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
		private string goal = "";
		private readonly StackPanel list = new() { MaxWidth = 760, Margin = new Thickness(16, 12, 16, 40), Spacing = 6 };

		public EnhancementsView(Action close)
		{
			this.close = close;
			this.Background = EditorUi.WindowBrush;
			this.Content = new ScrollViewer { Content = this.list };
		}

		/// <param name="backText">Where the page was opened, 'Start' or 'Game'</param>
		/// <param name="gameRules">The rules of the running game, they can't be changed any more</param>
		/// <param name="goal">The goal of the running game and how far the player is</param>
		public void Open(string backText, GameRules? gameRules = null, string goal = "")
		{
			this.goal = goal;
			int count = EnhancementSettings.All.Count(info => EnhancementSettings.IsOn(info.Enhancement));
			DockPanel header = new();
			Button back = EditorUi.Button("‹ " + backText, this.close);

			DockPanel.SetDock(back, Dock.Left);
			header.Children.Add(back);
			header.Children.Add(new TextBlock { Text = "Enhancements", FontSize = 24, FontWeight = FontWeight.Bold, Foreground = Brushes.White, Margin = new Thickness(12, 6), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });

			this.list.Children.Clear();
			this.list.Children.Add(header);
			if (goal.Length > 0)
			{
				this.list.Children.Add(EditorUi.Heading("Your goal"));
				this.list.Children.Add(EditorUi.Text(goal));
			}

			this.list.Children.Add(EditorUi.Text((count == 0) ? "Everything is off. The game shows only what the original shows." : $"{count} of {EnhancementSettings.All.Count} are on. You can change them at any time, also during a game."));
			this.list.Children.Add(EditorUi.Row(
				EditorUi.Button("Everything off", () => { EnhancementSettings.SetAll(false); Open(backText, gameRules, this.goal); }, (count == 0) ? EditorUi.AccentBrush : null),
				EditorUi.Button("Everything on", () => { EnhancementSettings.SetAll(true); Open(backText, gameRules, this.goal); }, (count == EnhancementSettings.All.Count) ? EditorUi.AccentBrush : null)));
			this.list.Children.Add(EditorUi.Heading("Help while you play. The rules stay the same"));

			foreach (EnhancementInfo info in EnhancementSettings.All)
			{
				this.list.Children.Add(CreateSwitch(info, backText, gameRules));
			}

			if (EnhancementSettings.IsOn(Enhancement.Statistics))
			{
				this.list.Children.Add(EditorUi.Heading("Your finished games"));
				this.list.Children.AddRange(StatisticsControls.Create(GameStatistics.Load(), name => ShowFilm(name, () => Open(backText, gameRules, this.goal))));
			}

			this.list.Children.Add(EditorUi.Heading("Automatic backup"));
			this.list.Children.Add(new BackupControls(gameRules == null));

			if (gameRules != null)
			{
				this.list.Children.Add(EditorUi.Heading("Rules of this game"));
				this.list.Children.Add(EditorUi.Text(RulesControls.Describe(gameRules) + " They stay the same until the game ends."));
				return;
			}

			GameRules rules = GameRules.LoadForNewGames();

			this.list.Children.Add(EditorUi.Heading("House rules for new games"));
			this.list.Children.Add(EditorUi.Text(RulesControls.Describe(rules) + " You choose them before a game starts. Games you have already started keep their rules."));
			this.list.Children.AddRange(RulesControls.Create(rules, () => { rules.SaveForNewGames(); Open(backText); }));
		}

		private void ShowFilm(string name, Action back)
		{
			this.list.Children.Clear();
			this.list.Children.Add(EditorUi.Row(EditorUi.Button("‹ Back", back)));

			try
			{
				MapFilm film = MapFilm.Load(name);

				this.list.Children.Add(EditorUi.Heading(film.Title));
				this.list.Children.Add(new FilmPlayer(film));
			}
			catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
			{
				this.list.Children.Add(EditorUi.Text($"The film can't be shown: {e.Message}"));
			}
		}

		private Control CreateSwitch(EnhancementInfo info, string backText, GameRules? gameRules)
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
			Button row = EditorUi.Button(info.Name, () => { EnhancementSettings.Set(info.Enhancement, !on); Open(backText, gameRules, this.goal); }, EditorUi.ItemBrush);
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
