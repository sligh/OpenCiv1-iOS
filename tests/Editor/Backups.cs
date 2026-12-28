using OpenCiv1.Editor;
using OpenCiv1.Enhancements;
using OpenCiv1.Graphics;
using OpenCiv1.Scenarios;
using System.IO.Compression;
using System.Text;

namespace OpenCiv1.Tests
{
	public static partial class Program
	{
		private sealed class TestBackupFolder : IBackupFolder
		{
			public string Path = "";
			public bool Available = true;

			public Task<(string Name, string Reference)?> ChooseAsync() => Task.FromResult<(string, string)?>(("iCloud", "reference"));

			public void Access(string reference, Action<string> action)
			{
				Expect(reference == "reference", "Another folder");

				if (!this.Available)
					throw new IOException("The folder is gone.");

				action(this.Path);
			}
		}

		private const string BackupName = Limits.Expanded ? "Civilization Expanded" : "Civilization";

		private static void TestBackup()
		{
			string folder = Path.Combine(WorkFolder, "Backup target"), civFolder = Path.Combine(WorkFolder, "Civ1");
			string online = Path.Combine(WorkFolder, "Multiplayer", "abc");
			string plans = Path.Combine(WorkFolder, "Plans.json"), save = Path.Combine(civFolder, "CIVIL0.SVE"), map = Path.Combine(civFolder, "CIVIL0.MAP");
			string password = Path.Combine(WorkFolder, "Multiplayer", "password.txt");
			string text = Path.Combine(civFolder, "HELP.TXT");

			// The other tests use the same folder
			Dictionary<string, byte[]?> original = new[] { plans, save, map }.ToDictionary(path => path, path => File.Exists(path) ? File.ReadAllBytes(path) : null);

			Directory.CreateDirectory(folder);
			Directory.CreateDirectory(online);
			File.WriteAllText(Path.Combine(online, "entry.json"), "old");
			File.WriteAllText(password, "secret");
			File.WriteAllText(plans, "[]");
			File.WriteAllBytes(save, new byte[EditorFiles.SaveLength]);
			File.WriteAllBytes(map, new byte[] { 1, 2, 3 });
			File.WriteAllText(Path.Combine(folder, "Holiday.zip"), "mine");
			File.WriteAllText(Path.Combine(folder, BackupName + " iPad ffff 2020-01-01 000000.zip"), "other device");

			try
			{
				TestBackupFolder target = new() { Path = folder };
				AutoBackup.Folder = target;
				AutoBackup.DeviceName = "iPad";
				Expect(!AutoBackup.Run(true) && Directory.GetFiles(folder).Length == 2, "A backup was made without a folder");
				Expect(AutoBackup.ChooseFolderAsync().Result && AutoBackup.FolderName == "iCloud", "The folder isn't stored");
				Expect(AutoBackup.Run() && !AutoBackup.Run() && AutoBackup.LastError == "", "Not one backup for the same files");

				string first = Directory.GetFiles(folder).Single(path => Path.GetFileName(path).StartsWith(BackupName + " iPad ") && !path.Contains("ffff"));
				byte[] data = File.ReadAllBytes(first);

				// Nothing from the original game
				using (ZipArchive archive = new(new MemoryStream(data)))
				{
					foreach (ZipArchiveEntry entry in archive.Entries)
					{
						Expect(!entry.FullName.Contains("password"), "The password is in the backup");
						Expect(!entry.FullName.StartsWith("Game/") || entry.FullName == "Game/FAME.DTA" || entry.FullName.StartsWith("Game/CIVIL"), $"{entry.FullName} is in the backup");
						Expect(!entry.FullName.EndsWith(".EXE") && !entry.FullName.EndsWith(".PIC") && !entry.FullName.EndsWith(".TXT"), $"{entry.FullName} is in the backup");
					}
				}

				// The files change, only the newest ten are kept and nothing else is deleted
				for (int i = 0; i < 12; i++)
				{
					File.WriteAllText(plans, $"[] {new string(' ', i)}");
					File.Move(Directory.GetFiles(folder).Where(path => Path.GetFileName(path).StartsWith(BackupName + " iPad ") && !path.Contains("ffff")).Max()!,
						Path.Combine(folder, Path.GetFileName(first).Substring(0, (BackupName + " iPad 0000 ").Length) + $"2025-01-{i + 1:00} 120000.zip"), true);
					Expect(AutoBackup.Run(), "A change isn't backed up");
				}

				string[] names = Directory.GetFiles(folder).Select(path => Path.GetFileName(path)!).ToArray();
				Expect(names.Length == AutoBackup.BackupCount + 2 && names.Contains("Holiday.zip") && names.Any(name => name.Contains("ffff")), $"Wrong files: {string.Join(", ", names)}");
				Expect(!names.Any(name => name.Contains("2025-01-01")) && names.Any(name => name.Contains("2025-01-12")), "The wrong ones were deleted");

				target.Available = false;
				Expect(!AutoBackup.Run(true) && AutoBackup.LastError == "The folder is gone.", "The error isn't shown");

				// Restore
				File.WriteAllBytes(save, new byte[EditorFiles.SaveLength + 1]);
				File.Delete(map);
				File.WriteAllText(Path.Combine(online, "entry.json"), "newer");
				byte[] help = File.ReadAllBytes(text);
				GameBackup backup = GameBackup.Read(data);
				Expect(backup.GameCount >= 1 && backup.OnlineGameCount >= 1, "The content is wrong");
				AutoBackup.Restore(backup);
				Expect(new FileInfo(save).Length == EditorFiles.SaveLength && File.ReadAllBytes(map).Length == 3 && File.ReadAllText(plans) == "[]", "The files aren't back");
				Expect(File.ReadAllText(Path.Combine(online, "entry.json")) == "newer", "A newer online game was replaced");
				Expect(File.ReadAllBytes(text).AsSpan().SequenceEqual(help), "A game file was changed");
				string safety = Directory.GetFiles(Path.Combine(WorkFolder, "Backups"), "Before restore *.zip").Max()!;
				GameBackup.Read(File.ReadAllBytes(safety)).Restore();
				Expect(new FileInfo(save).Length == EditorFiles.SaveLength + 1, "The games from before are lost");

				// On an empty device the online games come back, too
				Directory.Delete(online, true);
				backup.Restore();
				Expect(File.ReadAllText(Path.Combine(online, "entry.json")) == "old", "The online game isn't back");

				// Files from somewhere else
				string outside = Path.Combine(Path.GetTempPath(), "outside.txt");
				File.Delete(outside);
				const string BackupInfo = Limits.Expanded ? "{\"Expanded\":true}" : "{}";
				byte[] Zip(params (string Name, string Text)[] files)
				{
					MemoryStream stream = new();
					using (ZipArchive archive = new(stream, ZipArchiveMode.Create, true))
					{
						foreach ((string name, string content) in files) { using Stream entry = archive.CreateEntry(name).Open(); entry.Write(Encoding.UTF8.GetBytes(content)); }
					}
					return stream.ToArray();
				}
				GameBackup bad = GameBackup.Read(Zip(("Backup.json", BackupInfo), ("../outside.txt", "x"), ("Maps/../../outside.txt", "x"), ("Maps/../Plans.json", "x"), ("Game/HELP.TXT", "x"), ("Game/../Plans.json", "x"), ("/tmp/outside.txt", "x"), ("Backup2.json", "x"), ("Maps\\..\\x", "x")));
				Expect(bad.IsEmpty, "A file outside of the folders is accepted");
				ExpectMessage(() => GameBackup.Read(Zip(("Info.json", "{}"))), "damaged");
				ExpectMessage(() => GameBackup.Read(Zip(("Backup.json", "{\"Version\":2}"))), "newer");
				ExpectMessage(() => GameBackup.Read(Zip(("Backup.json", BackupInfo), ("Game/CIVIL0.SVE", "short"))), "damaged");
				ExpectMessage(() => GameBackup.Read(new byte[] { 1, 2, 3 }), "damaged");
				ExpectMessage(() => GameBackup.Read(Zip(("Backup.json", Limits.Expanded ? "{}" : "{\"Expanded\":true}"))), Limits.Expanded ? "original game" : "Civilization Expanded");

				AutoBackup.Stop();
				Expect(AutoBackup.FolderName == "" && !AutoBackup.Run(true), "It doesn't stop");
			}
			finally
			{
				AutoBackup.Folder = null;
				Directory.Delete(folder, true);
				File.Delete(password);

				if (Directory.Exists(online)) Directory.Delete(online, true);

				foreach ((string path, byte[]? content) in original)
				{
					if (content == null) File.Delete(path); else File.WriteAllBytes(path, content);
				}
			}
		}

		private static void ExpectMessage(Action action, string text)
		{
			try
			{
				action();
			}
			catch (EditorException e)
			{
				Expect(e.Message.Contains(text), $"Wrong message: {e.Message}");
				return;
			}

			Expect(false, $"There is no error with '{text}'");
		}

		/// <summary>
		/// The page was never shown, and the hall of fame got no score
		/// </summary>
		private static void TestScorePage()
		{
			using RunningGame running = new(CreateRome());
			GameData data = running.Game.GameData;
			// F9 opens it
			byte[] map = GetScreen();
			byte[] GetScreen() { lock (OpenCiv1Game.KeyboardAndMouseLock) { return running.Game.Graphics.Screens.GetValueByKey(0).Pixels.ToArray(); } }

			running.OpenWith(() => running.Press(0x4300));
			running.SavePicture("score");
			Expect(GetScreen().Zip(map).Count(pair => pair.First != pair.Second) > 20000, "The page isn't visible");
			Expect(running.Game.Var_aa_Screen0_Rectangle.ScreenID == 0, "The game draws on another screen");
			Expect(data.Players[data.HumanPlayerID].TotalPlayerScore > 0, "There is no score");
			running.Press(0x20);
			running.WaitForOrders();
			EndTurn(running);
		}

		private static void TestGuide()
		{
			Scenario scenario = Scenario.All.First(item => item.Name == "Dawn of Civilization");
			EditorDocument document = scenario.Create(GetPlayers(scenario.Nations[0].NationalityID), 1);
			OpenCiv1Game game = document.Game;
			GameData data = game.GameData;
			int playerID = data.HumanPlayerID, settlerID = Array.FindIndex(data.Players[playerID].Units, unit => unit.UnitType == UnitTypeEnum.Settler);

			data.TurnCount = 1;
			Expect(Guide.GetTip(game, playerID, settlerID) == null, "There is a tip although it's off");
			EnhancementSettings.Set(Enhancement.Guide, true);

			try
			{
				byte[] before = WriteGame(game);

				if (data.Cities.All(city => city.Status == CityStatusEnum.Invalid || city.PlayerID != playerID))
				{
					Expect(Guide.GetTip(game, playerID, settlerID)?.ID == "FirstCity", "The first tip is missing");
				}

				EditorDocument rome = CreateRome();
				GameData romeData = rome.Game.GameData;
				int legionID = Array.FindIndex(romeData.Players[playerID].Units, unit => unit.UnitType == UnitTypeEnum.Legion);
				Expect(Guide.GetTip(rome.Game, romeData.HumanPlayerID, legionID) == null, "There are tips in a late game");
				romeData.TurnCount = 30;
				byte[] romeBefore = WriteGame(rome.Game);

				// Each tip appears once
				List<string> tips = new();

				while (Guide.GetTip(rome.Game, romeData.HumanPlayerID, legionID) is GuideTip tip)
				{
					Expect(!tips.Contains(tip.ID) && tip.Text.Length is > 20 and < 230, $"The tip {tip.ID} comes again or is too long");
					tips.Add(tip.ID);
					Guide.Hide(tip.ID);
				}

				Console.WriteLine($"         {string.Join(", ", tips)}");
				Expect(tips.Contains("Research") && tips.Contains("Save") && tips.Count >= 5, "Tips are missing");
				Expect(before.AsSpan().SequenceEqual(WriteGame(game)) && romeBefore.AsSpan().SequenceEqual(WriteGame(rome.Game)), "The guide changes the game");
				EnhancementSettings.Set(Enhancement.Guide, true);
				Expect(Guide.GetTip(rome.Game, romeData.HumanPlayerID, legionID)?.ID == tips[0], "The guide doesn't start again");
			}
			finally
			{
				EnhancementSettings.Set(Enhancement.Guide, false);
				File.Delete(Path.Combine(WorkFolder, "Guide.json"));
			}
		}

		private static void TestOpenCity()
		{
			using RunningGame running = new(CreateRome());
			GameData data = running.Game.GameData;
			int cityID = Array.FindIndex(data.Cities, city => city.Status != CityStatusEnum.Invalid && city.PlayerID == data.HumanPlayerID);

			Expect(running.Game.OpenCityID == -1, "A city is open");
			running.OpenWith(() => running.Game.Assistant.OpenCity(cityID));
			Expect(running.Game.OpenCityID == cityID, "The open city isn't known");
			running.Press(0x1b);
			running.WaitForOrders();
			Expect(running.Game.OpenCityID == -1, "The city is still open");
		}

		private static void TestRulesInName()
		{
			foreach (string name in new[] { "Random", "Earth", "My map [2]", "Island []", new string('x', 60) })
			{
				string text = new GameRules().AddTo(name);
				Expect(GameRules.IsExpanded(text) == Limits.Expanded && !GameRules.IsExpanded(name) && (Limits.Expanded || text == name) && GameRules.Split(text).Rules.IsOriginal() && name.StartsWith(GameRules.Split(text).MapName) && (name.Length > 50 || GameRules.Split(text).MapName == name), $"'{name}' was changed");
			}

			foreach (string name in Scenario.All.Select(scenario => scenario.MapName).Append(new string('x', 60)).Append("My map [N]"))
			{
				GameRules rules = new() { NoNuclearWeapons = true, TurnLimit = 1000, PeaceTurns = 1000, SmartOpponents = true, Teams = TeamRule.TwoTeams };
				string text = rules.AddTo(name);
				(string mapName, GameRules result) = GameRules.Split(text);
				Expect(text.Length <= 60 && name.StartsWith(mapName) && (name.Length > 42 || mapName == name) && result.NoNuclearWeapons && result.SmartOpponents && result.Teams == TeamRule.TwoTeams && result.TurnLimit == 1000 && result.PeaceTurns == 1000, $"'{text}' is wrong");
			}

			(_, GameRules one) = GameRules.Split(new GameRules { PeaceTurns = 20 }.AddTo("Earth"));
			Expect(!one.NoNuclearWeapons && !one.SmartOpponents && one.TurnLimit == 0 && one.PeaceTurns == 20, "One rule is wrong");
		}

		private static void TestAutoSettlers()
		{
			EnhancementSettings.Set(Enhancement.AutoSettlers, true);

			try
			{
				EditorDocument document = CreateRome();
				int playerID = document.HumanPlayerID;

				foreach (int other in Enumerable.Range(1, 7).Where(id => id != playerID && document.IsActive(id)))
				{
					document.SetRelation(playerID, other, true, true);
				}

				GPoint home = document.GetCities(playerID).MaxBy(city => city.ActualSize)!.Position;

				for (int i = 0; i < 2; i++)
				{
					document.AddUnit(playerID, UnitTypeEnum.Settler, home, false);
				}

				document.RestoreMoves(playerID);
				OpenCiv1Game first = document.Game;
				first.Rules = new();
				int[] settlers = Enumerable.Range(0, 128).Where(id => first.GameData.Players[playerID].Units[id].UnitType == UnitTypeEnum.Settler).ToArray();
				string Improvements(OpenCiv1Game game) => string.Join(", ", new[] { TerrainImprovementFlagsEnum.Irrigation, TerrainImprovementFlagsEnum.Mines, TerrainImprovementFlagsEnum.Road }
					.Select(kind => $"{kind} {EditorDocument.AllCells().Count(cell => game.MapManagement.GetVisibleTerrainImprovements(cell.X, cell.Y).HasFlag(kind))}"));
				int Count(OpenCiv1Game game, GPoint cell) => System.Numerics.BitOperations.PopCount((uint)(game.MapManagement.GetVisibleTerrainImprovements(cell.X, cell.Y) &
					(TerrainImprovementFlagsEnum.Irrigation | TerrainImprovementFlagsEnum.Mines | TerrainImprovementFlagsEnum.Road)));
				Dictionary<GPoint, int> fields = new();

				// The number of the unit is stored with the game, damaged ones are ignored
				first.AutoSettlers.Start(playerID, settlers[0]);
				byte[] file = WriteGame(first);
				Expect(file.Length > EditorFiles.SaveLength && first.AutoSettlers.GetAll().SequenceEqual(new[] { (playerID * 128) + settlers[0] }), "It isn't stored");
				first.AutoSettlers.SetAll(new() { -5, 99999, playerID * 128 + 127, (playerID * 128) + settlers[0] });
				Expect(first.AutoSettlers.GetAll().Count == 1, "A damaged number is accepted");
				first.AutoSettlers.Stop(playerID, settlers[0]);
				Expect(WriteGame(first).Length == EditorFiles.SaveLength, "The format of the original has changed");

				// Nobody defends the settlers here
				first.Rules = new GameRules { PeaceTurns = 60 }.StartAt(first.GameData.TurnCount);

				using RunningGame running = new(document);
				OpenCiv1Game game = running.Game;
				GameData data = game.GameData;
				int asked = 0, dangers = 0, started = 0, turn = data.TurnCount;
				Console.WriteLine($"         turn {turn}: {Improvements(game)}");
				DateTime next = DateTime.Now, end = DateTime.Now.AddSeconds(100);

				int shown = -1;

				while (data.TurnCount < turn + 20)
				{
					if (shown != data.TurnCount)
					{
						shown = data.TurnCount;
						end = DateTime.Now.AddSeconds(30);
					}
					if (DateTime.Now >= end) running.SavePicture("hanging");

					Expect(DateTime.Now < end, $"The game hangs in turn {data.TurnCount - turn}, unit {game.OrdersUnitID}");
					Thread.Sleep(5);

					foreach (Unit unit in data.Players[playerID].Units.Where(unit => unit.UnitType == UnitTypeEnum.Settler && (unit.Status & (UnitStatusEnum.SettlerBuildIrrigation | UnitStatusEnum.SettlerBuildMineOrForest | UnitStatusEnum.SettlerBuildRoadOrRail)) != UnitStatusEnum.None))
					{
						fields.TryAdd(unit.Position, Count(game, unit.Position));
					}

					if (DateTime.Now < next || game.Keys.Count > 0)
						continue;

					next = DateTime.Now.AddMilliseconds(40);
					int unitID = game.OrdersUnitID;

					if (unitID is >= 0 and < 128 && data.Players[playerID].Units[unitID].UnitType == UnitTypeEnum.Settler)
					{
						// In danger the player decides, here they do nothing
						bool danger = game.AutoSettlers.IsInDanger(playerID, unitID);

						if (danger) { dangers++; } else if (started < settlers.Length) { started++; } else { asked++; }
						running.Press(danger ? 0x20 : AutoSettlers.Key);
						next = DateTime.Now.AddMilliseconds(150);
					}
					else
					{
						// The palace needs the numbers of a section and its kind
						running.Press((unitID >= 0) ? 0x20 : (DateTime.Now.Millisecond < 400) ? 0xd : (DateTime.Now.Millisecond < 600) ? 0x1b : (DateTime.Now.Millisecond < 800) ? '4' : '1');
					}
				}

				running.WaitForOrders(0xd);
				Console.WriteLine($"         turn {data.TurnCount}: {Improvements(game)}, {string.Join(", ", fields.Select(field => $"{field.Key.X},{field.Key.Y}: {field.Value} > {Count(game, field.Key)}"))}, asked {asked} times, {dangers} times in danger");
				running.SavePicture("automatic settlers");
				Expect(started >= 2 && asked <= 1 && fields.Count <= 12 && fields.Sum(field => Count(game, field.Key) - field.Value) >= 2, "The settlers don't work");
			}
			finally
			{
				EnhancementSettings.Set(Enhancement.AutoSettlers, false);
			}

			// Without the switch the key does nothing
			OpenCiv1Game original = CreateRome().Game;
			int id = Array.FindIndex(original.GameData.Players[original.GameData.HumanPlayerID].Units, unit => unit.UnitType == UnitTypeEnum.Settler);
			original.AutoSettlers.Start(original.GameData.HumanPlayerID, id);
			Expect(original.AutoSettlers.GetAll().Count == 0, "It works although it's off");
		}

		private static void TestCampaign()
		{
			string path = Path.Combine(WorkFolder, "Medals.json");

			File.Delete(path);

			for (int i = 0; i < Scenario.All.Count; i++)
			{
				Scenario scenario = Scenario.All[i];

				foreach (ScenarioNation nation in scenario.Nations)
				{
					GameData data = scenario.Create(GetPlayers(nation.NationalityID), 1).Game.GameData;
					Mission mission = Campaign.Create(scenario, data);
					int start = Mission.GetValue(data, data.HumanPlayerID, mission.Measure);
					int total = Enumerable.Range(1, 7).Sum(id => Mission.GetValue(data, id, mission.Measure));
					mission.Validate();

					if (nation == scenario.Nations[0] || nation == scenario.Nations[1])
					{
						Console.WriteLine($"         {scenario.Name}, {nation.Nation}: {start} of {total}, {mission.DescribeGoal()}, turn {data.TurnCount} to {mission.EndTurn}, {Mission.GetValue(data, data.HumanPlayerID, MissionMeasure.Points)} points");
					}

					Expect(mission.Levels[0] > start && mission.Check(data) == null, "The goal is reached at the start");
				}

				Expect(Campaign.IsOpen(i, MissionResults.Load()) == (i == 0), "The wrong scenario is open");
			}

			// The challenge depends only on the week
			HashSet<string> weeks = new();

			for (DateTime day = new(2026, 12, 21); day < new DateTime(2028, 2, 1); day = day.AddDays(1))
			{
				WeeklyChallenge challenge = WeeklyChallenge.Get(day), next = WeeklyChallenge.Get(day.AddDays(7));
				Expect(challenge == WeeklyChallenge.Get(day.AddHours(23)) && challenge.ID != next.ID && challenge.Scenario != next.Scenario && challenge.Difficulty is >= 1 and <= 3, $"The challenge of {day:d} is wrong");
				Expect(day.DayOfWeek == DayOfWeek.Sunday || challenge == WeeklyChallenge.Get(day.AddDays(1)), "It changes in the middle of the week");
				weeks.Add(challenge.ID);
			}

			Expect(weeks.Count == 59, $"{weeks.Count} weeks");

			// Two devices get the same game
			for (int i = 0; i < Scenario.All.Count * 3; i++)
			{
				WeeklyChallenge week = WeeklyChallenge.Get(new DateTime(2026, 12, 26).AddDays(i * 7));
				byte[] one = WriteGame(week.Create().Game), two = WriteGame(week.Create().Game);
				Console.WriteLine($"         {week.ID}: {week.Scenario.Name}, {week.Nation.Nation}, difficulty {week.Difficulty}");
				Expect(one.AsSpan().SequenceEqual(two), $"The challenge isn't the same for everybody, {string.Join(", ", Enumerable.Range(0, one.Length).Where(i => one[i] != two[i]).Take(20).Select(i => $"0x{i:x}: {one[i]} {two[i]}"))}");
			}

			// Medals
			GameData rome = CreateRome().Game.GameData;
			Mission goal = Campaign.Create(Scenario.All[3], rome);
			goal.Levels = new[] { 7, 8, 9 };
			Expect(goal.Check(rome)!.Contains("BRONZE") && goal.Check(rome) == null && goal.Medal == 1 && !goal.Ended, "There is no medal");
			rome.TurnCount = (short)goal.EndTurn;
			Expect(goal.Check(rome)!.Contains("over") && goal.Ended && goal.Check(rome) == null, "It doesn't end");
			Expect(MissionResults.GetMedal("Rome and Carthage") == 1 && Campaign.IsOpen(4, MissionResults.Load()), "The medal isn't stored");
			goal.Medal = 0;
			MissionResults.Add(goal, 3);
			Expect(MissionResults.GetMedal("Rome and Carthage") == 1, "A worse game replaces the medal");
			File.WriteAllText(path, "{\"x\":null");
			Expect(MissionResults.Load().Count == 0, "A damaged file is a problem");
			File.Delete(path);
		}

		private static void TestMissionGame()
		{
			EditorDocument document = CreateRome();
			Mission mission = Campaign.Create(Scenario.All[3], document.Game.GameData);

			mission.Levels = new[] { 1, 50, 60 };
			mission.EndTurn = document.Game.GameData.TurnCount + 2;
			document.Game.Mission = mission;

			using RunningGame running = new(document);
			Expect(running.Game.Mission is Mission stored && stored != mission && stored.EndTurn == mission.EndTurn && stored.Levels.SequenceEqual(mission.Levels), "The goal isn't stored with the game");
			EndTurn(running);
			Expect(running.Game.Mission!.Medal == 1 && !running.Game.Mission.Ended && MissionResults.GetMedal(mission.ID) == 1, "There is no medal in the game");
			EndTurn(running);
			Expect(running.Game.Mission.Ended, "The goal doesn't end");
			EndTurn(running);
			File.Delete(Path.Combine(WorkFolder, "Medals.json"));
		}

		private static void TestStatistics()
		{
			string path = Path.Combine(WorkFolder, "Statistics.json");

			File.Delete(path);
			OpenCiv1Game game = CreateRome().Game;
			GameStatistics.Add(game, GameResult.Retired);
			Expect(!File.Exists(path), "It's stored although it's off");

			EnhancementSettings.Set(Enhancement.Statistics, true);

			try
			{
				byte[] before = WriteGame(game);
				game.GameData.Players[game.GameData.HumanPlayerID].TotalPlayerScore = 400;
				GameStatistics.Add(game, GameResult.Conquest);
				game.GameData.Players[game.GameData.HumanPlayerID].TotalPlayerScore = 0;
				GameStatistics.Add(game, GameResult.Destroyed);
				Expect(before.AsSpan().SequenceEqual(WriteGame(game)), "The game was changed");
				List<FinishedGame> games = GameStatistics.Load();
				Expect(games.Count == 2 && games[0].IsVictory && !games[1].IsVictory && games[0].Cities > 0 && games[0].Nation == "Romans" && games[0].YearText == "260 BC", "The statistics are wrong");
				Expect(games[0].Rating == (400 * (game.GameData.DifficultyLevel + 1)) / 50, "The rating is wrong");
				File.WriteAllText(path, "{broken");
				Expect(GameStatistics.Load().Count == 0, "A damaged file is a problem");
			}
			finally
			{
				EnhancementSettings.Set(Enhancement.Statistics, false);
				File.Delete(path);
			}
		}
	}
}
