using OpenCiv1.Graphics;

namespace OpenCiv1.Enhancements
{
	/// <summary>
	/// The house rule 'Stronger computer players'. They follow the same rules as before, know nothing more and get nothing for free,
	/// but they keep defenders where enemies are near, and attack over the sea with full ships instead of single units.
	/// Everything that isn't decided here is decided by the original <see cref="AIEngine"/>
	/// </summary>
	public class SmartOpponents
	{
		/// <summary>One attack over the sea at a time for each civilization</summary>
		private class Invasion
		{
			public int CityID;
			/// <summary>The water where the units leave the ship</summary>
			public GPoint Sea;
			/// <summary>Where the units come together</summary>
			public int PortID;
			public int AttackerCount;
			public readonly HashSet<int> Attackers = new();
		}

		private const int Width = 80, Height = 50;
		private const int Unreachable = int.MaxValue;

		private readonly OpenCiv1Game parent;
		// It's made again in each turn, so nothing has to be stored with the game
		private readonly Invasion?[] invasions = new Invasion?[8];

		public SmartOpponents(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		/// <summary>The civilizations that use it when the rule is on. The tests let them play against the original ones</summary>
		public int PlayerFlags { get; set; } = 0xfe;

		/// <summary>What happened, for the tests</summary>
		public int Landings { get; private set; }

		private GameData Data => this.parent.GameData;
		private MapManagement Map => this.parent.MapManagement;

		public void Reset()
		{
			Array.Clear(this.invasions);
			this.Landings = 0;
		}

		public bool IsSmart(int playerID) => this.parent.Rules.SmartOpponents && playerID > 0 && playerID < 8 &&
			(this.PlayerFlags & (1 << playerID)) != 0 && !this.parent.IsHumanPlayer(playerID);

		#region What they know
		private UnitDefinition Define(UnitTypeEnum unitType) => this.Data.Units[(int)unitType];

		private bool IsHostile(int playerID, int otherID) => otherID >= 0 && playerID != otherID && !this.parent.Rules.IsPeace(this.Data.TurnCount, playerID, otherID) &&
			(otherID == 0 || (this.Data.Players[playerID].Diplomacy[otherID] & (DiplomacyFlagsEnum.Peace | DiplomacyFlagsEnum.PeaceTreaty)) != DiplomacyFlagsEnum.Peace);

		/// <summary>
		/// The same cities as in the original, see <see cref="AIEngine.RecalculateStatsAndPolicies"/>
		/// </summary>
		private bool KnowsCity(int playerID, City city) => city.PlayerID != this.Data.HumanPlayerID || this.Data.TurnCount * this.Data.DifficultyLevel > 200 ||
			(this.Data.MapVisibility[city.Position.X, city.Position.Y] & (1 << playerID)) != 0;

		private IEnumerable<GPoint> GetNeighbors(GPoint cell)
		{
			for (int i = 1; i < 9; i++)
			{
				GPoint neighbor = new(this.Map.AdjustXPosition(cell.X + this.parent.MoveDirections[i].X), cell.Y + this.parent.MoveDirections[i].Y);

				if (this.Map.ValidateMapCoordinates(neighbor))
				{
					yield return neighbor;
				}
			}
		}

		private int GetDirection(GPoint from, GPoint to)
		{
			for (int i = 1; i < 9; i++)
			{
				if (this.Map.AdjustXPosition(from.X + this.parent.MoveDirections[i].X) == to.X && from.Y + this.parent.MoveDirections[i].Y == to.Y)
					return i;
			}

			return 0;
		}

		private bool IsWater(GPoint cell) => this.Map.GetTerrainType(cell) == TerrainTypeEnum.Water;

		private bool IsCity(GPoint cell) => this.Map.GetVisibleTerrainImprovements(cell.X, cell.Y).HasFlag(TerrainImprovementFlagsEnum.City);

		private IEnumerable<City> GetCities(int playerID) => this.Data.Cities.Where(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == playerID);

		private static bool IsAttacker(UnitDefinition unit) => unit.MovementType == UnitMovementTypeEnum.Land && unit.UnitRoleType == UnitStrategyTypeEnum.LandAttack;

		private static bool IsDefender(UnitDefinition unit) => unit.MovementType == UnitMovementTypeEnum.Land && unit.UnitRoleType == UnitStrategyTypeEnum.Defense;

		private static bool IsTransport(UnitDefinition unit) => unit.MovementType == UnitMovementTypeEnum.Water && unit.TransportCapacity > 0;

		private int CountUnits(int playerID, GPoint cell, Func<UnitDefinition, bool> filter) =>
			this.Data.Players[playerID].Units.Count(unit => unit.UnitType != UnitTypeEnum.None && unit.Position == cell && filter(Define(unit.UnitType)));

		/// <summary>
		/// Two units of a city can be stored in it instead of the list
		/// </summary>
		private int CountDefenders(City city) => CountUnits(city.PlayerID, city.Position, IsDefender) +
			city.FirstFortifiedCityUnits.Count(unit => unit != -1 && IsDefender(this.Data.Units[unit & 0x3f]));

		/// <summary>
		/// The enemies which can soon attack this place, as far as they are seen
		/// </summary>
		private int CountThreats(int playerID, GPoint cell)
		{
			int count = 0;

			for (int i = 0; i < 8; i++)
			{
				if (!IsHostile(playerID, i))
					continue;

				foreach (Unit unit in this.Data.Players[i].Units)
				{
					if (unit.UnitType == UnitTypeEnum.None || (unit.VisibleByPlayer & (1 << playerID)) == 0)
						continue;

					UnitDefinition definition = Define(unit.UnitType);
					int distance = this.Map.GetDistance(unit.Position, cell);

					if ((IsAttacker(definition) && distance <= 2 + definition.MoveCount && !IsCity(unit.Position)) || (IsTransport(definition) && distance <= 5 && IsWater(unit.Position)))
					{
						count++;
					}
				}
			}

			return count;
		}

		private int GetNeededDefenders(City city)
		{
			int count = 1 + (city.ActualSize / 6) + Math.Min(2, CountThreats(city.PlayerID, city.Position));

			// A young civilization needs settlers more than soldiers
			return Math.Min(4, (city.HasImprovement(ImprovementEnum.Palace) && city.ActualSize >= 5) ? Math.Max(2, count) : count);
		}
		#endregion

		#region The plan for a turn
		/// <summary>
		/// Called before the civilization moves
		/// </summary>
		public void Plan(int playerID)
		{
			if (!IsSmart(playerID))
				return;

			Player player = this.Data.Players[playerID];

			KeepDefenders(playerID);
			this.invasions[playerID] = FindInvasion(playerID);

			for (int i = 0; i < player.Units.Length; i++)
			{
				// Who waited for a ship is free again when the plan has changed
				if (player.Units[i].UnitType != UnitTypeEnum.None && IsAttacker(Define(player.Units[i].UnitType)) && !IsWater(player.Units[i].Position) &&
					!(this.invasions[playerID]?.Attackers.Contains(i) ?? false))
				{
					player.Units[i].ClearStatusFlags(UnitStatusEnum.Sentry);
				}
			}

			foreach (int unitID in this.invasions[playerID]?.Attackers ?? new())
			{
				Unit unit = player.Units[unitID];
				GPoint port = this.Data.Cities[this.invasions[playerID]!.PortID].Position;

				if (unit.Position == port)
				{
					unit.Status |= UnitStatusEnum.Sentry;
					unit.GoToDestination = OpenCiv1Game.InvalidPosition;
				}
				else
				{
					unit.GoToDestination = port;
					unit.ClearStatusFlags(UnitStatusEnum.Sentry | UnitStatusEnum.Fortifying | UnitStatusEnum.Fortified);
				}
			}
		}

		private void KeepDefenders(int playerID)
		{
			Player player = this.Data.Players[playerID];
			bool bought = false;

			foreach (City city in GetCities(playerID).ToArray())
			{
				int defenders = CountDefenders(city), needed = GetNeededDefenders(city);

				if (defenders > needed)
					continue;

				foreach (Unit unit in player.Units)
				{
					if (unit.UnitType != UnitTypeEnum.None && unit.Position == city.Position && IsDefender(Define(unit.UnitType)))
					{
						unit.GoToDestination = OpenCiv1Game.InvalidPosition;

						if (!unit.Status.HasFlag(UnitStatusEnum.Fortified))
						{
							unit.Status |= UnitStatusEnum.Fortifying;
						}
					}
				}

				if (defenders == needed)
					continue;

				if (city.CurrentProductionID < 0 || !IsDefender(this.Data.Units[city.CurrentProductionID]))
				{
					// A wonder isn't given up without an enemy
					if (city.CurrentProductionID < -24 && defenders > 0 && CountThreats(playerID, city.Position) == 0)
						continue;

					this.parent.AIEngine.ChangeCityProduction(city.ID);
				}

				if (!bought && defenders < 2 && CountThreats(playerID, city.Position) > 0)
				{
					bought = Buy(player, city);
				}
			}
		}

		/// <summary>
		/// For the same price as everybody
		/// </summary>
		private bool Buy(Player player, City city)
		{
			if (city.CurrentProductionID < 0 || (city.Status & CityStatusEnum.CivilDisorder) != CityStatusEnum.None)
				return false;

			int cost = this.Data.Units[city.CurrentProductionID].Cost * 10;
			int missing = Math.Max(0, cost - city.ShieldsCount);
			int price = ((missing * missing) / 20) + (missing * 2);

			if (city.ShieldsCount == 0)
			{
				price *= 2;
			}

			if (missing == 0 || price > player.Coins)
				return false;

			city.ShieldsCount = (short)cost;
			player.Coins -= (short)price;

			return true;
		}

		private Invasion? FindInvasion(int playerID)
		{
			UnitTypeEnum ship = GetBestUnit(playerID, IsTransport, unit => (unit.TransportCapacity * 10) + unit.MoveCount);
			UnitTypeEnum attacker = GetBestUnit(playerID, IsAttacker, GetAttackValue);
			Player player = this.Data.Players[playerID];

			if (attacker == UnitTypeEnum.None || (ship == UnitTypeEnum.None && !player.Units.Any(unit => unit.UnitType != UnitTypeEnum.None && IsTransport(Define(unit.UnitType)))))
				return null;

			int speed = (ship == UnitTypeEnum.None) ? 3 : Define(ship).MoveCount;
			// A trireme belongs to the coast
			int range = (ship is UnitTypeEnum.Trireme or UnitTypeEnum.None) ? 14 : 45;
			City[] targets = this.Data.Cities.Where(city => city.Status != CityStatusEnum.Invalid && IsHostile(playerID, city.PlayerID) && KnowsCity(playerID, city)).ToArray();

			if (targets.Length == 0)
				return null;

			Invasion? best = null, old = this.invasions[playerID];
			double bestScore = -20;

			foreach (City port in GetCities(playerID).Where(city => (city.Status & CityStatusEnum.WaterAccess) != CityStatusEnum.None && CountDefenders(city) > 0))
			{
				int[,] distances = GetSeaDistances(playerID, port.Position);
				int portGroup = this.Map.GetGroupID(port.Position);

				foreach (City city in targets)
				{
					// The army goes there on foot
					if (this.Map.GetGroupID(city.Position) == portGroup)
						continue;

					(GPoint sea, int distance) = FindLandingSea(playerID, city, distances);

					if (distance > range)
						continue;

					int defenders = CountKnownDefenders(playerID, city);
					double score = Math.Min(10, (int)city.ActualSize) - (distance / (double)speed) - (defenders * 2) - (city.HasImprovement(ImprovementEnum.CityWalls) ? 5 : 0) +
						// The army should already be there, and the plan shouldn't change in each turn
						Math.Min(4, CountUnits(playerID, port.Position, IsAttacker)) + ((old?.CityID == city.ID) ? 4 : 0) + ((old?.PortID == port.ID) ? 2 : 0);

					if (score > bestScore)
					{
						bestScore = score;
						best = new() { CityID = city.ID, PortID = port.ID, Sea = sea, AttackerCount = Math.Clamp(defenders + 2, 3, 6) };
					}
				}
			}

			if (best != null)
			{
				GPoint port = this.Data.Cities[best.PortID].Position;
				int group = this.Map.GetGroupID(port);

				foreach (int unitID in Enumerable.Range(0, player.Units.Length).Where(i => player.Units[i].UnitType != UnitTypeEnum.None && IsAttacker(Define(player.Units[i].UnitType)) &&
					!IsWater(player.Units[i].Position) && this.Map.GetGroupID(player.Units[i].Position) == group && this.Map.GetDistance(player.Units[i].Position, port) <= 12 &&
					// Somebody who stands in front of an enemy stays there
					!this.parent.UnitManagement.F0_1866_1750_IsUnitOrCityNear(playerID, player.Units[i].Position.X, player.Units[i].Position.Y))
					.OrderBy(i => this.Map.GetDistance(player.Units[i].Position, port)).ThenBy(i => i).Take(best.AttackerCount))
				{
					best.Attackers.Add(unitID);
				}
			}

			return best;
		}

		private int CountKnownDefenders(int playerID, City city)
		{
			int seen = this.Data.Players[city.PlayerID].Units.Count(unit => unit.UnitType != UnitTypeEnum.None && unit.Position == city.Position &&
				(unit.VisibleByPlayer & (1 << playerID)) != 0 && Define(unit.UnitType).DefenseStrength > 0);

			// Nobody knows what's behind the walls, but a large city has more
			return Math.Max(seen, 1 + (city.ActualSize / 8));
		}

		/// <summary>
		/// The water beside a place for the army, which is beside the city
		/// </summary>
		private (GPoint Sea, int Distance) FindLandingSea(int playerID, City city, int[,] distances)
		{
			GPoint best = OpenCiv1Game.InvalidPosition;
			int bestDistance = Unreachable;

			foreach (GPoint land in GetNeighbors(city.Position).Where(cell => CanLand(playerID, cell)))
			{
				foreach (GPoint sea in GetNeighbors(land).Where(IsWater))
				{
					if (distances[sea.X, sea.Y] < bestDistance)
					{
						bestDistance = distances[sea.X, sea.Y];
						best = sea;
					}
				}
			}

			return (best, bestDistance);
		}

		private bool CanLand(int playerID, GPoint cell)
		{
			if (IsWater(cell) || IsCity(cell) || cell.Y < 1 || cell.Y > Height - 2)
				return false;

			int unitPlayerID = this.Map.GetCellActiveUnitPlayerID(cell.X, cell.Y);

			// More than two units of the computer can't stand together outside of a city
			return unitPlayerID == -1 || (unitPlayerID == playerID && CountUnits(playerID, cell, _ => true) < 2);
		}

		/// <summary>
		/// The number of moves for a ship to each cell
		/// </summary>
		private int[,] GetSeaDistances(int playerID, GPoint start)
		{
			int[,] distances = new int[Width, Height];
			Queue<GPoint> cells = new();

			for (int x = 0; x < Width; x++)
			{
				for (int y = 0; y < Height; y++)
				{
					distances[x, y] = Unreachable;
				}
			}

			distances[start.X, start.Y] = 0;
			cells.Enqueue(start);

			while (cells.TryDequeue(out GPoint cell))
			{
				foreach (GPoint next in GetNeighbors(cell))
				{
					if (distances[next.X, next.Y] != Unreachable || !IsWater(next))
						continue;

					int unitPlayerID = this.Map.GetCellActiveUnitPlayerID(next.X, next.Y);

					if (unitPlayerID != -1 && unitPlayerID != playerID)
						continue;

					distances[next.X, next.Y] = distances[cell.X, cell.Y] + 1;
					cells.Enqueue(next);
				}
			}

			return distances;
		}
		#endregion

		#region Production
		private static double GetAttackValue(UnitDefinition unit) => Math.Pow(unit.AttackStrength, 1.5) * (0.8 + (unit.MoveCount * 0.2)) / Math.Max(1, (int)unit.Cost);

		private UnitTypeEnum GetBestUnit(int playerID, Func<UnitDefinition, bool> filter, Func<UnitDefinition, double> getValue)
		{
			UnitTypeEnum best = UnitTypeEnum.None;
			double bestValue = 0;

			for (int i = 0; i < 28; i++)
			{
				UnitDefinition unit = this.Data.Units[i];

				if (filter(unit) && this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, unit.RequiredTechnology) &&
					!this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, unit.CancelTechnology) && getValue(unit) > bestValue)
				{
					best = (UnitTypeEnum)i;
					bestValue = getValue(unit);
				}
			}

			return best;
		}

		/// <returns>The unit the city should build, or null if the original decides</returns>
		public int? GetProduction(int playerID, int cityID)
		{
			if (!IsSmart(playerID))
				return null;

			City city = this.Data.Cities[cityID];
			Player player = this.Data.Players[playerID];

			if (player.UnitCount >= 110)
				return null;

			if (CountDefenders(city) < GetNeededDefenders(city))
			{
				// The strongest, and the cheapest of them
				UnitTypeEnum defender = GetBestUnit(playerID, IsDefender, unit => (unit.DefenseStrength * 100) - unit.Cost);

				if (defender != UnitTypeEnum.None)
					return (int)defender;
			}

			if (this.invasions[playerID] is not Invasion invasion || this.Data.Cities[invasion.PortID].PlayerID != playerID)
				return null;

			GPoint port = this.Data.Cities[invasion.PortID].Position;
			int distance = this.Map.GetDistance(city.Position, port);

			if (distance > 6 || this.Map.GetGroupID(city.Position) != this.Map.GetGroupID(port))
				return null;

			int coming = invasion.Attackers.Count + GetCities(playerID).Count(other => other.ID != cityID && other.CurrentProductionID >= 0 && IsAttacker(this.Data.Units[other.CurrentProductionID]));

			if (cityID == invasion.PortID && coming > 0)
			{
				int ships = player.Units.Count(unit => unit.UnitType != UnitTypeEnum.None && IsTransport(Define(unit.UnitType))) +
					GetCities(playerID).Count(other => other.ID != cityID && other.CurrentProductionID >= 0 && IsTransport(this.Data.Units[other.CurrentProductionID]));
				UnitTypeEnum ship = GetBestUnit(playerID, IsTransport, unit => (unit.TransportCapacity * 10) + unit.MoveCount);

				if (ships == 0 && ship != UnitTypeEnum.None)
					return (int)ship;
			}

			if (coming < invasion.AttackerCount)
			{
				UnitTypeEnum attacker = GetBestUnit(playerID, IsAttacker, GetAttackValue);

				if (attacker != UnitTypeEnum.None)
					return (int)attacker;
			}

			return null;
		}
		#endregion

		#region Moves
		/// <returns>The command for the unit like in <see cref="AIEngine.F0_25fb_0c9d_MoveUnit"/>, or null if the original decides</returns>
		public int? GetMove(int playerID, int unitID)
		{
			if (!IsSmart(playerID))
				return null;

			Unit unit = this.Data.Players[playerID].Units[unitID];
			UnitDefinition definition = Define(unit.UnitType);

			if (IsTransport(definition))
				return GetShipMove(playerID, unitID);

			if (!IsAttacker(definition) && !IsDefender(definition))
				return null;

			if (IsWater(unit.Position))
				return GetLandingMove(playerID, unit);

			if (IsAttacker(definition))
			{
				if (GetAttack(playerID, unit, definition) is int attack)
					return attack;

				if (this.invasions[playerID] is Invasion invasion && invasion.Attackers.Contains(unitID))
				{
					if (unit.Position == this.Data.Cities[invasion.PortID].Position)
						return 's';

					// Follows the way to the port
					if (unit.GoToDestination.X != -1)
						return 0;
				}
			}
			else if (IsCity(unit.Position) && this.Map.GetCityByLocation(unit.Position.X, unit.Position.Y) is int cityID && cityID >= 0 && this.Data.Cities[cityID].PlayerID == playerID &&
				CountDefenders(this.Data.Cities[cityID]) <= GetNeededDefenders(this.Data.Cities[cityID]))
			{
				return 'f';
			}

			return null;
		}

		/// <summary>
		/// The units beside an enemy's city attack together, or wait for the others
		/// </summary>
		private int? GetAttack(int playerID, Unit unit, UnitDefinition definition)
		{
			foreach (GPoint cell in GetNeighbors(unit.Position).Where(IsCity))
			{
				int cityID = this.Map.GetCityByLocation(cell.X, cell.Y);

				if (cityID < 0 || !IsHostile(playerID, this.Data.Cities[cityID].PlayerID))
					continue;

				int direction = GetDirection(unit.Position, cell);

				if (this.Map.GetCellActiveUnitID(cell.X, cell.Y) == -1)
					return direction;

				// An attack with less than the full strength is wasted
				if (unit.RemainingMoves < 3)
					return ' ';

				int friends = this.Data.Players[playerID].Units.Count(other => other.UnitType != UnitTypeEnum.None && IsAttacker(Define(other.UnitType)) &&
					!IsWater(other.Position) && this.Map.GetDistance(other.Position, cell) <= 1);

				if (friends >= 2 || definition.AttackStrength >= 6 || CountKnownDefenders(playerID, this.Data.Cities[cityID]) <= 1)
					return direction;
			}

			return null;
		}

		private int GetLandingMove(int playerID, Unit unit)
		{
			GPoint target = (this.invasions[playerID] is Invasion invasion) ? this.Data.Cities[invasion.CityID].Position : OpenCiv1Game.InvalidPosition;
			GPoint? best = null;
			int bestScore = int.MinValue;

			foreach (GPoint cell in GetNeighbors(unit.Position).Where(cell => CanLand(playerID, cell)))
			{
				// Beside the city, on hills if there are some, and not all in one place
				int score = ((target.X != -1) ? -10 * Math.Max(1, this.Map.GetDistance(cell, target)) : 0) + this.Data.Terrains[(int)this.Map.GetTerrainType(cell)].DefenseBonus -
					CountUnits(playerID, cell, _ => true);

				if (score > bestScore)
				{
					bestScore = score;
					best = cell;
				}
			}

			if (best == null)
				return ' ';

			this.Landings++;

			return GetDirection(unit.Position, best.Value);
		}

		private int? GetShipMove(int playerID, int unitID)
		{
			Player player = this.Data.Players[playerID];
			Unit ship = player.Units[unitID];
			Unit[] cargo = player.Units.Where(unit => unit.UnitType != UnitTypeEnum.None && unit.Position == ship.Position && Define(unit.UnitType).MovementType == UnitMovementTypeEnum.Land &&
				(IsWater(ship.Position) || !(unit.Status.HasFlag(UnitStatusEnum.Fortified) || unit.Status.HasFlag(UnitStatusEnum.Fortifying)))).ToArray();

			// Settlers look for a new home like before
			if (this.invasions[playerID] is not Invasion invasion || cargo.Any(unit => unit.UnitType == UnitTypeEnum.Settler) || this.Data.Cities[invasion.PortID].PlayerID != playerID)
				return null;

			GPoint port = this.Data.Cities[invasion.PortID].Position;
			int attackers = cargo.Count(unit => IsAttacker(Define(unit.UnitType)));

			if (ship.Position == port)
			{
				if (attackers < Math.Min(Define(ship.UnitType).TransportCapacity, invasion.AttackerCount))
					return ' ';
			}
			else if (attackers == 0 || !IsWater(ship.Position))
			{
				return GetSeaStep(playerID, ship, port);
			}

			if (ship.Position == invasion.Sea)
			{
				// The ship has done its work for this turn
				ship.RemainingMoves = 0;

				return 'u';
			}

			return GetSeaStep(playerID, ship, invasion.Sea);
		}

		private int? GetSeaStep(int playerID, Unit ship, GPoint target)
		{
			// From the target back to the ship
			int[,] distances = GetSeaDistances(playerID, target);
			int bestDistance = distances[ship.Position.X, ship.Position.Y];
			GPoint? best = null;

			foreach (GPoint cell in GetNeighbors(ship.Position))
			{
				if (distances[cell.X, cell.Y] < bestDistance)
				{
					bestDistance = distances[cell.X, cell.Y];
					best = cell;
				}
			}

			return (best == null) ? null : GetDirection(ship.Position, best.Value);
		}
		#endregion
	}
}
