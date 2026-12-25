global using GameWindow = OpenCiv1.UI.GameView;

using Avalonia.Threading;

namespace OpenCiv1.UI
{
	/// <summary>
	/// The same interface as the desktop MessageBox, but shown as an overlay inside of the game view
	/// </summary>
	public static class MessageBox
	{
		public static MessageBoxResult Show(string text, string title, MessageBoxIcon icon) =>
			Show(GameView.Current, text, title, icon, MessageBoxButtons.OK);

		public static MessageBoxResult Show(string text, string title, MessageBoxIcon icon, MessageBoxButtons buttons) =>
			Show(GameView.Current, text, title, icon, buttons);

		public static MessageBoxResult Show(GameView? owner, string text, string title, MessageBoxIcon icon) =>
			Show(owner, text, title, icon, MessageBoxButtons.OK);

		public static MessageBoxResult Show(GameView? owner, string text, string title, MessageBoxIcon icon, MessageBoxButtons buttons)
		{
			(string, MessageBoxResult)[] choices = buttons switch
			{
				MessageBoxButtons.OK => [("OK", MessageBoxResult.OK)],
				MessageBoxButtons.OKCancel => [("OK", MessageBoxResult.OK), ("Cancel", MessageBoxResult.Cancel)],
				MessageBoxButtons.YesNo => [("Yes", MessageBoxResult.Yes), ("No", MessageBoxResult.No)],
				MessageBoxButtons.YesNoCancel => [("Yes", MessageBoxResult.Yes), ("No", MessageBoxResult.No), ("Cancel", MessageBoxResult.Cancel)],
				MessageBoxButtons.RetryCancel => [("Retry", MessageBoxResult.Retry), ("Cancel", MessageBoxResult.Cancel)],
				_ => throw new NotSupportedException($"Message box buttons {buttons} are not supported")
			};

			if (owner == null || Dispatcher.UIThread.CheckAccess())
			{
				// The UI thread can't wait for the answer
				throw new InvalidOperationException($"The message can be shown only from the game thread: {text}");
			}

			return owner.Ask(title, text, choices);
		}
	}

	/// <summary>
	/// The same interface as the desktop EditBox, but shown as an overlay inside of the game view
	/// </summary>
	public static class EditBox
	{
		public static string? ShowEditBoxDialog(GameView owner, string title, string? placeholderText, string? defaultValue, int maxTextLength, bool allowEmptyText) =>
			owner.AskText(title, placeholderText, defaultValue, maxTextLength, allowEmptyText);
	}
}
