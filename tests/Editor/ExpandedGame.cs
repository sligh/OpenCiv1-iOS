#if EXPANDED
using System.Diagnostics;
using OpenCiv1.Editor;
using OpenCiv1.Enhancements;
using OpenCiv1.Graphics;
using OpenCiv1.Research;
using OpenCiv1.Scenarios;

namespace OpenCiv1.Tests
{
	/// <summary>
	/// What only Civilization Expanded has
	/// </summary>
	public static partial class Program
	{
		private static void RunExpanded()
		{
			Run("expanded: definitions", TestExpandedDefinitions);
			Run("expanded: effects in cities", TestExpandedCities);
			Run("expanded: needs of buildings", TestExpandedNeeds);
			Run("expanded: upkeep and unrest", TestExpandedUpkeep);
			Run("expanded: workshop", TestExpandedWorkshop);
			Run("expanded: defense", TestExpandedDefense);
			Run("expanded: partisans", TestExpandedPartisans);
			Run("expanded: spies", TestExpandedSpies);
			Run("expanded: flights", TestExpandedFlights);
			Run("expanded: game lengths", TestExpandedLengths);
			Run("expanded: saved games", TestExpandedSaves);
			Run("expanded: scenarios", TestExpandedScenarios);
			Run("expanded: pages", TestExpandedPages);
			Run("expanded: city view", TestExpandedCityView);
		}

		private static (EditorDocument Document, OpenCiv1Game Game, int PlayerID, City City) CreateExpanded()
		{
			Scenario scenario = Scenario.All.OfType<ColdWarScenario>().Single();
			EditorDocument document = scenario.Create(GetPlayers(scenario.Nations[0].NationalityID), 2);
			int playerID = document.HumanPlayerID;
			City city = document.GetCities(playerID).Where(item => item.Status.HasFlag(CityStatusEnum.WaterAccess) && document.GetBrushCells(item.Position, 3).Any(cell => document.GetTerrain(cell) == TerrainTypeEnum.Water)).MaxBy(item => item.ActualSize)!;

			document.SetAllTechnologies(playerID, true);

			return (document, document.Game, playerID, city);
		}

		/// <summary>Nobody knows the advance that ends the wonder</summary>
		private static void RestoreWonder(EditorDocument document, WonderEnum wonder)
		{
			for (int i = 1; i < 8; i++)
			{
				document.SetTechnology(i, document.Game.GameData.GetImprovementType(Limits.Improvements + (int)wonder).ObsoletesAfterDiscovery, false);
			}
		}

		private static void TestExpandedDefinitions()
		{
			GameData data = new();

			Expect(data.Units.Length == Limits.Units && data.TechnologyAdvances.Length >= Limits.Technologies, "Something is missing");

			for (int i = 0; i < Limits.Units; i++)
			{
				Expect((int)data.Units[i].UnitType == i, $"{data.Units[i].Name} has the wrong place");
			}

			for (int i = 1; i <= Limits.Improvements + Limits.Wonders; i++)
			{
				Expect(data.GetImprovementType(i).Name.Length > 2 && (i == 1 || data.GetImprovementType(i).Cost > 0), $"Improvement {i} is wrong");
			}

			// Each new advance is a branch at the side: nothing of the original needs one
			for (int i = 0; i < Limits.OriginalTechnologies; i++)
			{
				var advance = data.TechnologyAdvances[i];
				Expect((int)advance.RequiresTechnologyAdvance1 < Limits.OriginalTechnologies && (int)advance.RequiresTechnologyAdvance2 < Limits.OriginalTechnologies, $"{advance.Name} needs a new advance");
			}

			// And each of them is good for something
			for (int i = Limits.OriginalTechnologies; i < Limits.Technologies; i++)
			{
				TechnologyAdvanceEnum technology = (TechnologyAdvanceEnum)i;
				Expect(data.Units.Any(unit => unit.RequiredTechnology == technology) ||
					Enumerable.Range(2, Limits.Improvements + Limits.Wonders - 1).Any(item => data.GetImprovementType(item).RequiredDiscovery == technology), $"{data.TechnologyAdvances[i].Name} is good for nothing");
			}

			// The encyclopedia has a text for everything
			OpenCiv1Game game = EditorDocument.NewMap("").Game;

			foreach (string section in new[] { "BLURB0", "BLURB1", "BLURB2" })
			{
				int from = (section == "BLURB0") ? Limits.OriginalTechnologies : (section == "BLURB2") ? Limits.OriginalUnits : Limits.OriginalBuildings + 1;
				int to = (section == "BLURB0") ? Limits.Technologies : (section == "BLURB2") ? Limits.Units : Limits.Buildings + 1;

				for (int i = from; i < to; i++)
				{
					string name = (section == "BLURB0") ? data.TechnologyAdvances[i].Name : (section == "BLURB2") ? data.Units[i].Name : data.GetImprovementType(i).Name;
					Expect(ExpandedTexts.Find(section, "*" + name)?.Length > 40, $"{name} has no text in {section}");
				}
			}
		}

		private static void TestExpandedCities()
		{
			(EditorDocument document, OpenCiv1Game game, int playerID, City city) = CreateExpanded();

			// Everybody works at the sea or on irrigated land
			foreach (GPoint cell in document.GetBrushCells(city.Position, 5).Where(cell => document.GetCityID(cell) == -1 && document.GetTerrain(cell) != TerrainTypeEnum.Water).ToArray())
			{
				document.SetTerrain(new[] { cell }, TerrainTypeEnum.Plains);
				document.AddImprovement(new[] { cell }, TerrainImprovementFlagsEnum.Road);
			}

			document.SetCitySize(city.ID, 16);

			foreach (ImprovementEnum improvement in Enum.GetValues<ImprovementEnum>().Where(item => item is > ImprovementEnum.Palace and <= ImprovementEnum.SolarPlant))
			{
				document.SetCityImprovement(city.ID, improvement, false);
			}

			for (int i = 1; i <= Limits.Wonders; i++)
			{
				document.SetWonderCity(i, -1);
			}

			RestoreWonder(document, WonderEnum.KingRichardsCrusade);

			(int Food, int Shields, int Trade, int Income) Look()
			{
				document.ResetWorkers(city.ID);
				game.CityWorker.F0_1d12_0045_ProcessCityState(city.ID, -1);
				return (game.CityWorker.FoodResources, game.CityWorker.ProductionResources, game.CityWorker.TradeResources, game.CityWorker.CityIncome);
			}

			void Compare(string name, Action build, Action remove, Func<(int Food, int Shields, int Trade, int Income), (int Food, int Shields, int Trade, int Income), bool> better)
			{
				var before = Look();
				build();
				var after = Look();
				remove();
				Console.WriteLine($"         {name}: {before} > {after}");
				Expect(better(before, after), $"{name} has no effect");
				Expect(Look() == before, $"{name} leaves something behind");
			}

			void CompareBuilding(ImprovementEnum building, Func<(int Food, int Shields, int Trade, int Income), (int Food, int Shields, int Trade, int Income), bool> better) =>
				Compare(building.ToString(), () => document.SetCityImprovement(city.ID, building, true), () => document.SetCityImprovement(city.ID, building, false), better);

			CompareBuilding(ImprovementEnum.Harbour, (a, b) => b.Food > a.Food);
			CompareBuilding(ImprovementEnum.OffshorePlatform, (a, b) => b.Shields > a.Shields);
			CompareBuilding(ImprovementEnum.Superhighways, (a, b) => b.Trade > a.Trade);
			Compare("King Richard", () => document.SetWonderCity((int)WonderEnum.KingRichardsCrusade, city.ID), () => document.SetWonderCity((int)WonderEnum.KingRichardsCrusade, -1), (a, b) => b.Shields > a.Shields);

			document.SetCityImprovement(city.ID, ImprovementEnum.Factory, true);
			CompareBuilding(ImprovementEnum.SolarPlant, (a, b) => b.Shields > a.Shields);

			// More people stay only with a sewer
			document.SetCityImprovement(city.ID, ImprovementEnum.Aqueduct, true);
			Expect(!game.Expanded.CanBuild(city.ID, ImprovementEnum.StockExchange) && game.Expanded.CanBuild(city.ID, ImprovementEnum.SewerSystem), "The sewer isn't possible");
		}

		private static void TestExpandedNeeds()
		{
			(EditorDocument document, OpenCiv1Game game, int playerID, City city) = CreateExpanded();

			foreach (ImprovementEnum improvement in Enum.GetValues<ImprovementEnum>().Where(item => item is > ImprovementEnum.Palace and <= ImprovementEnum.SolarPlant))
			{
				document.SetCityImprovement(city.ID, improvement, false);
			}

			for (int i = 1; i <= Limits.Wonders; i++)
			{
				document.SetWonderCity(i, -1);
			}

			int[] choices = game.CityWorker.GetProductionChoices(playerID, city.ID);

			foreach ((ImprovementEnum building, ImprovementEnum needs) in new[] { (ImprovementEnum.SewerSystem, ImprovementEnum.Aqueduct), (ImprovementEnum.StockExchange, ImprovementEnum.Bank),
				(ImprovementEnum.ResearchLab, ImprovementEnum.University), (ImprovementEnum.SolarPlant, ImprovementEnum.Factory) })
			{
				Expect(!choices.Contains(-(int)building), $"{building} is possible at once");
				document.SetCityImprovement(city.ID, needs, true);
				Expect(game.CityWorker.GetProductionChoices(playerID, city.ID).Contains(-(int)building), $"{building} isn't possible");
			}

			foreach (ImprovementEnum building in new[] { ImprovementEnum.Harbour, ImprovementEnum.CoastalDefense, ImprovementEnum.Supermarket, ImprovementEnum.PoliceStation, ImprovementEnum.Superhighways,
				ImprovementEnum.Airport, ImprovementEnum.SAMBattery, ImprovementEnum.OffshorePlatform })
			{
				Expect(choices.Contains(-(int)building), $"{building} isn't possible");
			}

			Expect(choices.Count(item => item < -Limits.Improvements) == Limits.Wonders, "A wonder is missing");
			Expect(choices.Distinct().Count() == choices.Length && choices.Length <= Limits.Units + Limits.Improvements + Limits.Wonders, "Something is there twice");

			City? inland = document.GetCities(playerID).FirstOrDefault(item => !item.Status.HasFlag(CityStatusEnum.WaterAccess));
			Expect(inland == null || !game.CityWorker.GetProductionChoices(playerID, inland.ID).Contains(-(int)ImprovementEnum.Harbour), "A harbour without water");

			// A player without the advances doesn't see anything of it
			document.SetAllTechnologies(playerID, false);
			Expect(game.CityWorker.GetProductionChoices(playerID, city.ID).All(item => item >= -Limits.OriginalBuildings && item < Limits.OriginalUnits), "Something new is possible without its advance");
		}

		private static void TestExpandedUpkeep()
		{
			(EditorDocument document, OpenCiv1Game game, int playerID, City city) = CreateExpanded();

			for (int i = 1; i <= Limits.Wonders; i++)
			{
				document.SetWonderCity(i, -1);
			}

			int temple = game.Expanded.GetMaintenance(playerID, (int)ImprovementEnum.Temple), library = game.Expanded.GetMaintenance(playerID, (int)ImprovementEnum.University);
			document.SetWonderCity((int)WonderEnum.ASmithsTradingCo, city.ID);
			Expect(temple == 1 && game.Expanded.GetMaintenance(playerID, (int)ImprovementEnum.Temple) == 0 && library > 1 &&
				game.Expanded.GetMaintenance(playerID, (int)ImprovementEnum.University) == library, "A. Smith pays the wrong buildings");

			document.SetCityImprovement(city.ID, ImprovementEnum.PoliceStation, false);
			document.SetGovernment(playerID, GovernmentTypeEnum.Democracy);
			Expect(game.Expanded.GetUnrestPerUnit(playerID, city) == 2, "Wrong unrest");
			document.SetCityImprovement(city.ID, ImprovementEnum.PoliceStation, true);
			Expect(game.Expanded.GetUnrestPerUnit(playerID, city) == 1, "The police has no effect");
			document.SetGovernment(playerID, GovernmentTypeEnum.Republic);
			Expect(game.Expanded.GetUnrestPerUnit(playerID, city) == 0, "The police has no effect in a republic");
		}

		private static void TestExpandedWorkshop()
		{
			(EditorDocument document, OpenCiv1Game game, int playerID, City city) = CreateExpanded();

			foreach (Unit unit in document.GetUnits(playerID).ToArray())
			{
				document.DeleteUnit(playerID, unit.ID);
			}

			foreach (City other in document.GetCities(playerID))
			{
				document.SetGarrison(other.ID, 0, UnitTypeEnum.None, false);
				document.SetGarrison(other.ID, 1, UnitTypeEnum.None, false);
			}

			UnitTypeEnum[] old = { UnitTypeEnum.Militia, UnitTypeEnum.Archers, UnitTypeEnum.Chariot };

			foreach (UnitTypeEnum unitType in old)
			{
				document.AddUnit(playerID, unitType, city.Position, false);
			}

			int CountOld() => document.GetUnits(playerID).Count(unit => old.Contains(unit.UnitType));

			document.SetWonderCity((int)WonderEnum.LeonardosWorkshop, -1);
			game.GameData.HumanPlayerID = 0;
			game.Expanded.BeginTurn(playerID);
			Expect(CountOld() == 3, "Units change without the workshop");
			document.SetWonderCity((int)WonderEnum.LeonardosWorkshop, city.ID);

			RestoreWonder(document, WonderEnum.LeonardosWorkshop);

			for (int left = 2; left >= 0; left--)
			{
				game.Expanded.BeginTurn(playerID);
				Expect(CountOld() == left, $"{CountOld()} old units instead of {left}");
			}

			Console.WriteLine($"         {string.Join(", ", document.GetUnits(playerID).Select(unit => unit.UnitType))}");

			// The number of units of each kind is still right
			foreach (UnitTypeEnum unitType in document.GetUnits(playerID).Select(unit => unit.UnitType).Distinct())
			{
				Expect(document.GetPlayer(playerID).ActiveUnits[(int)unitType] == document.GetUnits(playerID).Count(unit => unit.UnitType == unitType), $"Wrong number of {unitType}");
			}
		}

		private static void TestExpandedDefense()
		{
			(EditorDocument document, OpenCiv1Game game, int playerID, City city) = CreateExpanded();
			document.SetCityImprovement(city.ID, ImprovementEnum.CoastalDefense, false);
			document.SetCityImprovement(city.ID, ImprovementEnum.SAMBattery, false);

			int Defend(UnitTypeEnum attacker, UnitTypeEnum defender) => game.Expanded.AdjustDefense(1, attacker, defender, city, 8);

			Expect(Defend(UnitTypeEnum.Knights, UnitTypeEnum.Pikemen) == 16 && Defend(UnitTypeEnum.Legion, UnitTypeEnum.Pikemen) == 8 && Defend(UnitTypeEnum.Knights, UnitTypeEnum.Phalanx) == 8, "Wrong pikemen");
			Expect(Defend(UnitTypeEnum.Battleship, UnitTypeEnum.Phalanx) == 8 && Defend(UnitTypeEnum.Bomber, UnitTypeEnum.Phalanx) == 8, "Wrong strength without buildings");
			document.SetCityImprovement(city.ID, ImprovementEnum.CoastalDefense, true);
			document.SetCityImprovement(city.ID, ImprovementEnum.SAMBattery, true);
			Expect(Defend(UnitTypeEnum.Battleship, UnitTypeEnum.Phalanx) == 16 && Defend(UnitTypeEnum.Bomber, UnitTypeEnum.Phalanx) == 16 && Defend(UnitTypeEnum.Armor, UnitTypeEnum.Phalanx) == 8 &&
				Defend(UnitTypeEnum.Nuclear, UnitTypeEnum.Phalanx) == 8, "Wrong strength with buildings");
		}

		private static void TestExpandedPartisans()
		{
			(EditorDocument document, OpenCiv1Game game, int playerID, City city) = CreateExpanded();
			int before = document.GetUnits(playerID).Count(unit => unit.UnitType == UnitTypeEnum.Partisans);
			game.GameData.HumanPlayerID = 0;

			game.Expanded.CityLost(playerID, city.ID, 2);
			Expect(document.GetUnits(playerID).Count(unit => unit.UnitType == UnitTypeEnum.Partisans) == before, "A village has partisans");
			game.Expanded.CityLost(playerID, city.ID, 12);
			Unit[] partisans = document.GetUnits(playerID).Where(unit => unit.UnitType == UnitTypeEnum.Partisans).ToArray();
			Expect(partisans.Length > before && partisans.Length <= before + 4, $"{partisans.Length - before} partisans");
			Expect(partisans.All(unit => document.GetTerrain(unit.Position) != TerrainTypeEnum.Water), "Partisans swim");
			ExpectConsistent(document, "partisans");
			document.SetTechnology(playerID, TechnologyAdvanceEnum.GuerillaWarfare, false);
			game.Expanded.CityLost(playerID, city.ID, 12);
			Expect(document.GetUnits(playerID).Count(unit => unit.UnitType == UnitTypeEnum.Partisans) == partisans.Length, "Partisans without the advance");
		}

		private static void TestExpandedSpies()
		{
			(EditorDocument document, OpenCiv1Game game, int playerID, City city) = CreateExpanded();
			int home = 0, gone = 0;
			game.GameData.HumanPlayerID = 0;

			for (int i = 0; i < 60; i++)
			{
				int spyID = document.AddUnit(playerID, UnitTypeEnum.Spy, city.Position, false), diplomatID = document.AddUnit(playerID, UnitTypeEnum.Diplomat, city.Position, false);
				game.Expanded.EndMission(playerID, diplomatID);
				Expect(document.GetUnit(playerID, diplomatID).UnitType == UnitTypeEnum.None, "A diplomat comes back");
				game.Expanded.EndMission(playerID, spyID);

				if (document.GetUnit(playerID, spyID).UnitType == UnitTypeEnum.None)
				{
					gone++;
				}
				else
				{
					home++;
					document.DeleteUnit(playerID, spyID);
				}
			}

			Expect(home > 15 && gone > 15, $"{home} spies came home, {gone} are gone");
			ExpectConsistent(document, "spies");
		}

		private static void TestExpandedFlights()
		{
			(EditorDocument document, OpenCiv1Game game, int playerID, City city) = CreateExpanded();
			City other = document.GetCities(playerID).First(item => item.ID != city.ID);
			int unitID = document.AddUnit(playerID, UnitTypeEnum.Armor, city.Position, false);
			document.RestoreMoves(playerID);

			document.SetCityImprovement(city.ID, ImprovementEnum.Airport, true);
			document.SetCityImprovement(other.ID, ImprovementEnum.Airport, false);
			Expect(!game.Expanded.CanAirlift(playerID, unitID, other.Position), "One airport is enough");
			document.SetCityImprovement(other.ID, ImprovementEnum.Airport, true);
			Expect(game.Expanded.CanAirlift(playerID, unitID, other.Position), "It can't fly");

			int jumperID = document.AddUnit(playerID, UnitTypeEnum.Paratroopers, city.Position, false);
			document.RestoreMoves(playerID);
			GPoint[] land = EditorDocument.AllCells().Where(cell => document.GetTerrain(cell) != TerrainTypeEnum.Water && IsFree(document, cell)).ToArray();
			document.SetVisibility(land, playerID, true);
			GPoint near = land.First(cell => game.MapManagement.GetDistance(cell, city.Position) is > 3 and < 9), far = land.First(cell => game.MapManagement.GetDistance(cell, city.Position) > 12);
			Expect(game.Expanded.CanJump(playerID, jumperID, near) && !game.Expanded.CanJump(playerID, jumperID, far) && !game.Expanded.CanJump(playerID, unitID, near), "Wrong jumps");
			ExpectConsistent(document, "flights");
		}

		private static void TestExpandedLengths()
		{
			(EditorDocument document, OpenCiv1Game game, int playerID, City _) = CreateExpanded();

			foreach (GameLength length in Enum.GetValues<GameLength>())
			{
				game.Rules = new() { Length = length };
				game.GameData.TurnCount = 0;
				game.GameData.Year = -4000;
				int turns = 0;

				while (game.GameData.Year < 2100 && turns < 2000)
				{
					game.GameEngine.AdvanceYear();
					game.GameData.TurnCount++;
					turns++;
					Expect(game.GameEngine.TurnCountToYear(turns) == game.GameData.Year || Math.Abs(game.GameEngine.TurnCountToYear(turns) - game.GameData.Year) <= 25, $"{length}, turn {turns}: {game.GameData.Year}, {game.GameEngine.TurnCountToYear(turns)}");
				}

				Console.WriteLine($"         {length}: {turns} turns, the 40th advance costs {ResearchPlanner.GetCost(40, 2, 0, turns / 2, game.Rules)}, {string.Join(", ", game.Rules.Describe())}");
				Expect(length == GameLength.Short ? turns is > 310 and < 335 : length == GameLength.Long ? turns is > 940 and < 990 : turns is > 630 and < 660, $"{length} has {turns} turns");
			}
		}

		private static void TestExpandedSaves()
		{
			(EditorDocument document, OpenCiv1Game game, int playerID, City city) = CreateExpanded();
			document.AddUnit(playerID, UnitTypeEnum.StealthBomber, city.Position, true);
			document.SetCityImprovement(city.ID, ImprovementEnum.SolarPlant, true);
			document.SetWonderCity((int)WonderEnum.EiffelTower, city.ID);
			document.SetProduction(city.ID, -(Limits.Improvements + (int)WonderEnum.StatueOfLiberty));

			EditorFile copy = new() { Kind = EditorFileKind.Scenario, Path = EditorFiles.GetScenarioPath("expanded") };
			document.Save(copy);
			byte[] file = Write(document);
			Expect(SaveFormat.IsExpanded(file), "The file has no header");
			EditorDocument again = EditorDocument.Open(copy);
			Expect(Write(again).SequenceEqual(file), "The file has changed");
			City cityAgain = again.GetCity(city.ID);
			Expect(cityAgain.HasImprovement(ImprovementEnum.SolarPlant) && again.GetWonderCity((int)WonderEnum.EiffelTower) == city.ID && cityAgain.CurrentProductionID == -(Limits.Improvements + (int)WonderEnum.StatueOfLiberty) &&
				again.GetUnits(playerID).Any(unit => unit.UnitType == UnitTypeEnum.StealthBomber) && again.HasTechnology(playerID, TechnologyAdvanceEnum.Stealth), "Something is lost");
			EditorFiles.Delete(copy);
		}

		private static void TestExpandedScenarios()
		{
			foreach ((Scenario scenario, TechnologyAdvanceEnum[] known, TechnologyAdvanceEnum[] unknown) in new[]
			{
				((Scenario)Scenario.All.OfType<DawnScenario>().First(), Array.Empty<TechnologyAdvanceEnum>(), new[] { TechnologyAdvanceEnum.WarriorCode }),
				(Scenario.All.OfType<RomeScenario>().Single(), new[] { TechnologyAdvanceEnum.WarriorCode, TechnologyAdvanceEnum.Seafaring }, new[] { TechnologyAdvanceEnum.Leadership }),
				(Scenario.All.OfType<ColdWarScenario>().Single(), new[] { TechnologyAdvanceEnum.Seafaring, TechnologyAdvanceEnum.Radio, TechnologyAdvanceEnum.GuerillaWarfare }, new[] { TechnologyAdvanceEnum.Stealth, TechnologyAdvanceEnum.Environmentalism })
			})
			{
				EditorDocument document = scenario.Create(GetPlayers(scenario.Nations[0].NationalityID), 2);

				Expect(known.All(item => document.HasTechnology(document.HumanPlayerID, item)), $"{scenario.Name} forgets a new advance");
				Expect(!unknown.Any(item => document.HasTechnology(document.HumanPlayerID, item)), $"{scenario.Name} has an advance that is too new");
				ExpectConsistent(document, scenario.Name);
			}
		}

		/// <summary>Shows a page in a thread of its own, takes a picture when it stands still, and closes it</summary>
		private static GBitmap ShowPage(OpenCiv1Game game, Action page, string name)
		{
			Exception? error = null;
			Thread thread = new(() =>
			{
				try { page(); }
				catch (Exception e) { error = e; }
			}, 16 * 1024 * 1024) { IsBackground = true };
			thread.Start();

			GBitmap screen = game.Graphics.Screens.GetValueByKey(0);
			byte[] last = Array.Empty<byte>(), first = Array.Empty<byte>();
			Stopwatch time = Stopwatch.StartNew();

			while (thread.IsAlive)
			{
				Thread.Sleep(60);
				byte[] now = screen.Pixels.ToArray();

				if (now.SequenceEqual(last))
				{
					if (first.Length == 0)
					{
						first = now;

						if (pictureFolder != null)
						{
							SaveScreen(game, name);
						}
					}

					lock (OpenCiv1Game.KeyboardAndMouseLock)
					{
						game.Keys.Enqueue(0x1b);
					}

					last = Array.Empty<byte>();
				}
				else
				{
					last = now;
				}

				Expect(time.ElapsedMilliseconds < 20000, $"{name} doesn't close");
			}

			game.Keys.Clear();
			Expect(error == null, $"{name}: {error}");
			Expect(first.Length > 0, $"{name} wasn't visible");
			GBitmap result = new(screen.Width, screen.Height);
			first.CopyTo(result.Pixels, 0);

			return result;
		}

		private static void TestExpandedPages()
		{
			(EditorDocument document, OpenCiv1Game game, int playerID, City city) = CreateExpanded();
			using RunningGame running = new(document);
			game = running.Game;

			List<(EncyclopediaTopicEnum Topic, int Index, string Name)> pages = new();
			pages.AddRange(Enumerable.Range(Limits.OriginalTechnologies, Limits.Technologies - Limits.OriginalTechnologies).Select(i => (EncyclopediaTopicEnum.TechnologyAdvance, i, game.GameData.TechnologyAdvances[i].Name)));
			pages.AddRange(Enumerable.Range(Limits.OriginalUnits, Limits.Units - Limits.OriginalUnits).Select(i => (EncyclopediaTopicEnum.UnitType, i, game.GameData.Units[i].Name)));
			pages.AddRange(Enumerable.Range(Limits.OriginalBuildings + 1, Limits.Buildings - Limits.OriginalBuildings).Select(i => (EncyclopediaTopicEnum.CityImprovement, i, game.GameData.GetImprovementType(i).Name)));
			pages.AddRange(Enumerable.Range(Limits.Improvements + Limits.OriginalWonders + 1, Limits.Wonders - Limits.OriginalWonders).Select(i => (EncyclopediaTopicEnum.CityImprovement, i, game.GameData.GetImprovementType(i).Name)));

			// Some of the original for comparison
			pages.Add((EncyclopediaTopicEnum.UnitType, (int)UnitTypeEnum.Legion, "Legion"));
			pages.Add((EncyclopediaTopicEnum.CityImprovement, (int)ImprovementEnum.Bank, "Bank"));

			HashSet<int> different = new();

			foreach ((EncyclopediaTopicEnum topic, int index, string name) in pages)
			{
				GBitmap picture = ShowPage(game, () => game.Encyclopedia.DisplayEncyclopediaTopic(topic, index), $"page {(int)topic} {index:00} {name}");
				HashCode code = new();
				code.AddBytes(picture.Pixels);
				Expect(different.Add(code.ToHashCode()), $"{name} looks like another page");
			}
		}

		private static void TestExpandedCityView()
		{
			(EditorDocument document, OpenCiv1Game _, int playerID, City city) = CreateExpanded();
			document.SetCitySize(city.ID, 14);
			document.AddAllImprovements(playerID);

			for (int i = 1; i <= Limits.Wonders; i++)
			{
				document.SetWonderCity(i, city.ID);
			}

			using RunningGame running = new(document);
			ShowPage(running.Game, () => running.Game.CityView.F19_0000_0000_ShowCityLayout(city.ID, 0, "All wonders\n"), "city view");
			ShowPage(running.Game, () => running.Game.CityWorker.F0_1d12_0045_ProcessCityState(city.ID, 1), "city screen");
		}
	}
}
#endif
