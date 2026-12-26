using OpenCiv1.Editor;
using OpenCiv1.Graphics;
using OpenCiv1.Research;
using System.IO.Compression;
using System.Text;

namespace OpenCiv1.Tests
{
	public static partial class Program
	{
		private static byte[] Zip(params (string Name, byte[] Data)[] files)
		{
			MemoryStream stream = new();

			using (ZipArchive archive = new(stream, ZipArchiveMode.Create, true))
			{
				foreach ((string name, byte[] data) in files)
				{
					using Stream entry = archive.CreateEntry(name).Open();
					entry.Write(data);
				}
			}

			return stream.ToArray();
		}

		private static string? GetReadError(byte[] data)
		{
			try
			{
				SharedFile.Read(data);
				return null;
			}
			catch (EditorException e)
			{
				return e.Message;
			}
		}

		private static void TestSharing(EditorFile save)
		{
			// The other tests have changed it
			save.Details = EditorFiles.DescribeSave(EditorFiles.GetSavePath(save.Path));

			byte[] saveData = File.ReadAllBytes(EditorFiles.GetSavePath(save.Path)), mapData = File.ReadAllBytes(save.Path);
			SharedFile received = SharedFile.Read(SharedFile.Create(save).Write());
			string slot3 = EditorFiles.GetSlotPath(3);
			Expect(received.Kind == SharedFileKind.Save && received.Title == save.Details, $"The title is {received.Title}");
			Expect(received.FileName.EndsWith(SharedFile.Extension) && !received.FileName.Contains(','), received.FileName);

			// The same bytes, and the replaced game is in the backups
			int backups = EditorFiles.ListBackups().Count;
			received.StoreSave(3);
			Expect(File.ReadAllBytes(slot3).SequenceEqual(mapData) && File.ReadAllBytes(EditorFiles.GetSavePath(slot3)).SequenceEqual(saveData), "The saved game is different");
			int free = EditorFiles.ListBackups().Count;
			received.StoreSave(3);
			Expect(EditorFiles.ListBackups().Count == free + 1 && free <= backups + 1, "The replaced game isn't in the backups");
			File.Delete(slot3);
			File.Delete(EditorFiles.GetSavePath(slot3));

			// A map and a scenario, twice, with a name that isn't a path
			EditorDocument map = EditorDocument.NewMap("../../Our islands");
			map.Edit("New map", () => map.GenerateRandomMap(1, 1, 1, 1, 77));
			map.Description = "Two islands";
			map.Save(new EditorFile { Kind = EditorFileKind.Map, Path = EditorFiles.GetMapPath("Shared source"), Title = "../../Our islands" });
			SharedFile sharedMap = SharedFile.Read(SharedFile.Create(EditorFiles.ListMaps().Single(file => file.Title == "../../Our islands")).Write());
			string first = sharedMap.Store(), second = sharedMap.Store();
			Expect(first != second && EditorFiles.ListMaps().Count(file => file.Title == first || file.Title == second) >= 2, "A map was replaced");
			CustomMap original = CustomMap.Load(EditorFiles.GetMapPath("Shared source")), stored = CustomMap.Load(EditorFiles.GetMapPath(second));
			Expect(stored.Description == "Two islands" && stored.Seed == original.Seed && File.ReadAllBytes(EditorFiles.GetMapPath(second)).SequenceEqual(File.ReadAllBytes(EditorFiles.GetMapPath("Shared source"))), "The map is different");

			EditorDocument scenario = EditorDocument.Open(save);
			scenario.Name = "The last stand";
			scenario.Save(new EditorFile { Kind = EditorFileKind.Scenario, Path = EditorFiles.GetScenarioPath("The last stand"), Title = "The last stand" });
			SharedFile sharedScenario = SharedFile.Read(SharedFile.Create(EditorFiles.ListScenarios().Single(file => file.Title == "The last stand")).Write());
			Expect(sharedScenario.Kind == SharedFileKind.Scenario && sharedScenario.Store() == "The last stand 2" && EditorFiles.ListScenarios().Any(file => file.Title == "The last stand 2"), "The scenario isn't stored");

			// Plans
			ResearchPlan plan = new() { Name = "Books" };
			plan.SetGoals(new[] { 5, 9 });
			SharedFile sharedPlan = SharedFile.Read(SharedFile.Create(plan).Write());
			Expect(sharedPlan.Store() == "Books" && sharedPlan.Store() == "Books 2" && ResearchPlans.Load().Plans.All(item => item.GetGoals().SequenceEqual(new[] { 5, 9 })), "The plan is different");
			File.Delete(Path.Combine(WorkFolder, "Plans.json"));

			// The two files of the original game
			ReceivedFiles.Add(new[] { ("CIVIL2.SVE", saveData), ("civil2.map", mapData) });
			Expect(SharedFile.Read(File.ReadAllBytes(ReceivedFiles.List().Single())).Title == save.Details, "The two files aren't a saved game");
			File.Delete(ReceivedFiles.List().Single());

			foreach ((string, byte[])[] files in new[] { new[] { ("CIVIL2.SVE", saveData) }, new[] { ("CIVIL2.MAP", mapData) }, new[] { ("CIVIL2.SVE", mapData), ("CIVIL2.MAP", mapData) } })
			{
				bool refused = false;
				try { ReceivedFiles.Add(files); }
				catch (EditorException) { refused = true; }
				Expect(refused && ReceivedFiles.List().Count == 0, "Files which aren't a saved game are accepted");
			}
		}

		private static void TestDamagedSharing(EditorFile save)
		{
			static byte[] Info(string kind, int version = 1) => Encoding.UTF8.GetBytes($"{{\"Version\":{version},\"Kind\":\"{kind}\",\"Title\":\"Test\"}}");

			byte[] saveData = File.ReadAllBytes(EditorFiles.GetSavePath(save.Path)), mapData = File.ReadAllBytes(save.Path);
			byte[] valid = SharedFile.Create(save).Write();
			string[] before = Directory.GetFiles(WorkFolder, "*", SearchOption.AllDirectories).Select(path => $"{path} {new FileInfo(path).Length} {File.GetLastWriteTimeUtc(path).Ticks}").ToArray();
			long memory = GC.GetTotalAllocatedBytes();

			Expect(GetReadError(valid) == null, "The file isn't accepted");
			Expect(GetReadError(Array.Empty<byte>()) != null && GetReadError(mapData) != null && GetReadError(valid[..^100]) != null, "Something else is accepted");
			Expect(GetReadError(Zip(("Info.json", Info("Save", 2)), ("CIVIL0.SVE", saveData), ("CIVIL0.MAP", mapData)))!.Contains("newer"), "Wrong message for a newer version");
			Expect(GetReadError(Zip(("Info.json", Info("7")), ("CIVIL0.SVE", saveData), ("CIVIL0.MAP", mapData))) != null, "An unknown kind is accepted");
			Expect(GetReadError(Zip(("Info.json", Info("Save")), ("CIVIL0.SVE", saveData))) != null, "A missing map is accepted");
			Expect(GetReadError(Zip(("Info.json", Info("Save")), ("CIVIL0.SVE", saveData[..^2]), ("CIVIL0.MAP", mapData))) != null, "A short game is accepted");
			Expect(GetReadError(Zip(("Info.json", Info("Plan")), ("Plan.json", Encoding.UTF8.GetBytes("{\"Goals\":null}")))) != null, "A plan without goals is accepted");
			// 200 MB in a small file, and a picture with 65535 x 65535 pixels
			Expect(GetReadError(Zip(("Info.json", Info("Save")), ("CIVIL0.SVE", new byte[200 * 1024 * 1024]), ("CIVIL0.MAP", mapData))) != null, "A huge file is accepted");
			Expect(GetReadError(Zip(("Info.json", Info("Map")), ("CIVIL0.MAP", new byte[] { 0x58, 0x30, 6, 0, 255, 255, 255, 255, 11, 0 }))) != null, "A huge picture is accepted");
			SharedFile text = SharedFile.Read(Zip(("Info.json", Encoding.UTF8.GetBytes("{\"Version\":1,\"Kind\":\"Plan\",\"Title\":\"A\\u202e\\n\\u0007B" + new string('x', 500) + "\"}")), ("Plan.json", Encoding.UTF8.GetBytes("{\"Goals\":[\"Alphabet\",\"Telepathy\"]}"))));
			Expect(text.Title.StartsWith("A B") && text.Title.Length == 40 && text.Plan!.Goals.Count == 1, $"The title is {text.Title}");

			// Damaged contents: refused, or a game that can be shown
			Random random = new(11);
			int accepted = 0;
			System.Diagnostics.Stopwatch time = System.Diagnostics.Stopwatch.StartNew();
			long longest = 0;

			for (int i = 0; i < 160; i++)
			{
				byte[] damagedSave = saveData.ToArray(), damagedMap = mapData.ToArray();

				for (int j = random.Next(1, 20); j > 0; j--)
				{
					byte[] target = (i % 2 == 0) ? damagedSave : damagedMap;
					target[random.Next(target.Length)] = (byte)random.Next(256);
				}

				long start = time.ElapsedMilliseconds;
				Task<string?> read = Task.Run(() => GetReadError(Zip(("Info.json", Info("Save")), ("CIVIL0.SVE", damagedSave), ("CIVIL0.MAP", damagedMap))));
				Expect(read.Wait(20000), $"Endless loop with file {i}");
				longest = Math.Max(longest, time.ElapsedMilliseconds - start);
				accepted += (read.Result == null) ? 1 : 0;
			}

			Console.WriteLine($"         {accepted} of 160 damaged files can still be opened, {longest} ms at most");
			Expect(Directory.GetFiles(WorkFolder, "*", SearchOption.AllDirectories).Select(path => $"{path} {new FileInfo(path).Length} {File.GetLastWriteTimeUtc(path).Ticks}").SequenceEqual(before), "Reading changed a file");
			Expect(Directory.GetDirectories(Path.GetTempPath(), "OpenCiv1Shared-*").Length == 0, "Temporary files are left");
		}
	}
}
