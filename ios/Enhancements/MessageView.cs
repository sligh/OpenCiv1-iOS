using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv1.Enhancements;

namespace OpenCiv1.UI
{
	/// <summary>
	/// The messages and questions of the game in large letters, over the lower part of the picture
	/// </summary>
	public class MessageView : UserControl
	{
		private const string AnyKey = "Press any key to continue.";

		private ReadableMessage? shown = null;

		/// <summary>Speaks a text, if somebody uses the device without looking at it</summary>
		public static Action<string>? Announce = null;

		public MessageView()
		{
			this.IsVisible = false;
			this.VerticalAlignment = VerticalAlignment.Bottom;
			this.HorizontalAlignment = HorizontalAlignment.Center;
			this.MaxWidth = 640;
			this.Margin = new Thickness(8);
		}

		public void Show(ReadableMessage? message)
		{
			if (message == this.shown)
				return;

			this.shown = message;
			this.IsVisible = message != null;

			if (message == null)
			{
				this.Content = null;
				return;
			}

			string text = (message.Text != AnyKey) ? message.Text.Replace("\n" + AnyKey, "") : "";
			StackPanel panel = new() { Spacing = 4 };

			if (text.Length > 0)
			{
				panel.Children.Add(new TextBlock { Text = text, FontSize = 20, Foreground = Brushes.White, Margin = new Thickness(4, 2, 4, 8), TextWrapping = TextWrapping.Wrap });
			}

			foreach (ReadableOption option in message.Options)
			{
				Button button = EditorUi.Button(option.Text, () => message.Choose(option.Index), option.Checked ? EditorUi.AccentBrush : null);

				button.Content = new TextBlock { Text = (option.Checked ? "✓ " : "") + option.Text, FontSize = 19, TextWrapping = TextWrapping.Wrap };
				button.Height = double.NaN;
				button.MinHeight = 48;
				button.Padding = new Thickness(11, 8);
				button.HorizontalAlignment = HorizontalAlignment.Stretch;
				button.HorizontalContentAlignment = HorizontalAlignment.Left;
				button.IsEnabled = option.Enabled;
				AutomationProperties.SetName(button, option.Text + (option.Checked ? ", chosen" : ""));
				panel.Children.Add(button);
			}

			Button close = EditorUi.Button((message.Options.Count > 0) ? "Close" : "Continue", () => message.Choose(ReadableMessage.Closed), (message.Options.Count > 0) ? null : EditorUi.AccentBrush);
			close.HorizontalAlignment = HorizontalAlignment.Right;
			close.MinHeight = 48;
			close.Margin = new Thickness(2, 6, 2, 2);
			// Always visible, also below a long list
			DockPanel.SetDock(close, Dock.Bottom);

			this.Content = new Border
			{
				Background = EditorUi.PanelBrush,
				CornerRadius = new CornerRadius(12),
				Padding = new Thickness(10),
				Child = new DockPanel { Children = { close, new ScrollViewer { Content = panel } } }
			};

			Announce?.Invoke(string.Join(". ", new[] { text.Replace('\n', ' ') }.Concat(message.Options.Where(option => option.Enabled).Select(option => option.Text)).Where(part => part.Length > 0)));
		}
	}
}
