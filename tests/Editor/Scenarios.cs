using OpenCiv1.Audio;
using OpenCiv1.Editor;
using OpenCiv1.Graphics;
using OpenCiv1.Multiplayer;
using OpenCiv1.Scenarios;

namespace OpenCiv1.Tests
{
	public static partial class Program
	{
		private static List<MultiplayerPlayerSetup> GetPlayers(params int[] nationalities) =>
			nationalities.Select(id => new MultiplayerPlayerSetup { NationalityID = id }).ToList();

		/// <summary>
		/// The scenario is complete for each nation
		/// </summary>
		private static void TestScenario(Scenario scenario)
		{
			Expect(scenario.Summary.Length is > 20 and < 100 && scenario.Description.Length > 100, "Bad description");
			Expect(Scenario.Find(scenario.MapName) == scenario && Scenario.IsMapName(scenario.MapName) && !Scenario.IsMapName("Earth"), "Not found by the map name");

			(int first, int second) = scenario.Duel;
			Expect(scenario.GetNation(first) != null && scenario.GetNation(second) != null && (first & 7) != (second & 7), "Two people can't play it");

			foreach (ScenarioNation nation in scenario.Nations)
			{
				EditorDocument document = scenario.Create(GetPlayers(nation.NationalityID), scenario.DefaultDifficulty);
				GameData data = document.Game.GameData;
				List<EditorDocument.Problem> problems = document.Check();

				Expect(problems.Count == 0, $"{nation.Nation}: {string.Join("; ", problems.Select(problem => $"{problem.Text} {problem.Position}"))}");
				Expect(data.HumanPlayerID == nation.PlayerID && data.TurnCount == scenario.Turn && data.DifficultyLevel == scenario.DefaultDifficulty, "Wrong start");
				Expect(System.Numerics.BitOperations.PopCount((uint)data.ActiveCivilizations) == scenario.CivilizationCount + 1, $"Wrong civilizations {data.ActiveCivilizations:x}");

				Player player = data.Players[nation.PlayerID];
				Expect(player.Name == nation.Leader && player.Nation == nation.Nation && player.Nationality == nation.Nationality && player.NationalityID == nation.NationalityID, $"Wrong texts: {player.Name}, {player.Nation}, {player.Nationality}");
				Expect(player.XStart >= 0 && player.XStart < 80, "Wrong start position");
				Expect(player.Units.Any(unit => unit.UnitType == UnitTypeEnum.Settler), "No settler");
				Expect(EditorDocument.AllCells().Any(cell => (data.MapVisibility[cell.X, cell.Y] & (1 << nation.PlayerID)) != 0), "Nothing is visible");

				foreach (City city in document.GetCities())
				{
					string name = data.CityNames[city.NameID];
					TerrainTypeEnum terrain = document.GetTerrain(city.Position);

					Expect(terrain is not (TerrainTypeEnum.Water or TerrainTypeEnum.Arctic or TerrainTypeEnum.Mountains), $"{name} is on {terrain}");
				}

				// The game reads its own files in the same way
				(byte[] save, GBitmap map) = document.CreateStartupGame();
				OpenCiv1Game game = new(null!);
				for (int i = 1; i < 3; i++) game.Graphics.AllocateScreen(i);
				game.LoadAndSave.LoadGame(save, map);
				Expect(game.GameData.HumanPlayerID == nation.PlayerID && game.GameData.Cities.Count(city => city.Status != CityStatusEnum.Invalid) == document.GetCities().Count(), "Not loaded");
			}

			EditorDocument picture = scenario.Create(GetPlayers(scenario.Nations[0].NationalityID), 1);
			picture.Draw();
			SavePicture(picture, $"scenario {scenario.Name}");

			ExpectError(() => scenario.Create(GetPlayers(), 1), "No player");
			ExpectError(() => scenario.Create(GetPlayers(scenario.Nations[0].NationalityID, scenario.Nations[0].NationalityID), 1), "The same nation twice");
			ExpectError(() => scenario.Create(GetPlayers(8), 1), "Barbarians");
		}

		/// <summary>
		/// Both islands have the same terrain, special resources and huts
		/// </summary>
		private static void TestFairIslands()
		{
			EditorDocument document = Scenario.All.OfType<IslandsScenario>().Single().Create(GetPlayers(1), 1);
			MapManagement map = document.Game.MapManagement;
			(int X, int Y) west = ScenarioMaps.IslandsPlaces["West"];
			int resources = 0, huts = 0, land = 0;

			Expect(ScenarioMaps.IslandsPlaces["East"] == (west.X + 36, west.Y + 4), "The start positions are different");

			foreach (GPoint cell in EditorDocument.AllCells().Where(cell => cell.X < 38 && cell.Y is > 1 and < 44))
			{
				GPoint other = new(cell.X + 36, cell.Y + 4);
				TerrainTypeEnum terrain = document.GetTerrain(cell);

				Expect(terrain == document.GetTerrain(other), $"Different terrain at {cell}");

				if (terrain != TerrainTypeEnum.Water)
				{
					bool resource = map.CellHasSpecialResource(cell.X, cell.Y);
					bool hut = map.CellHasMinorTribeHut(cell.X, cell.Y, terrain);

					Expect(resource == map.CellHasSpecialResource(other.X, other.Y) && hut == map.CellHasMinorTribeHut(other.X, other.Y, terrain) &&
						(((7 * cell.X) + (11 * cell.Y)) & 2) == (((7 * other.X) + (11 * other.Y)) & 2), $"Different resources at {cell}");
					land++;
					resources += resource ? 1 : 0;
					huts += hut ? 1 : 0;
				}
			}

			Console.WriteLine($"         {land} land cells, {resources} special resources and {huts} huts on each island");
			Expect(land > 400 && resources > 10, "The islands are too small");
		}

		/// <summary>
		/// Finding a path took forever if the only way leads past enemy cities, and there is much land behind them
		/// </summary>
		private static void TestCrowdedPath()
		{
			EditorDocument document = Scenario.All.OfType<GreatWarScenario>().Single().Create(GetPlayers(2), 2);
			(int X, int Y) algiers = ScenarioMaps.WorldPlaces["Algiers"];
			GPoint from = new(46, 12);
			int unitID = -1;

			document.Edit("Cannon", () => unitID = document.AddUnit(2, UnitTypeEnum.Cannon, from, false));

			Unit unit = document.GetPlayer(2).Units[unitID];
			unit.GoToDestination = new GPoint(algiers.X, algiers.Y);
			Expect(Task.Run(() => document.Game.UnitGoTo.GetNextGoToMove(2, unitID)).Wait(10000), "Finding a path takes forever");
			Expect(unit.GoToDestination.X == algiers.X && unit.GoToPath.Count is >= 20 and < 60, $"Bad path with {unit.GoToPath.Count} steps");
		}

		/// <summary>
		/// The button is only shown if there is something to destroy
		/// </summary>
		private static void TestPillage()
		{
			EditorDocument document = Scenario.All.OfType<GreatWarScenario>().Single().Create(GetPlayers(2), 2);
			UnitManagement units = document.Game.UnitManagement;
			GPoint[] land = Enumerable.Range(0, 80 * 46).Select(i => new GPoint(i % 80, 2 + (i / 80)))
				.Where(cell => document.GetTerrain(cell) == TerrainTypeEnum.Plains).ToArray();
			GPoint empty = land.First(cell => document.GetImprovements(cell) == TerrainImprovementFlagsEnum.None);
			GPoint road = land.First(cell => (document.GetImprovements(cell) & (TerrainImprovementFlagsEnum.City | TerrainImprovementFlagsEnum.Road)) == TerrainImprovementFlagsEnum.Road);
			GPoint city = land.First(cell => document.GetImprovements(cell).HasFlag(TerrainImprovementFlagsEnum.City | TerrainImprovementFlagsEnum.Road));

			bool CanPillage(UnitTypeEnum type, GPoint cell) => units.CanPillage(new Unit { UnitType = type, Position = cell });

			Expect(CanPillage(UnitTypeEnum.Cannon, road), "A road can't be pillaged");
			Expect(!CanPillage(UnitTypeEnum.Cannon, empty), "There is nothing to pillage");
			Expect(!CanPillage(UnitTypeEnum.Cannon, city), "A city can't be pillaged");
			Expect(!CanPillage(UnitTypeEnum.Diplomat, road) && !CanPillage(UnitTypeEnum.Caravan, road) && !CanPillage(UnitTypeEnum.Fighter, road), "This unit can't pillage");
		}

		/// <summary>
		/// Barbarians near a city at the edge of the map were placed outside of it, and the game crashed
		/// </summary>
		private static void TestBarbariansAtEdge()
		{
			(byte[] save, GBitmap map) = Scenario.All.OfType<AlexanderScenario>().Single().Create(GetPlayers(6), 4).CreateStartupGame();
			OpenCiv1Game game = new(null!);
			for (int i = 1; i < 3; i++) game.Graphics.AllocateScreen(i);
			game.LoadAndSave.LoadGame(save, map);

			GameData data = game.GameData;
			game.StartGameMenu.LoadGameBitmaps();
			// No uprising at sea in this turn
			data.TurnCount = 184;
			data.Players[data.HumanPlayerID].Coins = 30000;

			// The player doesn't see them, so there is no report
			foreach (GPoint cell in EditorDocument.AllCells())
			{
				data.MapVisibility[cell.X, cell.Y] = 0;
			}

			// They stay until there is no room for more, the places are still searched afterwards
			for (int i = 0; i < 40000; i++)
			{
				game.GameEngine.F0_1238_0980_GenerateBarbarianUprising();
			}

			Unit[] barbarians = data.Players[0].Units.Where(unit => unit.UnitType != UnitTypeEnum.None).ToArray();

			foreach (Unit unit in barbarians)
			{
				Expect(unit.Position.X is >= 0 and < 80 && unit.Position.Y is > 0 and < 49, $"Barbarians at {unit.Position}");
				Expect(game.MapManagement.GetTerrainType(unit.Position.X, unit.Position.Y) != TerrainTypeEnum.Water, "Barbarians in the sea");
			}

			Expect(barbarians.Length > 50, $"Only {barbarians.Length} barbarians");
		}

		/// <summary>
		/// The title music has to end at the map, no matter how the game was started
		/// </summary>
		private static void TestSilentStart()
		{
			Scenario scenario = Scenario.All.OfType<RomeScenario>().Single();
			MultiplayerSetup NewSetup() => new() { Name = "Silence", Scenario = scenario, CivilizationCount = scenario.CivilizationCount, Players = scenario.Nations.Take(2)
				.Select(nation => new MultiplayerPlayerSetup { NationalityID = nation.NationalityID, Name = nation.Leader }).ToList() };
			EditorDocument document = scenario.Create(GetPlayers(scenario.Nations[0].NationalityID), 2);
			(byte[], GBitmap) startupGame = document.CreateStartupGame();
			CustomMap map = document.CreateMap();

			document.Save(new EditorFile { Kind = EditorFileKind.Save, Slot = 0, Path = EditorFiles.GetSlotPath(0) });

			OpenCiv1Game Multiplayer(MultiplayerSession session)
			{
				OpenCiv1Game game = new(null!);
				session.Save = (_, _, _) => { };
				game.Multiplayer = new MultiplayerGame(game, session);

				return game;
			}

			(string Name, Func<OpenCiv1Game> Create)[] starts =
			{
				("scenario", () => new(null!) { StartupGame = startupGame }),
				("saved game", () => new(null!) { StartupSaveIndex = 0 }),
				("own map", () => new(null!) { StartupMap = map }),
				("multiplayer scenario", () => Multiplayer(new() { Setup = NewSetup() })),
				("multiplayer game", () => Multiplayer(new() { File = scenario.CreateMultiplayer(NewSetup()) }))
			};
			List<string> problems = new();

			foreach ((string name, Func<OpenCiv1Game> create) in starts)
			{
				(int before, int after) = ListenToStart(create);

				Console.WriteLine($"         {name}: loudest sample {before} at the start, {after} at the map");

				if (before < 1000 || after > 100)
				{
					problems.Add($"{name} {before} {after}");
				}
			}

			Expect(problems.Count == 0, $"Music at the map: {string.Join(", ", problems)}");
		}

		/// <returns>The loudest sample until the first unit waits for orders, and afterwards</returns>
		private static (int Before, int After) ListenToStart(Func<OpenCiv1Game> create)
		{
			SoundPlayer player = new(File.ReadAllBytes(OpenCiv1Game.ResourcePath + SoundDriver.FileName), true);
			loudness = 0;
			bool listening = true;
			// Like the output of the device, in blocks and in real time
			Thread output = new(() =>
			{
				short[] samples = new short[1024];
				System.Diagnostics.Stopwatch time = System.Diagnostics.Stopwatch.StartNew();

				for (long count = 0; Volatile.Read(ref listening); count += samples.Length)
				{
					player.Render(samples);
					loudness = Math.Max(loudness, samples.Max(sample => Math.Abs((int)sample)));

					while (time.Elapsed.TotalSeconds < (double)count / AdLibChip.Rate) Thread.Sleep(1);
				}
			}) { IsBackground = true };

			NSound.Player = player;
			OpenCiv1.UI.EditBox.AcceptDefault = true;
			OpenCiv1Game game = create();
			Exception? error = null;
			Thread thread = new(() =>
			{
				try { game.Start(); }
				catch (Exception e) { error = e; }
			}, 16 * 1024 * 1024) { IsBackground = true };

			try
			{
				output.Start();
				thread.Start();

				bool AtMap() => game.OrdersUnitID != -1;

				// Not too many keys, a unit would move or the turn would end
				for (DateTime end = DateTime.Now.AddSeconds(40); !AtMap() && error == null && DateTime.Now < end; Thread.Sleep(150))
				{
					lock (OpenCiv1Game.KeyboardAndMouseLock)
					{
						if (game.Keys.Count == 0)
						{
							game.Keys.Enqueue(0xd);
						}
					}
				}

				if (!AtMap()) SaveScreen(game, "silence");
				Expect(AtMap(), $"The game doesn't reach the map {error}");

				int before = loudness;
				// The last notes may fade out
				Thread.Sleep(2000);
				loudness = 0;
				Thread.Sleep(2500);

				return (before, loudness);
			}
			finally
			{
				game.OnApplicationExit();
				thread.Join(5000);
				Volatile.Write(ref listening, false);
				output.Join(1000);
				NSound.Player = null;
			}
		}

		private static volatile int loudness = 0;

		/// <summary>
		/// Plays a scenario with all nations for some turns, like TestPlay
		/// </summary>
		private static void PlayScenario(Scenario scenario, ScenarioNation nation, int turns)
		{
			(byte[], GBitmap) startupGame = scenario.Create(GetPlayers(nation.NationalityID), scenario.DefaultDifficulty).CreateStartupGame();
			OpenCiv1.UI.EditBox.AcceptDefault = true;
			OpenCiv1Game game = new(null!) { StartupGame = startupGame };
			game.GlobalPreferences.Debug.FastMode = true;
			Exception? error = null;
			bool finished = false;
			Thread thread = new(() =>
			{
				try { game.Start(); }
				catch (Exception e) { error = e; }

				finished = true;
			}, 16 * 1024 * 1024) { IsBackground = true };
			thread.Start();

			// The first turns can take a while, when all neighbors want to talk
			double seconds = double.Parse(Environment.GetEnvironmentVariable("SECONDS_PER_GAME") ?? "12");
			DateTime start = DateTime.Now;
			int[] keys = { 0x20, 0xd, 0x20, 0x1b, 0x20, '4', 0xd, 'A', '3', '5', 'B', 'C' };
			bool saved = false;

			for (int i = 0; (DateTime.Now < start.AddSeconds(seconds) || (game.GameData.TurnCount < scenario.Turn + 3 && DateTime.Now < start.AddSeconds(seconds + 40))) && !finished && game.GameData.TurnCount < scenario.Turn + turns; i++)
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					if (game.Keys.Count == 0)
					{
						// The first map before anything has moved
						if (!saved && game.OrdersUnitID != -1 && game.GameData.TurnCount == scenario.Turn && game.WaitingForKey)
						{
							SaveScreen(game, $"start {scenario.Name} {nation.Nation}");
							saved = true;
						}

						game.Keys.Enqueue(keys[i % keys.Length]);
					}
				}

				Thread.Sleep(1);
			}

			int turn = game.GameData.TurnCount;
			SaveScreen(game, $"end {scenario.Name} {nation.Nation}");
			game.OnApplicationExit();
			bool stopped = thread.Join(5000);

			if (!stopped && Environment.GetEnvironmentVariable("KEEP_HANGING") != null)
			{
				Console.WriteLine($"HANGING {Environment.ProcessId}");
				Thread.Sleep(100000);
			}

			int[] cities = Enumerable.Range(0, 8).Select(id => game.GameData.Cities.Count(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == id)).ToArray();

			Console.WriteLine($"         turns {scenario.Turn} to {turn}{(finished ? $", ended ({game.Var_dc48_GameEndType})" : "")}, cities {string.Join(" ", cities)}, civilizations {game.GameData.ActiveCivilizations:x}");
			Expect(error == null || error is ApplicationExitException, $"The game crashed: {error}");
			Expect(stopped, "The game is in an endless loop");
			Expect(turn >= scenario.Turn + 3, "The game doesn't continue");
		}
	}
}
