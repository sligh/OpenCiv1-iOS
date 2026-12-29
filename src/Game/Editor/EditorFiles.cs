using OpenCiv1.Enhancements;
using System.Text;

namespace OpenCiv1.Editor
{
	public enum EditorFileKind
	{
		/// <summary>A saved game in one of the slots of the game</summary>
		Save,
		Scenario,
		Map
	}

	/// <summary>
	/// A map, a scenario or a saved game which can be opened in the editor
	/// </summary>
	public class EditorFile
	{
		public EditorFileKind Kind;

		/// <summary>Path of the .MAP file, a saved game also has a .SVE file next to it</summary>
		public string Path = "";
		public string Title = "";
		public string Details = "";
		public DateTime Modified;

		/// <summary>The slot of a saved game, otherwise -1</summary>
		public int Slot = -1;

		/// <summary>Included in the app or a backup, can be opened but not changed</summary>
		public bool ReadOnly = false;
	}

	/// <summary>
	/// The folders and files used by the editor
	/// </summary>
	public static class EditorFiles
	{
		/// <summary>An original game without anything added</summary>
		public const int OriginalSaveLength = 37856;

#if EXPANDED
		/// <summary>The header, and the additional units, buildings, wonders and advances</summary>
		public const int SaveLength = OriginalSaveLength + 8 + (8 * 3 * 2 * (Limits.Units - Limits.OriginalUnits)) + (8 * 2 * (Limits.TechnologyFlags - 5)) + (128 * 4) +
			((Limits.Units - Limits.OriginalUnits) * 38) + (Limits.OriginalUnits * 4) + (10 * (Limits.AllTechnologies - Limits.OriginalAllTechnologies)) + (2 * (Limits.Wonders - Limits.OriginalWonders));
#else
		public const int SaveLength = OriginalSaveLength;
#endif
#if EXPANDED
		private static readonly int LongestSave = SaveLength + new WorldInfo(GameData.LargeWidth, GameData.LargeHeight, true).AdditionalSaveLength;
#else
		private const int LongestSave = SaveLength;
#endif

		/// <summary>
		/// Checks the length, the kind and what is added at the end
		/// </summary>
		public static bool IsValidSave(byte[] save)
		{
			bool expanded = SaveFormat.IsExpanded(save);

			if (expanded && !Limits.Expanded)
				return false;

			int length = expanded ? SaveLength : OriginalSaveLength;
#if EXPANDED

			try
			{
				SaveFormat.ReadHeader(new MemoryStream(save), out WorldInfo world);
				length += world.AdditionalSaveLength;
			}
			catch (Exception e) when (e is IOException or InvalidDataException)
			{
				return false;
			}
#endif

			return save.Length >= length && IsSaveLength(save.Length) && Enhancements.SaveExtension.IsValid(save.AsSpan(length));
		}

		/// <summary>Enhanced games have more data at the end</summary>
		public static bool IsSaveLength(long length) => length >= OriginalSaveLength && length <= LongestSave + SaveExtension.MaximumLength;

		private const int BackupCount = 30;

		public static string MapFolder => Path.Combine(OpenCiv1Game.MainPath, "Maps");
		public static string ScenarioFolder => Path.Combine(OpenCiv1Game.MainPath, "Scenarios");
		public static string BackupFolder => Path.Combine(OpenCiv1Game.MainPath, "Backups");

		/// <summary>The maps and scenarios included in the app, set by the platform host</summary>
		public static string? BuiltInFolder = null;

		public static string GetInfoPath(string mapPath) => Path.ChangeExtension(mapPath, ".json");

		public static string GetSavePath(string mapPath) => Path.ChangeExtension(mapPath, ".SVE");

		public static string GetSlotPath(int slot) => $"{OpenCiv1Game.GamePath}CIVIL{slot}.MAP";

		public static string GetSlotName(int slot) => (slot < 4) ? $"Save {slot + 1}" : (slot < 10) ? $"Autosave {slot - 3}" : "Resume";

		/// <summary>
		/// Writes a new file and then replaces the old one, so an error never leaves a damaged file
		/// </summary>
		public static void Replace(string path, Action<string> write)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);

			string temporaryPath = path + ".tmp";

			try
			{
				write(temporaryPath);
				File.Move(temporaryPath, path, true);
			}
			finally
			{
				File.Delete(temporaryPath);
			}
		}

		/// <summary>
		/// Returns a name which can be used as a file name. The names starting with CIVIL belong to the saved games
		/// </summary>
		public static string GetSafeName(string name)
		{
			StringBuilder result = new();

			foreach (char ch in name.Trim())
			{
				result.Append((char.IsLetterOrDigit(ch) || ch == ' ' || ch == '-' || ch == '_' || ch == '(' || ch == ')') ? ch : '_');
			}

			string safeName = result.ToString().Trim();

			if (safeName.Length > 60)
			{
				safeName = safeName.Substring(0, 60).Trim();
			}

			if (safeName.Length == 0)
			{
				safeName = "Untitled";
			}

			return safeName.StartsWith("CIVIL", StringComparison.OrdinalIgnoreCase) ? "_" + safeName : safeName;
		}

		public static string GetMapPath(string name) => Path.Combine(MapFolder, GetSafeName(name) + ".MAP");

		public static string GetScenarioPath(string name) => Path.Combine(ScenarioFolder, GetSafeName(name) + ".MAP");

		public static List<EditorFile> ListSaves() => ListSaves(OpenCiv1Game.GamePath);

#if EXPANDED
		/// <summary>The saved games of the original game on this device. They are only read</summary>
		public static List<EditorFile> ListOriginalSaves()
		{
			List<EditorFile> files = (OpenCiv1Game.GamePath == OpenCiv1Game.ResourcePath) ? new() : ListSaves(OpenCiv1Game.ResourcePath);

			foreach (EditorFile file in files)
			{
				file.ReadOnly = true;
			}

			return files;
		}
#endif

		private static List<EditorFile> ListSaves(string folder)
		{
			List<EditorFile> files = new();

			for (int slot = 0; slot < 11; slot++)
			{
				string path = $"{folder}CIVIL{slot}.MAP";

				if (File.Exists(path) && File.Exists(GetSavePath(path)))
				{
					files.Add(new EditorFile
					{
						Kind = EditorFileKind.Save,
						Path = path,
						Slot = slot,
						Title = GetSlotName(slot),
						Details = DescribeSave(GetSavePath(path)),
						Modified = File.GetLastWriteTime(GetSavePath(path))
					});
				}
			}

			return files;
		}

		public static string DraftPath => Path.Combine(BackupFolder, "Unsaved changes.MAP");

		public static void DeleteDraft()
		{
			if (!Directory.Exists(BackupFolder))
				return;

			File.Delete(DraftPath);
			File.Delete(GetSavePath(DraftPath));
			File.Delete(GetInfoPath(DraftPath));
		}

		/// <summary>
		/// The changes which were not saved when the app was closed
		/// </summary>
		public static EditorFile? FindDraft()
		{
			if (!File.Exists(DraftPath))
				return null;

			bool save = File.Exists(GetSavePath(DraftPath));

			return new EditorFile
			{
				Kind = save ? EditorFileKind.Save : EditorFileKind.Map,
				Path = DraftPath,
				ReadOnly = true,
				Title = "Unsaved changes",
				Details = string.Join(", ", new string[] { CustomMap.ReadInfo(DraftPath)?.Name ?? "", save ? DescribeSave(GetSavePath(DraftPath)) : "Map" }.Where(text => text.Length > 0)),
				Modified = File.GetLastWriteTime(DraftPath)
			};
		}

		/// <summary>
		/// The replaced and deleted saved games, the newest first
		/// </summary>
		public static List<EditorFile> ListBackups()
		{
			List<EditorFile> files = new();

			if (Directory.Exists(BackupFolder))
			{
				foreach (string path in Directory.GetFiles(BackupFolder, "*.MAP").Where(path => path != DraftPath))
				{
					bool save = File.Exists(GetSavePath(path));

					files.Add(new EditorFile
					{
						Kind = save ? EditorFileKind.Save : EditorFileKind.Map,
						Path = path,
						ReadOnly = true,
						Title = Path.GetFileNameWithoutExtension(path),
						Details = save ? DescribeSave(GetSavePath(path)) : "",
						Modified = File.GetLastWriteTime(path)
					});
				}
			}

			return files.OrderByDescending(file => file.Modified).ToList();
		}

		public static List<EditorFile> ListMaps() => List(MapFolder, "Maps", EditorFileKind.Map);

		public static List<EditorFile> ListScenarios() => List(ScenarioFolder, "Scenarios", EditorFileKind.Scenario);

		private static List<EditorFile> List(string folder, string builtInName, EditorFileKind kind)
		{
			List<EditorFile> files = new();

			foreach ((string? path, bool builtIn) in new (string?, bool)[] { (folder, false), (BuiltInFolder == null ? null : Path.Combine(BuiltInFolder, builtInName), true) })
			{
				if (!Directory.Exists(path))
					continue;

				foreach (string file in Directory.GetFiles(path).OrderBy(name => name, StringComparer.OrdinalIgnoreCase))
				{
					if (!file.EndsWith(".MAP", StringComparison.OrdinalIgnoreCase) || (kind == EditorFileKind.Scenario && !File.Exists(GetSavePath(file))))
						continue;

					CustomMapInfo? info = CustomMap.ReadInfo(file);

					files.Add(new EditorFile
					{
						Kind = kind,
						Path = file,
						ReadOnly = builtIn,
						Title = string.IsNullOrWhiteSpace(info?.Name) ? Path.GetFileNameWithoutExtension(file) : info.Name,
						Details = (kind == EditorFileKind.Scenario) ? DescribeSave(GetSavePath(file)) : (info?.Description ?? ""),
						Modified = File.GetLastWriteTime(file)
					});
				}
			}

			return files;
		}

		public static string DescribeSave(string path)
		{
			try
			{
				using FileStream stream = new(path, FileMode.Open, FileAccess.Read);

				if (!IsSaveLength(stream.Length))
					return "Not a valid saved game";

				SaveFormat.ReadHeader(stream, out _);
				int start = (int)stream.Position;
				short turn = LoadAndSave.ReadInt16(stream);
				short player = LoadAndSave.ReadInt16(stream);
				stream.Position = start + 8;
				short year = LoadAndSave.ReadInt16(stream);
				short difficulty = LoadAndSave.ReadInt16(stream);

				if (player < 0 || player > 7)
					return "Not a valid saved game";

				stream.Position = start + 16 + (player * 14);
				string name = LoadAndSave.ReadString(stream, 14).TrimEnd('\0');
				stream.Position = start + 128 + (player * 12);
				string nation = LoadAndSave.ReadString(stream, 12).TrimEnd('\0');

				return $"{GetDifficultyName(difficulty)} {name}, {nation}, {FormatYear(year)}, turn {turn}";
			}
			catch (Exception e) when (e is IOException or InvalidDataException)
			{
				return e.Message;
			}
		}

		public static readonly string[] DifficultyNames = { "Chieftain", "Warlord", "Prince", "King", "Emperor" };

		private static string GetDifficultyName(int difficulty) =>
			(difficulty >= 0 && difficulty < DifficultyNames.Length) ? DifficultyNames[difficulty] : "";

		public static string FormatYear(int year) => (year < 0) ? $"{-year} BC" : $"{year} AD";

		/// <summary>
		/// Copies the saved game before it is replaced
		/// </summary>
		public static void Backup(string mapPath)
		{
			string savePath = GetSavePath(mapPath);

			if (!File.Exists(mapPath) && !File.Exists(savePath))
				return;

			Directory.CreateDirectory(BackupFolder);

			// The name must not look like a saved game, the game collects these from all folders
			string backupPath = Path.Combine(BackupFolder, $"Backup {DateTime.Now:yyyy-MM-dd HH.mm.ss.fff} of {Path.GetFileNameWithoutExtension(mapPath)}");

			foreach (string path in new string[] { mapPath, savePath, GetInfoPath(mapPath) })
			{
				if (File.Exists(path))
				{
					File.Copy(path, backupPath + Path.GetExtension(path), true);
				}
			}

			// Keep only the newest ones
			foreach (IGrouping<string, string> backup in Directory.GetFiles(BackupFolder, "Backup *")
				.GroupBy(path => Path.GetFileNameWithoutExtension(path)).OrderByDescending(group => group.Key).Skip(BackupCount).ToArray())
			{
				foreach (string path in backup)
				{
					File.Delete(path);
				}
			}
		}

		/// <summary>
		/// Copies or renames a map or a scenario
		/// </summary>
		public static void Copy(EditorFile file, string name, bool move)
		{
			string path = (file.Kind == EditorFileKind.Map) ? GetMapPath(name) : GetScenarioPath(name);

			if (File.Exists(path) && !(move && path == file.Path))
				throw new EditorException($"There already is '{name}'.");

			CustomMapInfo info = CustomMap.ReadInfo(file.Path) ?? new CustomMapInfo();
			info.Name = name;

			if (path != file.Path)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(path)!);

				if (file.Kind == EditorFileKind.Scenario)
				{
					File.Copy(GetSavePath(file.Path), GetSavePath(path), true);
				}

				File.Copy(file.Path, path, true);
			}

			CustomMap.WriteInfo(path, info);

			if (move && !file.ReadOnly && path != file.Path)
			{
				File.Delete(file.Path);
				File.Delete(GetSavePath(file.Path));
				File.Delete(GetInfoPath(file.Path));
			}
		}

		public static void Delete(EditorFile file)
		{
			if (file.ReadOnly)
				throw new EditorException("This file can't be deleted.");

			if (file.Kind != EditorFileKind.Map)
			{
				Backup(file.Path);
				File.Delete(GetSavePath(file.Path));
			}

			File.Delete(file.Path);
			File.Delete(GetInfoPath(file.Path));
		}
	}

	/// <summary>
	/// The change is not possible, the message is shown to the user
	/// </summary>
	public class EditorException : Exception
	{
		public EditorException(string message) : base(message)
		{ }
	}
}
