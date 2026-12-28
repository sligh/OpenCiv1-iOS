using OpenCiv1.Editor;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpenCiv1.Enhancements
{
	/// <summary>
	/// Everything the player has made as one ZIP file: saved games, the hall of fame, maps, scenarios, plans, settings and
	/// the access to online games. The files of the original game are never included
	/// </summary>
	public class GameBackup
	{
		public const int MaximumLength = 64 * 1024 * 1024;
		private const int MaximumFileLength = 8 * 1024 * 1024;
		private const int MaximumFileCount = 5000;
		private const int Version = 1;
		private const string InfoName = "Backup.json";
		private const string GameFolder = "Game/";
		private static readonly string[] folders = { "Maps", "Scenarios", "Multiplayer", "Films" };
		private static readonly string[] settings = { "Plans.json", "Rules.json", "Enhancements.json", "Statistics.json", "Guide.json", "Medals.json" };
		// The password of the server can be typed again, it doesn't belong in a file that's sent around
		private const string PasswordName = "Multiplayer/password.txt";
		private static readonly Regex gameFile = new(@"^(CIVIL([0-9]|10)\.(SVE|MAP)|FAME\.DTA)$", RegexOptions.CultureInvariant);

		private class Info
		{
			public int Version { get; set; } = GameBackup.Version;
			public DateTime Time { get; set; }
			/// <summary>Of Civilization Expanded, whose files are different</summary>
			public bool Expanded { get; set; }
		}

		public DateTime Time { get; private init; }

		private readonly SortedDictionary<string, byte[]> files = new(StringComparer.Ordinal);

		public int GameCount => this.files.Keys.Count(name => name.StartsWith(GameFolder) && name.EndsWith(".SVE"));

		public int MapCount => this.files.Keys.Count(name => (name.StartsWith("Maps/") || name.StartsWith("Scenarios/")) && name.EndsWith(".MAP", StringComparison.OrdinalIgnoreCase));

		public int OnlineGameCount => this.files.Keys.Count(name => name.StartsWith("Multiplayer/") && name.EndsWith("/entry.json"));

		public bool IsEmpty => this.files.Count == 0;

		private GameBackup()
		{ }

		/// <summary>The same for the same files, no matter when the backup was made</summary>
		public string GetFingerprint()
		{
			using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

			foreach ((string name, byte[] data) in this.files)
			{
				hash.AppendData(Encoding.UTF8.GetBytes($"{name}\n{data.Length}\n"));
				hash.AppendData(data);
			}

			return Convert.ToHexString(hash.GetHashAndReset());
		}

		#region Create
		public static GameBackup Create()
		{
			// The game can save at the same time, then a saved game could have the map of another turn
			for (int i = 0; ; i++)
			{
				string before = GetState();
				GameBackup backup = new() { Time = DateTime.Now };

				try
				{
					foreach ((string name, string path) in ListFiles())
					{
						if (new System.IO.FileInfo(path).Length <= MaximumFileLength)
						{
							backup.files[name] = File.ReadAllBytes(path);
						}
					}

					if (before == GetState())
						return backup;
				}
				catch (IOException) when (i < 4)
				{ }

				if (i >= 4)
					throw new IOException("The files change all the time.");

				Thread.Sleep(200);
			}
		}

		private static string GetState() => string.Join("\n", ListFiles().Select(file => $"{file.Name} {new System.IO.FileInfo(file.Path).Length} {File.GetLastWriteTimeUtc(file.Path).Ticks}"));

		private static List<(string Name, string Path)> ListFiles()
		{
			List<(string, string)> list = new();

			if (Directory.Exists(OpenCiv1Game.GamePath))
			{
				list.AddRange(Directory.GetFiles(OpenCiv1Game.GamePath).Where(path => gameFile.IsMatch(Path.GetFileName(path))).Select(path => (GameFolder + Path.GetFileName(path), path)));
			}

			foreach (string folder in folders)
			{
				string path = Path.Combine(OpenCiv1Game.MainPath, folder);

				if (Directory.Exists(path))
				{
					list.AddRange(Directory.GetFiles(path, "*", SearchOption.AllDirectories).Where(file => !file.EndsWith(".tmp"))
						.Select(file => (Path.GetRelativePath(OpenCiv1Game.MainPath, file).Replace(Path.DirectorySeparatorChar, '/'), file)));
				}
			}

			list.AddRange(settings.Select(name => (name, Path.Combine(OpenCiv1Game.MainPath, name))).Where(file => File.Exists(file.Item2)));

			list.RemoveAll(file => file.Item1 == PasswordName);

			return list;
		}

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

				Add(InfoName, JsonSerializer.SerializeToUtf8Bytes(new Info { Time = this.Time, Expanded = Limits.Expanded }));

				foreach ((string name, byte[] data) in this.files)
				{
					Add(name, data);
				}
			}

			return stream.ToArray();
		}
		#endregion

		#region Restore
		/// <exception cref="EditorException">The file can't be used, the message is for the player</exception>
		public static GameBackup Read(byte[] data)
		{
			try
			{
				if (data.Length > MaximumLength)
					throw new EditorException("This file is too large.");

				using ZipArchive archive = new(new MemoryStream(data), ZipArchiveMode.Read);

				if (archive.Entries.Count > MaximumFileCount)
					throw new EditorException("This file is too large.");

				ZipArchiveEntry infoEntry = archive.GetEntry(InfoName) ?? throw new InvalidDataException("There is no information");
				Info info = JsonSerializer.Deserialize<Info>(ReadEntry(infoEntry)) ?? new Info();

				if (info.Version > Version)
					throw new EditorException("This backup was made with a newer version of the app.");

				if (info.Expanded != Limits.Expanded)
					throw new EditorException(Limits.Expanded ? "This is a backup of the original game. Restore it there." : "This is a backup of Civilization Expanded. Restore it there.");

				GameBackup backup = new() { Time = info.Time };
				long total = 0;

				foreach (ZipArchiveEntry entry in archive.Entries)
				{
					if (entry.FullName == InfoName || !IsAllowed(entry.FullName))
						continue;

					byte[] file = ReadEntry(entry);

					if ((total += file.Length) > MaximumLength)
						throw new EditorException("This file is too large.");

					if (entry.FullName.StartsWith(GameFolder) && entry.FullName.EndsWith(".SVE") && !EditorFiles.IsSaveLength(file.Length))
						throw new InvalidDataException($"{entry.FullName} has {file.Length} bytes");

					backup.files[entry.FullName] = file;
				}

				return backup;
			}
			catch (Exception e) when (e is not EditorException)
			{
				Console.WriteLine($"Backup: {e.Message}");
				throw new EditorException("This file is damaged, or it isn't a backup from this app.");
			}
		}

		private static byte[] ReadEntry(ZipArchiveEntry entry)
		{
			using Stream stream = entry.Open();
			MemoryStream result = new();
			byte[] buffer = new byte[81920];

			// The length in the file could be wrong
			for (int count; (count = stream.Read(buffer)) > 0;)
			{
				result.Write(buffer, 0, count);

				if (result.Length > MaximumFileLength)
					throw new InvalidDataException($"{entry.FullName} is too large");
			}

			return result.ToArray();
		}

		/// <summary>
		/// Only the files this app writes, and never outside of its folders
		/// </summary>
		private static bool IsAllowed(string name)
		{
			if (name.StartsWith(GameFolder))
				return gameFile.IsMatch(name.Substring(GameFolder.Length));

			if (settings.Contains(name))
				return true;

			if (name == PasswordName)
				return false;

			string[] parts = name.Split('/');

			return parts.Length is 2 or 3 && folders.Contains(parts[0]) &&
				parts.All(part => part.Length is > 0 and <= 120 && part.Trim('.', ' ').Length > 0 && part.IndexOfAny(new char[] { '\\', ':', '\0' }) == -1);
		}

		/// <summary>
		/// Replaces files with the same name, other files stay. An online game that's still on this device isn't changed, because
		/// it's newer than the backup
		/// </summary>
		public void Restore()
		{
			HashSet<string> onlineGames = new();
			string onlineFolder = Path.Combine(OpenCiv1Game.MainPath, "Multiplayer");

			if (Directory.Exists(onlineFolder))
			{
				onlineGames.UnionWith(Directory.GetDirectories(onlineFolder).Select(path => Path.GetFileName(path)!));
			}

			foreach ((string name, byte[] data) in this.files)
			{
				string[] parts = name.Split('/');

				if (parts[0] == "Multiplayer" && parts.Length == 3 && onlineGames.Contains(parts[1]))
					continue;

				string path = name.StartsWith(GameFolder) ? Path.Combine(OpenCiv1Game.GamePath, name.Substring(GameFolder.Length)) : Path.Combine(OpenCiv1Game.MainPath, Path.Combine(parts));

				EditorFiles.Replace(path, temporaryPath => File.WriteAllBytes(temporaryPath, data));
			}

			EnhancementSettings.Reload();
		}
		#endregion
	}
}
