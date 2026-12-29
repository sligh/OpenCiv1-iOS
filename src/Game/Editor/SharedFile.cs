using OpenCiv1.Research;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace OpenCiv1.Editor
{
	public enum SharedFileKind
	{
		Save,
		Scenario,
		Map,
		Plan
	}

	/// <summary>
	/// The file belongs to Civilization Expanded
	/// </summary>
	public class WrongGameException : EditorException
	{
		public WrongGameException() : base(SaveFormat.WrongGame)
		{ }
	}

	/// <summary>
	/// A saved game, a scenario, a map or a plan as one file for other players. It's a ZIP file, and contains nothing from the original game.
	/// A received file can contain anything, so everything is checked before it's used
	/// </summary>
	public class SharedFile
	{
		public const string Extension = ".openciv1";

		/// <summary>No regular file is anywhere near this size</summary>
		public const int MaximumLength = 1024 * 1024;

		private const int Version = 1;
		private const int MaximumNameLength = 40;
		private const int MaximumDescriptionLength = 1000;
		private const string InfoName = "Info.json";
		// Useful names for a friend who unpacks the file for the original game
		private const string SaveName = "CIVIL0.SVE";
		private const string MapName = "CIVIL0.MAP";
		private const string MapInfoName = "Map.json";
		private const string PlanName = "Plan.json";

		private class FileInfo
		{
			public int Version { get; set; } = SharedFile.Version;
			public string Kind { get; set; } = "";
			public string Title { get; set; } = "";
		}

		public SharedFileKind Kind { get; private init; }

		/// <summary>The name of a scenario, map or plan, for a saved game the player and the year</summary>
		public string Title { get; private init; } = "";

		public string Description => this.info?.Description ?? "";

		public ResearchPlan? Plan { get; private init; } = null;

		private byte[] save = Array.Empty<byte>();
		private byte[] map = Array.Empty<byte>();
		private CustomMapInfo? info = null;

		private SharedFile()
		{ }

		#region Send
		public static SharedFile Create(EditorFile file)
		{
			bool save = file.Kind != EditorFileKind.Map;

			return new SharedFile
			{
				Kind = (file.Kind == EditorFileKind.Save) ? SharedFileKind.Save : save ? SharedFileKind.Scenario : SharedFileKind.Map,
				Title = (file.Kind == EditorFileKind.Save) ? file.Details : file.Title,
				save = save ? File.ReadAllBytes(EditorFiles.GetSavePath(file.Path)) : Array.Empty<byte>(),
				map = File.ReadAllBytes(file.Path),
				info = CustomMap.ReadInfo(file.Path)
			};
		}

		public static SharedFile Create(ResearchPlan plan) =>
			new() { Kind = SharedFileKind.Plan, Title = plan.Name, Plan = new ResearchPlan { Name = plan.Name, Goals = plan.Goals.ToList() } };

		public string FileName => EditorFiles.GetSafeName(this.Title.Replace(",", "")) + Extension;

		public byte[] Write()
		{
			MemoryStream stream = new();

			using (ZipArchive archive = new(stream, ZipArchiveMode.Create, true))
			{
				void Add(string name, byte[] data)
				{
					using Stream entry = archive.CreateEntry(name).Open();
					entry.Write(data);
				}

				Add(InfoName, JsonSerializer.SerializeToUtf8Bytes(new FileInfo { Kind = this.Kind.ToString(), Title = this.Title }));

				if (this.Kind == SharedFileKind.Plan)
				{
					Add(PlanName, JsonSerializer.SerializeToUtf8Bytes(this.Plan));
				}
				else
				{
					if (this.Kind != SharedFileKind.Map)
					{
						Add(SaveName, this.save);
					}

					Add(MapName, this.map);

					if (this.info != null)
					{
						Add(MapInfoName, JsonSerializer.SerializeToUtf8Bytes(this.info));
					}
				}
			}

			return stream.ToArray();
		}
		#endregion

		#region Receive
		/// <summary>
		/// Reads and checks a received file
		/// </summary>
		/// <exception cref="EditorException">The file can't be used, the message is for the player</exception>
		public static SharedFile Read(byte[] data)
		{
			try
			{
				if (data.Length > MaximumLength)
					throw new EditorException("This file is too large.");

				using ZipArchive archive = new(new MemoryStream(data), ZipArchiveMode.Read);

				FileInfo fileInfo = JsonSerializer.Deserialize<FileInfo>(ReadEntry(archive, InfoName, true)!) ?? new FileInfo();

				if (fileInfo.Version > Version || !Enum.TryParse(fileInfo.Kind, out SharedFileKind kind) || !Enum.IsDefined(kind))
					throw new EditorException("This file was made with a newer version of the app.");

				byte[]? save = ReadEntry(archive, SaveName, kind is SharedFileKind.Save or SharedFileKind.Scenario);

				if (!Limits.Expanded && save != null && SaveFormat.IsExpanded(save))
					throw new WrongGameException();

				return Create(kind, fileInfo.Title,
					save,
					ReadEntry(archive, MapName, kind != SharedFileKind.Plan),
					ReadEntry(archive, MapInfoName, false),
					ReadEntry(archive, PlanName, kind == SharedFileKind.Plan));
			}
			catch (Exception e) when (e is not EditorException)
			{
				Console.WriteLine($"Received file: {e.Message}");
				throw new EditorException("This file is damaged, or it isn't from this app.");
			}
		}

		/// <summary>
		/// A saved game from the original game or the desktop version, which has two files
		/// </summary>
		public static SharedFile Create(byte[] save, byte[] map)
		{
			try
			{
				return Create(SharedFileKind.Save, "", save, map, null, null);
			}
			catch (Exception e) when (e is not EditorException)
			{
				Console.WriteLine($"Received files: {e.Message}");
				throw new EditorException("These files aren't a valid saved game.");
			}
		}

		private static SharedFile Create(SharedFileKind kind, string? title, byte[]? save, byte[]? map, byte[]? info, byte[]? plan)
		{
			ResearchPlan? newPlan = null;
			CustomMapInfo? newInfo = null;

			title = Clean(title, MaximumNameLength);

			if (kind == SharedFileKind.Plan)
			{
				ResearchPlan readPlan = JsonSerializer.Deserialize<ResearchPlan>(plan!)!;

				// Only the goals this version knows
				newPlan = new ResearchPlan { Name = title };
				newPlan.SetGoals((readPlan.Goals ?? new()).Any() ? readPlan.GetGoals() : Array.Empty<int>());

				if (newPlan.Goals.Count == 0)
					throw new EditorException("This plan has no goals.");
			}
			else if (info != null)
			{
				CustomMapInfo readInfo = JsonSerializer.Deserialize<CustomMapInfo>(info)!;

				newInfo = new CustomMapInfo
				{
					Name = title,
					Description = Clean(readInfo.Description, MaximumDescriptionLength),
					Seed = (ushort)readInfo.Seed,
					StartX = (readInfo.StartX is { Length: 8 }) ? readInfo.StartX : new CustomMapInfo().StartX,
					StartY = (readInfo.StartY is { Length: 8 }) ? readInfo.StartY : new CustomMapInfo().StartY
				};
			}

			SharedFile file = new() { Kind = kind, Plan = newPlan, save = save ?? Array.Empty<byte>(), map = map ?? Array.Empty<byte>(), info = newInfo };

			if (kind == SharedFileKind.Save)
			{
				// What it really is, and not what the file says
				title = file.UseFiles(item => EditorFiles.DescribeSave(EditorFiles.GetSavePath(item.Path)));
			}

			file = new() { Kind = kind, Title = (title.Length > 0) ? title : kind.ToString(), Plan = newPlan, save = file.save, map = file.map, info = newInfo };

			if (newPlan != null)
			{
				newPlan.Name = file.Title;
			}
			else
			{
				file.OpenDocument();
			}

			return file;
		}

		private static byte[]? ReadEntry(ZipArchive archive, string name, bool required)
		{
			ZipArchiveEntry? entry = archive.GetEntry(name);

			if (entry == null)
				return required ? throw new InvalidDataException($"{name} is missing") : null;

			// The length in the file could be wrong
			using Stream stream = entry.Open();
			byte[] buffer = new byte[MaximumLength + 1];
			int length = stream.ReadAtLeast(buffer, buffer.Length, false);

			return (length > MaximumLength) ? throw new InvalidDataException($"{name} is too large") : buffer[..length];
		}

		/// <summary>
		/// The text without line breaks and invisible characters
		/// </summary>
		private static string Clean(string? text, int maximumLength)
		{
			StringBuilder result = new();

			foreach (Rune rune in (text ?? "").EnumerateRunes())
			{
				if (result.Length + rune.Utf16SequenceLength > maximumLength)
					break;

				result.Append(Rune.IsWhiteSpace(rune) ? " " : (Rune.IsControl(rune) || Rune.GetUnicodeCategory(rune) == System.Globalization.UnicodeCategory.Format) ? "" : rune.ToString());
			}

			return result.ToString().Trim();
		}

		/// <summary>
		/// The content as files for a moment, outside of the folders of the game
		/// </summary>
		private T UseFiles<T>(Func<EditorFile, T> use)
		{
			string folder = Path.Combine(Path.GetTempPath(), $"OpenCiv1Shared-{Guid.NewGuid():N}");
			EditorFile file = new()
			{
				Kind = (this.Kind == SharedFileKind.Map) ? EditorFileKind.Map : (this.Kind == SharedFileKind.Scenario) ? EditorFileKind.Scenario : EditorFileKind.Save,
				Path = Path.Combine(folder, "Shared.MAP"),
				Title = this.Title,
				ReadOnly = true
			};

			Directory.CreateDirectory(folder);

			try
			{
				WriteFiles(file.Path);

				return use(file);
			}
			finally
			{
				Directory.Delete(folder, true);
			}
		}

		private void WriteFiles(string path)
		{
			EditorFiles.Replace(path, temporaryPath => File.WriteAllBytes(temporaryPath, this.map));

			if (this.Kind != SharedFileKind.Map)
			{
				EditorFiles.Replace(EditorFiles.GetSavePath(path), temporaryPath => File.WriteAllBytes(temporaryPath, this.save));
			}

			if (this.info != null)
			{
				CustomMap.WriteInfo(path, this.info);
			}
		}

		/// <summary>
		/// Opens the content without storing it
		/// </summary>
		public EditorDocument OpenDocument() => UseFiles(EditorDocument.OpenToRead);
		#endregion

		#region Store
		/// <summary>
		/// Stores a saved game in a slot. The one that was there is kept in the backups
		/// </summary>
		public void StoreSave(int slot)
		{
			if (this.Kind != SharedFileKind.Save)
				throw new EditorException("This isn't a saved game.");

			string path = EditorFiles.GetSlotPath(slot);

			EditorFiles.Backup(path);
			File.Delete(EditorFiles.GetInfoPath(path));
			WriteFiles(path);
		}

		/// <summary>
		/// Stores a scenario, a map or a plan, without replacing another one
		/// </summary>
		/// <returns>The name, with a number if there already was one with this name</returns>
		public string Store()
		{
			if (this.Plan != null)
			{
				ResearchPlans plans = ResearchPlans.Load();
				ResearchPlan plan = new() { Goals = this.Plan.Goals.ToList() };

				plan.Name = plans.GetFreeName(this.Title, null);
				plans.Plans.Add(plan);
				plans.Save();

				return plan.Name;
			}

			if (this.Kind == SharedFileKind.Save)
				throw new EditorException("A saved game needs a slot.");

			Func<string, string> getPath = (this.Kind == SharedFileKind.Map) ? EditorFiles.GetMapPath : EditorFiles.GetScenarioPath;
			string name = this.Title;

			for (int i = 2; File.Exists(getPath(name)); i++)
			{
				name = $"{this.Title} {i}";
			}

			CustomMapInfo newInfo = this.info ?? new CustomMapInfo();
			newInfo.Name = name;
			WriteFiles(getPath(name));
			CustomMap.WriteInfo(getPath(name), newInfo);

			return name;
		}
		#endregion
	}

	/// <summary>
	/// The files which were received and not answered yet. They are kept until then, also if the app is closed
	/// </summary>
	public static class ReceivedFiles
	{
		private static string Folder => Path.Combine(OpenCiv1Game.MainPath, "Received");

		/// <summary>Adds a file from this device, for example from the other game</summary>
		public static void Add(SharedFile file) => Add(file.Write());

		public static List<string> List() => Directory.Exists(Folder) ?
			Directory.GetFiles(Folder, "*" + SharedFile.Extension).OrderBy(path => path, StringComparer.Ordinal).ToList() : new();

		/// <summary>
		/// Adds everything that was opened together, so the two files of a saved game from the original game belong together
		/// </summary>
		public static void Add(IReadOnlyList<(string Name, byte[] Data)> files)
		{
			foreach ((string name, byte[] data) in files)
			{
				string extension = Path.GetExtension(name).ToUpperInvariant();

				if (extension == ".SVE")
				{
					byte[]? map = files.FirstOrDefault(file => string.Equals(file.Name, Path.ChangeExtension(name, ".MAP"), StringComparison.OrdinalIgnoreCase)).Data;

					Add(SharedFile.Create(data, map ?? throw new EditorException($"Please choose {name} and {Path.ChangeExtension(name, ".MAP")} together.")).Write());
				}
				else if (extension != ".MAP")
				{
					// It's checked when it's shown
					Add(data);
				}
				else if (!files.Any(file => string.Equals(file.Name, Path.ChangeExtension(name, ".SVE"), StringComparison.OrdinalIgnoreCase)))
				{
					throw new EditorException($"Please choose {name} and {Path.ChangeExtension(name, ".SVE")} together.");
				}
			}
		}

		private static void Add(byte[] data)
		{
			if (data.Length > SharedFile.MaximumLength)
				throw new EditorException("This file is too large.");

			string path = Path.Combine(Folder, $"{DateTime.UtcNow:yyyyMMddHHmmssfffffff}-{Guid.NewGuid():N}{SharedFile.Extension}");

			EditorFiles.Replace(path, temporaryPath => File.WriteAllBytes(temporaryPath, data));
		}
	}
}
