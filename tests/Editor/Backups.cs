using OpenCiv1.Editor;
using OpenCiv1.Enhancements;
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
			File.WriteAllText(Path.Combine(folder, "Civilization iPad ffff 2020-01-01 000000.zip"), "other device");

			try
			{
				TestBackupFolder target = new() { Path = folder };
				AutoBackup.Folder = target;
				AutoBackup.DeviceName = "iPad";
				Expect(!AutoBackup.Run(true) && Directory.GetFiles(folder).Length == 2, "A backup was made without a folder");
				Expect(AutoBackup.ChooseFolderAsync().Result && AutoBackup.FolderName == "iCloud", "The folder isn't stored");
				Expect(AutoBackup.Run() && !AutoBackup.Run() && AutoBackup.LastError == "", "Not one backup for the same files");

				string first = Directory.GetFiles(folder).Single(path => Path.GetFileName(path).StartsWith("Civilization iPad ") && !path.Contains("ffff"));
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
					File.Move(Directory.GetFiles(folder).Where(path => Path.GetFileName(path).StartsWith("Civilization iPad ") && !path.Contains("ffff")).Max()!,
						Path.Combine(folder, Path.GetFileName(first).Substring(0, "Civilization iPad 0000 ".Length) + $"2025-01-{i + 1:00} 120000.zip"), true);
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
				byte[] Zip(params (string Name, string Text)[] files)
				{
					MemoryStream stream = new();
					using (ZipArchive archive = new(stream, ZipArchiveMode.Create, true))
					{
						foreach ((string name, string content) in files) { using Stream entry = archive.CreateEntry(name).Open(); entry.Write(Encoding.UTF8.GetBytes(content)); }
					}
					return stream.ToArray();
				}
				GameBackup bad = GameBackup.Read(Zip(("Backup.json", "{}"), ("../outside.txt", "x"), ("Maps/../../outside.txt", "x"), ("Maps/../Plans.json", "x"), ("Game/HELP.TXT", "x"), ("Game/../Plans.json", "x"), ("/tmp/outside.txt", "x"), ("Backup2.json", "x"), ("Maps\\..\\x", "x")));
				Expect(bad.IsEmpty, "A file outside of the folders is accepted");
				ExpectMessage(() => GameBackup.Read(Zip(("Info.json", "{}"))), "damaged");
				ExpectMessage(() => GameBackup.Read(Zip(("Backup.json", "{\"Version\":2}"))), "newer");
				ExpectMessage(() => GameBackup.Read(Zip(("Backup.json", "{}"), ("Game/CIVIL0.SVE", "short"))), "damaged");
				ExpectMessage(() => GameBackup.Read(new byte[] { 1, 2, 3 }), "damaged");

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
				Expect(new GameRules().AddTo(name) == name && GameRules.Split(name).Rules.IsOriginal() && GameRules.Split(name).MapName == name, $"'{name}' was changed");
			}

			foreach (string name in Scenario.All.Select(scenario => scenario.MapName).Append(new string('x', 60)).Append("My map [N]"))
			{
				GameRules rules = new() { NoNuclearWeapons = true, TurnLimit = 1000, PeaceTurns = 1000 };
				string text = rules.AddTo(name);
				(string mapName, GameRules result) = GameRules.Split(text);
				Expect(text.Length <= 60 && name.StartsWith(mapName) && (name.Length > 45 || mapName == name) && result.NoNuclearWeapons && result.TurnLimit == 1000 && result.PeaceTurns == 1000, $"'{text}' is wrong");
			}

			(_, GameRules one) = GameRules.Split(new GameRules { PeaceTurns = 20 }.AddTo("Earth"));
			Expect(!one.NoNuclearWeapons && one.TurnLimit == 0 && one.PeaceTurns == 20, "One rule is wrong");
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
