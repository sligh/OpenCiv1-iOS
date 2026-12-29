using OpenCiv1.Editor;
using OpenCiv1.Graphics;
using OpenCiv1.Scenarios;
using SkiaSharp;
using System.Runtime.InteropServices;

namespace OpenCiv1.Tests
{
	public static partial class Program
	{
		public static readonly string WorkFolder = Path.Combine(Path.GetTempPath(), "OpenCiv1EditorTests-" + Guid.NewGuid().ToString("N"));

		private static int passed = 0;
		private static int failed = 0;
		private static string? pictureFolder = null;

		/// <param name="args">Folder with the original game files, folder with saved games, optional folder for the pictures</param>
		public static int Main(string[] args)
		{
			if (args.Length == 1 && args[0] == "portable")
				return RunPortable();

			if (args.Length < 2)
			{
				Console.WriteLine("Usage: EditorTests <folder with the original game files> <folder with CIVIL*.SVE and CIVIL*.MAP> [folder for pictures | play <seed> | scenario <number> [nation] | simulate <seed> <turns> <Standard|Short|Long> <civilizations without the additions> <seconds> | tournament <number> <flags of the stronger players> <turns> <seed>]");
				return 2;
			}

			bool play = args.Length > 2 && args[2] == "play";
			pictureFolder = args.Length > 2 && !play && args[2] != "scenario" && args[2] != "tournament" && args[2] != "simulate" ? args[2] : null;
			bool playScenario = args.Length > 3 && args[2] == "scenario";

			if (playScenario)
			{
				pictureFolder = Environment.GetEnvironmentVariable("PICTURES");
			}

			string civFolder = Path.Combine(WorkFolder, "Civ1");
			Directory.CreateDirectory(civFolder);

			try
			{
				foreach (string path in Directory.GetFiles(args[0]))
				{
					File.Copy(path, Path.Combine(civFolder, Path.GetFileName(path).ToUpperInvariant()));
				}

				foreach (string path in Directory.GetFiles(args[1], "CIVIL*"))
				{
					File.Copy(path, Path.Combine(civFolder, Path.GetFileName(path).ToUpperInvariant()), true);
				}

				if (playScenario)
				{
					Scenario scenario = Scenario.All[int.Parse(args[3])];

					foreach (ScenarioNation nation in scenario.Nations.Where(nation => args.Length < 5 || nation.Nation == args[4]))
					{
						Run($"play {scenario.Name}, {nation.Nation}", () => PlayScenario(scenario, nation, 15));
					}

					Console.WriteLine($"{passed} passed, {failed} failed");
					return failed;
				}

				if (args.Length > 6 && args[2] == "tournament")
				{
					Run("tournament", () => PlayTournament(Scenario.All[int.Parse(args[3])], int.Parse(args[4]), int.Parse(args[5]), uint.Parse(args[6])));
					return failed;
				}

				if (args.Length > 7 && args[2] == "simulate")
				{
					Run("simulation", () => Simulate(uint.Parse(args[3]), int.Parse(args[4]), Enum.Parse<Enhancements.GameLength>(args[5]), int.Parse(args[6]), int.Parse(args[7])));
					return failed;
				}

				if (play)
				{
					int seed = int.Parse(args[3]);
					EditorFile[] saves = EditorFiles.ListSaves().ToArray();
					Run($"play {saves[seed % saves.Length].Title}, seed {seed}", () => TestPlay(saves[seed % saves.Length], seed, seed < saves.Length));
					return failed;
				}

				foreach (EditorFile file in EditorFiles.ListSaves())
				{
					Console.WriteLine($"{file.Title}: {file.Details}");
					Run($"round trip {file.Title}", () => TestRoundTrip(file));
					Run($"groups {file.Title}", () => TestGroups(file));
					Run($"check {file.Title}", () => Expect(!EditorDocument.Open(file).Check().Any(problem => problem.Serious),
						string.Join("\n", EditorDocument.Open(file).Check())));
				}

				EditorFile save = EditorFiles.ListSaves().FirstOrDefault()!;
				Run("terrain", () => TestTerrain(save));
				Run("units", () => TestUnits(save));
				Run("cities", () => TestCities(save));
				Run("city owner", () => TestCityOwner(save));
				Run("players", () => TestPlayers(save));
				Run("human player", () => TestHumanPlayer(save));
				Run("technologies", () => TestTechnologies(save));
				Run("computer players", () => TestComputerPlayers(save));
				Run("draft and backup", () => TestDraft(save));
				Run("map without ocean", TestLandMap);
				Run("paths after undo", () => TestPaths(save));
				Run("damaged save", () => TestRepair(save));
				Run("save and backup", () => TestSave(save));
				Run("random edits", () => TestRandomEdits(save));
				Run("drawing", () => TestDrawing(save));
				Run("custom map", TestCustomMap);
				Run("map with many islands", TestIslands);
				Run("generated maps", TestGeneratedMaps);
				Run("file names", TestFileNames);

				foreach (Scenario scenario in Scenario.All)
				{
					Run($"scenario {scenario.Name}", () => TestScenario(scenario));
				}

				Run("fair islands", TestFairIslands);
				Run("path between enemy cities", TestCrowdedPath);
				Run("pillage", TestPillage);
				Run("barbarians at the edge", TestBarbariansAtEdge);
				Run("silence after the start", TestSilentStart);
				Run("quickest way", TestResearchPath);
				Run("offered advances", () => TestResearchChoices(save));
				Run("plans", TestResearchPlans);
				Run("science", () => TestScience(save));
				Run("following a plan", TestFollowPlan);
				Run("enhancement settings", TestEnhancementSettings);
				Run("chance to win", TestBattleOdds);

				foreach (EditorFile file in EditorFiles.ListSaves())
				{
					Run($"city list {file.Title}", () => TestCityOverview(file));
				}

				Run("Women's Suffrage", TestWomensSuffrage);
				Run("Great Library", TestGreatLibrary);
				Run("device: own city", TestOwnCity);
				Run("device: lost unit", TestDrawLostUnit);
#if EXPANDED
				Run("device: long list", TestLongProductionList);
#endif
				Run("fingerprint", TestFingerprint);
				Run("same game with enhancements", TestSameGame);
				Run("enhancements: disorder", TestDisorder);
				Run("enhancements: attack", TestAttackQuestion);
				Run("text of the leaders", TestLeaderTexts);
				Run("small palaces", TestMiniPalaces);
				Run("scene of a new advance", TestDiscoveryScene);
				Run("backup and restore", TestBackup);
				Run("statistics", TestStatistics);
				Run("score page", TestScorePage);
				Run("guide", TestGuide);
				Run("open city", TestOpenCity);
				Run("rules in the name", TestRulesInName);
				Run("automatic settlers", TestAutoSettlers);
				Run("stronger computer players", TestSmartOpponents);
				Run("film of a game", TestFilm);
				Run("campaign", TestCampaign);
				Run("campaign: a game", TestMissionGame);
				Run("map to zoom", TestWorldMap);
				Run("rules: saved games", TestSaveExtension);
				Run("rules: build queue", TestBuildQueue);
				Run("rules: no nuclear weapons", TestNoNuclearWeapons);
				Run("rules: peace", TestPeace);
				Run("rules: turn limit", TestTurnLimit);
#if EXPANDED
				RunExpanded();
				RunLargeWorlds();
#endif
				Run("sharing", () => TestSharing(save));
				Run("damaged shared files", () => TestDamagedSharing(save));
			}
			finally
			{
				Directory.Delete(WorkFolder, true);
			}

			Console.WriteLine($"{passed} passed, {failed} failed");

			return failed == 0 ? 0 : 1;
		}

		/// <summary>
		/// The tests that don't need the files of the original game
		/// </summary>
		private static int RunPortable()
		{
			Directory.CreateDirectory(Path.Combine(WorkFolder, "Civ1"));
			File.WriteAllText(Path.Combine(WorkFolder, "Civ1", "HELP.TXT"), "In place of a file of the game");

			try
			{
				Run("file names", TestFileNames);
				Run("quickest way", TestResearchPath);
				Run("plans", TestResearchPlans);
				Run("enhancement settings", TestEnhancementSettings);
				Run("chance to win", TestBattleOdds);
				Run("backup and restore", TestBackup);
				Run("rules in the name", TestRulesInName);
			}
			finally
			{
				Directory.Delete(WorkFolder, true);
			}

			Console.WriteLine($"{passed} passed, {failed} failed");

			return failed == 0 ? 0 : 1;
		}

		private static int testNumber = 0;

		private static void Run(string name, Action test)
		{
			// A part of the tests, to run several parts side by side: PART="1/4"
			if (Environment.GetEnvironmentVariable("PART")?.Split('/') is [string part, string count] && testNumber++ % int.Parse(count) != int.Parse(part) - 1)
				return;

			// To repeat some of the tests: ONLY="city list" EditorTests ...
			if (Environment.GetEnvironmentVariable("ONLY") is string only && !name.Contains(only))
				return;

			System.Diagnostics.Stopwatch time = System.Diagnostics.Stopwatch.StartNew();

			try
			{
				test();
				passed++;
				Console.WriteLine($"  ok     {name} ({time.ElapsedMilliseconds} ms)");
			}
			catch (Exception e)
			{
				failed++;
				Console.WriteLine($"  FAILED {name}: {(e is TestException ? e.Message : e)}");
			}
		}

		private class TestException : Exception
		{
			public TestException(string message) : base(message)
			{ }
		}

		private static void Expect(bool condition, string message)
		{
			if (!condition)
				throw new TestException(message);
		}

		private static void ExpectError(Action action, string name)
		{
			try
			{
				action();
			}
			catch (EditorException)
			{
				return;
			}

			throw new TestException($"{name} should not be possible");
		}

		private static void ExpectConsistent(EditorDocument document, string name)
		{
			List<EditorDocument.Problem> problems = document.Check().Where(problem => problem.Serious).ToList();
			Expect(problems.Count == 0, $"{name}: {string.Join("; ", problems.Select(problem => problem.Text))}");
		}

		private static byte[] Write(EditorDocument document)
		{
			MemoryStream stream = new();
			document.Game.LoadAndSave.WriteGameData(stream);
			return stream.ToArray().Concat(document.Game.GameData.Map.Pixels).ToArray();
		}

		private static GPoint FindCell(EditorDocument document, Func<GPoint, bool> condition) => EditorDocument.AllCells().First(cell => cell.Y > 4 && cell.Y < 45 && condition(cell));

		private static bool IsFree(EditorDocument document, GPoint cell) => document.GetUnitsAt(cell).Count == 0 && document.GetCityID(cell) == -1;

		private static bool IsFreeLand(EditorDocument document, GPoint cell) => document.GetTerrain(cell) != TerrainTypeEnum.Water && IsFree(document, cell) &&
			document.GetBrushCells(cell, 5).All(other => IsFree(document, other));

		private static bool IsFreeWater(EditorDocument document, GPoint cell) => document.GetTerrain(cell) == TerrainTypeEnum.Water && IsFree(document, cell);

		private static void SaveScreen(OpenCiv1Game game, string name)
		{
			GBitmap screen = game.Graphics.Screens.GetValueByKey(0);
			using SKBitmap bitmap = new(screen.Width, screen.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);

			for (int y = 0; y < screen.Height; y++)
			{
				for (int x = 0; x < screen.Width; x++)
				{
					bitmap.SetPixel(x, y, new SKColor(screen.Palette[screen.GetPixel(x, y)].ToUInt32() | 0xff000000));
				}
			}

			using FileStream file = File.Create(Path.Combine(Path.GetTempPath(), $"OpenCiv1 {name}.png"));
			bitmap.Encode(file, SKEncodedImageFormat.Png, 100);
		}

		private static void SavePicture(EditorDocument document, string name)
		{
			document.Draw();

			if (pictureFolder != null)
			{
				using SKBitmap bitmap = new(1280, 800, SKColorType.Bgra8888, SKAlphaType.Opaque);
				Marshal.Copy(document.Picture, 0, bitmap.GetPixels(), document.Picture.Length);
				using FileStream stream = File.Create(Path.Combine(pictureFolder, name + ".png"));
				bitmap.Encode(stream, SKEncodedImageFormat.Png, 100);
			}
		}

		private static void TestRoundTrip(EditorFile file)
		{
			EditorDocument document = EditorDocument.Open(file);

			if (Limits.Expanded)
			{
				// It converts a game of the original, its own ones stay the same
				file = new() { Kind = EditorFileKind.Scenario, Path = EditorFiles.GetScenarioPath("converted") };
				document.Save(file);
				document = EditorDocument.Open(file);
			}

			byte[] original = File.ReadAllBytes(EditorFiles.GetSavePath(file.Path));
			byte[] map = GBitmap.FromPICFile(file.Path, true)!.Pixels;

			EditorFile copy = new() { Kind = EditorFileKind.Scenario, Path = EditorFiles.GetScenarioPath("copy") };
			document.Save(copy);

			byte[] written = File.ReadAllBytes(EditorFiles.GetSavePath(copy.Path));
			int[] different = Enumerable.Range(0, original.Length).Where(i => original[i] != written[i]).ToArray();

			Expect(different.Length == 0, $"{different.Length} bytes differ, the first at {different.FirstOrDefault()}: {string.Join(",", different.Take(12))}");
			Expect(map.SequenceEqual(GBitmap.FromPICFile(copy.Path, true)!.Pixels), "The map differs");
			Expect(!document.Modified, "Modified without a change");
			EditorFiles.Delete(copy);
		}

		private static void TestGroups(EditorFile file)
		{
			EditorDocument document = EditorDocument.Open(file);
			int[] groups = EditorDocument.AllCells().Select(document.GetGroup).ToArray();
			int[] sites = EditorDocument.AllCells().Select(document.GetSiteValue).ToArray();
			int[] owners = EditorDocument.AllCells().Select(cell => document.Game.MapManagement.GetPlayerLandOwnership(cell.X, cell.Y)).ToArray();
			int[] sizes = document.Game.GameData.Continents.Concat(document.Game.GameData.Oceans).Select(continent => continent.Size * 1000 + continent.BuildSiteCount).ToArray();
			int[] paths = document.Game.UnitGoTo.Arr_db44_LandPath.Cast<int>().ToArray();

			MapAnalysis.Recalculate(document.Game, true);
			MapAnalysis.RecalculatePaths(document.Game);

			int Count(int[] before, IEnumerable<int> after) => before.Zip(after).Count(pair => pair.First != pair.Second);

			int groupCount = Count(groups, EditorDocument.AllCells().Select(document.GetGroup));
			int siteCount = Count(sites, EditorDocument.AllCells().Select(document.GetSiteValue));
			int ownerCount = Count(owners, EditorDocument.AllCells().Select(cell => document.Game.MapManagement.GetPlayerLandOwnership(cell.X, cell.Y)));
			int sizeCount = Count(sizes.Take(16).ToArray(), document.Game.GameData.Continents.Take(16).Select(continent => continent.Size * 1000 + continent.BuildSiteCount));
			int pathCount = Count(paths, document.Game.UnitGoTo.Arr_db44_LandPath.Cast<int>());

			Console.WriteLine($"         different from the game: {groupCount} groups, {siteCount} sites, {ownerCount} owners, {sizeCount} sizes, {pathCount} paths");
			// Continents of the same size can be numbered in another order
			Expect(groupCount < 40 && siteCount == 0 && sizeCount < 4 && ownerCount < 40, "Too many differences");
		}

		private static void TestTerrain(EditorFile file)
		{
			EditorDocument document = EditorDocument.Open(file);
			byte[] before = Write(document);
			// The continents are not connected over the map edge
			GPoint water = FindCell(document, cell => cell.X > 4 && cell.X < 75 && document.GetBrushCells(cell, 5).All(other => IsFreeWater(document, other)));

			Expect(document.Edit("Island", () => document.SetTerrain(document.GetBrushCells(water, 3), TerrainTypeEnum.Hills)), "Nothing changed");
			Expect(document.GetTerrain(water) == TerrainTypeEnum.Hills, "Not painted");
			int group = document.GetGroup(water);
			Expect(group > 0 && document.GetBrushCells(water, 3).All(cell => document.GetGroup(cell) == group), "The island has no number");

			document.Edit("Mine", () => document.AddImprovement(new[] { water }, TerrainImprovementFlagsEnum.Mines));
			document.Edit("Irrigation", () => document.AddImprovement(new[] { water }, TerrainImprovementFlagsEnum.Irrigation));
			Expect(document.GetImprovements(water) == TerrainImprovementFlagsEnum.Irrigation, "Irrigation should replace the mine");
			document.Edit("Railroad", () => document.AddImprovement(new[] { water }, TerrainImprovementFlagsEnum.RailRoad));
			Expect(document.GetImprovements(water).HasFlag(TerrainImprovementFlagsEnum.Road), "A railroad needs a road");
			document.Edit("Flood", () => document.SetTerrain(document.GetBrushCells(water, 3), TerrainTypeEnum.Water));
			Expect(document.GetImprovements(water) == TerrainImprovementFlagsEnum.None, "Improvements in the water");

			byte[] after = Write(document);
			for (int i = 0; i < 5; i++) document.Undo();
			Expect(Write(document).SequenceEqual(before) && !document.Modified && document.UndoAction == null, "Undo doesn't restore the original");
			for (int i = 0; i < 5; i++) document.Redo();
			Expect(Write(document).SequenceEqual(after), "Redo doesn't restore the changes");

			// A city and units can't be flooded
			City city = document.GetCities().First();
			document.ResetSkippedCellCount();
			document.Edit("Flood", () => document.SetTerrain(EditorDocument.AllCells(), TerrainTypeEnum.Water));
			Expect(document.GetTerrain(city.Position) != TerrainTypeEnum.Water && document.SkippedCellCount > 0, "The city was flooded");
			Expect(city.Status == CityStatusEnum.Invalid || document.GetCity(city.ID).Status.HasFlag(CityStatusEnum.WaterAccess), "The city should be at the coast");
			ExpectConsistent(document, "After the flood");
		}

		private static void TestUnits(EditorFile file)
		{
			EditorDocument document = EditorDocument.Open(file);
			int human = document.HumanPlayerID;
			int other = Enumerable.Range(1, 7).First(i => i != human && document.IsActive(i));
			GPoint land = FindCell(document, cell => IsFreeLand(document, cell));
			GPoint sea = FindCell(document, cell => IsFreeWater(document, cell));

			int first = -1;
			document.Edit("Units", () =>
			{
				first = document.AddUnit(human, UnitTypeEnum.Armor, land, true);
				document.AddUnit(human, UnitTypeEnum.Settler, land, false);
				document.AddUnit(human, UnitTypeEnum.Fighter, land, false);
			});
			Expect(document.GetUnitsAt(land).Count == 3 && document.IsVisible(human, land), "The units are missing");
			ExpectConsistent(document, "Stack");

			ExpectError(() => document.Edit("Enemy", () => document.AddUnit(other, UnitTypeEnum.Militia, land, false)), "Two civilizations on one cell");
			ExpectError(() => document.Edit("Swim", () => document.AddUnit(human, UnitTypeEnum.Militia, sea, false)), "A militia in the water");
			ExpectError(() => document.Edit("Ship", () => document.AddUnit(human, UnitTypeEnum.Transport, land, false)), "A ship on land");

			int ship = -1;
			document.Edit("Ship", () => ship = document.AddUnit(human, UnitTypeEnum.Transport, sea, false));
			document.Edit("Load", () => document.MoveUnits(human, new[] { first }, sea));
			Expect(document.GetUnit(human, first).Position == sea, "Not loaded");
			ExpectConsistent(document, "Loaded");
			GPoint sea2 = FindCell(document, cell => IsFreeWater(document, cell) && cell.X > 40);
			ExpectError(() => document.Edit("Leave", () => document.MoveUnits(human, new[] { ship }, sea2)), "Leaving the passengers");
			document.Edit("Sail", () => document.MoveUnits(human, new[] { ship, first }, sea2));
			ExpectConsistent(document, "Moved");
			document.Edit("Sink", () => document.DeleteUnit(human, ship));
			Expect(document.GetUnitsAt(sea2).Count == 0, "The passengers should sink");
			ExpectConsistent(document, "Sunk");

			// Up to the limit
			GPoint many = FindCell(document, cell => IsFreeLand(document, cell));
			ExpectError(() => { for (int i = 0; i < 130; i++) document.Edit("Many", () => document.AddUnit(human, UnitTypeEnum.Legion, many, false)); }, "130 units");
			Expect(document.GetUnits(human).Count() == 127, "Wrong number of units");
			ExpectConsistent(document, "127 units");
			ExpectReload(document);
		}

		/// <summary>
		/// What is written must be read again without a difference
		/// </summary>
		private static void ExpectReload(EditorDocument document)
		{
			EditorFile copy = new() { Kind = EditorFileKind.Scenario, Path = EditorFiles.GetScenarioPath("reload") };
			document.Save(copy);
			byte[] data = Write(document);
			EditorDocument loaded = EditorDocument.Open(copy);
			Expect(Write(loaded).SequenceEqual(data), "Not the same after saving and opening");
			ExpectConsistent(loaded, "Opened again");
			EditorFiles.Delete(copy);
		}

		private static void TestCities(EditorFile file)
		{
			EditorDocument document = EditorDocument.Open(file);
			int human = document.HumanPlayerID;
			GPoint cell = FindCell(document, cell => IsFreeLand(document, cell) && document.GetBrushCells(cell, 7).All(other => IsFree(document, other)));
			int cityID = -1;

			document.Edit("City", () => cityID = document.AddCity(human, cell, 7));
			Expect(document.GetCityID(cell) == cityID && document.GetImprovements(cell).HasFlag(TerrainImprovementFlagsEnum.City), "No city");
			Expect(document.GetLandOwner(cell) == human, "The land has no owner");
			Expect(document.GetCityName(cityID).Length > 0 && document.GetCities().Count(city => city.NameID == document.GetCity(cityID).NameID) == 1, "Not an own name");
			ExpectError(() => document.Edit("City", () => document.AddCity(human, new GPoint((cell.X + 1) % 80, cell.Y), 1)), "An adjacent city");

			document.Edit("Change", () =>
			{
				document.RenameCity(cityID, "  Çedit city with a long name ");
				document.SetCityImprovement(cityID, ImprovementEnum.Palace, true);
				document.SetCityImprovement(cityID, ImprovementEnum.CityWalls, true);
				document.SetWonderCity((int)WonderEnum.HooverDam, cityID);
				document.SetProduction(cityID, -25);
				document.SetGarrison(cityID, 1, UnitTypeEnum.Phalanx, true);
				document.SetTradeRoute(cityID, 0, document.GetCities().First(city => city.ID != cityID).ID);
				document.SetCitySize(cityID, 12);
				document.SetFood(cityID, 9999);
				document.SetCityStatus(cityID, CityStatusEnum.Celebrating, true);
			});
			City changed = document.GetCity(cityID);
			Expect(document.GetCityName(cityID) == "edit city wi", $"Wrong name '{document.GetCityName(cityID)}'");
			Expect(document.GetCities(human).Count(city => city.HasImprovement(ImprovementEnum.Palace)) == 1, "Two palaces");
			Expect(changed.FirstFortifiedCityUnits[0] == ((int)UnitTypeEnum.Phalanx | 0x40), "Wrong garrison");
			Expect(changed.FoodCount == 130 && changed.Status.HasFlag(CityStatusEnum.Celebrating), "Wrong values");
			ExpectConsistent(document, "Changed");
			ExpectReload(document);

			// Units at home in the city survive
			int unitID = -1;
			document.Edit("Unit", () => unitID = document.AddUnit(human, UnitTypeEnum.Knights, cell, false));
			Expect(document.GetUnit(human, unitID).HomeCityID == cityID, "Wrong home city");
			document.Edit("Delete", () => document.DeleteCity(cityID));
			Expect(document.GetCityID(cell) == -1 && !document.GetImprovements(cell).HasFlag(TerrainImprovementFlagsEnum.City), "Not deleted");
			Expect(document.GetUnit(human, unitID).HomeCityID != cityID && document.GetWonderCity((int)WonderEnum.HooverDam) == -1, "Still used");
			ExpectConsistent(document, "Deleted");
			ExpectReload(document);

			// Up to the limit
			int last = 0;
			ExpectError(() =>
			{
				foreach (GPoint position in EditorDocument.AllCells().Where(position => position.X % 2 == 0 && position.Y % 2 == 0))
				{
					if (document.GetTerrain(position) == TerrainTypeEnum.Water)
						document.Edit("Land", () => document.SetTerrain(new[] { position }, TerrainTypeEnum.Plains));
					if (document.GetCities().All(city => document.Game.MapManagement.GetDistance(city.Position, position) > 1) && document.GetUnitsAt(position).Count == 0)
						document.Edit("City", () => last = document.AddCity(human, position, 1));
				}
			}, "More than 128 cities");
			Expect(document.GetCities().Count() == 128 && document.GetCities().Select(city => city.NameID).Distinct().Count() == 128, "Wrong number of cities or names");
			ExpectConsistent(document, "128 cities");
			ExpectReload(document);
		}

		private static void TestCityOwner(EditorFile file)
		{
			EditorDocument document = EditorDocument.Open(file);
			int human = document.HumanPlayerID;
			int other = Enumerable.Range(1, 7).First(i => i != human);
			City city = document.GetCities(human).First();
			// The garrison becomes visible on the map
			int unitCount = document.GetUnitsAt(city.Position).Count + city.FirstFortifiedCityUnits.Count(unit => unit != -1);

			document.Edit("Owner", () => document.SetCityOwner(city.ID, other));
			Expect(document.GetCity(city.ID).PlayerID == other && document.GetLandOwner(city.Position) == other, "Wrong owner");
			Expect(document.GetUnitsAt(city.Position).Count == unitCount && document.GetUnitsAt(city.Position).All(item => item.PlayerID == other), "Wrong units");
			Expect(document.GetUnits(human).All(unit => unit.HomeCityID != city.ID), "The units still have their home there");
			Expect(document.GetCities(other).Count(item => item.HasImprovement(ImprovementEnum.Palace)) == 1, "No palace");
			ExpectConsistentExceptEnd(document);
			ExpectReload(document, false);
		}

		private static void ExpectConsistentExceptEnd(EditorDocument document)
		{
			string[] problems = document.Check().Where(problem => problem.Serious && !problem.Text.Contains("lose the game")).Select(problem => problem.Text).ToArray();
			Expect(problems.Length == 0, string.Join("; ", problems));
		}

		private static void ExpectReload(EditorDocument document, bool consistent)
		{
			if (consistent)
			{
				ExpectReload(document);
			}
			else
			{
				EditorFile copy = new() { Kind = EditorFileKind.Scenario, Path = EditorFiles.GetScenarioPath("reload2") };
				document.Save(copy);
				byte[] data = Write(document);
				Expect(Write(EditorDocument.Open(copy)).SequenceEqual(data), "Not the same after saving and opening");
			}
		}

		private static void TestPlayers(EditorFile file)
		{
			EditorDocument document = EditorDocument.Open(file);
			int human = document.HumanPlayerID;

			ExpectError(() => document.Edit("Remove", () => document.RemovePlayer(human)), "Removing the human player");

			foreach (int playerID in Enumerable.Range(1, 7).Where(i => i != human))
			{
				document.Edit("Remove", () => document.RemovePlayer(playerID));
				Expect(!document.IsActive(playerID) && !document.GetUnits(playerID).Any() && !document.GetCities(playerID).Any(), "Not removed");
			}

			ExpectConsistent(document, "Removed");
			GPoint cell = FindCell(document, cell => IsFreeLand(document, cell));
			int newPlayer = Enumerable.Range(1, 7).First(i => i != human);
			document.Edit("Add", () => document.AddUnit(newPlayer, UnitTypeEnum.Settler, cell, false));
			Expect(document.IsActive(newPlayer) && document.GetPlayer(newPlayer).Nation.Length > 0, "Not added");
			document.Edit("Values", () =>
			{
				document.SetNation(newPlayer, newPlayer + 8);
				document.SetPlayerTexts(newPlayer, "Leader name too long", "Nation name too long", "Nationality too long");
				document.SetCoins(newPlayer, 99999);
				document.SetTaxes(newPlayer, 7, 8);
				document.SetRelation(human, newPlayer, true, true);
				document.SetDiplomacyFlag(human, newPlayer, DiplomacyFlagsEnum.EmbassyEstablished, true);
				document.SetTurn(300);
				document.SetDifficulty(4);
				document.GetUnitDefinition(UnitTypeEnum.Militia).AttackStrength = 9;
				document.SetUnitName(UnitTypeEnum.Militia, "Super militia");
			});
			Player player = document.GetPlayer(newPlayer);
			Expect(player.Coins == 30000 && player.TaxRate + player.ScienceTaxRate == 10 && player.Name.Length == 13, "Wrong values");
			Expect(document.Game.GameData.Year == 1500, $"Wrong year {document.Game.GameData.Year}");
			Expect(document.GetDiplomacy(newPlayer, human).HasFlag(DiplomacyFlagsEnum.Peace), "No peace");
			ExpectReload(document);
			document.Edit("Rules", document.ResetUnitDefinitions);
			Expect(document.GetUnitDefinition(UnitTypeEnum.Militia).AttackStrength == 1 && document.GetUnitDefinition(UnitTypeEnum.Militia).Name.StartsWith("Militia"), "Rules not restored");
			ExpectReload(document);
		}

		private static void TestHumanPlayer(EditorFile file)
		{
			EditorDocument document = EditorDocument.Open(file);
			int other = Enumerable.Range(1, 7).First(i => i != document.HumanPlayerID && document.IsActive(i));

			document.Edit("Human", () => document.SetHumanPlayer(other));
			Expect(document.HumanPlayerID == other, "Not changed");
			Expect(EditorDocument.AllCells().All(cell => (document.Game.MapManagement.GetMiniMapCell(cell.X, cell.Y) != 0) == document.IsVisible(other, cell)), "Wrong minimap");
			ExpectConsistent(document, "Human");
			ExpectReload(document);
			document.Edit("Reveal", () => document.SetVisibility(EditorDocument.AllCells(), other, true));
			Expect(document.GetCities().All(city => city.VisibleSize == city.ActualSize), "Hidden cities");
			document.Edit("Hide", () => document.SetVisibility(EditorDocument.AllCells(), other, false));
			Expect(!EditorDocument.AllCells().Any(cell => document.IsVisible(other, cell)), "Not hidden");
		}

		private static void TestTechnologies(EditorFile file)
		{
			EditorDocument document = EditorDocument.Open(file);
			int human = document.HumanPlayerID;

			int Count() => Enumerable.Range(0, EditorDocument.TechnologyCount).Count(i => document.HasTechnology(human, (TechnologyAdvanceEnum)i));
			int difference = document.GetPlayer(human).DiscoveredTechnologyCount - Count();

			document.Edit("Railroad", () => document.SetTechnology(human, TechnologyAdvanceEnum.Railroad, true));
			Expect(document.HasTechnology(human, TechnologyAdvanceEnum.BronzeWorking) && document.HasTechnology(human, TechnologyAdvanceEnum.SteamEngine), "The required technologies are missing");
			Expect(document.GetPlayer(human).DiscoveredTechnologyCount - Count() == difference, "Wrong count");
			document.Edit("Alphabet", () => document.SetTechnology(human, TechnologyAdvanceEnum.Alphabet, false));
			Expect(!document.HasTechnology(human, TechnologyAdvanceEnum.Writing) && document.HasTechnology(human, TechnologyAdvanceEnum.BronzeWorking), "Wrong technologies removed");
			document.Edit("All", () => document.SetAllTechnologies(human, true));
			Expect(Count() == EditorDocument.TechnologyCount && !document.GetResearchChoices(human).Any(), "Not all");
			document.Edit("None", () => document.SetAllTechnologies(human, false));
			Expect(Count() == 0 && document.GetPlayer(human).DiscoveredTechnologyCount == Math.Max(0, difference), "Not none");
			ExpectReload(document);
		}

		private static void TestRepair(EditorFile file)
		{
			EditorDocument document = EditorDocument.Open(file);
			int human = document.HumanPlayerID;
			GPoint sea = FindCell(document, cell => IsFreeWater(document, cell));
			GPoint land = FindCell(document, cell => IsFreeLand(document, cell));
			document.Edit("Units", () => { document.AddUnit(human, UnitTypeEnum.Legion, land, false); document.AddUnit(human, UnitTypeEnum.Legion, land, false); });

			document.GetUnitsAt(land)[0].Unit.NextUnitID = 99;
			document.GetUnitsAt(land)[1].Unit.HomeCityID = 120;
			document.Game.GameData.Map.SetPixel(sea.X, sea.Y + 100, 1);
			document.GetCities(human).First().RemoveImprovement(ImprovementEnum.Palace);
			Expect(document.Check().Count >= 3, "The damage was not found");
			document.Edit("Repair", document.Repair);
			Expect(document.Check().Count == 0 || !document.Check().Any(problem => problem.Serious), "Not repaired");
			ExpectReload(document);
		}

		private static void TestSave(EditorFile file)
		{
			EditorDocument document = EditorDocument.Open(file);
			document.Edit("Coins", () => document.SetCoins(document.HumanPlayerID, 1234));
			Expect(document.Modified, "Not modified");

			EditorFile slot = new() { Kind = EditorFileKind.Save, Slot = 3, Path = EditorFiles.GetSlotPath(3) };
			document.Save(slot);
			int backups = Directory.Exists(EditorFiles.BackupFolder) ? Directory.GetFiles(EditorFiles.BackupFolder).Length : 0;
			document.Edit("Coins", () => document.SetCoins(document.HumanPlayerID, 4321));
			document.Save(slot);
			document.Edit("Coins", () => document.SetCoins(document.HumanPlayerID, 1));
			document.SaveDraft();
			Expect(EditorFiles.FindDraft() is EditorFile draft && EditorDocument.Open(draft).GetPlayer(document.HumanPlayerID).Coins == 1, "No draft");
			document.Undo();
			EditorFiles.DeleteDraft();
			Expect(!document.Modified && Directory.GetFiles(EditorFiles.BackupFolder).Length == backups + 2, "No backup");
			Expect(EditorFiles.ListSaves().Any(item => item.Slot == 3) && EditorDocument.Open(slot).GetPlayer(document.HumanPlayerID).Coins == 4321, "Not saved");
			Expect(Directory.GetFiles(OpenCiv1Game.ResourcePath, "*.tmp").Length == 0, "Temporary files left");
			EditorFiles.Delete(slot);
			ExpectError(() => EditorDocument.NewMap("x").Save(slot), "Saving a map over a saved game");

			File.WriteAllBytes(EditorFiles.GetSavePath(slot.Path), new byte[100]);
			File.Copy(file.Path, slot.Path);
			ExpectError(() => EditorDocument.Open(slot), "Opening a damaged file");
			File.Delete(EditorFiles.GetSavePath(slot.Path));
			File.Delete(slot.Path);
		}

		/// <summary>
		/// Any order of possible actions has to leave a consistent game
		/// </summary>
		private static void TestComputerPlayers(EditorFile file)
		{
			EditorDocument document = EditorDocument.Open(file);
			GameData data = document.Game.GameData;
			int human = document.HumanPlayerID;
			int other = Enumerable.Range(1, 7).First(i => i != human && document.IsActive(i));
			int cityID = -1;

			document.Edit("City", () =>
			{
				cityID = document.AddCity(human, FindCell(document, cell => IsFreeLand(document, cell) && cell.Y is > 5 and < 44), 5);
				document.SetCityImprovement(cityID, ImprovementEnum.Palace, true);
				document.SetGarrison(cityID, 0, UnitTypeEnum.Musketeers, true);
				document.SetProduction(cityID, -1);
				document.SetShields(cityID, 5000);
				data.SpaceshipFlags = (short)(0x101 << human);
			});
			Expect(document.GetCity(cityID).ShieldsCount == 999, "The game resets more than 999 shields");

			// The city is now controlled by the computer
			document.Edit("Owner", () => document.SetCityOwner(cityID, other));
			City city = document.GetCity(cityID);
			List<(int PlayerID, Unit Unit)> units = document.GetUnitsAt(city.Position);
			Expect(city.FirstFortifiedCityUnits.All(unit => unit == -1) && units.Count == 1 && units[0].PlayerID == other &&
				units[0].Unit.UnitType == UnitTypeEnum.Musketeers && units[0].Unit.Status.HasFlag(UnitStatusEnum.Veteran) && units[0].Unit.Status.HasFlag(UnitStatusEnum.Fortified), "The garrison is not on the map");
			Expect(city.CurrentProductionID != -1, "The computer can't build a palace");
			Expect(data.SpaceshipFlags == 0, "The spaceship was not cancelled");
			ExpectError(() => document.Edit("Production", () => document.SetProduction(cityID, -1)), "Palace of a computer player");
			ExpectError(() => document.Edit("Garrison", () => document.SetGarrison(cityID, 0, UnitTypeEnum.Militia, false)), "Garrison of a computer player");

			data.SpaceshipFlags = (short)(0x101 << other);
			document.Edit("Remove", () => document.RemovePlayer(other));
			Expect(data.SpaceshipFlags == 0 && data.Cities.All(item => item.Status != CityStatusEnum.Invalid || item.PlayerID != other), "The removed player still has something");

			GPoint water = FindCell(document, cell => IsFreeWater(document, cell));
			document.Edit("Ship", () => document.AddUnit(human, UnitTypeEnum.Trireme, water, false));
			document.Edit("Unit", () => document.AddUnit(human, UnitTypeEnum.Militia, water, false));
			document.Edit("Unit", () => document.AddUnit(human, UnitTypeEnum.Militia, water, false));
			ExpectError(() => document.Edit("Unit", () => document.AddUnit(human, UnitTypeEnum.Militia, water, false)), "Too many units on a ship");
			ExpectReload(document, false);
		}

		private static void TestDraft(EditorFile file)
		{
			EditorDocument map = EditorDocument.NewMap("Draft map");
			map.Edit("Earth", map.LoadEarthMap);
			map.Edit("Start", () => map.SetStartPosition(2, FindCell(map, cell => map.GetTerrain(cell) == TerrainTypeEnum.Plains)));
			map.SaveDraft();
			Expect(EditorDocument.Open(EditorFiles.FindDraft()!).Modified, "A draft is not saved");

			// Another document replaces the draft, but the old one stays in the backups with its start position
			EditorDocument save = EditorDocument.Open(file);
			save.Edit("Coins", () => save.SetCoins(save.HumanPlayerID, 7));
			save.SaveDraft();
			EditorDocument draft = EditorDocument.Open(EditorFiles.FindDraft()!);
			Expect(!draft.IsMap && draft.GetPlayer(draft.HumanPlayerID).Coins == 7, "Wrong draft");
			EditorDocument backup = EditorDocument.Open(EditorFiles.ListBackups()[0]);
			Expect(backup.IsMap && backup.StartPositions[2] == map.StartPositions[2] && backup.Seed == map.Seed, "The backup is not complete");
			draft.DiscardDraft();
			Expect(EditorFiles.FindDraft() == null, "The draft was not deleted");

			EditorFile scenario = new() { Kind = EditorFileKind.Scenario, Path = EditorFiles.GetScenarioPath("Named"), Title = "Named" };
			save.Name = "Named";
			save.Save(scenario);
			Expect(!EditorDocument.Open(EditorFiles.ListScenarios().Single(item => item.Title == "Named")).Modified, "Modified after opening");

			for (int i = 0; i < 35; i++)
			{
				EditorFiles.Backup(scenario.Path);
				Thread.Sleep(2);
			}

			Expect(EditorFiles.ListBackups().Count == 30 && Directory.GetFiles(EditorFiles.BackupFolder).Length == 90, "Wrong number of backups");
			EditorFiles.Delete(scenario);
			Directory.Delete(EditorFiles.BackupFolder, true);
		}

		/// <summary>The game looked for a large ocean without an end</summary>
		private static void TestLandMap()
		{
			EditorDocument document = EditorDocument.NewMap("Land");
			document.Edit("Land", () => document.Clear(TerrainTypeEnum.Grassland));
			Expect(document.Check().Any(problem => problem.Text.Contains("ocean")), "No warning");

			OpenCiv1Game game = new(null!) { StartupMap = document.CreateMap() };
			game.MapInitAndIntro.ShowStory = false;
			for (int i = 1; i < 3; i++) game.Graphics.AllocateScreen(i);
			game.MapInitAndIntro.GenerateNewMap();
			game.GameData.TurnCount = 159;
			Expect(Task.Run(game.GameEngine.F0_1238_0980_GenerateBarbarianUprising).Wait(10000), "Endless loop");
		}

		private static void TestPaths(EditorFile file)
		{
			EditorDocument document = EditorDocument.Open(file);
			EditorFile copy = new() { Kind = EditorFileKind.Scenario, Path = EditorFiles.GetScenarioPath("Paths"), Title = "Paths" };

			void ExpectPaths(string message)
			{
				document.Save(copy);
				byte[] saved = Write(document);
				MapAnalysis.RecalculatePaths(document.Game);
				Expect(saved.AsSpan().SequenceEqual(Write(document)), message);
			}

			// A bridge over the whole map
			document.Edit("Land", () => document.SetTerrain(document.GetRectangleCells(new GPoint(0, 20), new GPoint(79, 28)), TerrainTypeEnum.Grassland));
			document.Undo();
			ExpectPaths("Wrong paths after undo");
			document.Redo();
			ExpectPaths("Wrong paths after redo");
			document.Edit("Water", () => document.SetTerrain(document.GetRectangleCells(new GPoint(20, 20), new GPoint(30, 28)), TerrainTypeEnum.Water));
			ExpectPaths("Wrong paths after a change");
			EditorFiles.Delete(copy);
		}

		private static void TestRandomEdits(EditorFile file)
		{
			EditorDocument document = EditorDocument.Open(file);
			Random random = new(1);
			int done = 0;
			int refused = 0;

			for (int i = 0; i < 1000; i++)
			{
				GPoint cell = new(random.Next(80), random.Next(50));
				int playerID = random.Next(8);
				City? city = document.GetCities().OrderBy(_ => random.Next()).FirstOrDefault();
				Unit? unit = document.GetUnits(playerID).OrderBy(_ => random.Next()).FirstOrDefault();
				int choice = random.Next(12);

				try
				{
					document.Edit("Random", () =>
					{
						switch (choice)
						{
							case 0:
							case 1: document.AddUnit(playerID, (UnitTypeEnum)random.Next(28), cell, random.Next(2) == 0); break;
							case 2: document.AddCity(playerID, cell, random.Next(1, 20)); break;
							case 3: if (city != null && random.Next(3) == 0) document.DeleteCity(city.ID); break;
							case 4: if (city != null) document.SetCityOwner(city.ID, playerID); break;
							case 5: if (unit != null) document.DeleteUnit(playerID, unit.ID == -1 ? 0 : unit.ID); break;
							case 6: if (unit != null) document.MoveUnits(playerID, document.GetUnitsAt(unit.Position).Select(item => Array.IndexOf(document.GetPlayer(item.PlayerID).Units, item.Unit)).ToArray(), cell); break;
							case 7: if (unit != null) document.ChangeUnitType(playerID, Array.IndexOf(document.GetPlayer(playerID).Units, unit), (UnitTypeEnum)random.Next(28)); break;
							case 8: document.SetTerrain(document.GetBrushCells(cell, 5), (TerrainTypeEnum)random.Next(12)); break;
							case 9: document.AddImprovement(document.GetBrushCells(cell, 5), (TerrainImprovementFlagsEnum)(2 << random.Next(6))); break;
							case 10: document.SetVisibility(document.GetBrushCells(cell, 5), playerID, random.Next(2) == 0); break;
							case 11: if (random.Next(20) == 0) document.RemovePlayer(playerID); else if (random.Next(5) == 0) document.SetHumanPlayer(playerID); break;
						}
					});
					done++;
				}
				catch (EditorException)
				{
					refused++;
				}

				if (i % 10 == 0)
				{
					ExpectConsistentExceptEnd(document);
				}

				foreach (Player player in document.Game.GameData.Players)
				{
					// The game itself starts counting the settlers with -1
					Expect(player.ActiveUnits.All(count => count >= -1), $"Negative number of units after action {choice} number {i}: {string.Join(",", player.ActiveUnits)}");
				}
			}

			Console.WriteLine($"         {done} actions, {refused} refused, {document.GetCities().Count()} cities");
			Expect(done > 450, "Too many refused");
			ExpectReload(document, false);
			SavePicture(document, "random");
		}

		/// <summary>
		/// Makes random changes and lets the game continue with the result. Enter and space are pressed all the time
		/// </summary>
		private static void TestPlay(EditorFile file, int seed, bool unchanged)
		{
			EditorDocument document = EditorDocument.Open(file);
			Random random = new(seed);

			for (int i = 0; i < 150 && !unchanged; i++)
			{
				GPoint cell = new(random.Next(80), random.Next(50));

				if (i % 3 != 0)
				{
					cell = EditorDocument.AllCells().Where(item => document.GetTerrain(item) != TerrainTypeEnum.Water && item.Y is > 3 and < 46).OrderBy(_ => random.Next()).First();
				}

				int playerID = random.Next(8);
				int other = random.Next(1, 8);
				City? city = document.GetCities().OrderBy(_ => random.Next()).FirstOrDefault();
				Unit? unit = document.GetUnits(playerID).OrderBy(_ => random.Next()).FirstOrDefault();
				int unitID = Array.IndexOf(document.GetPlayer(playerID).Units, unit);
				int choice = random.Next(26);

				try
				{
					document.Edit("Random", () =>
					{
						switch (choice)
						{
							case 0:
							case 1:
							case 2: document.AddUnit(playerID, (UnitTypeEnum)random.Next(28), cell, random.Next(2) == 0); break;
							case 3:
							case 4:
							case 5: document.AddCity(playerID, cell, random.Next(1, 30)); break;
							case 6: if (city != null && random.Next(3) == 0) document.DeleteCity(city.ID); break;
							case 7: if (city != null) document.SetCityOwner(city.ID, playerID); break;
							case 8: if (unit != null) document.DeleteUnit(playerID, unitID); break;
							case 9: if (unit != null) document.MoveUnits(playerID, new[] { unitID }, cell); break;
							case 10: if (unit != null) document.ChangeUnitType(playerID, unitID, (UnitTypeEnum)random.Next(28)); break;
							case 11: document.SetTerrain(document.GetBrushCells(cell, 5), (TerrainTypeEnum)random.Next(12)); break;
							case 12: document.AddImprovement(document.GetBrushCells(cell, 5), (TerrainImprovementFlagsEnum)(2 << random.Next(6))); break;
							case 13: document.SetVisibility(document.GetBrushCells(cell, 9), playerID, random.Next(2) == 0); break;
							case 14: if (random.Next(4) == 0) document.RemovePlayer(playerID); break;
							case 15: if (random.Next(3) == 0) document.SetHumanPlayer(playerID); break;
							case 16: if (city != null) document.SetCityImprovement(city.ID, (ImprovementEnum)random.Next(1, 22), true); break;
							case 17: if (city != null) document.SetWonderCity(random.Next(1, 22), random.Next(4) == 0 ? EditorDocument.DestroyedWonder : city.ID); break;
							case 18: if (city != null) document.SetProduction(city.ID, document.GetProductions().OrderBy(_ => random.Next()).First().ID); break;
							case 19: if (city != null) document.SetGarrison(city.ID, random.Next(2), UnitTypeEnum.Musketeers, true); break;
							case 20: if (city != null) document.SetTradeRoute(city.ID, random.Next(3), document.GetCities().OrderBy(_ => random.Next()).First().ID); break;
							case 21: if (playerID != 0) document.SetTechnology(playerID, (TechnologyAdvanceEnum)random.Next(67), random.Next(4) != 0); break;
							case 22: if (playerID != 0) document.SetAllTechnologies(playerID, random.Next(3) != 0); break;
							case 23: if (playerID != 0 && playerID != other) document.SetRelation(playerID, other, random.Next(3) != 0, random.Next(2) == 0); break;
							case 24: if (playerID != 0) { document.SetGovernment(playerID, (GovernmentTypeEnum)random.Next(6)); document.SetCoins(playerID, random.Next(30001)); document.SetNation(playerID, playerID + (random.Next(2) * 8)); } break;
							case 25: document.SetTurn(random.Next(550)); document.SetDifficulty(random.Next(5)); document.SetSeed(random.Next(0x8000)); break;
						}
					});
				}
				catch (EditorException) { }
			}

			if (!document.GetCities(document.HumanPlayerID).Any())
			{
				GPoint cell = FindCell(document, cell => IsFreeLand(document, cell) && cell.Y is > 5 and < 44);
				document.Edit("City", () => document.AddCity(document.HumanPlayerID, cell, 5));
			}

			EditorDocument.Problem[] problems = document.Check().Where(problem => problem.Serious).ToArray();

			if (problems.Length > 0)
			{
				Console.WriteLine($"         {string.Join("; ", problems.Select(problem => problem.Text))}");
				document.Edit("Repair", document.Repair);
				problems = document.Check().Where(problem => problem.Serious).ToArray();

				Expect(problems.Length == 0, "The problems were not repaired");
			}

			document.Save(new EditorFile { Kind = EditorFileKind.Save, Slot = 0, Path = EditorFiles.GetSlotPath(0) });
			OpenCiv1.UI.EditBox.AcceptDefault = true;

			OpenCiv1Game game = new(null!) { StartupSaveIndex = 0 };
			Exception? error = null;
			bool finished = false;
			int startTurn = document.Game.GameData.TurnCount;
			Thread thread = new(() =>
			{
				try
				{
					game.Start();
				}
				catch (Exception e)
				{
					error = e;
				}

				finished = true;
			}, 16 * 1024 * 1024) { IsBackground = true };
			thread.Start();

			DateTime end = DateTime.Now.AddSeconds(25);
			DateTime lastTurnTime = DateTime.Now;
			int lastTurn = startTurn;
			int[] keys = { 0x20, 0xd, 0x20, 0x1b, 0x20, 0x5000, 0xd, '1', '2', '3', '4', '5', '6', '7', 'A', 'B', 'C' };

			for (int i = 0; DateTime.Now < end && !finished && lastTurn < startTurn + 40 && DateTime.Now < lastTurnTime.AddSeconds(15); i++)
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					if (game.Keys.Count == 0)
					{
						game.Keys.Enqueue(keys[i % keys.Length]);
					}
				}

				Thread.Sleep(2);

				if (game.GameData.TurnCount != lastTurn && game.GameData.TurnCount != 0)
				{
					lastTurn = game.GameData.TurnCount;
					lastTurnTime = DateTime.Now;
				}
			}

			bool ended = finished;

			if (lastTurn < startTurn + 40)
			{
				SaveScreen(game, $"stopped {seed}");
			}

			// The game checks this while it waits for a key, so it doesn't stop if it's in an endless loop
			game.OnApplicationExit();
			bool stopped = thread.Join(5000);
			Console.WriteLine($"         {document.GetCities().Count()} cities, {Enumerable.Range(0, 8).Sum(i => document.GetUnits(i).Count())} units, played turns {startTurn} to {lastTurn}{(ended ? $", the game has ended ({game.Var_dc48_GameEndType}), your cities: {game.GameData.Cities.Count(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == game.GameData.HumanPlayerID)}, units: {game.GameData.Players[game.GameData.HumanPlayerID].Units.Count(unit => unit.UnitType != UnitTypeEnum.None)}, civilizations {game.GameData.ActiveCivilizations:x}" : "")}, last turn {(DateTime.Now - lastTurnTime).TotalSeconds:0} s ago");
			Expect(error == null || error is ApplicationExitException, $"The game crashed: {error}");
			Expect(stopped, $"The game is in an endless loop");
		}

		private static void TestDrawing(EditorFile file)
		{
			EditorDocument document = EditorDocument.Open(file);
			byte[] before = Write(document);
			Expect(document.Draw() == null, "The first picture should be complete");
			Expect(Write(document).SequenceEqual(before), "Drawing has changed the game");
			Expect(document.Draw()!.Count == 0, "Nothing has changed");
			SavePicture(document, "save");

			GPoint cell = FindCell(document, cell => IsFreeLand(document, cell));
			document.Edit("Unit", () => document.AddUnit(document.HumanPlayerID, UnitTypeEnum.Armor, cell, false));
			List<GPoint> changed = document.Draw()!;
			Expect(changed.Contains(cell) && changed.Count < 200, $"{changed.Count} cells drawn");

			// Drawing only the changes has to give the same picture as drawing everything
			document.Edit("Terrain", () => document.SetTerrain(document.GetBrushCells(new GPoint(0, 20), 5), TerrainTypeEnum.River));
			document.Draw();
			int[] partial = document.Picture.ToArray();
			EditorFile copy = new() { Kind = EditorFileKind.Scenario, Path = EditorFiles.GetScenarioPath("drawing") };
			document.Save(copy);
			EditorDocument complete = EditorDocument.Open(copy);
			complete.Draw();
			Expect(complete.Picture.SequenceEqual(partial), "The partially drawn picture is different");
		}

		private static void TestCustomMap()
		{
			EditorDocument document = EditorDocument.NewMap("Test map");
			Expect(document.Check().Any(problem => problem.Serious), "An empty map is not playable");
			document.Edit("Earth", document.LoadEarthMap);
			document.Edit("Start", () => document.SetStartPosition(3, EditorDocument.AllCells().First(cell => cell.Y > 20 && document.GetTerrain(cell) == TerrainTypeEnum.Grassland)));
			ExpectError(() => document.Edit("Start", () => document.SetStartPosition(4, FindCell(document, cell => document.GetTerrain(cell) == TerrainTypeEnum.Water))), "Start in the water");
			document.Edit("Road", () => document.AddImprovement(document.GetBrushCells(document.StartPositions[3], 3), TerrainImprovementFlagsEnum.Road));
			SavePicture(document, "earth");
			EditorDocument earth = EditorDocument.FromMap(document.CreateMap());
			earth.Draw();
			Expect(earth.Picture.SequenceEqual(document.Picture), "The picture of a generated map is different");

			TerrainTypeEnum[] terrain = EditorDocument.AllCells().Select(document.GetTerrain).ToArray();
			document.Edit("Flip", document.FlipHorizontally);
			Expect(document.GetTerrain(document.StartPositions[3]) == TerrainTypeEnum.Grassland, "The start position was not flipped");
			document.Edit("Flip", document.FlipHorizontally);
			document.Edit("Flip", document.FlipVertically);
			document.Edit("Flip", document.FlipVertically);
			document.Edit("Shift", () => document.Shift(30));
			document.Edit("Shift", () => document.Shift(-30));
			Expect(EditorDocument.AllCells().Select(document.GetTerrain).SequenceEqual(terrain), "Not the same after moving back");

			EditorFile file = new() { Kind = EditorFileKind.Map, Path = EditorFiles.GetMapPath(document.Name) };
			document.Description = "Description";
			document.Save(file);
			EditorDocument loaded = EditorDocument.Open(EditorFiles.ListMaps().Single());
			Expect(loaded.IsMap && loaded.Name == "Test map" && loaded.Description == "Description" && loaded.Seed == document.Seed, "Wrong information");
			Expect(loaded.StartPositions.SequenceEqual(document.StartPositions), "Wrong start positions");
			Expect(EditorDocument.AllCells().All(cell => loaded.GetTerrain(cell) == document.GetTerrain(cell) && loaded.GetImprovements(cell) == document.GetImprovements(cell)), "Wrong map");
			PrepareGame(loaded.CreateMap());

			// The map of a saved game
			EditorDocument save = EditorDocument.Open(EditorFiles.ListSaves()[0]);
			EditorDocument extracted = EditorDocument.FromMap(save.CreateMap());
			Expect(!EditorDocument.AllCells().Any(cell => extracted.GetImprovements(cell).HasFlag(TerrainImprovementFlagsEnum.City)), "Cities on the map");
		}

		/// <summary>
		/// Does the same as the game before the first turn
		/// </summary>
		private static void PrepareGame(CustomMap map)
		{
			OpenCiv1Game game = new(null!) { StartupMap = map };
			game.MapInitAndIntro.ShowStory = false;
			for (int i = 1; i < 3; i++) game.Graphics.AllocateScreen(i);
			game.MapInitAndIntro.GenerateNewMap();

			for (int i = 1; i < 8; i++)
			{
				GPoint position = map.GameStartPositions[i];
				Expect(position.X != -1 && game.MapManagement.GetTerrainType(position) != TerrainTypeEnum.Water, $"Bad start position {i}");
				Expect(map.StartPositions[i].X == -1 || map.StartPositions[i] == position, "The start position was changed");
			}

			CustomMap result = CustomMap.FromGame(game);
			result.Save(EditorFiles.GetMapPath("game"));
			map.Save(EditorFiles.GetMapPath("map"));
			Expect(File.ReadAllBytes(EditorFiles.GetMapPath("game")).SequenceEqual(File.ReadAllBytes(EditorFiles.GetMapPath("map"))), "The game has changed the map");
		}

		private static void TestIslands()
		{
			EditorDocument document = EditorDocument.NewMap("Islands");
			document.Edit("Islands", () => document.SetTerrain(EditorDocument.AllCells().Where(cell => cell.X % 3 == 0 && cell.Y % 3 == 0), TerrainTypeEnum.Grassland));
			document.Edit("Caps", document.AddPolarCaps);
			PrepareGame(document.CreateMap());

			EditorDocument single = EditorDocument.NewMap("One cell");
			single.Edit("Cell", () => single.SetTerrain(new[] { new GPoint(10, 10) }, TerrainTypeEnum.Desert));
			PrepareGame(single.CreateMap());
		}

		private static void TestGeneratedMaps()
		{
			EditorDocument document = EditorDocument.NewMap("Random");

			for (int i = 0; i < 9; i++)
			{
				document.Edit("Random", () => document.GenerateRandomMap(i % 3, i / 3, i % 3, 2 - (i / 3), 1000 + i));
				Expect(!document.Check().Any(problem => problem.Serious), "Not playable");
				PrepareGame(document.CreateMap());
			}

			document.Edit("Random", () => document.GenerateRandomMap(1, 1, 1, 1, 77));
			TerrainTypeEnum[] first = EditorDocument.AllCells().Select(document.GetTerrain).ToArray();
			document.Edit("Random", () => document.GenerateRandomMap(2, 1, 1, 1, 78));
			document.Edit("Random", () => document.GenerateRandomMap(1, 1, 1, 1, 77));
			Expect(EditorDocument.AllCells().Select(document.GetTerrain).SequenceEqual(first), "The same seed gives another map");
			SavePicture(document, "random-map");
		}

		private static void TestFileNames()
		{
			Expect(EditorFiles.GetSafeName("civil0") == "_civil0" && EditorFiles.GetSafeName("../a/b") == "___a_b" && EditorFiles.GetSafeName(" ") == "Untitled", "Unsafe name");
		}
	}
}
