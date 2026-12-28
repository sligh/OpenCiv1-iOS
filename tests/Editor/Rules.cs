using OpenCiv1.Editor;
using OpenCiv1.Enhancements;
using OpenCiv1.Graphics;
using OpenCiv1.Scenarios;
using System.Text;

namespace OpenCiv1.Tests
{
	public static partial class Program
	{
		private static EditorDocument CreateRome(int difficulty = 2)
		{
			Scenario scenario = Scenario.All.OfType<RomeScenario>().Single();

			return scenario.Create(GetPlayers(scenario.Nations[0].NationalityID), difficulty);
		}

		private static int FirstEnemy(EditorDocument document) => Enumerable.Range(1, 7).First(id => id != document.HumanPlayerID && document.IsActive(id));

		/// <summary>
		/// The part of a saved game the original doesn't have
		/// </summary>
		private static void TestSaveExtension()
		{
			EditorDocument document = CreateRome();
			OpenCiv1Game game = document.Game;
			byte[] original = WriteGame(game);
			Expect(original.Length == EditorFiles.SaveLength, "An original game has a different length");

			game.Rules = new GameRules { NoNuclearWeapons = true, TurnLimit = 100, PeaceTurns = 20 }.StartAt(188);
			City[] cities = document.GetCities(document.HumanPlayerID).Take(2).ToArray();
			game.BuildQueues.Set(cities[0].ID, new[] { 3, -4, -3 });
			game.BuildQueues.Set(cities[1].ID, new[] { 1 });
			byte[] enhanced = WriteGame(game);

			Expect(enhanced.AsSpan(0, original.Length).SequenceEqual(original), "The original part has changed");
			Expect(EditorFiles.IsSaveLength(enhanced.Length), "The editor would refuse the length");

			OpenCiv1Game copy = CreateRome().Game;
			copy.LoadAndSave.ReadGameData(new MemoryStream(enhanced));
			Expect(copy.Rules is { NoNuclearWeapons: true, TurnLimit: 100, PeaceTurns: 20, StartTurn: 188 } && copy.Rules.GetEndTurn() == 288, "The rules are different");
			Expect(copy.BuildQueues.Get(cities[0].ID).SequenceEqual(new[] { 3, -4, -3 }) && copy.BuildQueues.Get(cities[1].ID).Count == 1, "The queues are different");
			Expect(WriteGame(copy).AsSpan().SequenceEqual(enhanced), "The game is written differently");

			// Another owner, and another city with the same number
			copy.GameData.Cities[cities[1].ID].PlayerID = 0;
			Expect(copy.BuildQueues.Get(cities[1].ID).Count == 0 && copy.BuildQueues.GetAll().Count == 1, "The queue belongs to the wrong player");

			copy.LoadAndSave.ReadGameData(new MemoryStream(original));
			Expect(copy.Rules.IsOriginal() && copy.BuildQueues.GetAll().Count == 0, "An original game keeps the rules of the game before");

			byte[] WithBlock(string json, int extra = 0)
			{
				byte[] data = Encoding.UTF8.GetBytes(json);
				return original.Concat(Encoding.ASCII.GetBytes("OCIVEXT1")).Concat(BitConverter.GetBytes(data.Length + extra)).Concat(data).ToArray();
			}

			void Refused(byte[] file, string text)
			{
				try { copy.LoadAndSave.ReadGameData(new MemoryStream(file)); }
				catch (InvalidDataException) { return; }

				throw new Exception($"Accepted: {text}");
			}

			Refused(enhanced[..^5], "an incomplete file");
			Refused(WithBlock("{ damaged"), "damaged rules");
			Refused(WithBlock("null"), "no rules");
			Refused(WithBlock("{}", 7), "a wrong length");
			Refused(WithBlock("{}", -900000), "a negative length");
			Refused(WithBlock("{\"Version\":2}"), "a newer version");
			Refused(WithBlock("{\"Rules\":{\"TurnLimit\":-5}}"), "a negative limit");

			copy.LoadAndSave.ReadGameData(new MemoryStream(WithBlock("{\"Queues\":[null,{\"CityID\":500,\"Items\":[1]},{\"CityID\":1,\"Items\":null},{\"CityID\":" + cities[0].ID + ",\"PlayerID\":" + cities[0].PlayerID +
				",\"X\":" + cities[0].Position.X + ",\"Y\":" + cities[0].Position.Y + ",\"Items\":[99,-200,2]}]}")));
			Expect(copy.BuildQueues.GetAll().Count == 1 && copy.BuildQueues.Get(cities[0].ID).SequenceEqual(new[] { 2 }), "Wrong queues weren't removed");
			copy.LoadAndSave.ReadGameData(new MemoryStream(original.Concat(new byte[] { 1, 2, 3 }).ToArray()));

			// Files, shared files and the undo function of the editor
			game.LoadAndSave.SaveGameData("CIVIL3.SVE");
			EditorFile file = EditorFiles.ListSaves().Single(item => item.Path.EndsWith("CIVIL3.MAP"));
			Expect(file.Details.Contains("turn"), $"The list shows: {file.Details}");
			EditorDocument opened = EditorDocument.Open(file);
			Expect(opened.Game.Rules.TurnLimit == 100 && !opened.Modified, "The editor lost the rules");
			opened.SetCitySize(cities[0].ID, 7);
			opened.Save(file);
			Expect(EditorDocument.Open(file).Game.Rules.PeaceTurns == 20, "The editor saved without the rules");
			SharedFile shared = SharedFile.Read(SharedFile.Create(file).Write());
			Expect(shared.OpenDocument().Game.Rules.NoNuclearWeapons, "Sharing has lost the rules");
			File.Delete(file.Path);
			File.Delete(EditorFiles.GetSavePath(file.Path));

			GameRules rules = new() { PeaceTurns = 40 };
			rules.SaveForNewGames();
			Expect(GameRules.LoadForNewGames().PeaceTurns == 40, "The rules for new games weren't stored");
			File.WriteAllText(Path.Combine(WorkFolder, "Rules.json"), "[1]");
			Expect(GameRules.LoadForNewGames().IsOriginal(), "Damaged rules are a problem");
			File.Delete(Path.Combine(WorkFolder, "Rules.json"));
		}

		private static void EndTurn(RunningGame running)
		{
			int turn = running.Game.GameData.TurnCount;
			DateTime next = DateTime.Now;

			running.Wait(() =>
			{
				if (running.Game.GameData.TurnCount > turn && running.Game.OrdersUnitID >= 0)
					return true;

				if (DateTime.Now > next && running.Game.Keys.Count == 0)
				{
					next = DateTime.Now.AddMilliseconds(60);
					// Space ends the turn of a unit and closes messages, Enter takes the first choice
					running.Press((running.Game.OrdersUnitID >= 0) ? 0x20 : (DateTime.Now.Millisecond < 500) ? 0xd : 0x1b);
				}

				return false;
			}, "The turn doesn't end");
		}

		private static void TestBuildQueue()
		{
			EditorDocument document = CreateRome();
			int playerID = document.HumanPlayerID;
			City city = document.GetCities(playerID).OrderByDescending(item => item.ActualSize).First();
			int cityID = city.ID;

			document.SetProduction(cityID, (int)UnitTypeEnum.Militia);
			EnhancementSettings.SetAll(false);

			try
			{
				EnhancementSettings.Set(Enhancement.BuildQueue, true);
				using RunningGame running = new(document);
				OpenCiv1Game game = running.Game;
				City running1 = game.GameData.Cities[cityID];

				QueuePage GetPage(int[]? items)
				{
					game.Assistant.RequestQueue(cityID, items);
					running.Wait(() => game.Assistant.Queue != null, "The page isn't calculated");
					return game.Assistant.Queue!;
				}

				byte[] before = WriteGame(game);
				QueuePage page = GetPage(null);
				Expect(page.Items.Count == 0 && page.Current.ID == (int)UnitTypeEnum.Militia && page.Choices.Count > 5, "The page is wrong");
				Expect(WriteGame(game).AsSpan().SequenceEqual(before), "Looking at the queue has changed the game");
				Console.WriteLine($"         {page.CityName}: {string.Join(", ", page.Choices.Select(item => $"{item.Name} {item.Turns}"))}");

				int[] improvements = page.Choices.Where(item => item.ID is < -1 and >= -21).Select(item => item.ID).Take(2).ToArray();
				Expect(improvements.Length == 2, "There is nothing to test with");
				// The Manhattan Project isn't possible yet and has to be skipped
				int[] wanted = { improvements[0], -41, improvements[1], (int)UnitTypeEnum.Settler };
				page = GetPage(wanted);
				Expect(page.Items.Select(item => item.ID).SequenceEqual(wanted), "The queue wasn't stored");
				Expect(!page.Choices.Any(item => improvements.Contains(item.ID)), "An improvement can be built twice");

				List<int> built = new() { running1.CurrentProductionID };

				for (int i = 0; i < 4; i++)
				{
					running1.ShieldsCount = 990;
					EndTurn(running);
					built.Add(running1.CurrentProductionID);
				}

				Console.WriteLine($"         {string.Join(", ", built)}");
				Expect(built.SequenceEqual(new[] { (int)UnitTypeEnum.Militia, improvements[0], improvements[1], (int)UnitTypeEnum.Settler, (int)UnitTypeEnum.Settler }), "The city builds something else");
				Expect(improvements.All(id => running1.HasImprovement(City.BitToImprovementEnum(-id - 1))), "An improvement is missing");
				Expect(game.BuildQueues.Get(cityID).Count == 0, "The queue isn't empty");
				short[] inProduction = game.GameData.Players[playerID].UnitsInProduction;
				Expect(inProduction[(int)UnitTypeEnum.Settler] >= 1, "The number of units in production is wrong");
			}
			finally
			{
				EnhancementSettings.SetAll(false);
			}
		}

		private static void TestNoNuclearWeapons()
		{
			Scenario scenario = Scenario.All.MaxBy(item => item.Create(GetPlayers(item.Nations[0].NationalityID), 2).Game.GameData.Year)!;
			EditorDocument document = scenario.Create(GetPlayers(scenario.Nations[0].NationalityID), 2);
			OpenCiv1Game game = document.Game;
			int playerID = document.HumanPlayerID;
			int cityID = document.GetCities(playerID).First().ID;

			foreach (TechnologyAdvanceEnum technology in new[] { TechnologyAdvanceEnum.NuclearFission, TechnologyAdvanceEnum.Rocketry })
			{
				document.SetTechnology(playerID, technology, true);
			}

			short oldCity = game.GameData.WonderCityID[17];
			int manhattan = -(Limits.Improvements + (int)WonderEnum.ManhattanProject);

			foreach (bool built in new[] { false, true })
			{
				game.GameData.WonderCityID[17] = (short)(built ? cityID : -1);
				game.Rules = new();
				int[] original = game.CityWorker.GetProductionChoices(playerID, cityID);
				game.Rules = new() { NoNuclearWeapons = true };
				int[] peaceful = game.CityWorker.GetProductionChoices(playerID, cityID);

				Expect(original.Contains(built ? (int)UnitTypeEnum.Nuclear : manhattan), "The original game has no nuclear weapons");
				Expect(peaceful.SequenceEqual(original.Where(item => item != (int)UnitTypeEnum.Nuclear && item != manhattan)), "The rule changes something else");
			}

			game.GameData.WonderCityID[17] = oldCity;
		}

		private static void TestPeace()
		{
			foreach (int peace in new[] { 20, 0 })
			{
				EditorDocument document = CreateRome();
				int playerID = document.HumanPlayerID, enemyID = FirstEnemy(document);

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
				document.Game.Rules = new GameRules { PeaceTurns = peace }.StartAt(document.Game.GameData.TurnCount);

				using RunningGame running = new(document);
				GameData data = running.Game.GameData;
				int battles = 0;
				running.Game.BattleEnded = _ => battles++;
				Expect(running.Game.OrdersUnitID == attackerID && running.Game.Rules.PeaceTurns == peace, "The test game is wrong");

				if (peace > 0)
				{
					running.OpenWith(() => running.Press(0x4d00));
					running.SavePicture("peace");
					running.Press(0xd);
					running.WaitForOrders();
					Expect(battles == 0 && data.Players[playerID].Units[attackerID].Position == from && data.Players[enemyID].Units[defenderID].UnitType == UnitTypeEnum.Militia, "The rule was ignored");

					// Also the computer players
					int sizes = data.Cities.Count(city => city.Status != CityStatusEnum.Invalid);
					int[] owners = data.Cities.Select(city => (int)city.PlayerID).ToArray();

					for (int i = 0; i < 5; i++)
					{
						EndTurn(running);
					}

					Expect(battles == 0 && Enumerable.Range(0, 128).All(id => owners[id] <= 0 || data.Cities[id].Status == CityStatusEnum.Invalid || data.Cities[id].PlayerID == owners[id]), "A city was captured");
				}
				else
				{
					running.Press(0x4d00);
					running.Wait(() => battles == 1, "There was no battle without the rule");
				}
			}
		}

		private static void TestTurnLimit()
		{
			EditorDocument document = CreateRome();
			int start = document.Game.GameData.TurnCount;

			document.Game.Rules = new GameRules { TurnLimit = 3 }.StartAt(start);
			File.Delete(Path.Combine(WorkFolder, "Statistics.json"));
			EnhancementSettings.Set(Enhancement.Statistics, true);

			using RunningGame running = new(document);
			EndTurn(running);
			EndTurn(running);
			Expect(running.Game.GameData.TurnCount == start + 2 && running.Game.Var_dc48_GameEndType == 0, "The game ended too early");

			DateTime next = DateTime.Now;
			bool ended = false, last = false;

			running.Wait(() =>
			{
				if (running.Game.GameData.TurnCount == start + 3 && !last)
				{
					last = true;
					Thread.Sleep(600);
					running.SavePicture("turn limit");
				}

				ended |= running.Game.Var_dc48_GameEndType != 0;

				if (DateTime.Now > next && running.Game.Keys.Count == 0)
				{
					next = DateTime.Now.AddMilliseconds(100);
					running.Press((running.Game.OrdersUnitID >= 0) ? 0x20 : (DateTime.Now.Millisecond < 500) ? 0xd : 0x1b);
				}

				// The player can continue after the end, then the limit doesn't count any more
				return ended || running.Game.GameData.TurnCount > start + 4;
			}, "The game doesn't end");
			Console.WriteLine($"         {(ended ? "ended" : "continued")} in turn {running.Game.GameData.TurnCount - start}");
			Expect(last, "The last turn is missing");
			EnhancementSettings.Set(Enhancement.Statistics, false);
			Expect(GameStatistics.Load() is { Count: 1 } games && games[0].Result == nameof(GameResult.TimeOver) && games[0].Score > 0 && games[0].HouseRules, "The end of the game isn't in the statistics");
		}
	}
}
