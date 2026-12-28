using Avalonia.Platform.Storage;

namespace OpenCiv1
{
	public partial class OpenCiv1Game
	{
		static partial void ConfigurePlatformPaths(ref string resourcePath, ref string mainPath, ref string savePath)
		{
			// Visible in the Files app as 'On My iPad/OpenCiv1'
			mainPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
			resourcePath = $"{mainPath}{Path.DirectorySeparatorChar}Civ1{Path.DirectorySeparatorChar}";
#if EXPANDED
			// The pictures and texts are the ones of the original game. Everything else has its own place, so the two games never touch each other's files
			mainPath = $"{mainPath}{Path.DirectorySeparatorChar}{GameFiles.ExpandedFolder}";
			gameFilePath = $"{mainPath}{Path.DirectorySeparatorChar}Games{Path.DirectorySeparatorChar}";
			Directory.CreateDirectory(gameFilePath);
#endif
			savePath = $"{mainPath}{Path.DirectorySeparatorChar}Saves";
		}
	}

	/// <summary>
	/// Finds, imports and checks the files from the Original game
	/// </summary>
	public static class GameFiles
	{
		/// <summary>The folder of Civilization Expanded in the folder of the app</summary>
		public const string ExpandedFolder = "Expanded";

		private static readonly HashSet<string> requiredFiles = new(OpenCiv1Game.RequiredResourceFiles.Select(name => name.ToUpperInvariant()));

		private static bool IsSaveFile(string upperName) => upperName == "FAME.DTA" ||
			(upperName.StartsWith("CIVIL") && (upperName.EndsWith(".SVE") || upperName.EndsWith(".MAP")));

		private static bool IsGameFile(string upperName) => requiredFiles.Contains(upperName) || IsSaveFile(upperName) ||
			upperName == OpenCiv1.Audio.SoundDriver.FileName;

		public static List<string> GetMissingFiles()
		{
			return requiredFiles.Where(name => !File.Exists(OpenCiv1Game.ResourcePath + name)).OrderBy(name => name).ToList();
		}

		/// <summary>
		/// Files copied with Finder or the Files app can be in any folder and letter case, while the game expects
		/// upper case names in one folder and iPad file system is case sensitive
		/// </summary>
		public static void CollectFiles()
		{
			Directory.CreateDirectory(OpenCiv1Game.ResourcePath);

			HashSet<string> existing = new(Directory.GetFiles(OpenCiv1Game.ResourcePath).Select(path => Path.GetFileName(path)));

			string root = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
			string expanded = Path.Combine(root, ExpandedFolder) + Path.DirectorySeparatorChar;

			foreach (string path in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
			{
				// The saved games of Civilization Expanded have the same names
				if (path.StartsWith(expanded, StringComparison.OrdinalIgnoreCase))
					continue;

				string name = Path.GetFileName(path);
				string upperName = name.ToUpperInvariant();

				// Never replace a file the game already uses
				if (IsGameFile(upperName) && existing.Add(upperName))
				{
					File.Move(path, OpenCiv1Game.ResourcePath + upperName);
				}
			}
		}

		/// <summary>
		/// Copies the game files from a folder selected by the user, including its sub folders
		/// </summary>
		public static async Task<int> ImportAsync(IStorageFolder folder, int depth = 0)
		{
			int count = 0;

			Directory.CreateDirectory(OpenCiv1Game.ResourcePath);

			await foreach (IStorageItem item in folder.GetItemsAsync())
			{
				string upperName = item.Name.ToUpperInvariant();

				if (item is IStorageFolder subFolder)
				{
					if (depth < 3)
					{
						count += await ImportAsync(subFolder, depth + 1);
					}
				}
				else if (item is IStorageFile file && IsGameFile(upperName) && !File.Exists(OpenCiv1Game.ResourcePath + upperName))
				{
					string temporaryPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

					using (Stream input = await file.OpenReadAsync())
					using (FileStream output = new(temporaryPath, FileMode.Create))
					{
						await input.CopyToAsync(output);
					}

					File.Move(temporaryPath, OpenCiv1Game.ResourcePath + upperName);
					count++;
				}
			}

			return count;
		}
	}
}
