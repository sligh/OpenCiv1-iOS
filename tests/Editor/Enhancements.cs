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

			public RunningGame(EditorDocument document)
			{
				OpenCiv1.UI.EditBox.AcceptDefault = true;
				this.Game = new(null!) { StartupGame = document.CreateStartupGame() };
				this.Game.GlobalPreferences.Debug.FastMode = true;
				this.thread = new(() =>
				{
					try { this.Game.Start(); }
					catch (Exception e) { this.error = e; }
				}, 16 * 1024 * 1024) { IsBackground = true };
				this.thread.Start();
				WaitForOrders(0x20, 0xd);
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
				running.Game.BattleEnded = battles.Add;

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
				Expect(battles[0] == (defender.UnitType == UnitTypeEnum.None) && battles[0] != (attacker.UnitType == UnitTypeEnum.None), "The wrong result was reported");
			}
			finally
			{
				EnhancementSettings.SetAll(false);
			}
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
