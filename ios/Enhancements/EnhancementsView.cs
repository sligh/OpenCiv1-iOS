using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv1.Enhancements;

namespace OpenCiv1.UI
{
	/// <summary>
	/// The switches for everything that isn't a part of the original game
	/// </summary>
	public class EnhancementsView : UserControl
	{
		private readonly Action close;
		private readonly StackPanel list = new() { MaxWidth = 760, Margin = new Thickness(16, 12, 16, 40), Spacing = 6 };

		public EnhancementsView(Action close)
		{
			this.close = close;
			this.Background = EditorUi.WindowBrush;
			this.Content = new ScrollViewer { Content = this.list };
		}

		/// <param name="backText">Where the page was opened, 'Start' or 'Game'</param>
		public void Open(string backText)
		{
			int count = EnhancementSettings.All.Count(info => EnhancementSettings.IsOn(info.Enhancement));
			DockPanel header = new();
			Button back = EditorUi.Button("‹ " + backText, this.close);

			DockPanel.SetDock(back, Dock.Left);
			header.Children.Add(back);
			header.Children.Add(new TextBlock { Text = "Enhancements", FontSize = 24, FontWeight = FontWeight.Bold, Foreground = Brushes.White, Margin = new Thickness(12, 6), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });

			this.list.Children.Clear();
			this.list.Children.Add(header);
			this.list.Children.Add(EditorUi.Text((count == 0) ? "Everything is off. You play the original game." : $"{count} of {EnhancementSettings.All.Count} are on. You can change them at any time, also during a game."));
			this.list.Children.Add(EditorUi.Row(
				EditorUi.Button("Original game", () => { EnhancementSettings.SetAll(false); Open(backText); }, (count == 0) ? EditorUi.AccentBrush : null),
				EditorUi.Button("Everything on", () => { EnhancementSettings.SetAll(true); Open(backText); }, (count == EnhancementSettings.All.Count) ? EditorUi.AccentBrush : null)));
			this.list.Children.Add(EditorUi.Heading("Help while you play. The rules stay the same"));

			foreach (EnhancementInfo info in EnhancementSettings.All)
			{
				this.list.Children.Add(CreateSwitch(info, backText));
			}
		}

		private Control CreateSwitch(EnhancementInfo info, string backText)
		{
			bool on = EnhancementSettings.IsOn(info.Enhancement);
			Border state = new()
			{
				Background = on ? EditorUi.AccentBrush : EditorUi.ButtonBrush,
				CornerRadius = new CornerRadius(8),
				Width = 56,
				Height = 36,
				Margin = new Thickness(12, 0, 0, 0),
				VerticalAlignment = VerticalAlignment.Center,
				Child = new TextBlock { Text = on ? "On" : "Off", FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
			};
			StackPanel text = new()
			{
				Spacing = 3,
				VerticalAlignment = VerticalAlignment.Center,
				Children =
				{
					new TextBlock { Text = info.Name, FontSize = 16, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap },
					new TextBlock { Text = info.Description, FontSize = 14, Foreground = EditorUi.SecondaryTextBrush, TextWrapping = TextWrapping.Wrap }
				}
			};

			DockPanel.SetDock(state, Dock.Right);

			// The whole row is the switch
			Button row = EditorUi.Button(info.Name, () => { EnhancementSettings.Set(info.Enhancement, !on); Open(backText); }, EditorUi.ItemBrush);
			row.Content = new DockPanel { Children = { state, text } };
			row.Height = double.NaN;
			row.MinHeight = 60;
			row.Padding = new Thickness(14, 10);
			row.HorizontalAlignment = HorizontalAlignment.Stretch;
			row.HorizontalContentAlignment = HorizontalAlignment.Stretch;
			AutomationProperties.SetName(row, $"{info.Name}, {(on ? "on" : "off")}");
			AutomationProperties.SetHelpText(row, info.Description);

			return row;
		}
	}
}
