global using GameWindow = OpenCiv1.UI.TestWindow;

namespace OpenCiv1.UI
{
	public class TestWindow
	{ }

	/// <summary>The editor must never call a function that waits for the user</summary>
	public static class MessageBox
	{
		public static MessageBoxResult Show(string text, string title, MessageBoxIcon icon) => throw new InvalidOperationException(text);

		public static MessageBoxResult Show(string text, string title, MessageBoxIcon icon, MessageBoxButtons buttons) => throw new InvalidOperationException(text);

		public static MessageBoxResult Show(TestWindow? owner, string text, string title, MessageBoxIcon icon) => throw new InvalidOperationException(text);

		public static MessageBoxResult Show(TestWindow? owner, string text, string title, MessageBoxIcon icon, MessageBoxButtons buttons) => throw new InvalidOperationException(text);
	}

	public static class EditBox
	{
		public static string? ShowEditBoxDialog(TestWindow owner, string title, string? placeholderText, string? defaultValue, int maxTextLength, bool allowEmptyText) =>
			AcceptDefault ? defaultValue : throw new InvalidOperationException(title);

		/// <summary>Only while the game itself is running</summary>
		public static bool AcceptDefault = false;
	}
}

namespace OpenCiv1
{
	public partial class OpenCiv1Game
	{
		static partial void ConfigurePlatformPaths(ref string resourcePath, ref string mainPath, ref string savePath)
		{
			// A temporary folder, the tests never touch the player's files
			mainPath = OpenCiv1.Tests.Program.WorkFolder;
			resourcePath = $"{mainPath}{Path.DirectorySeparatorChar}Civ1{Path.DirectorySeparatorChar}";
			savePath = $"{mainPath}{Path.DirectorySeparatorChar}Saves";
		}
	}
}
