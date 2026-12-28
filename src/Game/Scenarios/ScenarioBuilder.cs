using OpenCiv1.Editor;
using OpenCiv1.Graphics;

namespace OpenCiv1.Scenarios
{
	/// <summary>
	/// Places the civilizations of a scenario on the map
	/// </summary>
	public class ScenarioBuilder
	{
		public readonly EditorDocument Document;
		/// <summary>The civilizations that take part, in the order of the players</summary>
		public readonly IReadOnlyList<ScenarioNation> Nations;

		/// <summary>For everything that isn't the same in each game, a challenge gives it a fixed start</summary>
		public Random Random { get; init; } = new();

		public ScenarioBuilder(EditorDocument document, IReadOnlyList<ScenarioNation> nations)
		{
			this.Document = document;
			this.Nations = nations;

			foreach (ScenarioNation nation in nations)
			{
				int id = nation.PlayerID;

				document.GetPlayer(id).NationalityID = (short)nation.NationalityID;
				document.ActivatePlayer(id);
				document.SetPlayerTexts(id, nation.Leader, nation.Nation, nation.Nationality);

				int science = document.Game.GameData.Nations[nation.NationalityID].Ideology + 3;
				document.SetTaxes(id, 9 - science, science);
			}
		}

		public static GPoint GetCell((int X, int Y) place) => new(place.X, place.Y);

		public void Units(int playerID, (int X, int Y) place, params UnitTypeEnum[] units) => Units(playerID, place, false, units);

		/// <summary>
		/// Land units stay fortified in a city, the others wait for orders
		/// </summary>
		public void Units(int playerID, (int X, int Y) place, bool veteran, params UnitTypeEnum[] units)
		{
			GPoint cell = GetCell(place);
			bool city = this.Document.GetCityID(cell) != -1;
			bool defended = false;

			foreach (UnitTypeEnum type in units)
			{
				int unitID = this.Document.AddUnit(playerID, type, cell, veteran);

				if (city && this.Document.GetUnitDefinition(type) is { MovementType: UnitMovementTypeEnum.Land } definition && definition.DefenseStrength > 0 &&
					(!defended || definition.DefenseStrength >= definition.AttackStrength) && type is not (UnitTypeEnum.Settler or UnitTypeEnum.Diplomat or UnitTypeEnum.Caravan))
				{
					this.Document.SetOrder(playerID, unitID, UnitStatusEnum.Fortified);
					defended = true;
				}
			}
		}

		/// <summary>
		/// A city with fields and mines around it. The first city of a player is the capital
		/// </summary>
		public int City(int playerID, string name, (int X, int Y) place, int size, ImprovementEnum[] improvements, params UnitTypeEnum[] units)
		{
			GPoint cell = GetCell(place);
			int cityID = this.Document.AddCity(playerID, cell, size);

			this.Document.RenameCity(cityID, name);

			foreach (ImprovementEnum improvement in improvements)
			{
				this.Document.SetCityImprovement(cityID, improvement, true);
			}

			int count = size + 1;

			foreach (GPoint field in this.Document.GetBrushCells(cell, 3).Where(field => field != cell && this.Document.GetCityID(field) == -1))
			{
				TerrainTypeEnum terrain = this.Document.GetTerrain(field);

				if (count > 0 && terrain is TerrainTypeEnum.Grassland or TerrainTypeEnum.Plains or TerrainTypeEnum.River or TerrainTypeEnum.Hills or TerrainTypeEnum.Desert)
				{
					this.Document.AddImprovement(new[] { field }, TerrainImprovementFlagsEnum.Road);
					this.Document.AddImprovement(new[] { field }, (terrain == TerrainTypeEnum.Hills) ? TerrainImprovementFlagsEnum.Mines : TerrainImprovementFlagsEnum.Irrigation);
					count--;
				}
			}

			Units(playerID, place, units);

			return cityID;
		}

		/// <summary>
		/// Builds roads or railroads between the near cities of a player. Each city is connected only once, so there are no parallel ones
		/// </summary>
		public void Connect(int playerID, TerrainImprovementFlagsEnum road, int maximumLength)
		{
			GPoint[] cities = this.Document.GetCities(playerID).Select(city => city.Position).ToArray();
			// The number of the network each city belongs to
			int[] network = Enumerable.Range(0, cities.Length).ToArray();
			IEnumerable<(int From, int To, int Distance)> pairs = Enumerable.Range(0, cities.Length).SelectMany(from => Enumerable.Range(from + 1, cities.Length - from - 1)
				.Select(to => (from, to, this.Document.Game.MapManagement.GetDistance(cities[from], cities[to])))).Where(pair => pair.Item3 <= maximumLength).OrderBy(pair => pair.Item3);

			foreach ((int from, int to, _) in pairs)
			{
				if (network[from] != network[to] && FindPath(cities[from], cities[to]) is List<GPoint> path)
				{
					this.Document.AddImprovement(path, road);

					int old = network[to];
					network = network.Select(number => (number == old) ? network[from] : number).ToArray();
				}
			}

			List<GPoint>? FindPath(GPoint from, GPoint to)
			{
				Dictionary<GPoint, (int Cost, GPoint Previous)> found = new() { [from] = (0, from) };
				PriorityQueue<GPoint, int> queue = new();
				queue.Enqueue(from, 0);

				while (queue.TryDequeue(out GPoint cell, out int cost) && cell != to)
				{
					if (cost > found[cell].Cost)
						continue;

					foreach (GPoint next in this.Document.GetBrushCells(cell, 3))
					{
						int nextCost = GetCost(next);
						// A straight line is nicer than one with corners
						int total = cost + nextCost + ((next.X != cell.X && next.Y != cell.Y) ? 1 : 0);

						if (nextCost >= 0 && total <= maximumLength * 15 && (!found.TryGetValue(next, out (int Cost, GPoint) old) || old.Cost > total))
						{
							found[next] = (total, cell);
							queue.Enqueue(next, total);
						}
					}
				}

				if (!found.ContainsKey(to))
					return null;

				List<GPoint> path = new() { to };

				while (path[^1] != from)
				{
					path.Add(found[path[^1]].Previous);
				}

				return path;
			}

			// -1 if it isn't possible
			int GetCost(GPoint cell)
			{
				int city = this.Document.GetCityID(cell);

				return this.Document.GetTerrain(cell) switch
				{
					_ when city != -1 => (this.Document.GetCity(city).PlayerID == playerID) ? 2 : -1,
					TerrainTypeEnum.Water or TerrainTypeEnum.Arctic => -1,
					_ when this.Document.GetImprovements(cell).HasFlag(road) => 3,
					TerrainTypeEnum.Mountains => 40,
					// Nobody builds through the Sahara
					TerrainTypeEnum.Desert => 25,
					TerrainTypeEnum.Jungle or TerrainTypeEnum.Swamp => 20,
					_ => 10
				};
			}
		}

		/// <summary>
		/// Shows everything around the cities of a player, or the whole world
		/// </summary>
		public void Explore(int playerID, int distance)
		{
			GPoint[] cities = this.Document.GetCities(playerID).Select(city => city.Position).ToArray();

			this.Document.SetVisibility(EditorDocument.AllCells().Where(cell => cities.Any(city => this.Document.Game.MapManagement.GetDistance(city, cell) <= distance)).ToArray(), playerID, true);
		}

		/// <summary>
		/// There are no villages of minor tribes that could be discovered
		/// </summary>
		public void RemoveVillages()
		{
			foreach (GPoint cell in EditorDocument.AllCells())
			{
				this.Document.Game.GameData.MapVisibility[cell.X, cell.Y] |= 1;
			}
		}

#if EXPANDED
		/// <summary>The year from which a nation with the needed knowledge has a new advance</summary>
		private static readonly (TechnologyAdvanceEnum Technology, int Year)[] laterAdvances =
		{
			(TechnologyAdvanceEnum.WarriorCode, -3000), (TechnologyAdvanceEnum.Seafaring, -900), (TechnologyAdvanceEnum.Leadership, 1650), (TechnologyAdvanceEnum.Economics, 1776),
			(TechnologyAdvanceEnum.Sanitation, 1850), (TechnologyAdvanceEnum.Tactics, 1870), (TechnologyAdvanceEnum.Refrigeration, 1880), (TechnologyAdvanceEnum.MachineTools, 1890),
			(TechnologyAdvanceEnum.Radio, 1920), (TechnologyAdvanceEnum.GuerillaWarfare, 1937), (TechnologyAdvanceEnum.AmphibiousWarfare, 1942), (TechnologyAdvanceEnum.CombinedArms, 1944),
			(TechnologyAdvanceEnum.Espionage, 1947), (TechnologyAdvanceEnum.Miniaturization, 1965), (TechnologyAdvanceEnum.Environmentalism, 1970), (TechnologyAdvanceEnum.Stealth, 1981)
		};

		/// <summary>
		/// The scenarios only name the advances of the original game. The new ones follow from what a nation knows, and from the time
		/// </summary>
		private void AddLaterAdvances()
		{
			for (int playerID = 1; playerID < 8; playerID++)
			{
				if (!this.Document.IsActive(playerID))
					continue;

				// The order is the one of history, so an advance another one needs comes first. The scenarios often forget pottery
				foreach ((TechnologyAdvanceEnum technology, int year) in laterAdvances)
				{
					if (this.Document.Game.GameData.Year >= year && this.Document.GetRequiredTechnologies(technology).All(needed => needed == TechnologyAdvanceEnum.Pottery || this.Document.HasTechnology(playerID, needed)))
					{
						this.Document.SetTechnology(playerID, technology, true);
					}
				}
			}
		}

#endif
		public void Technologies(int playerID, params TechnologyAdvanceEnum[] technologies)
		{
			foreach (TechnologyAdvanceEnum technology in technologies)
			{
				this.Document.SetTechnology(playerID, technology, true);
			}
		}

		public void Government(int playerID, GovernmentTypeEnum government, int coins)
		{
			this.Document.SetGovernment(playerID, government);
			this.Document.SetCoins(playerID, coins);
		}

		public void Wonder(WonderEnum wonder, int cityID) => this.Document.SetWonderCity((int)wonder, cityID);

		public void War(int playerID, params int[] others) => SetRelations(playerID, others, false);

		public void Peace(int playerID, params int[] others) => SetRelations(playerID, others, true);

		private void SetRelations(int playerID, int[] others, bool peace)
		{
			foreach (int other in others)
			{
				this.Document.SetRelation(playerID, other, true, peace);
			}
		}

		public void Finish()
		{
#if EXPANDED
			AddLaterAdvances();
#endif
			foreach (ScenarioNation nation in this.Nations)
			{
				// The center of the world map of this player
				GPoint? home = this.Document.GetCities(nation.PlayerID).FirstOrDefault()?.Position ?? this.Document.GetUnits(nation.PlayerID).FirstOrDefault()?.Position;

				if (home is GPoint position)
				{
					this.Document.GetPlayer(nation.PlayerID).XStart = (short)position.X;
				}
			}
		}
	}
}
