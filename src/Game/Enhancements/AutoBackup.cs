using OpenCiv1.Editor;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpenCiv1.Enhancements
{
	/// <summary>
	/// A folder outside of the app, for example in iCloud Drive. The platform decides how to get there
	/// </summary>
	public interface IBackupFolder
	{
		/// <summary>
		/// Lets the player choose a folder
		/// </summary>
		/// <returns>The name for the player and the data to find the folder again, null if nothing was chosen</returns>
		Task<(string Name, string Reference)?> ChooseAsync();

		/// <summary>
		/// Calls the action with the path while the folder can be used
		/// </summary>
		void Access(string reference, Action<string> action);
	}

	/// <summary>
	/// Writes a backup to the folder of the player whenever something has changed, and keeps the newest ones
	/// </summary>
	public static class AutoBackup
	{
		public const int BackupCount = 10;

		private class Settings
		{
			public string FolderName { get; set; } = "";
			public string Reference { get; set; } = "";
			/// <summary>Several devices can use the same folder</summary>
			public string DeviceID { get; set; } = "";
			public DateTime LastTime { get; set; }
			public string LastFingerprint { get; set; } = "";
			public string LastError { get; set; } = "";
		}

		private static readonly object runLock = new();

		/// <summary>Set by the platform host</summary>
		public static IBackupFolder? Folder = null;
		public static string DeviceName = "Device";

		private static string FilePath => Path.Combine(OpenCiv1Game.MainPath, "Backup.json");

		private static string SafetyFolder => Path.Combine(OpenCiv1Game.MainPath, "Backups");

		/// <summary>Empty if automatic backups are off</summary>
		public static string FolderName => Load().FolderName;

		public static DateTime LastTime => Load().LastTime;

		public static string LastError => Load().LastError;

		public static async Task<bool> ChooseFolderAsync()
		{
			if (Folder == null || await Folder.ChooseAsync() is not (string name, string reference))
				return false;

			lock (runLock)
			{
				Settings settings = Load();

				settings.FolderName = name;
				settings.Reference = reference;
				settings.LastFingerprint = "";
				settings.LastError = "";
				settings.LastTime = default;

				if (settings.DeviceID.Length == 0)
				{
					settings.DeviceID = Guid.NewGuid().ToString("N").Substring(0, 4);
				}

				Save(settings);
			}

			return true;
		}

		/// <summary>
		/// The files in the folder stay
		/// </summary>
		public static void Stop()
		{
			lock (runLock)
			{
				Save(new Settings { DeviceID = Load().DeviceID });
			}
		}

		/// <param name="always">Also if nothing has changed since the last one</param>
		/// <returns>True if a backup was written</returns>
		public static bool Run(bool always = false)
		{
			lock (runLock)
			{
				Settings settings = Load();

				if (Folder == null || settings.Reference.Length == 0)
					return false;

				try
				{
					GameBackup backup = GameBackup.Create();
					string fingerprint = backup.GetFingerprint();

					if (backup.IsEmpty || (!always && fingerprint == settings.LastFingerprint))
						return false;

					byte[] data = backup.Write();
					bool written = false;

					Folder.Access(settings.Reference, folder =>
					{
						string prefix = $"Civilization {(Limits.Expanded ? "Expanded " : "")}{EditorFiles.GetSafeName(DeviceName)} {settings.DeviceID} ";
						string path = Path.Combine(folder, $"{prefix}{backup.Time:yyyy-MM-dd HHmmss}.zip");

						EditorFiles.Replace(path, temporaryPath => File.WriteAllBytes(temporaryPath, data));
						written = true;

						// Only the old ones from this device. The names have the date
						Regex own = new($"^{Regex.Escape(prefix)}[0-9]{{4}}-[0-9]{{2}}-[0-9]{{2}} [0-9]{{6}}\\.zip$", RegexOptions.CultureInvariant);

						foreach (string old in Directory.GetFiles(folder).Where(file => own.IsMatch(Path.GetFileName(file))).OrderByDescending(file => Path.GetFileName(file), StringComparer.Ordinal).Skip(BackupCount))
						{
							File.Delete(old);
						}
					});

					if (!written)
						throw new IOException("The folder can't be used.");

					settings.LastTime = backup.Time;
					settings.LastFingerprint = fingerprint;
					settings.LastError = "";
					Save(settings);

					return true;
				}
				catch (Exception e)
				{
					Console.WriteLine($"Backup: {e}");
					settings.LastError = e.Message;
					Save(settings);

					return false;
				}
			}
		}

		/// <summary>
		/// Restores a backup. What was there before is kept as a backup in the app
		/// </summary>
		public static void Restore(GameBackup backup)
		{
			lock (runLock)
			{
				GameBackup before = GameBackup.Create();

				if (!before.IsEmpty)
				{
					string path = Path.Combine(SafetyFolder, $"Before restore {before.Time:yyyy-MM-dd HHmmss}.zip");

					EditorFiles.Replace(path, temporaryPath => File.WriteAllBytes(temporaryPath, before.Write()));
				}

				backup.Restore();
			}
		}

		private static Settings Load()
		{
			try
			{
				if (File.Exists(FilePath) && JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) is Settings settings)
					return settings;
			}
			catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
			{
				Console.WriteLine($"{FilePath}: {e.Message}");
			}

			return new Settings();
		}

		private static void Save(Settings settings) =>
			EditorFiles.Replace(FilePath, path => File.WriteAllText(path, JsonSerializer.Serialize(settings)));
	}
}
