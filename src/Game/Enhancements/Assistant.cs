using OpenCiv1.Graphics;

namespace OpenCiv1.Enhancements
{
	public enum CityProblemType
	{
		Disorder,
		DisorderSoon,
		Hunger,
		LosesUnits,
		EnemyNear,
		NoDefender,
		NothingToBuild
	}

	public record CityProblem(CityProblemType Type, string Text);

	/// <param name="Food">What's left for the storage each turn, negative if the storage gets smaller</param>
	/// <param name="Shields">What's left for the production each turn</param>
	/// <param name="Turns">Until the production is finished, 0 if it never is</param>
	public record CitySummary(int ID, string Name, int Size, GPoint Position, int Food, int Shields, int Trade, string Production, int Turns, IReadOnlyList<CityProblem> Problems, int QueueLength = 0);

	/// <summary>
	/// Answers questions about the running game. Everything here runs on the game thread while it waits for orders,
	/// the screens only ask with <see cref="Request"/> and read the finished result
	/// </summary>
	public class Assistant
	{
		private readonly OpenCiv1Game parent;

		private volatile bool requested = false;
		private volatile int cityToOpen = -1;
		private volatile IReadOnlyList<CitySummary>? cities = null;
		private volatile int queueCity = -1;
		private volatile int[]? newQueue = null;
		private volatile QueuePage? queue = null;

		// The problems each player already knows, and the turn that was stopped because of a new one
		private readonly HashSet<(int CityID, CityProblemType Type)>[] knownProblems = new HashSet<(int, CityProblemType)>[8];
		private readonly int[] checkedTurn = new int[8];
		private readonly bool[] stopped = new bool[8];

		public Assistant(OpenCiv1Game parent)
		{
			this.parent = parent;
			Array.Fill(this.checkedTurn, -1);

			for (int i = 0; i < this.knownProblems.Length; i++)
			{
				this.knownProblems[i] = new();
			}
		}

		/// <summary>The result of the last request, null while the game works on it</summary>
		public IReadOnlyList<CitySummary>? Cities => this.cities;

		/// <summary>The number of cities with problems at the end of this turn, 0 while units still wait</summary>
		public volatile int ProblemCount = 0;

		/// <summary>For the beginner, about the unit that waits now</summary>
		public volatile GuideTip? Tip = null;

		public void Request()
		{
			this.cities = null;
			this.requested = true;
		}

		/// <summary>The result of <see cref="RequestQueue"/>, null while the game works on it</summary>
		public QueuePage? Queue => this.queue;

		/// <param name="items">What the city should build next, or null to only show it</param>
		public void RequestQueue(int cityID, IEnumerable<int>? items = null)
		{
			this.queue = null;
			this.newQueue = items?.ToArray();
			this.queueCity = cityID;
		}

		/// <summary>The game should stop to wait for a key and call <see cref="HandleRequests"/></summary>
		public bool HasRequest => this.requested || this.queueCity != -1 || this.cityToOpen != -1;

		public void OpenCity(int cityID) => this.cityToOpen = cityID;

		/// <summary>
		/// Called by the game while it waits for orders
		/// </summary>
		/// <returns>The city the player wants to see, or -1</returns>
		public int HandleRequests(int playerID)
		{
			if (this.requested)
			{
				this.requested = false;
				this.cities = GetCities(playerID);
			}

			int queueCityID = this.queueCity;

			if (queueCityID != -1)
			{
				int[]? items = this.newQueue;
				this.queueCity = -1;

				if (IsOwnCity(queueCityID, playerID))
				{
					if (items != null)
					{
						this.parent.BuildQueues.Set(queueCityID, items);
					}

					this.queue = this.parent.BuildQueues.GetPage(queueCityID);
				}
			}

			int cityID = this.cityToOpen;
			this.cityToOpen = -1;

			return IsOwnCity(cityID, playerID) ? cityID : -1;
		}

		private bool IsOwnCity(int cityID, int playerID) => cityID >= 0 && cityID < this.parent.GameData.Cities.Length && this.parent.GameData.Cities[cityID].Status != CityStatusEnum.Invalid &&
			this.parent.GameData.Cities[cityID].PlayerID == playerID;

		/// <summary>
		/// The game calculates a city like for its reports. That can change the city, and looking at it must not
		/// </summary>
		public static T Look<T>(OpenCiv1Game game, City city, Func<T> calculate)
		{
			CityStatusEnum status = city.Status;
			uint workers = city.WorkerFlags;
			ushort specialWorkers = city.SpecialWorkerFlags;
			sbyte trade = city.BaseTrade;
			short shieldsCount = city.ShieldsCount;
			int fontID = game.Var_aa_Screen0_Rectangle.FontID;

			// Otherwise the function puts the two fortified units back into the city
			city.ClearStatusFlags(CityStatusEnum.FortifiedUnitsRestored);

			T result = calculate();

			city.Status = status;
			city.WorkerFlags = workers;
			city.SpecialWorkerFlags = specialWorkers;
			city.BaseTrade = trade;
			city.ShieldsCount = shieldsCount;
			game.Var_aa_Screen0_Rectangle.FontID = fontID;

			return result;
		}

		/// <summary>
		/// Called when no unit waits for orders any more
		/// </summary>
		/// <returns>True if the turn shouldn't end by itself, because the player doesn't know about a problem yet</returns>
		public bool CheckTurn(int playerID)
		{
			if (!EnhancementSettings.IsOn(Enhancement.TurnCheck) || playerID != this.parent.GameData.HumanPlayerID)
				return false;

			(int CityID, CityProblemType Type)[] problems = GetCities(playerID).SelectMany(city => city.Problems.Select(problem => (city.ID, problem.Type))).ToArray();
			int turn = this.parent.GameData.TurnCount;

			this.ProblemCount = problems.Select(problem => problem.CityID).Distinct().Count();

			if (this.checkedTurn[playerID] != turn)
			{
				this.checkedTurn[playerID] = turn;
				this.stopped[playerID] = false;
			}

			// The turn stays open after the first problem was solved, there could be another one
			this.stopped[playerID] |= problems.Any(problem => !this.knownProblems[playerID].Contains(problem));
			this.knownProblems[playerID].Clear();
			this.knownProblems[playerID].UnionWith(problems);

			return this.stopped[playerID];
		}

		public IReadOnlyList<CitySummary> GetCities(int playerID)
		{
			GameData data = this.parent.GameData;
			List<CitySummary> list = new();
			GPoint[] enemies = FindEnemies(this.parent, playerID).ToArray();

			foreach (City city in data.Cities.Where(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == playerID))
			{
				list.Add(GetSummary(city, enemies));
			}

			// The worst first
			return list.OrderBy(city => (city.Problems.Count > 0) ? (int)city.Problems.Min(problem => problem.Type) : int.MaxValue).ThenBy(city => city.Name, StringComparer.Ordinal).ToArray();
		}

		private CitySummary GetSummary(City city, GPoint[] enemies)
		{
			GameData data = this.parent.GameData;
			CityWorker worker = this.parent.CityWorker;
			Player player = data.Players[city.PlayerID];

			CityStatusEnum status = city.Status;
			int happiness = Look(this.parent, city, () => worker.F0_1d12_0045_ProcessCityState(city.ID, -1));
			int settlerFood = (player.GovernmentType is GovernmentTypeEnum.Anarchy or GovernmentTypeEnum.Despotism) ? 1 : 2;
			int food = worker.FoodResources - (settlerFood * this.parent.Var_e3c6) - (city.ActualSize * 2);
			int shields = worker.ProductionResources - this.parent.Var_d2f6;
			int tradeResources = worker.TradeResources;

			bool disorder = (status & CityStatusEnum.CivilDisorder) != CityStatusEnum.None;
			int product = city.CurrentProductionID;
			int cost = 10 * ((product >= 0) ? data.Units[product].Cost : data.GetImprovementType(-product).Cost);
			int missing = cost - city.ShieldsCount;
			int turns = (disorder && happiness < 0) ? 0 : (missing <= 0) ? 1 : (shields > 0) ? (missing + shields - 1) / shields : 0;
			List<CityProblem> problems = new();

			if (disorder && happiness < 0)
			{
				problems.Add(new(CityProblemType.Disorder, "Civil disorder"));
			}
			else if (happiness < 0)
			{
				problems.Add(new(CityProblemType.DisorderSoon, "Civil disorder next turn"));
			}

			if (city.FoodCount + food < 0)
			{
				problems.Add(new(CityProblemType.Hunger, "The food runs out"));
			}

			if (shields < 0)
			{
				problems.Add(new(CityProblemType.LosesUnits, "Not enough shields for its units"));
			}

			if (enemies.Any(enemy => this.parent.MapManagement.GetDistance(city.Position, enemy) <= 2))
			{
				problems.Add(new(CityProblemType.EnemyNear, "An enemy is near"));
			}

			if (!HasDefender(this.parent, city))
			{
				problems.Add(new(CityProblemType.NoDefender, "No defender"));
			}

			if (!CanFinishProduction(city))
			{
				problems.Add(new(CityProblemType.NothingToBuild, "Can't finish what it builds"));
			}
			else if (shields == 0 && missing > 0)
			{
				problems.Add(new(CityProblemType.NothingToBuild, "No shields left to build anything"));
			}

			return new CitySummary(city.ID, this.parent.Actions.F0_2459_08c6_GetCityName(city.ID).TrimEnd('\0', ' '), city.ActualSize, city.Position, food, shields, tradeResources,
				(product >= 0) ? data.Units[product].Name : data.GetImprovementType(-product).Name, turns, problems, this.parent.BuildQueues.Get(city.ID).Count);
		}

		public static bool HasDefender(OpenCiv1Game game, City city)
		{
			GameData data = game.GameData;

			return city.FirstFortifiedCityUnits.Any(unit => unit != -1) || data.Players[city.PlayerID].Units.Any(unit => unit.UnitType != UnitTypeEnum.None &&
				unit.Position == city.Position && data.Units[(int)unit.UnitType].DefenseStrength > 0 && data.Units[(int)unit.UnitType].MovementType == UnitMovementTypeEnum.Land &&
				// These have a strength of 1 only on paper
				!unit.UnitType.IsSettler() && !unit.UnitType.IsPeaceful());
		}

		/// <summary>
		/// The same conditions as in the city screen, which marks such a product
		/// </summary>
		private bool CanFinishProduction(City city)
		{
			GameData data = this.parent.GameData;
			int product = city.CurrentProductionID;

			return product switch
			{
				>= 0 => data.Players[city.PlayerID].UnitCount < 127,
				>= -Limits.Buildings => !city.HasImprovement(City.BitToImprovementEnum(-product - 1)),
				>= -Limits.Improvements => (data.SpaceshipFlags & (1 << city.PlayerID)) == 0,
				_ => data.WonderCityID[-product - Limits.Improvements] == -1
			};
		}

		/// <summary>
		/// Only the units the player can see on the map, and which could attack
		/// </summary>
		public static IEnumerable<GPoint> FindEnemies(OpenCiv1Game game, int playerID)
		{
			GameData data = game.GameData;

			for (int i = 0; i < 8; i++)
			{
				if (i == playerID || (i != 0 && data.Players[playerID].Diplomacy[i].HasFlag(DiplomacyFlagsEnum.Peace)))
					continue;

				foreach (Unit unit in data.Players[i].Units)
				{
					if (unit.UnitType != UnitTypeEnum.None && (unit.VisibleByPlayer & (1 << playerID)) != 0 && data.Units[(int)unit.UnitType].AttackStrength > 0 &&
						// Units in their own city are not on their way
						!game.MapManagement.GetTerrainImprovements(unit.Position.X, unit.Position.Y).HasFlag(TerrainImprovementFlagsEnum.City))
					{
						yield return unit.Position;
					}
				}
			}
		}
	}
}
