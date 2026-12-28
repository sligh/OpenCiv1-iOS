using Foundation;
using OpenCiv1.Enhancements;
using UIKit;

namespace OpenCiv1.UI
{
	/// <summary>
	/// What the platform gives to Civilization Expanded, the same as Main.cs does for the original game
	/// </summary>
	public static class ExpandedApp
	{
		public static void Prepare(Func<double> getTextScale)
		{
			OpenCiv1.Editor.EditorFiles.BuiltInFolder = NSBundle.MainBundle.ResourcePath;
			Sharing.ShowFile = ShareSheet.Show;
			TextSize.GetDeviceScale = getTextScale;
			MessageView.Announce = text =>
			{
				if (UIAccessibility.IsVoiceOverRunning)
				{
					UIAccessibility.PostNotification(UIAccessibilityPostNotification.Announcement, new NSString(text));
				}
			};
			AutoBackup.Folder = new BackupFolder();
			AutoBackup.DeviceName = UIDevice.CurrentDevice.Model;
			CopySettings();
		}

		/// <summary>
		/// The first time it has the enhancements the player has chosen in the original game, then each game keeps its own
		/// </summary>
		private static void CopySettings()
		{
			const string name = "Enhancements.json";
			string original = Path.Combine(Path.GetDirectoryName(OpenCiv1Game.MainPath)!, name), own = Path.Combine(OpenCiv1Game.MainPath, name);

			try
			{
				if (File.Exists(original) && !File.Exists(own))
				{
					File.Copy(original, own);
				}
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
				Console.WriteLine($"Settings: {e.Message}");
			}
		}
	}
}
