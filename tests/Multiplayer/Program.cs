using OpenCiv1.Editor;
using OpenCiv1.Graphics;
using OpenCiv1.Multiplayer;
using OpenCiv1.Scenarios;
using System.Diagnostics;
using OpenCiv1.Enhancements;
using System.Text;

namespace OpenCiv1.Tests
{
	public static class Program
	{
		public static readonly string WorkFolder = Path.Combine(Path.GetTempPath(), "OpenCiv1MultiplayerTests-" + Guid.NewGuid().ToString("N"));

		private static int passed = 0;
		private static int failed = 0;

		/// <param name="args">Folder with the original game files, folder with saved games, and optionally: play, seed</param>
		public static int Main(string[] args)
		{
			if (args.Length < 2)
			{
				Console.WriteLine("Usage: MultiplayerTests <folder with the original game files> <folder with CIVIL*.SVE and CIVIL*.MAP> [play <seed>...]");
				return 2;
			}

			string civFolder = Path.Combine(WorkFolder, "Civ1");
			Directory.CreateDirectory(civFolder);
			UI.EditBox.AcceptDefault = true;

			try
			{
				if (Environment.GetEnvironmentVariable("SERVER") != null)
				{
					Console.WriteLine($"Testing {Environment.GetEnvironmentVariable("SERVER")}");
				}

				foreach (string path in Directory.GetFiles(args[0]).Concat(Directory.GetFiles(args[1], "CIVIL*")))
				{
					File.Copy(path, Path.Combine(civFolder, Path.GetFileName(path).ToUpperInvariant()), true);
				}

				if (args.Length > 3 && args[2] == "partner")
				{
					PlayWithApp(int.Parse(args[3]));
				}
				else if (args.Length > 3 && args[2] == "play")
				{
					foreach (int seed in args.Skip(3).Select(int.Parse))
					{
						Run($"play, seed {seed}", () => TestPlay(seed));
					}
				}
				else
				{
					Run("new game", TestNewGame);
					Run("save and load", TestSaveAndLoad);
					Run("damaged files", TestDamagedFiles);
					Run("views", TestViews);
					Run("offers", TestProposals);
					Run("attacks", TestAttacks);
					Run("captured city", TestCapture);
					Run("two devices", TestTwoDevices);
					Run("interrupted turn", TestInterruptedTurn);
					Run("look at the map", TestLookOnly);
					Run("replaced player", TestReplacedPlayer);
					Run("elimination and victory", TestElimination);
					Run("games on this device", TestLocalEntry);
					Run("house rules", TestHouseRules);
					Run("teams", TestTeams);
					Run("moves of the others", TestMoves);
					Run("staying in the game", TestStaying);
					Run("online rules", TestOnlineRules);
					Run("password and messages", TestMessages);
					Run("watching", TestWatching);
					Run("time limit", TestTimeLimit);
					Run("skipped turn", TestSkippedTurn);

					foreach (Scenario scenario in Scenario.All)
					{
						// The two suggested opponents, and a group
						Run($"scenario {scenario.Name}, two people", () => TestScenario(scenario, new[] { scenario.Duel.First, scenario.Duel.Second }));

						if (scenario.CivilizationCount > 2)
						{
							Run($"scenario {scenario.Name}, three people", () => TestScenario(scenario, scenario.Nations.DistinctBy(nation => nation.PlayerID).Take(3).Select(nation => nation.NationalityID).ToArray()));
						}
					}

					Run("online scenario", TestOnlineScenario);
					Run("online game", TestOnlineGame);
				}
			}
			finally
			{
				Directory.Delete(WorkFolder, true);
			}

			Console.WriteLine($"{passed} passed, {failed} failed");

			return failed == 0 ? 0 : 1;
		}

		/// <summary>The games of Expanded have a mark in the name of the map</summary>
		private static string OnlineMap(string name) => new OpenCiv1.Enhancements.GameRules().AddTo(name);

		private static int testNumber = 0;

		private static void Run(string name, Action test)
		{
			// A part of the tests, to run several parts side by side: PART="1/4"
			if (Environment.GetEnvironmentVariable("PART")?.Split('/') is [string part, string count] && testNumber++ % int.Parse(count) != int.Parse(part) - 1)
				return;

			// To repeat some of the tests: ONLY="house rules" MultiplayerTests ...
			if (Environment.GetEnvironmentVariable("ONLY") is string only && !name.Contains(only))
				return;

			Stopwatch time = Stopwatch.StartNew();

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

		#region Games
		/// <summary>
		/// A game that runs on its own thread, like in the app
		/// </summary>
		private class Device
		{
			public readonly OpenCiv1Game Game;
			public readonly List<(byte[] File, MultiplayerInfo Info, MultiplayerSaveType Type)> Saves = new();
			public Exception? Error = null;
			public volatile bool Finished = false;
			/// <summary>Time the computer players needed</summary>
			public readonly Stopwatch BackgroundTime = new();
			private readonly Thread thread;

			public Device(MultiplayerSession session, int seed = 1)
			{
				Action<byte[], MultiplayerInfo, MultiplayerSaveType> save = session.Save;

				session.Save = (file, info, type) =>
				{
					save(file, info, type);

					lock (this.Saves)
					{
						this.Saves.Add((file, MultiplayerState.ReadInfo(file), type));
					}
				};

				this.Game = new OpenCiv1Game(null!);
				this.Game.Multiplayer = new MultiplayerGame(this.Game, session);
				this.Game.GlobalPreferences.Debug.FastMode = true;
				this.Game.GameRNG = new IRB.RNG.MT19937(seed);
				this.thread = new Thread(() =>
				{
					try
					{
						this.Game.Start();
					}
					catch (ApplicationExitException) { }
					catch (Exception e)
					{
						this.Error = e;
					}

					this.Finished = true;
				}, 16 * 1024 * 1024) { IsBackground = true };
				this.thread.Start();
			}

			public byte[] LastFile
			{
				get { lock (this.Saves) { return this.Saves[^1].File; } }
			}

			/// <summary>
			/// Presses keys until the condition is true or the game ends
			/// </summary>
			public bool Press(int[] keys, Func<bool> condition, double seconds)
			{
				DateTime end = DateTime.Now.AddSeconds(seconds);

				for (int i = 0; DateTime.Now < end && !this.Finished && !condition(); )
				{
					lock (OpenCiv1Game.KeyboardAndMouseLock)
					{
						if (this.Game.Keys.Count == 0 && keys.Length > 0)
						{
							this.Game.Keys.Enqueue(keys[i++ % keys.Length]);
						}
					}

					if (this.Game.InBackground)
					{
						this.BackgroundTime.Start();
					}
					else
					{
						this.BackgroundTime.Stop();
					}

					Thread.Sleep(1);
				}

				return condition();
			}

			public void Stop()
			{
				this.Game.OnApplicationExit();
				Expect(this.thread.Join(5000), "The game is in an endless loop");
				Expect(this.Error == null, $"The game crashed: {this.Error}");
			}
		}

		private static readonly int[] idleKeys = { 0x20, 0xd, 0x20, 0x1b };

		private static MultiplayerSetup NewSetup(params int[] nationalities) => new()
		{
			Name = "Test",
			DifficultyLevel = 2,
			CivilizationCount = 5,
			Players = nationalities.Select(id => new MultiplayerPlayerSetup { NationalityID = id, Name = $"Player {id}" }).ToList()
		};

		private static OpenCiv1Game NewEngine()
		{
			OpenCiv1Game game = new(null!);

			game.GlobalPreferences.Debug.FastMode = true;

			for (int i = 1; i < 3; i++)
			{
				game.Graphics.AllocateScreen(i);
			}

			return game;
		}

		/// <summary>
		/// Lets several people play a normal saved game
		/// </summary>
		private static byte[] FromSavedGame(int index, params int[] humans)
		{
			OpenCiv1Game game = NewEngine();
			EditorFile[] saves = EditorFiles.ListSaves().ToArray();
			EditorFile save = saves[index % saves.Length];

			Expect(game.LoadAndSave.LoadGameData(Path.GetFileName(save.Path)), "The saved game was not loaded");

			MultiplayerState state = new();
			state.Info.Name = save.Title;
			state.Info.CurrentPlayerID = 0;

			foreach (int id in humans)
			{
				state.Info.Seats.Add(new() { PlayerID = id, Name = $"Player {id}", Nation = game.GameData.Players[id].Nation });

				for (int i = 0; i < 80 * 50; i++)
				{
					state.KnownImprovements[id][i] = (byte)((game.GameData.Map.GetPixel(i % 80, i / 80 + 100) & 0xf) | ((game.GameData.Map.GetPixel(i % 80, i / 80 + 150) & 0xf) << 4));
				}
			}

			return state.Save(game);
		}

		/// <summary>
		/// The living players of the first saved game that has enough of them
		/// </summary>
		private static int[] GetCandidates(int index, int count)
		{
			OpenCiv1Game game = NewEngine();
			EditorFile[] saves = EditorFiles.ListSaves().ToArray();

			Expect(game.LoadAndSave.LoadGameData(Path.GetFileName(saves[index % saves.Length].Path)), "The saved game was not loaded");

			return Enumerable.Range(1, 7).Where(id => game.GameData.Cities.Any(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == id)).Take(count).ToArray();
		}

		/// <summary>
		/// A game without its own thread, to call single functions
		/// </summary>
		private static (OpenCiv1Game, MultiplayerGame, List<byte[]>) Open(byte[] file, int playerID)
		{
			OpenCiv1Game game = NewEngine();
			List<byte[]> files = new();
			MultiplayerState state = MultiplayerState.Load(game, file);

			state.Info.CurrentPlayerID = playerID;
			state.Info.TurnStarted = true;
			byte[] changed = state.Save(game);

			game.Multiplayer = new MultiplayerGame(game, new MultiplayerSession { File = changed, Save = (data, _, _) => files.Add(data) });
			game.Multiplayer.Open();
			game.StartGameMenu.LoadGameBitmaps();
			game.StartGameMenu.LoadGovernmentImage();
			Expect(game.GameData.HumanPlayerID == playerID, "The wrong player looks at the screen");

			return (game, game.Multiplayer, files);
		}

		private static void SaveScreen(OpenCiv1Game game, int seed)
		{
			if (Environment.GetEnvironmentVariable("PICTURES") is string folder)
			{
				GBitmap screen = game.Graphics.Screens.GetValueByKey(0);
				using FileStream stream = File.Create(Path.Combine(folder, $"mp{seed}.ppm"));

				stream.Write(System.Text.Encoding.ASCII.GetBytes("P6 320 200 255\n"));

				foreach (byte pixel in screen.Pixels)
				{
					uint color = screen.Palette[pixel].ToUInt32();
					stream.Write([(byte)(color >> 16), (byte)(color >> 8), (byte)color]);
				}
			}
		}

		private static void ExpectConsistent(OpenCiv1Game game)
		{
			for (int i = 0; i < 128; i++)
			{
				City city = game.GameData.Cities[i];

				Expect(city.Status == CityStatusEnum.Invalid || (city.PlayerID >= 0 && city.PlayerID < 8 && city.ActualSize > 0), $"City {i} is damaged");
			}
		}
		#endregion

		private static void TestNewGame()
		{
			MultiplayerSession session = new() { Setup = NewSetup(1, 10, 6) };
			Device device = new(session);

			Expect(device.Press(idleKeys, () => device.Game.GameData.TurnCount >= 12, 60), $"Only {device.Game.GameData.TurnCount} turns, error: {device.Error}");
			device.Stop();

			GameData data = device.Game.GameData;
			MultiplayerInfo info = device.Game.Multiplayer!.Info;

			Expect(info.Seats.Select(seat => seat.PlayerID).SequenceEqual(new[] { 1, 2, 6 }), "Wrong players");
			Expect(data.Players[2].Nationality == "Zulu" && data.Players[2].Name == "Player 10" && data.Players[2].NationalityID == 10, "Wrong nation");
			Expect((data.ActiveCivilizations & 1) != 0 && System.Numerics.BitOperations.PopCount((uint)data.ActiveCivilizations) == 6, $"Wrong civilizations {data.ActiveCivilizations:x}");

			// All three had their turns, one after the other
			int[] order;
			lock (device.Saves) order = device.Saves.Where(save => save.Type == MultiplayerSaveType.LookBack).Select(save => save.Info.CurrentPlayerID).Take(9).ToArray();
			Expect(order.SequenceEqual(new[] { 1, 2, 6, 1, 2, 6, 1, 2, 6 }), $"Wrong order {string.Join(",", order)}");

			// Two people can't have the same place
			try
			{
				OpenCiv1Game game = NewEngine();
				game.Multiplayer = new MultiplayerGame(game, new MultiplayerSession { Setup = NewSetup(1, 9) });
				game.Multiplayer.Open();
				game.Multiplayer.InitNewGame();
			}
			catch (InvalidOperationException)
			{
				return;
			}

			throw new TestException("Romans and Russians use the same place");
		}

		private static void TestSaveAndLoad()
		{
			for (int i = 0; i < EditorFiles.ListSaves().Count(); i++)
			{
				byte[] file = FromSavedGame(i, GetCandidates(i, 3));
				OpenCiv1Game game = NewEngine();
				MultiplayerState state = MultiplayerState.Load(game, file);

				state.AddReport(3, MenuBoxReportTypeEnum.SpiesReport, "Test\nreport\n");
				state.Meetings[2].Add(4);
				state.CitiesToVisit[1].Add(127);
				state.Proposals.Add(new() { Type = ProposalType.Technology, FromPlayerID = 1, ToPlayerID = 2, OfferedTechnology = 5, WantedCoins = 100 });
				game.GameData.Players[2].PalaceLevels[3] = 2;
				game.GameData.Players[3].ResearchTechnologyID = 12;
				game.Var_d2de = 4;

				byte[] first = state.Save(game);
				OpenCiv1Game game2 = NewEngine();
				MultiplayerState state2 = MultiplayerState.Load(game2, first);

				Expect(state2.Reports[3].Single() == new MultiplayerReport(MenuBoxReportTypeEnum.SpiesReport, "Test\nreport"), "Wrong report");
				Expect(state2.Meetings[2].Single() == 4 && state2.CitiesToVisit[1].Single() == 127 && state2.Proposals.Single().WantedCoins == 100, "Wrong lists");
				Expect(game2.GameData.Players[2].PalaceLevels[3] == 2 && game2.GameData.Players[3].ResearchTechnologyID == 12 && game2.Var_d2de == 4, "Wrong player");
				Expect(game.GameRNG.Next(1000000) == game2.GameRNG.Next(1000000), "Different random numbers");
				Expect(game.GameData.Map.Pixels.SequenceEqual(game2.GameData.Map.Pixels), "Different map");

				MemoryStream save1 = new();
				MemoryStream save2 = new();
				game.LoadAndSave.WriteGameData(save1);
				game2.LoadAndSave.WriteGameData(save2);
				Expect(save1.ToArray().SequenceEqual(save2.ToArray()), "Different game");
				Expect(MultiplayerState.ReadInfo(first).Seats.Count == state.Info.Seats.Count, "Wrong information");
			}
		}

		private static void TestDamagedFiles()
		{
			byte[] file = FromSavedGame(0, GetCandidates(0, 2));
			Random random = new(1);
			int accepted = 0;

			for (int i = 0; i < 150; i++)
			{
				byte[] damaged = (i % 3 == 0) ? file[..random.Next(file.Length)] : (byte[])file.Clone();

				for (int j = 0; j < i % 3; j++)
				{
					damaged[random.Next((i % 2 == 0) ? 100 : damaged.Length)] = (byte)random.Next(256);
				}

				try
				{
					MultiplayerState.Load(NewEngine(), damaged);
					accepted++;
				}
				catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or FormatException)
				{ }
			}

			Expect(accepted < 80, $"{accepted} damaged files were accepted");
		}

		private static void TestViews()
		{
			int[] humans = GetCandidates(0, 2);
			(OpenCiv1Game game, MultiplayerGame multiplayer, _) = Open(FromSavedGame(0, humans), humans[0]);
			GPoint cell = game.GameData.Cities.First(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == humans[0]).Position;

			// Only the player at the screen sees the change
			game.MapManagement.SetTerrainImprovements(cell.X, cell.Y, TerrainImprovementFlagsEnum.Fortress);
			game.MapManagement.UpdateVisibleCellStatus(cell.X, cell.Y);
			Expect(game.MapManagement.GetTerrainImprovements(cell.X, cell.Y).HasFlag(TerrainImprovementFlagsEnum.Fortress), "The change is not visible");
			multiplayer.RunAs(humans[1], () => Expect(!game.MapManagement.GetTerrainImprovements(cell.X, cell.Y).HasFlag(TerrainImprovementFlagsEnum.Fortress), "Another player sees the change"));
			Expect(game.MapManagement.GetTerrainImprovements(cell.X, cell.Y).HasFlag(TerrainImprovementFlagsEnum.Fortress), "The view was not restored");
			Expect(game.IsHumanPlayer(humans[0]) && game.IsHumanPlayer(humans[1]) && !game.IsHumanPlayer(0), "Wrong people");
		}

		/// <summary>
		/// Answers the dialogs of a function that waits for keys
		/// </summary>
		private static void WithKeys(OpenCiv1Game game, int[] keys, Action action)
		{
			bool finished = false;
			Exception? error = null;
			Thread thread = new(() =>
			{
				try
				{
					action();
				}
				catch (Exception e)
				{
					error = e;
				}

				finished = true;
			}, 16 * 1024 * 1024) { IsBackground = true };
			thread.Start();

			DateTime end = DateTime.Now.AddSeconds(20);

			for (int i = 0; !finished && DateTime.Now < end; )
			{
				if (game.WaitingForKey || game.Keys.Count == 0)
				{
					lock (OpenCiv1Game.KeyboardAndMouseLock) game.Keys.Enqueue(keys[i++ % keys.Length]);
				}

				Thread.Sleep(30);
			}

			bool done = thread.Join(100);
			Expect(error == null, $"{error}");
			Expect(done, "The function still waits");
		}

		private static void TestProposals()
		{
			int[] humans = GetCandidates(0, 2);
			(OpenCiv1Game game, MultiplayerGame multiplayer, _) = Open(FromSavedGame(0, humans), humans[0]);
			Player player0 = game.GameData.Players[humans[0]];
			Player player1 = game.GameData.Players[humans[1]];

			foreach ((Player player, int other) in new[] { (player0, humans[1]), (player1, humans[0]) })
			{
				player.Diplomacy[other] = DiplomacyFlagsEnum.Contact;
				player.DiscoveredTechnologyFlags[0] = 0;
				player.Coins = 500;
			}

			player0.DiscoveredTechnologyFlags[0] = 1;
			player1.DiscoveredTechnologyFlags[0] = 2;

			multiplayer.State.Proposals.Add(new() { Type = ProposalType.Peace, FromPlayerID = humans[1], ToPlayerID = humans[0] });
			multiplayer.State.Proposals.Add(new() { Type = ProposalType.Embassies, FromPlayerID = humans[1], ToPlayerID = humans[0] });
			multiplayer.State.Proposals.Add(new() { Type = ProposalType.Technology, FromPlayerID = humans[1], ToPlayerID = humans[0], OfferedTechnology = 1, WantedTechnology = 0 });
			// Impossible, they are ignored
			multiplayer.State.Proposals.Add(new() { Type = ProposalType.Technology, FromPlayerID = humans[1], ToPlayerID = humans[0], OfferedTechnology = 7 });

			WithKeys(game, new[] { 0xd }, () => typeof(MultiplayerGame).GetMethod("ShowProposals", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(multiplayer, new object[] { humans[0] }));

			Expect(player0.Diplomacy[humans[1]].HasFlag(DiplomacyFlagsEnum.Peace) && player1.Diplomacy[humans[0]].HasFlag(DiplomacyFlagsEnum.Peace), "No peace");
			Expect(player0.Diplomacy[humans[1]].HasFlag(DiplomacyFlagsEnum.EmbassyEstablished) && player1.Diplomacy[humans[0]].HasFlag(DiplomacyFlagsEnum.EmbassyEstablished), "No embassies");
			Expect((player0.DiscoveredTechnologyFlags[0] & 3) == 3 && (player1.DiscoveredTechnologyFlags[0] & 3) == 3, "The technologies were not exchanged");
			Expect(multiplayer.State.Proposals.Count == 0, "Not all offers were answered");
			Expect(multiplayer.State.Reports[humans[1]].Count(report => report.Text.Contains("accepts")) == 3, "The sender doesn't know the answers");
			Expect(!multiplayer.Background && game.Var_aa_Screen0_Rectangle.ScreenID == 0 && game.GameData.HumanPlayerID == humans[0], "The view was not restored");

			// Making an offer with the menu
			player1.Diplomacy[humans[0]] = player0.Diplomacy[humans[1]] = DiplomacyFlagsEnum.Contact;
			WithKeys(game, new[] { 0xd }, multiplayer.ShowDiplomacyMenu);
			Expect(multiplayer.State.Proposals.Single() is { Type: ProposalType.Peace } proposal && proposal.ToPlayerID == humans[1], "No offer");
		}

		private static (int AttackerUnit, int DefenderUnit) PlaceUnits(OpenCiv1Game game, int attackerID, int defenderID, UnitTypeEnum attacker, UnitTypeEnum defender)
		{
			// Two free neighbours on land, away from the cities
			for (int y = 5; y < 45; y++)
			{
				for (int x = 2; x < 78; x++)
				{
					if (Enumerable.Range(0, 2).All(i => game.MapManagement.GetTerrainType(x + i, y) is not TerrainTypeEnum.Water &&
						game.MapManagement.GetCellActiveUnitPlayerID(x + i, y) == -1 && game.MapManagement.GetCityByLocationOrNone(x + i, y) == -1))
					{
						return (game.UnitManagement.F0_1866_0cf5_CreateUnit(attackerID, attacker, x, y), game.UnitManagement.F0_1866_0cf5_CreateUnit(defenderID, defender, x + 1, y));
					}
				}
			}

			throw new TestException("No place");
		}

		private static int GetCityByLocationOrNone(this MapManagement map, int x, int y) =>
			map.GetVisibleTerrainImprovements(x, y).HasFlag(TerrainImprovementFlagsEnum.City) ? 1 : -1;

		private static void TestAttacks()
		{
			int[] humans = GetCandidates(0, 2);
			(OpenCiv1Game game, MultiplayerGame multiplayer, _) = Open(FromSavedGame(0, humans), humans[0]);
			int computer = Enumerable.Range(1, 7).First(id => !humans.Contains(id) && (game.GameData.ActiveCivilizations & (1 << id)) != 0);

			game.GameData.Players[humans[0]].Diplomacy[humans[1]] = DiplomacyFlagsEnum.Contact;
			game.GameData.Players[humans[1]].Diplomacy[humans[0]] = DiplomacyFlagsEnum.Contact;

			// By the player at the screen
			WithKeys(game, new[] { 0xd }, () =>
			{
				(int attacker, int defender) = PlaceUnits(game, humans[0], humans[1], UnitTypeEnum.Armor, UnitTypeEnum.Militia);
				multiplayer.State.Reports[humans[1]].Clear();
				game.AttackActions.AttackUnit(humans[0], attacker, humans[1], defender, true);
			});
			Expect(multiplayer.State.Reports[humans[1]].Any(report => report.Text.Contains("Militia") && report.Text.Contains("Armor")), "The attacked player doesn't know it");
			Expect(multiplayer.State.Reports[humans[0]].Count == 0, "The attacker gets a report");

			// By the computer, nobody presses a key
			typeof(MultiplayerGame).GetMethod("EnterBackground", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(multiplayer, null);
			multiplayer.State.Reports[humans[1]].Clear();
			(int attacker, int defender) = PlaceUnits(game, computer, humans[1], UnitTypeEnum.Armor, UnitTypeEnum.Militia);
			game.AttackActions.AttackUnit(computer, attacker, humans[1], defender, true);
			Expect(multiplayer.State.Reports[humans[1]].Any(report => report.Text.Contains("Militia")), "The attacked player doesn't know it");
			Expect(multiplayer.State.Reports[humans[0]].All(report => !report.Text.Contains("Militia")), "Another player gets the report");
			Expect(game.GameData.HumanPlayerID == humans[0], "The view was not restored");
			// Leaders wait until the player is back
			game.GameData.Players[computer].Diplomacy[humans[1]] = game.GameData.Players[humans[1]].Diplomacy[computer] = DiplomacyFlagsEnum.None;
			game.Diplomacy.F0_2517_0737_UpdateDiplomacyStatus(computer, humans[1], 20, 20);
			Expect(multiplayer.State.Meetings[humans[1]].Contains(computer), "No meeting");
		}

		private static void TestCapture()
		{
			int[] humans = GetCandidates(0, 2);

			foreach (bool background in new[] { false, true })
			{
				(OpenCiv1Game game, MultiplayerGame multiplayer, _) = Open(FromSavedGame(0, humans), humans[0]);
				City city = game.GameData.Cities.Where(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == humans[1]).MaxBy(city => city.ActualSize)!;
				city.ActualSize = 8;
				string name = game.Actions.F0_2459_08c6_GetCityName(city.ID).Trim('\0', ' ');
				int attackerID = background ? Enumerable.Range(1, 7).First(id => !humans.Contains(id) && (game.GameData.ActiveCivilizations & (1 << id)) != 0) : humans[0];
				Action capture = () =>
				{
					foreach (Unit unit in game.GameData.Players[humans[1]].Units.Where(unit => unit.UnitType != UnitTypeEnum.None && unit.Position == city.Position).ToArray())
					{
						game.UnitManagement.F0_1866_0f10_DeleteUnit(humans[1], Array.IndexOf(game.GameData.Players[humans[1]].Units, unit));
					}

					game.UnitManagement.F0_1866_0cf5_CreateUnit(attackerID, UnitTypeEnum.Armor, city.Position.X, city.Position.Y);
					game.Actions.F0_2459_0000_CityTakeover(attackerID, city.ID, false);
				};

				if (background)
				{
					typeof(MultiplayerGame).GetMethod("EnterBackground", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(multiplayer, null);
					capture();
				}
				else
				{
					WithKeys(game, new[] { 0x1b, 0xd }, capture);
				}

				Expect(city.PlayerID == attackerID, "The city was not captured");
				Expect(multiplayer.State.Reports[humans[1]].Any(report => report.Text.Contains(name) && report.Text.Contains("capture")),
					$"No report about {name}: {string.Join("; ", multiplayer.State.Reports[humans[1]])}");
				Expect(game.GameData.HumanPlayerID == humans[0], "The view was not restored");
				Expect(Enumerable.Range(1, 7).Count(id => (game.GameData.ActiveCivilizations & (1 << id)) != 0) > 2, "Players were removed");
			}
		}

		private static void TestTwoDevices()
		{
			int[] ids = { 1, 3 };
			byte[]? file = null;
			int[] turns = new int[2];

			for (int i = 0; i < 10; i++)
			{
				int player = i % 2;
				Device device = new(new MultiplayerSession { Setup = (file == null) ? NewSetup(1, 3) : null, File = file, LocalPlayers = new() { ids[player] } }, 5);

				Expect(device.Press(idleKeys, () => false, 30) || device.Finished, "The turn doesn't end");
				device.Stop();

				(byte[] last, MultiplayerInfo info, MultiplayerSaveType type) = device.Saves[^1];
				Expect(type == MultiplayerSaveType.HandOver && info.CurrentPlayerID == ids[1 - player], $"Turn {i}: {type} to {info.CurrentPlayerID}");
				Expect(device.Saves.Any(save => save.Type == MultiplayerSaveType.LookBack), "Nothing to look at");
				Expect(info.Turn == (i + 1) / 2, $"Turn {i} is in round {info.Turn}");
				Expect(!info.TurnStarted, "The turn has already started");
				turns[player]++;
				file = last;
			}

			// Opening the same turn again gives the same result
			byte[][] results = new byte[2][];

			for (int i = 0; i < 2; i++)
			{
				Device device = new(new MultiplayerSession { File = file, LocalPlayers = new() { 1 } }, 100 + i);
				device.Press(new[] { 0xd, 0x20 }, () => device.Saves.Count > 0, 20);
				results[i] = device.Saves[0].File;
				device.Stop();
			}

			Expect(results[0].SequenceEqual(results[1]), "The same turn starts differently");
		}

		/// <summary>
		/// The app is closed in the middle of a turn, the units must still have their moves
		/// </summary>
		private static void TestInterruptedTurn()
		{
			Device device = new(new MultiplayerSession { Setup = NewSetup(1, 3), LocalPlayers = new() { 1 } });
			device.Game.RecoverySaves = true;
			Expect(device.Press(new[] { 0xd }, () => device.Game.OrdersUnitID == 0, 20), "The settlers don't wait for orders");
			// Nothing is pressed when the app is closed
			Thread.Sleep(500);
			Expect(device.Game.OrdersUnitID == 0 && device.Game.Keys.Count == 0, "The settlers don't wait");
			int count = device.Saves.Count;
			device.Game.RecoverySaveRequested = true;
			Expect(device.Press(Array.Empty<int>(), () => device.Saves.Count > count, 5), "The turn was not saved");
			byte[] file = device.LastFile;
			device.Stop();

			for (int i = 0; i < 2; i++)
			{
				device = new(new MultiplayerSession { File = file, LocalPlayers = new() { 1 } });
				device.Game.RecoverySaves = true;
				Expect(device.Press(Array.Empty<int>(), () => device.Game.OrdersUnitID == 0, 10), $"The settlers don't continue, finished {device.Finished}, moves {device.Game.GameData.Players[1].Units[0].RemainingMoves}, orders {device.Game.OrdersUnitID}, waits {device.Game.WaitingForKey}");
				Thread.Sleep(300);
				Expect(device.Game.OrdersUnitID == 0 && !device.Finished, "The turn ended without orders");

				// Without another unit the game waits for the end of the turn
				// Once, because the second time would end the turn
				lock (OpenCiv1Game.KeyboardAndMouseLock) { device.Game.Keys.Enqueue(0x20); }
				Expect(device.Press(Array.Empty<int>(), () => device.Game.GameData.Players[1].Units[0].RemainingMoves == 0, 10), "The settlers still have moves");
				Expect(device.Press(Array.Empty<int>(), () => device.Game.OrdersUnitID >= 128, 10), "The end of the turn isn't shown");
				Thread.Sleep(800);
				Expect(device.Game.OrdersUnitID >= 128 && !device.Finished && device.Saves.All(save => save.Type == MultiplayerSaveType.Progress), "The turn ended by itself");
				device.Stop();
			}
		}

		private static void TestLookOnly()
		{
			int[] humans = GetCandidates(0, 2);
			(OpenCiv1Game game, MultiplayerGame multiplayer, List<byte[]> files) = Open(FromSavedGame(0, humans), humans[0]);
			multiplayer.State.Info.TurnStarted = true;
			Device device = new(new MultiplayerSession { File = multiplayer.State.Save(game), LocalPlayers = new() { humans[0] }, LookOnly = true });

			Expect(!device.Press(idleKeys, () => false, 20) && device.Finished, "Looking doesn't end");
			device.Stop();
			Expect(device.Saves.Count == 0, "Something was saved");
		}

		private static void TestReplacedPlayer()
		{
			int[] humans = GetCandidates(0, 3);
			byte[] file = FromSavedGame(0, humans);
			Device device = new(new MultiplayerSession { File = file, ReplacedPlayers = new() { humans[1] } });
			int start = MultiplayerState.ReadInfo(file).Turn;

			Expect(device.Press(idleKeys, () => device.Game.GameData.TurnCount >= start + 4, 60), $"Turn {device.Game.GameData.TurnCount}, {device.Error}");
			device.Stop();
			Expect(!device.Game.IsHumanPlayer(humans[1]) && device.Game.IsHumanPlayer(humans[2]), "Wrong players");
			Expect(device.Saves.All(save => save.Info.CurrentPlayerID != humans[1] || !save.Info.TurnStarted), "The computer player has a turn at the screen");
		}

		private static void TestElimination()
		{
			int[] humans = GetCandidates(0, 2);
			(OpenCiv1Game game, MultiplayerGame multiplayer, _) = Open(FromSavedGame(0, humans), humans[0]);

			// The first player has lost everything
			foreach (City city in game.GameData.Cities.Where(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == humans[0]).ToArray())
			{
				game.GameEngine.F0_1ade_018e_DeleteCity(city.ID, city.Position.X, city.Position.Y);
			}

			for (int i = 0; i < 128; i++)
			{
				game.UnitManagement.F0_1866_0f10_DeleteUnit(humans[0], i);
			}

			multiplayer.State.Info.TurnStarted = false;
			Device device = new(new MultiplayerSession { File = multiplayer.State.Save(game) });
			Expect(device.Press(idleKeys, () => device.Saves.Any(save => save.Info.CurrentPlayerID == humans[1] && save.Info.TurnStarted), 40), $"The game doesn't continue, {device.Error}");
			device.Stop();
			Expect(!device.Game.IsHumanPlayer(humans[0]) && (device.Game.GameData.ActiveCivilizations & (1 << humans[0])) == 0, "The player still exists");

			// Now the others disappear too
			game.GameData.ActiveCivilizations = (short)((1 << humans[1]) | 1);
			multiplayer.State.Info.GetSeat(humans[0])!.IsHuman = false;
			multiplayer.State.Info.CurrentPlayerID = humans[1];
			device = new(new MultiplayerSession { File = multiplayer.State.Save(game) });
			Expect(!device.Press(new[] { 0xd, 0x20, 0x1b }, () => false, 60) && device.Finished, "The game doesn't end");
			device.Stop();
			Expect(device.Saves[^1].Info.Finished && device.Saves[^1].Info.Result.Contains("conquered"), $"Wrong result {device.Saves[^1].Info.Result}");
		}

		private static void Finish(MultiplayerSession session, int[] keys)
		{
			// Otherwise the player waits for the next turn
			session.StayOpen = false;
			Device device = new(session);

			// The device records the saves, the entry must get them too
			Expect(!device.Press(keys, () => false, 40) && device.Finished, "The game doesn't end");
			device.Stop();
		}

		/// <summary>
		/// Also with a real server
		/// </summary>
		private static void TestWatching()
		{
			using TestServer server = new();
			string address = Environment.GetEnvironmentVariable("SERVER") ?? server.Address;
			OnlineClient client = new(address);
			byte[] file = FromSavedGame(0, GetCandidates(0, 2));

			if (!client.GetFeaturesAsync().Result.Contains("watch"))
			{
				Console.WriteLine("         the server is too old");
				return;
			}

			(OnlineState state, string key1) = client.CreateAsync("Watch", 3, 3, OnlineMap("Earth"), "Anna", 1, "secret").Result;
			string code = state.Code;
			(_, string key2) = client.JoinAsync(code, "Ben", 3, "secret").Result;
			Expect(state is { Watch: "", Limit: 0, Overdue: false }, "Somebody can watch a new game");
			ExpectRefused("host", () => client.InviteWatchersAsync(code, key2, true));
			state = client.InviteWatchersAsync(code, key1, true).Result;
			string first = state.Watch!;
			Expect(first.Length == 8 && client.GetStateAsync(code, key2).Result.Watch == "", "Wrong code");
			state = client.StartAsync(code, key1, state.Revision, "s1", file).Result;

			// Somebody who watches can read, but not write
			string watch = OnlineClient.WatchPrefix + first.ToLowerInvariant();
			watch = (address == server.Address) ? OnlineClient.WatchPrefix + first : watch;
			OnlineState watched = client.GetStateAsync(code, watch, "open").Result;
			Expect(watched is { You: null, YourTurn: false, Chat: null, Watch: "", CanSkip: false, CanReplace: false, Version: 1 } && client.GetFileAsync(code, watch, 1).Result.SequenceEqual(file), "Nothing to see");
			client.SendMovesAsync(code, key1, 1, new byte[] { 1, 2, 3 }).Wait();
			Expect(client.GetMovesAsync(code, watch, 1, 1).Result.SequenceEqual(new byte[] { 2, 3 }), "No live moves");
			ExpectRefused("key", () => client.SendTurnAsync(code, watch, 1, "s2", file));
			ExpectRefused("key", () => client.SendTurnAsync(code, watch, 1, "s2", file, true));
			ExpectRefused("key", () => client.SendMovesAsync(code, watch, 1, new byte[] { 1 }));
			ExpectRefused("key", () => client.SendMessageAsync(code, watch, 0, "Hello", "m1", 0));
			ExpectRefused("key", () => client.GetMessagesAsync(code, watch, 0));
			ExpectRefused("key", () => client.InviteWatchersAsync(code, watch, true));
			ExpectRefused("key", () => client.ReplaceAsync(code, watch, 3));
			ExpectRefused("key", () => client.LeaveAsync(code, watch));
			ExpectRefused("key", () => client.DeleteAsync(code, watch));

			// The entry on the device
			Expect(!OnlineClient.SplitWatchCode(code, out _, out _) && !OnlineClient.SplitWatchCode("AAAA-BBBB", out _, out _), "A usual code is one for watching");
			MultiplayerEntry entry = MultiplayerEntry.WatchAsync(address, $"{code}-{first}").Result;
			Expect(entry is { IsWatching: true, PlayerID: 1, IsOnline: true } && MultiplayerEntry.WatchAsync(address, $"{code}{first}").Result.Folder == entry.Folder, "Wrong entry");
			Expect(TurnReminder.Create(entry, DateTimeOffset.UtcNow.ToUnixTimeSeconds()) == null && MultiplayerEntry.FindNewsAsync().Result.All(news => news.Entry.Code != code), "Somebody who watches gets notifications");

			// The next world replaces the one on the screen
			int[] humans = GetCandidates(0, 2);
			entry.PlayerID = humans[1];
			MultiplayerSession session = entry.CreateLookSessionAsync().Result;
			Device device = new(session);
			Expect(device.Press(Array.Empty<int>(), () => device.Game.OrdersUnitID == 128, 30) && device.Game.GameData.HumanPlayerID == humans[1], $"The world isn't open {device.Error}");
			OpenCiv1Game changed = NewEngine();
			MultiplayerState next = MultiplayerState.Load(changed, file);
			changed.GameData.Players[humans[1]].Coins = 4321;
			next.Info.CurrentPlayerID = 3;
			client.SendTurnAsync(code, key1, 1, "s3", next.Save(changed)).Wait();
			entry.RefreshAsync().Wait();
			session.Next = entry.CreateLookSessionAsync().Result;
			Expect(device.Press(Array.Empty<int>(), () => device.Game.GameData.Players[humans[1]].Coins == 4321 && session.Next == null, 30), $"The next world doesn't arrive {device.Error}");
			Thread.Sleep(300);
			Expect(device.Game.Multiplayer!.LookOnly && !device.Finished && device.Saves.Count == 0, "Somebody who watches can play");
			device.Stop();

			// Leaving doesn't change the game, and a removed code is useless
			entry.LeaveAsync().Wait();
			Expect(client.GetStateAsync(code, key1).Result.Players.All(player => !player.Left), "A player has left");
			client.InviteWatchersAsync(code, key1, false).Wait();
			ExpectRefused("key", () => client.GetStateAsync(code, watch));
			string second = client.InviteWatchersAsync(code, key1, true).Result.Watch!;
			Expect(second != first && client.GetStateAsync(code, OnlineClient.WatchPrefix + second).Result.Playing, "The new code doesn't work");
			client.DeleteAsync(code, key1).Wait();
		}

		private static void TestTimeLimit()
		{
			using TestServer server = new();
			string address = Environment.GetEnvironmentVariable("SERVER") ?? server.Address;
			OnlineClient client = new(address);

			if (!client.GetFeaturesAsync().Result.Contains("limit"))
			{
				Console.WriteLine("         the server is too old");
				return;
			}

			byte[] file = FromSavedGame(0, GetCandidates(0, 2));

			if (address != server.Address)
			{
				ExpectRefused("request", () => client.CreateAsync("Limit", 3, 3, OnlineMap("Earth"), "Anna", 1, "", 1000));
			}

			(OnlineState state, string key1) = client.CreateAsync("Limit", 3, 3, OnlineMap("Earth"), "Anna", 1, "", 24).Result;
			(_, string key2) = client.JoinAsync(state.Code, "Ben", 3).Result;
			state = client.StartAsync(state.Code, key1, client.GetStateAsync(state.Code, key1).Result.Revision, "s1", file).Result;
			Expect(state is { Limit: 24, Overdue: false, CanSkip: false } && state.TimeLeft is > 86000 and <= 86400, $"Wrong limit {state.Limit}, {state.TimeLeft}");
			ExpectRefused("turn", () => client.SendTurnAsync(state.Code, key2, 1, "s2", file, true));

			if (address == server.Address)
			{
				server.PassTime(state.Code, 25);
				Expect(client.GetStateAsync(state.Code, key2).Result is { Overdue: true, CanSkip: true, TimeLeft: 0 } && !client.GetStateAsync(state.Code, key1).Result.CanSkip, "The time isn't over");
				ExpectRefused("turn", () => client.SendTurnAsync(state.Code, key2, 1, "s2", file));
				ExpectRefused("version", () => client.SendTurnAsync(state.Code, key2, 7, "s2", file, true));
				state = client.SendTurnAsync(state.Code, key2, 1, "s2", file, true).Result;
				Expect(state is { Version: 2, Overdue: false }, "The turn wasn't skipped");
			}

			client.DeleteAsync(state.Code, key1).Wait();

			// The reminder on the device
			long now = 1000000;
			OnlineState waiting = new() { Status = "playing", Time = now + 500, Received = now, TurnStarted = now + 500 - 3600, Limit = 0,
				Players = { new() { Id = 1, Name = "Anna", You = true, Actor = true }, new() { Id = 3, Name = "Ben" } } };
			MultiplayerEntry entry = new() { State = waiting };
			Expect(TurnReminder.Create(entry, now) is { Seconds: 82800, Text: "Ben waits for your turn." }, "Wrong reminder");
			waiting.Limit = 24;
			Expect(TurnReminder.Create(entry, now + 3600) is { Seconds: 57600, Text: "Ben waits for your turn. In 6 hours the computer can play it." }, "Wrong reminder with a limit");
			waiting.Limit = 168;
			Expect(TurnReminder.Create(entry, now) is { Seconds: 82800 } && TurnReminder.Create(entry, now + 90000) == null, "Wrong reminder with a long limit");
			waiting.Players[0].Actor = false;
			Expect(TurnReminder.Create(entry, now) == null, "A reminder of the turn of somebody else");
		}

		private static void TestSkippedTurn()
		{
			using TestServer server = new();
			MultiplayerSetup setup = NewSetup(1);
			setup.TurnHours = 24;
			MultiplayerEntry host = MultiplayerEntry.CreateOnlineAsync(server.Address, setup, "Random", "").Result;
			MultiplayerEntry guest = MultiplayerEntry.JoinAsync(server.Address, host.Code, "Ben", 3).Result;
			host.RefreshAsync().Wait();
			Finish(host.CreateStartSession(), idleKeys);
			host.RefreshAsync().Wait();
			guest.RefreshAsync().Wait();
			Expect(host.State!.YourTurn, "The first player doesn't begin");

			ExpectRefused("turn", () => guest.CreateSkipSessionAsync());
			server.PassTime(host.Code, 24);
			byte[] before = new OnlineClient(server.Address).GetFileAsync(host.Code, host.Key, host.State.Version).Result;
			Finish(guest.CreateSkipSessionAsync().Result, idleKeys);
			guest.RefreshAsync().Wait();
			Expect(guest.State!.YourTurn && !guest.HasOutbox && guest.State.Version == host.State.Version + 1, "The turn didn't go on");

			OpenCiv1Game game = NewEngine();
			MultiplayerState state = MultiplayerState.Load(game, new OnlineClient(server.Address).GetFileAsync(guest.Code, guest.Key, guest.State.Version).Result);
			OpenCiv1Game old = NewEngine();
			MultiplayerState.Load(old, before);
			Expect(state.Info.GetSeat(1)!.IsHuman && state.Info.CurrentPlayerID == 3 && state.Reports[1].Any(report => report.Text.Contains("computer has played")), "The player isn't in the game any more");
			Expect(game.GameData.Players[1].TaxRate == old.GameData.Players[1].TaxRate && game.GameData.Players[1].GovernmentType == old.GameData.Players[1].GovernmentType, "The computer has changed the country");
			Expect(game.GameData.Cities.Any(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == 1) || game.GameData.Players[1].Units[0].Position != old.GameData.Players[1].Units[0].Position, "The computer didn't do anything");
			Expect(!game.IsAttackForbidden(1, 1) && !game.IsAttackForbidden(1, 3), "The player can't fight any more");

			// The one who was late plays on, a turn that was already begun doesn't count
			Expect(!host.RefreshAsync().Result.YourTurn, "Two players have the turn");
			host.Delete();
			guest.Delete();
		}

		private static void TestTeams()
		{
			// Allies know each other and the same world
			int[] humans = GetCandidates(0, 3);
			(OpenCiv1Game game, MultiplayerGame multiplayer, _) = Open(FromSavedGame(0, humans), humans[0]);
			GameData data = game.GameData;
			(int me, int enemy, int ally) = (humans[0], humans[1], humans[2]);
			int computer = Enumerable.Range(1, 7).First(id => !humans.Contains(id) && (data.ActiveCivilizations & (1 << id)) != 0);

			Expect(!multiplayer.IsAlly(me, ally) && multiplayer.GetTeam(me) == 0, "There are teams without the rule");
			game.Rules = new GameRules { Teams = TeamRule.TwoTeams }.StartAt(data.TurnCount);
			Expect(multiplayer.IsAlly(me, ally) && !multiplayer.IsAlly(me, enemy) && !multiplayer.IsAlly(me, computer) && !multiplayer.IsAlly(me, me) && !multiplayer.IsAlly(0, computer), "Wrong teams");

			foreach (int id in humans)
			{
				data.Players[me].Diplomacy[id] = data.Players[id].Diplomacy[me] = DiplomacyFlagsEnum.None;
			}

			bool Sees(GPoint cell) => (data.MapVisibility[cell.X, cell.Y] & (1 << me)) != 0;

			for (int y = 0; y < 50; y++)
			{
				for (int x = 0; x < 80; x++) data.MapVisibility[x, y] &= (ushort)~(1 << me);
			}

			City hidden = data.Cities.First(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == ally);
			hidden.ActualSize = 9;
			(int enemyUnit, int allyUnit) = PlaceUnits(game, enemy, ally, UnitTypeEnum.Armor, UnitTypeEnum.Militia);
			Unit seen = data.Players[enemy].Units[enemyUnit];
			seen.VisibleByPlayer = (ushort)((1 << enemy) | (1 << ally));
			data.Players[ally].Units[allyUnit].VisibleByPlayer = (ushort)(1 << ally);
			// Something only the enemy knows
			GPoint secret = new(-1, -1);

			for (int y = 5; y < 45 && secret.X < 0; y++)
			{
				for (int x = 0; x < 80 && secret.X < 0; x++) if ((data.MapVisibility[x, y] & (1 << ally)) == 0) secret = new(x, y);
			}

			Invoke(multiplayer, "ShareVision", me);
			Expect(Sees(hidden.Position) && hidden.VisibleSize == 9, "The city of the ally isn't visible");
			Expect(secret.X < 0 || !Sees(secret), "Too much is visible");
			Expect((seen.VisibleByPlayer & (1 << me)) != 0 && (data.Players[ally].Units[allyUnit].VisibleByPlayer & (1 << me)) != 0, "The units aren't visible");
			Expect(data.Players[me].Diplomacy[ally].HasFlag(DiplomacyFlagsEnum.Peace | DiplomacyFlagsEnum.EmbassyEstablished | DiplomacyFlagsEnum.Contact) &&
				data.Players[ally].Diplomacy[me].HasFlag(DiplomacyFlagsEnum.Peace) && data.Players[me].Diplomacy[enemy] == DiplomacyFlagsEnum.None, "Wrong treaties");
			Expect(game.IsAttackForbidden(me, ally) && !game.IsAttackForbidden(me, enemy) && !game.IsAttackForbidden(0, me), "Wrong enemies");

			// The rule stays with the game, and older apps refuse it
			byte[] file = multiplayer.State.Save(game);
			Expect(Encoding.ASCII.GetString(file, 0, 8) == (Limits.Expanded ? "OCIVMP04" : "OCIVMP03"), "Older versions would play without teams");
			OpenCiv1Game copy = NewEngine();
			MultiplayerState.Load(copy, file);
			Expect(copy.Rules.Teams == TeamRule.TwoTeams, "The teams are lost");

			// The last two are allies, or enemies
			foreach (bool allies in new[] { true, false })
			{
				(game, multiplayer, _) = Open(FromSavedGame(0, humans), me);
				game.Rules = new GameRules { Teams = TeamRule.TwoTeams }.StartAt(game.GameData.TurnCount);
				game.GameData.ActiveCivilizations = (short)((1 << me) | (1 << (allies ? ally : enemy)) | 1);
				multiplayer.State.Info.CurrentPlayerID = me;
				multiplayer.State.Info.TurnStarted = true;
				Device last = new(new MultiplayerSession { File = multiplayer.State.Save(game) });
				bool stopped = last.Press(idleKeys.Append(0x1b).ToArray(), () => !allies && last.Saves.Any(save => save.Info.CurrentPlayerID == enemy), 60);
				last.Stop();
				MultiplayerInfo info = last.Saves[^1].Info;
				Expect(allies ? !stopped && info.Finished && info.Result.Contains("have conquered") && info.Result.Contains($"Player {me} (") && info.Result.Contains($"Player {ally} (") :
					stopped && !info.Finished, $"Allies {allies}, finished {info.Finished}: {info.Result} {last.Error}");
			}

			// A new game against the computer. The host and the third one to join are a team, whatever they play
			MultiplayerSetup setup = NewSetup(1, 2);
			setup.Rules = new GameRules { Teams = TeamRule.Together };
			Device device = new(new MultiplayerSession { Setup = setup });
			Expect(device.Press(idleKeys, () => device.Game.GameData.TurnCount >= 3, 60), $"The game doesn't continue {device.Error}");
			device.Stop();
			Expect(device.Game.Multiplayer!.IsAlly(1, 2) && device.Game.GameData.Players[1].Diplomacy[2].HasFlag(DiplomacyFlagsEnum.Peace), "They aren't allies");

			using TestServer server = new();
			setup = NewSetup(6);
			setup.Rules = new GameRules { Teams = TeamRule.TwoTeams };
			MultiplayerEntry host = MultiplayerEntry.CreateOnlineAsync(server.Address, setup, "Random", "").Result;

			foreach (int nation in new[] { 1, 2 })
			{
				MultiplayerEntry.JoinAsync(server.Address, host.Code, $"Player {nation}", nation).Result.Delete();
			}

			host.RefreshAsync().Wait();
			host = MultiplayerEntry.List().Single(item => item.Folder == host.Folder);
			Expect(host.CreateStartSession().Setup!.Players.Select(player => player.NationalityID).SequenceEqual(new[] { 6, 1, 2 }) && host.State!.Rules.Teams == TeamRule.TwoTeams, "The teams depend on the nations");
			host.Delete();
		}

		private static void Invoke(MultiplayerGame multiplayer, string method, params object[] values) =>
			typeof(MultiplayerGame).GetMethod(method, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(multiplayer, values);

		private static void TestHouseRules()
		{
			GameRules rules = new() { TurnLimit = 2, PeaceTurns = 20, NoNuclearWeapons = true };

			// The limit ends the game for everybody
			MultiplayerEntry local = MultiplayerEntry.Create("Rules");
			local.SaveEntry();
			MultiplayerSetup setup = NewSetup(1, 2);
			setup.Rules = rules;
			Device device = new(local.CreateLocalSession(setup));
			Expect(!device.Press(new[] { 0xd, 0x20, 0x1b }, () => false, 60) && device.Finished, "The game doesn't end");
			device.Stop();
			MultiplayerInfo info = device.Saves[^1].Info;
			Expect(info.Finished && info.Turn == 2 && info.Result.Contains("2 turns"), $"Turn {info.Turn}: {info.Result}");
			Expect(Encoding.ASCII.GetString(device.LastFile, 0, 8) == (Limits.Expanded ? "OCIVMP04" : "OCIVMP02"), "Older versions would play without the rules");
			local.Delete();

			// The rules of the host reach the others, also with a scenario
			using TestServer server = new();

			foreach (Scenario? scenario in new Scenario?[] { null, Scenario.All[0] })
			{
				int[] nations = scenario?.Nations.Select(nation => nation.NationalityID).Take(2).ToArray() ?? new[] { 3, 9 };
				setup = NewSetup(nations[0]);
				setup.Rules = new GameRules { PeaceTurns = 40 };
				MultiplayerEntry host = MultiplayerEntry.CreateOnlineAsync(server.Address, setup, scenario?.MapName ?? "Random", "").Result;
				MultiplayerEntry guest = MultiplayerEntry.JoinAsync(server.Address, host.Code, "Ben", nations[1]).Result;
				Expect(guest.State!.Rules.PeaceTurns == 40 && guest.State.MapName == (scenario?.MapName ?? "Random"), "The guest doesn't know the rules in the lobby");

				host.RefreshAsync().Wait();
				host = MultiplayerEntry.List().Single(item => item.Folder == host.Folder);
				Finish(host.CreateStartSession(), idleKeys);
				host.RefreshAsync().Wait();
				guest.RefreshAsync().Wait();

				OpenCiv1Game game = NewEngine();
				MultiplayerState.Load(game, new OnlineClient(server.Address).GetFileAsync(guest.Code, guest.Key, guest.State!.Version).Result);
				Expect(game.Rules.PeaceTurns == 40 && game.Rules.GetPeaceTurnsLeft(game.GameData.TurnCount) == 40, "The guest has other rules");
				host.Delete();
				guest.Delete();
			}
		}

		private static void TestLocalEntry()
		{
			MultiplayerEntry entry = MultiplayerEntry.Create("Local");
			entry.SaveEntry();
			Device device = new(entry.CreateLocalSession(NewSetup(1, 2)));
			Expect(device.Press(idleKeys, () => device.Game.GameData.TurnCount >= 3, 30), "The game doesn't continue");
			device.Stop();

			MultiplayerEntry loaded = MultiplayerEntry.List().Single(item => item.Folder == entry.Folder);
			int turn = MultiplayerEntry.ReadInfo(loaded.GamePath)!.Turn;
			Expect(loaded is { Name: "Local", IsOnline: false } && turn >= 2, "The game was not saved");

			device = new(loaded.CreateLocalSession(null));
			Expect(device.Press(idleKeys, () => device.Game.GameData.TurnCount >= turn + 2, 30), "The loaded game doesn't continue");
			device.Stop();
			loaded.Delete();
			Expect(MultiplayerEntry.List().All(item => item.Folder != entry.Folder), "The game was not deleted");
		}

		/// <summary>
		/// Runs the stand-in for the server for 25 minutes. A partner joins each new game and plays it
		/// </summary>
		private static void PlayWithApp(int port)
		{
			using TestServer server = new(port);
			DateTime end = DateTime.Now.AddMinutes(25);
			List<MultiplayerEntry> entries = new();

			Console.WriteLine($"Server at {server.Address}");

			while (DateTime.Now < end)
			{
				try
				{
					foreach (string code in server.OpenGames)
					{
						entries.Add(MultiplayerEntry.JoinAsync(server.Address, code, "Partner", 13, server.GetPassword(code)).Result);
						Console.WriteLine($"Joined {code}");
					}

					foreach (MultiplayerEntry entry in entries)
					{
						OnlineState state = entry.RefreshAsync(entry.State!.YourTurn ? "playing" : "open").Result;
						OnlineMessage[] unread = entry.UnreadMessages.ToArray();
						entry.MarkMessagesRead();

						foreach (OnlineMessage message in unread)
						{
							entry.SendMessageAsync(message.To == 0 ? 0 : message.From, $"You wrote: {message.Text}", Guid.NewGuid().ToString("N")).Wait();
							Console.WriteLine($"Message {message.Text}");
						}

						if (state.YourTurn)
						{
							Finish(entry.CreateTurnSessionAsync().Result, idleKeys);
							Console.WriteLine($"Played turn {entry.RefreshAsync().Result.Turn}");
						}
					}
				}
				catch (Exception e)
				{
					Console.WriteLine(e.InnerException?.Message ?? e.Message);
				}

				Thread.Sleep(1000);
			}
		}

		/// <summary>
		/// Joining with a short code and a password, messages to everybody and to one player, and deleting the game
		/// </summary>
		private static void TestMessages()
		{
			using TestServer server = new();
			string address = Environment.GetEnvironmentVariable("SERVER") ?? server.Address;
			OnlineClient client = new(address);

			ExpectRefused("request", () => client.CreateAsync("Short", 1, 3, OnlineMap("Random"), "Ann", 1, "abc"));
			(OnlineState state, string ann) = client.CreateAsync("Secret", 1, 4, OnlineMap("Random"), "Ann", 1, " Tiger-Zürich 7 ").Result;
			string code = state.Code;
			Expect(code.Length == 4 && state.Chat == 0, $"Wrong code {code}");

			try
			{
				ExpectRefused("password", () => client.LookAsync(code));
				ExpectRefused("password", () => client.LookAsync(code, "tiger-zürich 8"));
				ExpectRefused("password", () => client.JoinAsync(code, "Ben", 2));
				ExpectRefused("password", () => client.JoinAsync(code, "Ben", 2, "wrong"));
				Expect(client.LookAsync(code.ToLowerInvariant(), "tiger-zürich 7").Result is { Name: "Secret", Chat: null, Players.Count: 1 }, "The password isn't accepted");
				(state, string ben) = client.JoinAsync(code, "Ben", 2, "TIGER-ZÜRICH 7").Result;
				(state, string cleo) = client.JoinAsync(code, "Cleo", 3, "tiger-zürich 7").Result;
				int revision = state.Revision;

				// To everybody, to one player, and the same one again because the answer was lost
				Expect(client.SendMessageAsync(code, ann, 0, "Hello\n <b>all</b> 😀 \"ü\"", "m1", 0).Result.Single() is { Id: 1, From: 1, To: 0, Name: "Ann" } first && first.Text.Contains("<b>all</b> 😀 \"ü\""), "Wrong message");
				Expect(client.SendMessageAsync(code, ben, 1, "Only for Ann", "m2", 1).Result.Single().Text == "Only for Ann", "The message has not arrived");
				Expect(client.SendMessageAsync(code, ben, 1, "Only for Ann", "m2", 1).Result.Count == 1, "The message arrived twice");
				Expect(client.GetMessagesAsync(code, ann, 0).Result.Count == 2 && client.GetMessagesAsync(code, ann, 1).Result.Single().From == 2, "Ann doesn't get her messages");
				Expect(client.GetMessagesAsync(code, cleo, 0).Result.Single().Id == 1, "Cleo can read a private message");
				Expect(client.GetStateAsync(code, ann).Result.Chat == 2 && client.GetStateAsync(code, cleo).Result.Chat == 1, "Cleo knows about a private message");
				Expect(client.GetStateAsync(code, ann, "online").Result.Revision == revision, "A message has changed the game");
				Expect(client.GetStateAsync(code, ben).Result.Players.Single(player => player.Id == 1) is { Activity: "online", Seen: > 0 }, "Ann isn't online");
				Expect(client.SendMessageAsync(code, ann, 0, new string('x', 500), "m3", 2).Result.Single().Text.Length == 500, "The message was cut");
				ExpectRefused("request", () => client.SendMessageAsync(code, ann, 0, "  ", "m4", 0));
				ExpectRefused("player", () => client.SendMessageAsync(code, ann, 1, "Me", "m5", 0));
				ExpectRefused("player", () => client.SendMessageAsync(code, ann, 6, "Nobody", "m6", 0));
				ExpectRefused("key", () => client.GetMessagesAsync(code, "wrong", 0));

				// Somebody else gets the place of Ben, but not his messages
				client.LeaveAsync(code, ben).Wait();
				(state, ben) = client.JoinAsync(code, "Dan", 10, "tiger-zürich 7").Result;
				Expect(client.GetMessagesAsync(code, ben, 0).Result.All(message => message.To == 0 && message.From != 2), "Dan can read the messages of Ben");

				// The files on the devices
				MultiplayerEntry host = MultiplayerEntry.CreateOnlineAsync(address, NewSetup(3), "Random", "", "secret").Result;
				MultiplayerEntry guest = MultiplayerEntry.JoinAsync(address, host.Code, "Ben", 1, "secret").Result;
				Expect(host.Password == "secret" && guest.Password == "secret", "The password isn't kept");
				host.SendMessageAsync(0, "Are you there?", "n1").Wait();
				Expect(!host.UnreadMessages.Any(), "The own message is new");
				Expect(MultiplayerEntry.FindNewsAsync().Result.Single() is { Entry.PlayerID: 1 } news && news.Text.EndsWith(": Are you there?"), "No notification about the message");
				Expect(MultiplayerEntry.FindNewsAsync().Result.Count == 0, "The notification is repeated");
				guest.RefreshAsync("open").Wait();
				Expect(guest.UnreadMessages.Single().Text == "Are you there?", "The message isn't new");
				guest.MarkMessagesRead();
				guest = MultiplayerEntry.List().Single(entry => entry.Folder == guest.Folder);
				Expect(!guest.UnreadMessages.Any() && guest.Chat.Messages.Count == 1, "The message isn't kept");

				// Deleted for everybody, and then the others don't ask again
				ExpectRefused("host", () => guest.DeleteForAllAsync());
				host.DeleteForAllAsync().Wait();
				ExpectRefused("game", () => guest.RefreshAsync());
				Expect(MultiplayerEntry.List().Single(entry => entry.Folder == guest.Folder).Gone, "The game isn't gone");
				guest.LeaveAsync().Wait();
				Expect(MultiplayerEntry.List().All(entry => entry.Folder != guest.Folder && entry.Folder != host.Folder), "The files are still there");
			}
			finally
			{
				client.DeleteAsync(code, ann).Wait();
			}

			ExpectRefused("game", () => client.LookAsync(code, "tiger-zürich 7"));
		}

		private static void ExpectRefused(string type, Func<Task> action)
		{
			try
			{
				action().GetAwaiter().GetResult();
			}
			catch (OnlineException e)
			{
				// Depends on the moment the connection is lost
				Expect(e.Type == type || (type == "network" && e.Temporary), $"Refused with {e.Type} instead of {type}: {e.Message}");
				return;
			}

			throw new TestException($"Not refused: {type}");
		}

		/// <summary>
		/// The rules of the server. With the environment variable SERVER it tests a real one
		/// </summary>
		private static void TestOnlineRules()
		{
			using TestServer server = new();
			string address = Environment.GetEnvironmentVariable("SERVER") ?? server.Address;
			OnlineClient client = new(address);
			byte[] file = FromSavedGame(0, GetCandidates(0, 2));
			int next = MultiplayerState.ReadInfo(file).CurrentPlayerID;
			Expect(next == 0, "Wrong file");

			(OnlineState state, string key1) = client.CreateAsync("Tëst", 3, 3, OnlineMap("Earth"), "Änne", 9).Result;
			string code = state.Code;
			Expect(code.Length == 8 && state is { Name: "Tëst", InLobby: true, Difficulty: 3, Civilizations: 3, MapName: "Earth", Version: 0 } && state.Map == OnlineMap("Earth") && state.You is { Id: 1, Nation: 9, Name: "Änne", Host: true }, "Wrong new game");
			ExpectRefused("game", () => client.LookAsync("AAAAAAAA"));
			ExpectRefused("nation", () => client.JoinAsync(code, "Ben", 1));
			(state, string key2) = client.JoinAsync(code[..4] + "-" + code[4..].ToLowerInvariant(), "Ben", 3).Result;
			Expect(state.You is { Id: 3, Host: false } && state.Players.Count == 2 && client.LookAsync(code).Result is { You: null, Players.Count: 2 }, "Wrong player");
			(state, string key3) = client.JoinAsync(code, "Cleo", 5).Result;
			ExpectRefused("full", () => client.JoinAsync(code, "Dan", 6));
			ExpectRefused("key", () => client.GetStateAsync(code, "wrong"));
			ExpectRefused("host", () => client.StartAsync(code, key2, state.Revision, "s0", file));
			ExpectRefused("changed", () => client.StartAsync(code, key1, state.Revision - 1, "s1", file));

			// Leaving the lobby, and coming back
			client.LeaveAsync(code, key3).Wait();
			Expect(client.LookAsync(code).Result.Players.Count == 2, "The player is still there");
			(state, key3) = client.JoinAsync(code, "Cleo", 13).Result;

			state = client.StartAsync(code, key1, state.Revision, "s2", file).Result;
			Expect(state is { Playing: true, Version: 1, YourTurn: true }, "Not started");
			Expect(client.StartAsync(code, key1, state.Revision, "s2", file).Result.Version == 1, "Started twice");
			ExpectRefused("started", () => client.JoinAsync(code, "Dan", 6));
			Expect(client.GetFileAsync(code, key3, 1).Result.SequenceEqual(file), "Another file");
			ExpectRefused("key", () => client.GetFileAsync(code, "", 1));
			ExpectRefused("version", () => client.GetFileAsync(code, key1, 2));
			ExpectRefused("turn", () => client.SendTurnAsync(code, key2, 1, "s3", file));

			byte[] For(int playerID, bool finished = false)
			{
				OpenCiv1Game game = NewEngine();
				MultiplayerState changed = MultiplayerState.Load(game, file);
				changed.Info.CurrentPlayerID = playerID;
				changed.Info.Finished = finished;
				changed.Info.Result = finished ? "Ben wins & all\nis well" : "";

				return changed.Save(game);
			}

			ExpectRefused("version", () => client.SendTurnAsync(code, key1, 7, "s4", file));
			state = client.SendTurnAsync(code, key1, 1, "s5", For(3)).Result;
			Expect(state is { Version: 2, YourTurn: false } && state.Actor?.Id == 3, "Wrong turn");
			// The answer was lost, the same turn is sent again
			Expect(client.SendTurnAsync(code, key1, 1, "s5", For(3)).Result.Version == 2, "The turn was counted twice");
			ExpectRefused("host", () => client.ReplaceAsync(code, key2, 1));

			// The next device plays for somebody who is replaced
			state = client.ReplaceAsync(code, key1, 3).Result;
			Expect(state.Actor?.Id == 5 && state.Players.Single(player => player.Left).Id == 3, "Not replaced");
			ExpectRefused("turn", () => client.SendTurnAsync(code, key2, 2, "s6", For(5)));
			state = client.SendTurnAsync(code, key3, 2, "s7", For(1)).Result;
			client.LeaveAsync(code, key1).Wait();
			state = client.GetStateAsync(code, key3).Result;
			Expect(state is { YourTurn: true, You.Host: true }, "Nobody continues for the host");
			state = client.SendTurnAsync(code, key3, 3, "s8", For(5, true)).Result;
			Expect(state is { Finished: true, YourTurn: false } && state.Result.StartsWith("Ben wins & all"), $"Not finished: {state.Result}");
			client.LeaveAsync(code, key3).Wait();
			ExpectRefused("game", () => client.LookAsync(code));
		}

		/// <summary>
		/// Three devices play with each other through the server
		/// </summary>
		/// <summary>
		/// What the others do is recorded for the people who can see it, and played back at the beginning of the turn
		/// </summary>
		private static void TestMoves()
		{
			int[] humans = GetCandidates(0, 2);
			(OpenCiv1Game game, MultiplayerGame multiplayer, _) = Open(FromSavedGame(0, humans), humans[0]);
			int computer = Enumerable.Range(1, 7).First(id => !humans.Contains(id) && (game.GameData.ActiveCivilizations & (1 << id)) != 0);
			List<MultiplayerMove> moves = multiplayer.State.Moves[humans[1]];
			System.Reflection.MethodInfo moveUnit = game.PlayerTurn.GetType().GetMethod("MoveUnit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

			void Move(int playerID, int unitID, Func<GPoint, bool> condition)
			{
				Unit unit = game.GameData.Players[playerID].Units[unitID];

				for (int i = 1; i < 9; i++)
				{
					GPoint target = unit.Position + game.MoveDirections[i];

					if (game.MapManagement.GetTerrainType(target) != TerrainTypeEnum.Water && game.MapManagement.GetCellActiveUnitID(target.X, target.Y) == -1 && condition(target))
					{
						unit.RemainingMoves = 9;
						moveUnit.Invoke(game.PlayerTurn, new object[] { playerID, unit, i, 0 });
						Expect(unit.Position == target, "The unit didn't move");
						return;
					}
				}

				throw new TestException("There is no room for the move");
			}

			game.GameData.Players[humans[0]].Diplomacy[humans[1]] = DiplomacyFlagsEnum.Contact;
			game.GameData.Players[humans[1]].Diplomacy[humans[0]] = DiplomacyFlagsEnum.Contact;

			// One person sees the other one arrive, and is attacked
			WithKeys(game, new[] { 0xd, 0x1b }, () =>
			{
				(int unitID, int otherID) = PlaceUnits(game, humans[0], humans[1], UnitTypeEnum.Armor, UnitTypeEnum.Militia);
				GPoint other = game.GameData.Players[humans[1]].Units[otherID].Position;

				// A unit can't move from one cell beside an enemy to another one, so it arrives from two cells away
				bool IsFree(GPoint cell) => game.MapManagement.GetTerrainType(cell) != TerrainTypeEnum.Water && game.MapManagement.GetCellActiveUnitID(cell.X, cell.Y) == -1;
				GPoint start;
				game.UnitManagement.F0_1866_0f10_DeleteUnit(humans[0], unitID);
				start = Enumerable.Range(0, 25).Select(i => new GPoint(other.X + (i % 5) - 2, other.Y + (i / 5) - 2)).First(cell => IsFree(cell) &&
					game.MapManagement.GetDistance(cell, other) == 2 && Enumerable.Range(1, 8).Any(i => IsFree(cell + game.MoveDirections[i]) && game.MapManagement.GetDistance(cell + game.MoveDirections[i], other) == 1));
				unitID = game.UnitManagement.F0_1866_0cf5_CreateUnit(humans[0], UnitTypeEnum.Armor, start.X, start.Y);

				Move(humans[0], unitID, target => game.MapManagement.GetDistance(target, other) == 1);
				Expect(moves.Count == 1 && moves[0] is { Type: MultiplayerMoveType.Move, UnitType: UnitTypeEnum.Armor } && moves[0].From == start &&
					moves[0].To == game.GameData.Players[humans[0]].Units[unitID].Position, "The move was not recorded");
				Expect(game.AttackActions.AttackUnit(humans[0], unitID, humans[1], otherID, true) != -1, "No attack");
				Expect(moves.Count == 2 && moves[1] is { Type: MultiplayerMoveType.Attack, OtherUnitType: UnitTypeEnum.Militia }, "The attack was not recorded");
			});
			Expect(multiplayer.State.Moves[humans[0]].Count == 0, "Own moves were recorded");

			// A computer player captures a city
			typeof(MultiplayerGame).GetMethod("EnterBackground", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(multiplayer, null);
			City city = game.GameData.Cities.Where(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == humans[1]).MaxBy(city => city.ActualSize)!;
			city.ActualSize = 8;

			foreach (Unit unit in game.GameData.Players[humans[1]].Units.Where(unit => unit.UnitType != UnitTypeEnum.None && unit.Position == city.Position).ToArray())
			{
				game.UnitManagement.F0_1866_0f10_DeleteUnit(humans[1], Array.IndexOf(game.GameData.Players[humans[1]].Units, unit));
			}

			GPoint gate = Enumerable.Range(1, 8).Select(i => city.Position + game.MoveDirections[i]).First(cell =>
				game.MapManagement.GetTerrainType(cell) != TerrainTypeEnum.Water && game.MapManagement.GetCellActiveUnitID(cell.X, cell.Y) == -1);
			int armorID = game.UnitManagement.F0_1866_0cf5_CreateUnit(computer, UnitTypeEnum.Armor, gate.X, gate.Y);
			game.GameData.Players[computer].Diplomacy[humans[1]] = game.GameData.Players[humans[1]].Diplomacy[computer] = DiplomacyFlagsEnum.Contact;
			int before = moves.Count;
			Move(computer, armorID, target => target == city.Position);
			Expect(city.PlayerID == computer, "The city was not captured");
			Expect(moves.Skip(before).Select(move => move.Type).SequenceEqual(new[] { MultiplayerMoveType.Move, MultiplayerMoveType.City }),
				$"Recorded {string.Join(",", moves.Skip(before).Select(move => move.Type))}");

			// Somebody without a city needs settlers to stay in the game
			PlaceUnits(game, humans[1], humans[1], UnitTypeEnum.Settler, UnitTypeEnum.Settler);
			game.GameData.Players[humans[1]].SettlerCount = Math.Max(game.GameData.Players[humans[1]].SettlerCount, (short)1);

			// They are still there on the other device
			multiplayer.State.Info.CurrentPlayerID = humans[1];
			multiplayer.State.Info.TurnStarted = false;
			byte[] file = multiplayer.State.Save(game);
			Expect(MultiplayerState.Load(NewEngine(), file).Moves[humans[1]].Count == moves.Count, "The moves were not saved");

			Device device = new(new MultiplayerSession { File = file, LocalPlayers = new() { humans[1] } });
			MultiplayerGame other = device.Game.Multiplayer!;
			Expect(device.Press(Array.Empty<int>(), () => other.PlaybackOffered, 20), "The playback wasn't offered");
			Thread.Sleep(300);
			SaveScreen(device.Game, 900);
			// Another key would skip it
			lock (OpenCiv1Game.KeyboardAndMouseLock) device.Game.Keys.Enqueue(0xd);
			Expect(device.Press(Array.Empty<int>(), () => other.PlaybackRunning, 10), "The playback doesn't start");

			for (int i = 1; i < 40 && other.PlaybackRunning; i++)
			{
				SaveScreen(device.Game, 900 + i);
				Thread.Sleep(120);
			}

			Expect(device.Press(Array.Empty<int>(), () => !other.PlaybackRunning, 20), "The playback doesn't end");
			Expect(device.Press(new[] { 0x1b, 0xd }, () => device.Saves.Count > 0 && device.Game.OrdersUnitID != -1, 20), "The turn doesn't start");
			Expect(device.Saves[0].File.Length > 0 && other.HasMoves, "The moves can't be played again");

			// Again during the turn, and skipped
			lock (OpenCiv1Game.KeyboardAndMouseLock) device.Game.Keys.Enqueue(MultiplayerGame.PlaybackKey);
			Expect(device.Press(Array.Empty<int>(), () => other.PlaybackRunning, 10), "The playback doesn't start again");
			Expect(device.Press(new[] { 0x1b }, () => !other.PlaybackRunning, 2), "The playback can't be skipped");
			Expect(device.Press(idleKeys, () => device.Finished, 40), "The turn doesn't end");
			device.Stop();
			Expect(MultiplayerState.Load(NewEngine(), device.LastFile).Moves[humans[1]].All(move => move.PlayerID != humans[0]), "Old moves are kept");

			// Live, while waiting with the game open. Only the rest is offered at the beginning of the turn
			foreach (int count in new[] { 2, moves.Count })
			{
				List<MultiplayerMove> sent = LiveMoves.Read(LiveMoves.Write(moves.Take(count).Select(move => (humans[1], move)).Prepend((humans[0], moves[0]))), humans[1]);
				Expect(sent.Count == count && sent.Zip(moves).All(pair => pair.First.IsSame(pair.Second)), "The moves have changed on the way");

				MultiplayerSession session = new() { File = file, LocalPlayers = new() { humans[1] }, LookOnly = true, StayOpen = true };
				Device viewer = new(session);
				MultiplayerGame view = viewer.Game.Multiplayer!;
				Expect(viewer.Press(Array.Empty<int>(), () => viewer.Game.OrdersUnitID == 128, 20), "The map isn't shown");
				sent.ForEach(session.IncomingMoves.Enqueue);
				DateTime end = DateTime.Now.AddSeconds(8);

				for (int i = 0; i < 6; i++)
				{
					Thread.Sleep(200);
					SaveScreen(viewer.Game, 950 + (count * 10) + i);
				}

				Expect(viewer.Press(Array.Empty<int>(), () => session.IncomingMoves.IsEmpty && viewer.Game.OrdersUnitID == 128 && DateTime.Now > end.AddSeconds(-5), 15), "The live moves aren't shown");
				Expect(viewer.Saves.Count == 0 && view.LookOnly, "Looking has changed something");

				session.Next = new MultiplayerSession { File = file, LocalPlayers = new() { humans[1] } };

				if (count < moves.Count)
				{
					Expect(viewer.Press(Array.Empty<int>(), () => view.PlaybackOffered, 20), "The rest wasn't offered");
					Thread.Sleep(200);
					SaveScreen(viewer.Game, 999);
				}

				bool offered = false;
				Expect(viewer.Press(new[] { 0x1b }, () => { offered |= view.PlaybackOffered; return viewer.Saves.Count > 0; }, 20), "The turn doesn't start");
				Expect(count < moves.Count || !offered, "Moves that were seen live are offered again");
				Expect(viewer.Press(new[] { 0x1b }, () => viewer.Game.OrdersUnitID != -1 && view.HasMoves, 10), "The moves can't be repeated");
				viewer.Stop();
			}
		}

		/// <summary>
		/// The game stays open on one device, while the other player begins every turn anew
		/// </summary>
		private static void TestStaying()
		{
			using TestServer server = new();
			string address = Environment.GetEnvironmentVariable("SERVER") ?? server.Address;
			MultiplayerEntry host = MultiplayerEntry.CreateOnlineAsync(address, NewSetup(3), "Random", "").Result;
			MultiplayerEntry guest = MultiplayerEntry.JoinAsync(address, host.Code, "Ben", 1).Result;

			host.RefreshAsync().Wait();
			Finish(host.CreateStartSession(), idleKeys);
			host.RefreshAsync("open").Wait();
			Expect(guest.RefreshAsync("playing").Result.Players.Single(player => player.Host) is { Seen: > 0, Activity: "open" }, "The host wasn't seen");

			// The host waits for the guest before the first turn
			MultiplayerSession session = host.CreateLookSessionAsync().Result;
			Device device = new(session);
			MultiplayerGame game = device.Game.Multiplayer!;
			int[] tries = { 'b', '=', 0x4800, ' ', 0xd, 'S', 0x3b00, 0x1b };

			Expect(device.Press(Array.Empty<int>(), () => device.Game.OrdersUnitID == 128, 20) && game.LookOnly, "The map isn't shown");

			for (int turn = 0; turn < 4; turn++)
			{
				short taxes = device.Game.GameData.Players[3].TaxRate;
				int cities = device.Game.GameData.Players[3].CityCount;
				DateTime end = DateTime.Now.AddMilliseconds(600);
				device.Press(tries, () => DateTime.Now > end, 5);
				Expect(!device.Finished && game.LookOnly && device.Game.GameData.Players[3].TaxRate == taxes && device.Game.GameData.Players[3].CityCount == cities, "Something was changed while waiting");
				device.Press(new[] { 0x1b }, () => device.Game.OrdersUnitID == 128, 10);

				guest.RefreshAsync().Wait();
				Expect(guest.State!.YourTurn, "It isn't the turn of the guest");
				Finish(guest.CreateTurnSessionAsync().Result, idleKeys);
				guest.RefreshAsync().Wait();

				Expect(host.RefreshAsync("open").Result.YourTurn, "It isn't the turn of the host");
				MultiplayerSession next = host.CreateTurnSessionAsync().Result;

				// A fresh engine must begin the turn in exactly the same way
				List<byte[]> fresh = new();
				Device other = new(new MultiplayerSession { File = next.File, LocalPlayers = new() { 3 }, Save = (file, _, _) => fresh.Add(file) }, 77);
				int[] answers = { 0x1b, 0xd };
				Expect(other.Press(answers, () => other.Saves.Count > 0, 20), "The turn doesn't start");
				other.Stop();

				int saves = device.Saves.Count;
				session.TurnReady = true;
				session.Next = next;
				Expect(device.Press(answers, () => device.Saves.Count > saves, 20), "The turn doesn't start in the open game");
				Expect(!game.LookOnly && device.Game.GameData.HumanPlayerID == 3, "Still looking");
				Expect(device.Saves[saves].File.SequenceEqual(fresh[0]), $"Turn {turn} starts differently in the open game");

				Expect(device.Press(new[] { 0x20, 0xd }, () => game.LookOnly && device.Game.OrdersUnitID == 128, 30), "The game doesn't stay open");
				Expect(host.HasOutbox && host.HasLook && !device.Finished, "The turn wasn't handed over");

				// The guest watches the turn of the host, and gets it in two parts
				if (turn == 0)
				{
					byte[] part = LiveMoves.Write(new[] { (1, new MultiplayerMove { PlayerID = 3, UnitType = UnitTypeEnum.Militia, From = new GPoint(5, 6), To = new GPoint(6, 6), Text = "Zürich" }) });

					host.SendMovesAsync(part).Wait();
					host.SendMovesAsync(part).Wait();
					Expect(guest.RefreshAsync("open").Result.Moves == 2 * part.Length, "The moves didn't arrive");
					Expect(LiveMoves.Read(guest.GetMovesAsync(guest.State!.Version, part.Length).Result, 1).Single() is { Text: "Zürich", To.X: 6 }, "Wrong moves");
					ExpectRefused("turn", () => guest.SendMovesAsync(part));
				}

				host.RefreshAsync("open").Wait();
			}

			// Leaves without a question
			Expect(device.Press(new[] { 0x1000 }, () => device.Finished, 10), "The game can't be closed");
			device.Stop();

			host.LeaveAsync().Wait();
			guest.LeaveAsync().Wait();
		}

		private static void TestOnlineGame()
		{
			using TestServer server = new();
			string? realServer = Environment.GetEnvironmentVariable("SERVER");
			string address = realServer ?? server.Address;
			MultiplayerSetup setup = NewSetup(3);
			List<MultiplayerEntry> entries = new() { MultiplayerEntry.CreateOnlineAsync(address, setup, "Random", "").Result };
			string code = entries[0].Code;

			entries.Add(MultiplayerEntry.JoinAsync(address, code, "Ben", 9).Result);
			entries.Add(MultiplayerEntry.JoinAsync(address, code, "Cleo", 6).Result);
			Expect(entries[0].RefreshAsync().Result.Players.Count == 3, "Not all have joined");

			// The world is created and sent, although the first answer is lost
			Finish(entries[0].CreateStartSession(), idleKeys);
			Expect(entries[0].HasOutbox && !entries[0].HasGame, "The world was not created");

			// Only the stand-in can lose answers
			if (realServer == null)
			{
				server.LoseAnswer = "start";
				ExpectRefused("network", () => entries[0].RefreshAsync());
				Expect(entries[0].HasOutbox, "The world is lost");
			}

			Expect(entries[0].RefreshAsync().Result is { Playing: true, Version: 1 } && !entries[0].HasOutbox, "The world was not sent");

			List<int> order = new();

			for (int i = 0; i < 9; i++)
			{
				foreach (MultiplayerEntry entry in entries)
				{
					entry.RefreshAsync().Wait();
				}

				MultiplayerEntry player = entries.Single(entry => entry.State!.YourTurn);
				order.Add(player.PlayerID);

				if (i == 3)
				{
					// The turn is interrupted, the app was closed
					Device device = new(player.CreateTurnSessionAsync().Result);
					Expect(device.Press(new[] { 0xd, 0x20 }, () => player.HasGame && MultiplayerEntry.ReadInfo(player.GamePath)!.TurnStarted, 20), "The turn doesn't start");
					device.Stop();
					player = MultiplayerEntry.List().Single(entry => entry.Folder == player.Folder);
					entries[entries.FindIndex(entry => entry.Folder == player.Folder)] = player;
				}

				Finish(player.CreateTurnSessionAsync().Result, idleKeys);
				Expect(player.HasOutbox && player.HasLook && !player.HasGame, "The turn doesn't end with a handover");

				if (i == 4 && realServer == null)
				{
					server.Offline = true;
					ExpectRefused("network", () => player.RefreshAsync());
					server.Offline = false;
				}
				else if (i == 5 && realServer == null)
				{
					server.LoseAnswer = "turn";
					ExpectRefused("network", () => player.RefreshAsync());
				}

				player.RefreshAsync().Wait();
				Expect(!player.HasOutbox && player.State!.Version == i + 2, $"Version {player.State!.Version} after turn {i}");
			}

			Expect(order.SequenceEqual(new[] { 1, 3, 6, 1, 3, 6, 1, 3, 6 }), $"Wrong order {string.Join(",", order)}");
			Expect(entries[2].State!.Turn == 3, $"Round {entries[2].State!.Turn}");

			// Looking around changes nothing
			Finish(entries[2].CreateLookSessionAsync().Result, idleKeys);
			Expect(!entries[2].HasOutbox && !entries[2].HasGame, "Looking has changed something");

			// The next turn is announced once
			Expect(MultiplayerEntry.FindNewsAsync().Result.Single() is { Entry.PlayerID: 1, Text: "It's your turn." } && MultiplayerEntry.FindNewsAsync().Result.Count == 0, "Wrong notifications");

			// The host replaces the first player, and plays on
			entries[0].ReplaceAsync(1).Wait();
			Expect(entries[0].State!.YourTurn, "The host doesn't continue");
			Finish(entries[0].CreateTurnSessionAsync().Result, idleKeys);
			entries[0].RefreshAsync().Wait();
			Expect(entries[0].State!.Actor?.Id == 6, "The wrong player continues");
			Expect(!MultiplayerState.ReadInfo(new OnlineClient(address).GetFileAsync(code, entries[0].Key, entries[0].State!.Version).Result).GetSeat(1)!.IsHuman, "The computer didn't take over");
			// The replaced one still sees the game
			Expect(entries[1].RefreshAsync().Result is { You.Left: true, YourTurn: false }, "The replaced player can play");

			foreach (MultiplayerEntry entry in entries)
			{
				entry.LeaveAsync().Wait();
			}

			Expect(MultiplayerEntry.List().Count == 0, "Games are left");
		}

		/// <summary>
		/// Replaces the first saved game with a late one with many cities, armies, all technologies and spaceships
		/// </summary>
		private static void CreateLateGame(Random random)
		{
			EditorFile file = EditorFiles.ListSaves().First();
			EditorDocument document = EditorDocument.Open(file);
			UnitTypeEnum[] types = { UnitTypeEnum.Armor, UnitTypeEnum.Diplomat, UnitTypeEnum.Nuclear, UnitTypeEnum.Bomber, UnitTypeEnum.Settler, UnitTypeEnum.Artillery, UnitTypeEnum.Musketeers, UnitTypeEnum.Caravan };
			GPoint[] land = EditorDocument.AllCells().Where(cell => document.GetTerrain(cell) != TerrainTypeEnum.Water && cell.Y is > 4 and < 45).OrderBy(_ => random.Next()).ToArray();
			int[] players = Enumerable.Range(1, 7).Where(id => document.GetCities(id).Any()).ToArray();

			void Try(Action action)
			{
				try
				{
					document.Edit("Random", action);
				}
				catch (EditorException) { }
			}

			for (int i = 0; i < 260 && i < land.Length; i++)
			{
				int playerID = players[random.Next(players.Length)];

				if (i < 60)
				{
					Try(() => document.AddCity(playerID, land[i], random.Next(3, 20)));
				}
				else
				{
					Try(() => document.AddUnit(playerID, types[random.Next(types.Length)], land[i], random.Next(2) == 0));
				}
			}

			foreach (int playerID in players)
			{
				Try(() => document.SetAllTechnologies(playerID, true));
				Try(() => document.SetCoins(playerID, random.Next(5000, 20000)));
				Try(() => document.SetGovernment(playerID, (GovernmentTypeEnum)random.Next(1, 6)));

				foreach (int other in players.Where(other => other != playerID))
				{
					Try(() => document.SetRelation(playerID, other, random.Next(2) == 0, random.Next(2) == 0));
				}
			}

			foreach (City city in document.GetCities().Where((_, i) => i % 5 == 0).ToArray())
			{
				Try(() => document.SetProduction(city.ID, document.GetProductions().OrderBy(_ => random.Next()).First().ID));
				Try(() => document.SetWonderCity(random.Next(1, 22), city.ID));
				Try(() => document.SetCityImprovement(city.ID, ImprovementEnum.Factory, true));
			}

			Try(() => document.SetTurn(330 + random.Next(150)));
			document.Repair();
			document.Save(file);
		}

		/// <summary>
		/// Several people play each scenario, and see their own part of the world
		/// </summary>
		private static void TestScenario(Scenario scenario, int[] nationalities)
		{
			MultiplayerSetup setup = NewSetup(nationalities);
			int[] ids = setup.Players.Select(player => player.NationalityID & 7).ToArray();
			setup.Scenario = scenario;

			byte[] file = scenario.CreateMultiplayer(setup);
			MultiplayerState state = MultiplayerState.Load(NewEngine(), file);

			Expect(state.Info.Seats.Select(seat => seat.PlayerID).SequenceEqual(ids) && state.Info.Turn == scenario.Turn, $"{scenario.Name}: wrong players");

			foreach (int id in ids)
			{
				(OpenCiv1Game game, _, _) = Open(file, id);
				Player player = game.GameData.Players[id];
				ScenarioNation nation = scenario.Nations.First(nation => nation.NationalityID == player.NationalityID);

				Expect(player.Nation == nation.Nation && player.Name == $"Player {nation.NationalityID}", $"{scenario.Name}: wrong texts {player.Name}, {player.Nation}");
				Expect(game.GameData.Cities.Where(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == id).All(city => city.VisibleSize == city.ActualSize), $"{scenario.Name}: the own cities are hidden");
				Expect(scenario.Turn == 0 || player.PalaceBuildCount > 0, $"{scenario.Name}: no palace");
			}

			Stopwatch time = Stopwatch.StartNew();
			Device device = new(new MultiplayerSession { Setup = setup });
			Expect(device.Press(new[] { 0x20, 0xd, 0x20, 0x1b, '4', 0xd, 'A', '3', '5' }, () => device.Game.GameData.TurnCount >= scenario.Turn + 3, 60), $"{scenario.Name}: only turn {device.Game.GameData.TurnCount}, error: {device.Error}");
			device.Stop();
			Console.WriteLine($"         {scenario.Name}: turns {scenario.Turn} to {device.Game.GameData.TurnCount} in {time.ElapsedMilliseconds} ms");
			ExpectConsistent(device.Game);

			int[] order;
			lock (device.Saves) order = device.Saves.Where(save => save.Type == MultiplayerSaveType.LookBack).Select(save => save.Info.CurrentPlayerID).Take(ids.Length * 2).ToArray();
			Expect(order.SequenceEqual(ids.Order().Concat(ids.Order())), $"{scenario.Name}: wrong order {string.Join(",", order)}");
		}

		private static void TestOnlineScenario()
		{
			using TestServer server = new();
			string address = Environment.GetEnvironmentVariable("SERVER") ?? server.Address;
			Scenario scenario = Scenario.All.OfType<RomeScenario>().Single();
			MultiplayerSetup setup = NewSetup(1);
			setup.CivilizationCount = scenario.CivilizationCount;

			List<MultiplayerEntry> entries = new() { MultiplayerEntry.CreateOnlineAsync(address, setup, scenario.MapName, "").Result };
			entries.Add(MultiplayerEntry.JoinAsync(address, entries[0].Code, "Ben", 2).Result);
			Expect(entries[0].RefreshAsync().Result is { Players.Count: 2 } state && state.MapName == scenario.MapName, "The scenario isn't known");

			Finish(entries[0].CreateStartSession(), idleKeys);

			for (int i = 0; i < 4; i++)
			{
				// The first time sends the turn, the second time everybody sees it
				foreach (MultiplayerEntry entry in entries.Concat(entries))
				{
					entry.RefreshAsync().Wait();
				}

				MultiplayerEntry player = entries.Single(entry => entry.State!.YourTurn);
				Expect(player == entries[i % 2] && player.State!.Turn == scenario.Turn + (i / 2), $"Turn {i}: wrong player or turn {player.State!.Turn}");
				Finish(player.CreateTurnSessionAsync().Result, new[] { 0x20, 0xd, 0x20, 0x1b, '4', 0xd, 'A', '3', '5' });
			}

			// An older version of the app lets somebody join with a nation that isn't in the scenario
			MultiplayerEntry other = MultiplayerEntry.CreateOnlineAsync(address, setup, scenario.MapName, "").Result;
			MultiplayerEntry guest = MultiplayerEntry.JoinAsync(address, other.Code, "Ben", 5).Result;
			other.RefreshAsync().Wait();

			bool refused = false;

			try
			{
				other.CreateStartSession();
			}
			catch (InvalidDataException)
			{
				refused = true;
			}

			foreach (MultiplayerEntry entry in entries.Concat(new[] { guest, other }))
			{
				entry.LeaveAsync().Wait();
			}

			Expect(refused, "Americans in ancient Rome");
		}

		private static void TestPlay(int seed)
		{
			Random random = new(seed);

			if (seed % 4 > 1)
			{
				CreateLateGame(random);
			}

			int saveCount = EditorFiles.ListSaves().Count();
			MultiplayerSession session = new();
			int start = 0;

			if (seed % 4 == 0)
			{
				session.Setup = NewSetup(Enumerable.Range(1, 7).OrderBy(_ => random.Next()).Take(2 + random.Next(4)).Select(id => id + (random.Next(2) * 8)).ToArray());
				session.Setup.CivilizationCount = 7;
				session.Setup.EarthMap = seed % 8 == 0;
			}
			else
			{
				int index = (seed % 4 > 1) ? 0 : seed;
				int[] humans = GetCandidates(index, 7).OrderBy(_ => random.Next()).Take(2 + random.Next(2)).ToArray();

				session.File = FromSavedGame(index, humans);
				start = MultiplayerState.ReadInfo(session.File).Turn;
			}

			Device device = new(session, seed);
			int[] keys = Enumerable.Range(0, 97).Select(_ => new[] { 0x20, 0x20, 0x20, 0xd, 0xd, 0x1b, 0x5000, 0x4d00, 0x4800, 0x4b00, '1', '2', '3', '4', '6', '7', '8', '9', 'b', 'f', 'k', 'g', 'i', 'r', 'm' }[random.Next(25)]).ToArray();

			device.Press(keys, () => device.Game.GameData.TurnCount >= start + 25, 25);

			bool ended = device.Finished;
			int turn = device.Game.GameData.TurnCount;
			int reports = device.Game.Multiplayer!.State.Reports.Sum(list => list.Count);

			device.Stop();
			Console.WriteLine($"         {(session.Setup != null ? "new game" : "saved game")}, {device.Game.Multiplayer!.Info.Seats.Count} people, turns {start} to {turn}{(ended ? $", ended: {device.Game.Multiplayer.Info.Result}" : "")}, {device.Saves.Count} saves, {reports} open reports, computer players {device.BackgroundTime.ElapsedMilliseconds / Math.Max(1, turn - start)} ms per turn, game at {device.Game.Multiplayer.Info.CurrentPlayerID}, {device.Game.OrdersUnitID}, {device.Game.WaitingForKey}");
			SaveScreen(device.Game, seed);
			ExpectConsistent(device.Game);
			Expect(ended || turn > start, "The game doesn't continue");

			// The reports are saved when a player is absent
			Dictionary<string, int> texts = new();

			for (int i = 0; i < device.Saves.Count; i++)
			{
				if (i >= device.Saves.Count - 3 || i % 9 == 0)
				{
					MultiplayerState state = MultiplayerState.Load(NewEngine(), device.Saves[i].File);

					foreach (MultiplayerReport report in state.Reports.SelectMany(list => list))
					{
						string text = $"{report.Style}: {report.Text.Replace("\n", " / ")}";
						texts[text] = texts.GetValueOrDefault(text) + 1;
					}
				}
			}

			if (Environment.GetEnvironmentVariable("SHOW_REPORTS") != null)
			{
				foreach (string text in texts.Keys)
				{
					Console.WriteLine($"         | {text}");
				}
			}
		}
	}
}
