using IRB.RNG;
using OpenCiv1.Editor;
using OpenCiv1.Enhancements;
using OpenCiv1.Graphics;
using OpenCiv1.Scenarios;

namespace OpenCiv1.Tests
{
	public static partial class Program
	{
		private static void TestEnhancementSettings()
		{
			string path = Path.Combine(WorkFolder, "Enhancements.json");

			File.Delete(path);
			EnhancementSettings.Reload();
			Expect(EnhancementSettings.All.All(info => !EnhancementSettings.IsOn(info.Enhancement)), "Something is on without a choice");
			Expect(EnhancementSettings.All.Select(info => info.Enhancement).Order().SequenceEqual(Enum.GetValues<Enhancement>()), "An enhancement has no switch");

			EnhancementSettings.Set(Enhancement.AttackOdds, true);
			EnhancementSettings.Set(Enhancement.CityList, true);
			EnhancementSettings.Set(Enhancement.CityList, false);
			EnhancementSettings.Reload();
			Expect(EnhancementSettings.IsOn(Enhancement.AttackOdds) && !EnhancementSettings.IsOn(Enhancement.CityList), "The setting wasn't stored");

			File.WriteAllText(path, "[\"TurnCheck\",\"FromTheFuture\",\"77\"]");
			EnhancementSettings.Reload();
			Expect(EnhancementSettings.IsOn(Enhancement.TurnCheck) && !EnhancementSettings.IsOn(Enhancement.AttackOdds), "A name from a newer version is a problem");

			File.WriteAllText(path, "{ damaged");
			EnhancementSettings.Reload();
			Expect(!EnhancementSettings.IsOn(Enhancement.TurnCheck), "A damaged file is a problem");

			EnhancementSettings.SetAll(true);
			EnhancementSettings.Reload();
			Expect(EnhancementSettings.All.All(info => EnhancementSettings.IsOn(info.Enhancement)), "Not everything is on");
			EnhancementSettings.SetAll(false);
		}

		private static void TestBattleOdds()
		{
			MT19937 random = new(4711);

			foreach ((int attack, int defense) in new[] { (0, 0), (0, 5), (5, 0), (1, 1), (8, 8), (32, 12), (12, 32), (96, 36), (7, 8), (8, 7), (144, 20) })
			{
				int better = 0;

				for (int a = 0; a <= attack; a++)
				{
					for (int d = 0; d <= defense; d++)
					{
						if (a > d) better++;
					}
				}

				double chance = BattleOdds.GetChance(attack, defense);
				Expect(Math.Abs(chance - (better / (double)((attack + 1) * (defense + 1)))) < 1e-9, $"Wrong chance for {attack} against {defense}: {chance}");

				// The same comparison as in the game
				int won = Enumerable.Range(0, 100000).Count(_ => random.Next(attack + 1) > random.Next(defense + 1));
				Expect(Math.Abs(chance - (won / 100000.0)) < 0.01, $"{attack} against {defense} wins {won} of 100000, not {chance}");
			}

			Expect(BattleOdds.Format(0.999) == "99%" && BattleOdds.Format(0.001) == "1%" && BattleOdds.Format(0) == "0%", "The text shows a wrong certainty");
		}

		/// <summary>
		/// Looking at the cities must not change the game
		/// </summary>
		private static void TestCityOverview(EditorFile file)
		{
			OpenCiv1Game game = EditorDocument.Open(file).Game;
			byte[] before = WriteGame(game);
			int random = game.GameRNG.Next();
			MT19937 same = new(99);
			game.GameRNG = new MT19937(99);

			for (int player = 1; player < 8; player++)
			{
				IReadOnlyList<CitySummary> cities = game.Assistant.GetCities(player);

				Expect(cities.Count == game.GameData.Cities.Count(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == player), "Not all cities are listed");

				if (player == game.GameData.HumanPlayerID)
				{
					Console.WriteLine($"         {cities.Count} cities, {cities.Count(city => city.Problems.Count > 0)} with problems: " +
						string.Join(", ", cities.SelectMany(city => city.Problems).GroupBy(problem => problem.Type).Select(group => $"{group.Count()} {group.Key}")));
				}
			}

			Expect(WriteGame(game).AsSpan().SequenceEqual(before), "The game has changed");
			Expect(game.GameRNG.Next() == same.Next(), "A random number was used");
		}

		private static GBitmap CopyMap(GBitmap map)
		{
			GBitmap copy = new(map.Width, map.Height);
			map.Pixels.CopyTo(copy.Pixels, 0);

			return copy;
		}

		private static byte[] WriteGame(OpenCiv1Game game)
		{
			using MemoryStream stream = new();
			game.LoadAndSave.WriteGameData(stream);

			return stream.ToArray();
		}

		/// <summary>
		/// The same game with the same random numbers must have the same result with and without the enhancements
		/// </summary>
		private static void TestSameGame()
		{
			Scenario scenario = Scenario.All.OfType<AlexanderScenario>().Single();
			(byte[] save, GBitmap map) = scenario.Create(GetPlayers(scenario.Nations[0].NationalityID), 2).CreateStartupGame();
			byte[][] results = new byte[3][];
			string text = "";

			// Two times without them, to be sure that a difference comes from the enhancements

			for (int i = 0; i < 3; i++)
			{
				EnhancementSettings.SetAll(i == 2);
				(results[i], string info) = PlayTurns(save, map, 12, i == 2);

				if (i == 2) text = info;
			}

			EnhancementSettings.SetAll(false);
			Console.WriteLine($"         {text}");
			Expect(results[0].AsSpan().SequenceEqual(results[1]), "The test game isn't repeatable");
			Expect(results[0].AsSpan().SequenceEqual(results[2]), $"The game is different with the enhancements, first at byte {results[0].Zip(results[2]).TakeWhile(pair => pair.First == pair.Second).Count()}");
		}

		private static (byte[] Save, string Info) PlayTurns(byte[] save, GBitmap map, int turns, bool look)
		{
			OpenCiv1.UI.EditBox.AcceptDefault = true;
			OpenCiv1Game game = new(null!) { StartupGame = (save, CopyMap(map)) };
			game.GlobalPreferences.Debug.FastMode = true;
			Exception? error = null;
			Thread thread = new(() =>
			{
				try { game.Start(); }
				catch (Exception e) { error = e; }
			}, 16 * 1024 * 1024) { IsBackground = true };
			thread.Start();

			byte[]? result = null;
			int startTurn = -1, lookedTurn = -1, stops = 0, compared = 0, right = 0, disorders = 0, predicted = 0;
			Dictionary<int, (CitySummary Summary, int FoodCount)> expected = new();
			DateTime end = DateTime.Now.AddSeconds(60);
			DateTime lastProgress = DateTime.Now;

			while (result == null && error == null && DateTime.Now < end)
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					GameData data = game.GameData;
					int orders = game.OrdersUnitID;

					if (orders >= 0 && startTurn == -1)
					{
						startTurn = data.TurnCount;
						game.GameRNG = new MT19937(12345);
						data.RandomSeed = 77;
					}

					if (startTurn == -1 || orders < 0)
					{
						if (game.Keys.Count == 0)
						{
							// Enter takes the first choice, Escape is only for the pages that don't react to it
							bool stuck = DateTime.Now - lastProgress > TimeSpan.FromSeconds(1.5);
							game.Keys.Enqueue((startTurn == -1 && stuck) ? 0x20 : stuck ? 0x1b : 0xd);
							if (stuck) lastProgress = DateTime.Now;
						}
					}
					else if (data.TurnCount >= startTurn + turns)
					{
						result = WriteGame(game);
					}
					else if (look && lookedTurn != data.TurnCount)
					{
						if (game.Assistant.Cities is IReadOnlyList<CitySummary> cities)
						{
							foreach (CitySummary summary in cities)
							{
								City city = data.Cities[summary.ID];

								if (expected.TryGetValue(summary.ID, out var old) && old.Summary.Size == summary.Size)
								{
									bool disorder = (city.Status & CityStatusEnum.CivilDisorder) != CityStatusEnum.None;

									// The cities divide their fields in the first turn, and a famine empties the storage
									if (data.TurnCount > startTurn + 1 && old.FoodCount + old.Summary.Food >= 0)
									{
										compared++;
										if (city.FoodCount == old.FoodCount + old.Summary.Food) right++;
									}

									if (disorder) disorders++;
									if (disorder && old.Summary.Problems.Any(problem => problem.Type is CityProblemType.Disorder or CityProblemType.DisorderSoon)) predicted++;
								}

								expected[summary.ID] = (summary, city.FoodCount);
							}

							lookedTurn = data.TurnCount;
							game.Assistant.Request();
						}
						else if (lookedTurn == -1)
						{
							game.Assistant.Request();
							lookedTurn = -2;
						}
					}
					else if (game.Keys.Count == 0)
					{
						if (orders == 128 && look) stops++;
						game.Keys.Enqueue(0x20);
						lastProgress = DateTime.Now;
					}
				}

				Thread.Sleep(1);
			}

			game.OnApplicationExit();
			thread.Join(5000);
			Expect(error == null || error is ApplicationExitException, $"The game crashed: {error}");
			Expect(result != null, $"Only {game.GameData.TurnCount - startTurn} turns were played");

			if (look)
			{
				Expect(compared > 0 && right >= compared * 0.9, $"The food was only right {right} of {compared} times");
				Expect(predicted >= disorders * 0.8, $"Only {predicted} of {disorders} disorders were announced");
			}

			return (result!, $"{turns} turns, stopped {stops} times, food right {right} of {compared} times, {predicted} of {disorders} disorders announced");
		}

		/// <summary>
		/// A running game which is controlled step by step
		/// </summary>
		private sealed class RunningGame : IDisposable
		{
			public readonly OpenCiv1Game Game;
			private readonly Thread thread;
			private Exception? error = null;
			public bool Stopped => this.error != null;

			public RunningGame(EditorDocument document) : this(new OpenCiv1Game(null!) { StartupGame = document.CreateStartupGame() })
			{
			}

			/// <param name="menuIndex">The choice in the main menu, if the game doesn't know yet what to start</param>
			public RunningGame(OpenCiv1Game game, int menuIndex = -1)
			{
				OpenCiv1.UI.EditBox.AcceptDefault = true;
				this.Game = game;
				this.Game.GlobalPreferences.Debug.FastMode = true;
				this.thread = new(() =>
				{
					try { this.Game.Start(); }
					catch (Exception e) { this.error = e; }
				}, 16 * 1024 * 1024) { IsBackground = true };
				this.thread.Start();

				if (menuIndex != -1)
				{
					// Only to know when the menu is open
					EnhancementSettings.Set(Enhancement.ReadableMessages, true);
					DateTime next = DateTime.Now;

					Wait(() =>
					{
						if (this.Game.MenuBoxDialog.Message != null)
							return true;

						if (this.Game.Keys.Count == 0 && DateTime.Now > next)
						{
							next = DateTime.Now.AddMilliseconds(100);
							Press(0x20);
						}

						return false;
					}, "The main menu doesn't open");
					Thread.Sleep(200);
					// The first letter selects the line
					Press("slecv"[menuIndex]);
					Press(0xd);
					Wait(() => this.Game.MenuBoxDialog.Message == null || this.Game.Var_6b32_SelectedGameType != -1, "The menu doesn't close");
				}

				// Enter isn't an order, so it doesn't matter if the last one comes too late
				WaitForOrders(0xd);
				Wait(() => this.Game.Keys.Count == 0, "The game doesn't read the keys");
				Thread.Sleep(300);
				WaitForOrders();
			}

			/// <summary>Until the condition is true, or the game waits for a key if there is none</summary>
			public void Wait(Func<bool> condition, string text)
			{
				DateTime end = DateTime.Now.AddSeconds(30);

				while (!condition())
				{
					Expect(this.error == null, $"The game crashed: {this.error}");
					Expect(DateTime.Now < end, text);
					Thread.Sleep(5);
				}
			}

			public void WaitForOrders(params int[] keys)
			{
				int i = 0;
				DateTime next = DateTime.Now;

				Wait(() =>
				{
					if (this.Game.OrdersUnitID >= 0)
						return true;

					if (keys.Length > 0 && DateTime.Now > next && this.Game.Keys.Count == 0)
					{
						next = DateTime.Now.AddMilliseconds(100);
						Press(keys[i++ % keys.Length]);
					}

					return false;
				}, "The game doesn't wait for orders");
			}

			public void Press(int key)
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					this.Game.Keys.Enqueue(key);
				}
			}

			/// <summary>Sends an order, and waits until a page or a question is open</summary>
			public void OpenWith(Action order)
			{
				WaitForOrders();
				order();
				Wait(() => this.Game.OrdersUnitID < 0, "Nothing has opened");
				Thread.Sleep(700);
				Expect(this.Game.OrdersUnitID < 0, "It has closed by itself");
			}

			public void SavePicture(string name)
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					SaveScreen(this.Game, name);
				}
			}

			public void Dispose()
			{
				this.Game.OnApplicationExit();
				this.thread.Join(5000);
			}
		}

		/// <summary>
		/// The history report draws a palace for each leader, with any number of points
		/// </summary>
		private static void TestMiniPalaces()
		{
			OpenCiv1Game game = EditorDocument.NewMap("").Game;
			game.GameData.HumanPlayerID = 1;

			for (int player = 2; player < 8; player++)
			{
				game.GameData.Players[player].CityCount = 5;

				for (int seed = 1; seed < 0x8000; seed += 997)
				{
					game.GameData.RandomSeed = (ushort)seed;

					for (int level = 0; level < 40; level++)
					{
						game.GameEngine.F0_1238_14a3_DrawMiniPalace(player, level, 128, 40);
					}
				}
			}
		}

		/// <summary>
		/// Everything a leader says fits into the box, in all their letters
		/// </summary>
		private static void TestLeaderTexts()
		{
			OpenCiv1Game game = EditorDocument.NewMap("").Game;
			string[] topics = { "EXCHANGE", "CANCEL", "TRIBUTE", "TAKECIV", "PROVOKE", "REJECT", "RID", "PEACE", "TREATY", "GIVECIV", "GIVECASH", "GROVEL", "MOBILIZE", "ATTITUDE", "THREAT",
				"GIVEMORE", "NOCONTACT", "MERCENARY", "UNFORTUNATE", "ATWAR", "GAPE", "HELPME", "CRUSADE" };
			int wrapped = 0;

			for (int i = 0; i < game.Array_30b8.Length; i++)
			{
				game.Array_30b8[i] = (i == 2) ? "1000" : "Carthaginians";
			}

			foreach (int font in game.Array_36fa_0_LeaderFontID.Select(id => id + 8).Append(3).Distinct())
			{
				game.Var_aa_Screen0_Rectangle.FontID = font;
				// Like during a talk
				game.Var_3936 = 1;

				foreach (string topic in topics)
				{
					string text = game.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*" + topic);
					string[] lines = game.MenuBoxDialog.WrapInlineText(text, 36, 139).Split('\n', StringSplitOptions.RemoveEmptyEntries);

					Expect(!text.Contains("- "), $"There is a split word: {text}");
					Expect(string.Join(" ", lines).Replace("  ", " ") == text.Trim().Replace('\n', ' ').Replace("  ", " "), $"The text has changed: {topic}");
					Expect(lines.Where(line => !line.StartsWith(' ') && !line.StartsWith('_')).All(line => game.Graphics.GetDrawStringSize(font, line).Width <= 248), $"{topic} is too wide in font {font}: {string.Join("|", lines)}");
					Expect(lines.Length <= 61 / 8, $"{topic} has {lines.Length} lines in font {font}: {text}");
					game.Var_3936 = -1;
					int height = game.Graphics.GetTextHeight(font);
					int count = game.MenuBoxDialog.WrapInlineText(text, 36, 139).Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
					Expect(count * height <= 61 || count == text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length, $"The options of {topic} would be cut off");
					game.Var_3936 = 1;
					wrapped += (lines.Length > text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length) ? 1 : 0;
				}
			}

			Expect(game.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*EXCHANGE").Contains("primitive civilization") && wrapped > 0, "Nothing had to be wrapped");
		}

		/// <summary>
		/// The words and the picture of every advance stay inside the board of the scientists, and beside the wise men
		/// </summary>
		private static void TestDiscoveryScene()
		{
			OpenCiv1Game game = EditorDocument.NewMap("").Game;
			string nation = game.GameData.Nations.Select(item => item.Nationality).MaxBy(name => name.Length)!;

			game.Graphics.AllocateScreen(1);

			foreach (bool modern in new[] { false, true })
			{
				for (int i = 0; i < 72; i++)
				{
					string name = game.GameData.TechnologyAdvances[i].Name + ((i == 71) ? " 25" : "");

					game.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, $"DISCOVR{(modern ? 2 : 1)}.PIC", false);
					game.Graphics.DrawImage(game.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, game.Var_aa_Screen0_Rectangle, 0, 0);

					int[] before = Enumerable.Range(0, 320 * 200).Select(at => (int)game.Graphics.GetPixel(0, at % 320, at / 320)).ToArray();

					game.Var_aa_Screen0_Rectangle.FontID = 1;
					game.GameEngine.DrawDiscovery($"{nation} {(modern ? "scientists" : "wise men")}\ndiscover the secret\nof {name}!\n", game.Encyclopedia.GetTechnologyAdvanceFileID(i), modern);

					GPoint[] changed = Enumerable.Range(0, before.Length).Where(at => before[at] != game.Graphics.GetPixel(0, at % 320, at / 320)).Select(at => new GPoint(at % 320, at / 320)).ToArray();

					Expect(changed.Length > 300, $"{name} isn't visible");
					Expect(changed.All(at => modern ? at.X is >= 83 and <= 256 && at.Y is >= 29 and <= 120 :
						(at.Y < 60 && at.X < 318) || (at.X is >= 118 and <= 230 && at.Y is >= 61 and <= 131)), $"{name} is larger than the frame, modern: {modern}");
				}
			}
		}

		/// <summary>
		/// The question before an attack, and a city that's opened from the list
		/// </summary>
		private static void TestAttackQuestion()
		{
			Scenario scenario = Scenario.All.OfType<RomeScenario>().Single();
			EditorDocument document = scenario.Create(GetPlayers(scenario.Nations[0].NationalityID), 2);
			int playerID = document.HumanPlayerID;
			int enemyID = Enumerable.Range(1, 7).First(id => id != playerID && document.IsActive(id));

			foreach (Unit unit in document.GetUnits(playerID).ToArray())
			{
				document.DeleteUnit(playerID, unit.ID);
			}

			GPoint[] land = EditorDocument.AllCells().Where(cell => document.GetTerrain(cell) is TerrainTypeEnum.Plains or TerrainTypeEnum.Grassland &&
				document.GetUnitsAt(cell).Count == 0 && document.GetCityID(cell) == -1).ToArray();
			GPoint from = land.First(cell => land.Contains(new GPoint(cell.X + 1, cell.Y)));
			GPoint to = new(from.X + 1, from.Y);
			int attackerID = document.AddUnit(playerID, UnitTypeEnum.Cannon, from, false);
			int defenderID = document.AddUnit(enemyID, UnitTypeEnum.Militia, to, false);
			document.SetRelation(playerID, enemyID, true, false);
			document.RestoreMoves(playerID);

			EnhancementSettings.SetAll(false);

			try
			{
				EnhancementSettings.Set(Enhancement.AttackOdds, true);
				using RunningGame running = new(document);
				GameData data = running.Game.GameData;
				Unit attacker = data.Players[playerID].Units[attackerID];
				Unit defender = data.Players[enemyID].Units[defenderID];
				List<bool> battles = new();
				bool correct = false;
				// Compared at once: without another unit the turn ends, and the others move
				running.Game.BattleEnded = won =>
				{
					correct = won == (defender.UnitType == UnitTypeEnum.None) && won != (attacker.UnitType == UnitTypeEnum.None);
					battles.Add(won);
				};

				int moves = attacker.RemainingMoves;
				Expect(running.Game.OrdersUnitID == attackerID && defender.Position == to, "The test game is wrong");
				running.OpenWith(() => running.Press(0x4d00));
				running.SavePicture("chance to win");
				running.Press(0x5000);
				running.Press(0xd);
				running.WaitForOrders();
				Expect(attacker.UnitType == UnitTypeEnum.Cannon && defender.UnitType == UnitTypeEnum.Militia && attacker.Position == from && attacker.RemainingMoves == moves && battles.Count == 0, "Cancel has attacked");

				running.OpenWith(() => running.Press(0x4d00));
				running.Press(0x1b);
				running.WaitForOrders();
				Expect(defender.UnitType == UnitTypeEnum.Militia && attacker.RemainingMoves == moves && battles.Count == 0, "Escape has attacked");

				// A city from the list, then back to the map
				int cityID = running.Game.GameData.Cities.First(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == playerID).ID;
				running.OpenWith(() => running.Game.Assistant.OpenCity(cityID));
				running.SavePicture("city from the list");
				running.Press(0x1b);
				running.WaitForOrders();
				Expect(running.Game.OrdersUnitID == attackerID, "The unit doesn't wait any more");
				int enemyCity = data.Cities.First(city => city.Status != CityStatusEnum.Invalid && city.PlayerID != playerID).ID;
				running.Game.Assistant.OpenCity(enemyCity);
				Thread.Sleep(300);
				Expect(running.Game.OrdersUnitID == attackerID, "The city of an enemy can be opened");

				running.OpenWith(() => running.Press(0x4d00));
				running.Press(0xd);
				running.Wait(() => battles.Count == 1, "There was no battle");
				Expect(correct, "The wrong result was reported");
			}
			finally
			{
				EnhancementSettings.SetAll(false);
			}
		}

		/// <summary>
		/// The map that can be zoomed shows the same as the game, and a touch does the same as a click
		/// </summary>
		private static void TestWorldMap()
		{
			EditorDocument document = CreateRome();
			int playerID = document.HumanPlayerID;

			using RunningGame running = new(document);
			OpenCiv1Game game = running.Game;
			GameData data = game.GameData;
			int[] pixels = new int[1280 * 800];
			List<GPoint>? changes = null;

			WorldPage WaitForPage()
			{
				WorldPage? page = null;
				running.Wait(() => (page = game.WorldMap.Take((picture, _, cells) => { picture.CopyTo(pixels, 0); changes = cells; })) != null, "There is no picture");
				return page!;
			}

			int firstUnitID = game.OrdersUnitID;
			byte[] before = WriteGame(game);
			int viewX = game.Var_d4cc_MapViewX, viewY = game.Var_d75e_MapViewY;
			Expect(game.WorldMap.Take((_, _, _) => { }) == null, "Something was drawn although nobody looks at it");
			System.Diagnostics.Stopwatch time = System.Diagnostics.Stopwatch.StartNew();
			game.WorldMap.Active = true;
			WorldPage page = WaitForPage();
			long first = time.ElapsedMilliseconds;
			Expect(changes == null && page.ActiveCell is GPoint active && active == data.Players[playerID].Units[game.OrdersUnitID].Position, "The first picture is wrong");
			Expect(page.Cities.Count(city => city.Own) == data.Cities.Count(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == playerID), "A city is missing");
			byte[] after = WriteGame(game);
			Expect(after.AsSpan().SequenceEqual(before) && viewX == game.Var_d4cc_MapViewX && viewY == game.Var_d75e_MapViewY && firstUnitID == game.OrdersUnitID,
				$"Drawing has changed the game: bytes {string.Join(", ", Enumerable.Range(0, before.Length).Where(i => before[i] != after[i]).Take(8).Select(i => $"{i}: {before[i]} > {after[i]}"))}, view {viewX},{viewY} > {game.Var_d4cc_MapViewX},{game.Var_d75e_MapViewY}, unit {firstUnitID} > {game.OrdersUnitID}");
			Console.WriteLine($"         first picture after {first} ms, {page.UnitText}, {page.PlayerText}");

			int[] GetScreen() { lock (OpenCiv1Game.KeyboardAndMouseLock) { GBitmap screen = game.Graphics.Screens.GetValueByKey(0); return screen.Pixels.Select(color => (int)(screen.Palette[color].ToUInt32() | 0xff000000)).ToArray(); } }

			// The same cells as in the picture of the game, without the blinking unit and the names of cities
			void Compare()
			{
				int[] screen = GetScreen();
				HashSet<GPoint> skip = new() { data.Players[playerID].Units[game.OrdersUnitID & 127].Position };

				foreach ((GPoint cell, _, _) in page.Cities)
				{
					for (int i = -3; i <= 5; i++) skip.Add(new GPoint((cell.X + i + 80) % 80, cell.Y + 1));
				}

				int same = 0, different = 0, hidden = 0;

				for (int i = 0; i < 15 * 12; i++)
				{
					GPoint cell = new((game.Var_d4cc_MapViewX + (i % 15)) % 80, game.Var_d75e_MapViewY + (i / 15));

					if (skip.Contains(cell))
						continue;

					bool equal = true;

					for (int j = 0; j < 256 && equal; j++)
					{
						equal = pixels[(((cell.Y * 16) + (j / 16)) * 1280) + (cell.X * 16) + (j % 16)] == screen[((8 + ((i / 15) * 16) + (j / 16)) * 320) + 80 + ((i % 15) * 16) + (j % 16)];
					}

					if (equal) same++; else different++;
					if ((data.MapVisibility[cell.X, cell.Y] & (1 << playerID)) == 0) hidden++;
				}

				Console.WriteLine($"         {same} cells are the same, {different} different, {hidden} unknown");
				Expect(different <= 2 && same > 80, "The picture is different from the game");
			}

			Compare();

			// Unknown cells are black
			foreach (GPoint cell in EditorDocument.AllCells().Where(cell => (data.MapVisibility[cell.X, cell.Y] & (1 << playerID)) == 0))
			{
				Expect(pixels[((cell.Y * 16 + 5) * 1280) + (cell.X * 16) + 5] == unchecked((int)0xff000000), "An unknown cell is visible");
			}

			// Holding the finger on the next cell moves the unit, and only a few cells are drawn again
			Unit unit = data.Players[playerID].Units[game.OrdersUnitID];
			GPoint from = unit.Position;
			GPoint to = Enumerable.Range(1, 8).Select(i => new GPoint(from.X + game.MoveDirections[i].X, from.Y + game.MoveDirections[i].Y))
				.First(cell => game.MapManagement.GetTerrainType(cell.X, cell.Y) != TerrainTypeEnum.Water && game.MapManagement.GetCellActiveUnitID(cell.X, cell.Y) == -1 &&
					!game.MapManagement.GetVisibleTerrainImprovements(cell.X, cell.Y).HasFlag(TerrainImprovementFlagsEnum.City));
			game.WorldMap.Touch(to, true);
			running.Wait(() => unit.Position == to, "The unit doesn't move");
			page = WaitForPage();
			running.WaitForOrders();
			Expect(changes != null && changes.Count is > 0 and < 400 && changes.Contains(from) && changes.Contains(to), $"{changes?.Count ?? -1} cells were drawn again");

			// A city far outside of the picture opens
			City city = data.Cities.Where(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == playerID).MaxBy(city => game.MapManagement.GetDistance(city.Position, from))!;
			running.OpenWith(() => game.WorldMap.Touch(city.Position, false));
			running.SavePicture("city from the map");
			running.Press(0x1b);
			running.WaitForOrders();
			page = WaitForPage();
			Compare();

			// Go to: the order first, then a touch far away
			Unit traveler = data.Players[playerID].Units[game.OrdersUnitID];
			GPoint start = traveler.Position;
			GPoint goal = data.Cities.First(other => other.Status != CityStatusEnum.Invalid && other.PlayerID == playerID && other.Position != start &&
				game.MapManagement.GetGroupID(other.Position.X, other.Position.Y) == game.MapManagement.GetGroupID(start.X, start.Y) && game.MapManagement.GetDistance(other.Position, start) > 2).Position;
			running.Press('g');
			Thread.Sleep(500);
			game.WorldMap.Touch(goal, false);
			running.Wait(() => traveler.GoToDestination == goal || traveler.Position != start, "The unit doesn't go there");

			running.WaitForOrders();
			game.WorldMap.Active = false;
			EndTurn(running);
			Expect(game.WorldMap.Take((_, _, _) => { }) == null, "It's still drawn");
		}

		/// <summary>
		/// Disorder is announced one turn before
		/// </summary>
		private static void TestDisorder()
		{
			Scenario scenario = Scenario.All.OfType<RomeScenario>().Single();
			EditorDocument document = scenario.Create(GetPlayers(scenario.Nations[0].NationalityID), 4);
			int playerID = document.HumanPlayerID;

			foreach (City city in document.GetCities(playerID).Take(4).ToArray())
			{
				document.SetCitySize(city.ID, 9);
			}

			(byte[] save, GBitmap map) = document.CreateStartupGame();

			try
			{
				EnhancementSettings.SetAll(true);
				Console.WriteLine($"         {PlayTurns(save, map, 6, true).Info}");
			}
			finally
			{
				EnhancementSettings.SetAll(false);
			}
		}
	}
}
