using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv1.Enhancements;

namespace OpenCiv1.UI
{
	/// <summary>
	/// All cities of the player, the ones with problems first. A touch opens the city in the game
	/// </summary>
	public class CityListView : UserControl
	{
		private static readonly IBrush problemBrush = new SolidColorBrush(Color.FromRgb(255, 176, 92));

		private enum SortOrder { Problems, Name, Size, Shields }

		private readonly Action close;
		private readonly Action<int> openCity;
		private readonly Action<int> openQueue;
		private IReadOnlyList<CitySummary>? cities = null;
		private bool onlyProblems = false;
		private SortOrder order = SortOrder.Problems;

		public CityListView(Action close, Action<int> openCity, Action<int> openQueue)
		{
			this.close = close;
			this.openCity = openCity;
			this.openQueue = openQueue;
			this.Background = EditorUi.WindowBrush;
		}

		/// <param name="cities">Null while the game still calculates them</param>
		public void Show(IReadOnlyList<CitySummary>? cities, bool onlyProblems)
		{
			this.cities = cities;
			this.onlyProblems = onlyProblems && (cities == null || cities.Any(city => city.Problems.Count > 0));
			Update();
		}

		private void Update()
		{
			StackPanel list = new() { MaxWidth = 860, Margin = new Thickness(16, 12, 16, 40), Spacing = 6 };
			DockPanel header = new();
			Button back = EditorUi.Button("‹ Game", this.close);

			DockPanel.SetDock(back, Dock.Left);
			header.Children.Add(back);
			header.Children.Add(new TextBlock { Text = "Cities", FontSize = 24, FontWeight = FontWeight.Bold, Foreground = Brushes.White, Margin = new Thickness(12, 6), VerticalAlignment = VerticalAlignment.Center });
			list.Children.Add(header);

			if (this.cities == null)
			{
				list.Children.Add(EditorUi.Text("One moment, please."));
			}
			else if (this.cities.Count == 0)
			{
				list.Children.Add(EditorUi.Text("You have no cities yet."));
			}
			else
			{
				int problemCount = this.cities.Count(city => city.Problems.Count > 0);

				list.Children.Add(EditorUi.Choice(new[] { (false, $"All ({this.cities.Count})"), (true, $"With problems ({problemCount})") }, this.onlyProblems, value => { this.onlyProblems = value; Update(); }));
				list.Children.Add(EditorUi.Choice(new[] { (SortOrder.Problems, "Problems first"), (SortOrder.Name, "Name"), (SortOrder.Size, "Size"), (SortOrder.Shields, "Shields") }, this.order, value => { this.order = value; Update(); }));

				foreach (CitySummary city in Sort(this.cities.Where(city => !this.onlyProblems || city.Problems.Count > 0)))
				{
					list.Children.Add(CreateRow(city));
				}

				if (this.onlyProblems && problemCount == 0)
				{
					list.Children.Add(EditorUi.Text("No city has a problem."));
				}
			}

			this.Content = new ScrollViewer { Content = list };
		}

		private IEnumerable<CitySummary> Sort(IEnumerable<CitySummary> cities) => this.order switch
		{
			SortOrder.Name => cities.OrderBy(city => city.Name, StringComparer.CurrentCultureIgnoreCase),
			SortOrder.Size => cities.OrderByDescending(city => city.Size),
			SortOrder.Shields => cities.OrderByDescending(city => city.Shields),
			// The game delivers them in this order
			_ => cities
		};

		private static string Signed(int value) => (value > 0) ? $"+{value}" : (value < 0) ? $"−{-value}" : "0";

		private Control CreateRow(CitySummary city)
		{
			string production = $"{city.Production}, {(city.Turns == 0 ? "never finished" : city.Turns == 1 ? "next turn" : $"{city.Turns} turns")}";
			string numbers = $"Food {Signed(city.Food)}, shields {Signed(city.Shields)}, trade {city.Trade}";
			StackPanel text = new()
			{
				Spacing = 2,
				Children =
				{
					new TextBlock { Text = $"{city.Name} ({city.Size})", FontSize = 16, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis },
					new TextBlock { Text = production, FontSize = 14, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap },
					new TextBlock { Text = numbers, FontSize = 13, Foreground = EditorUi.SecondaryTextBrush, TextWrapping = TextWrapping.Wrap }
				}
			};

			if (city.Problems.Count > 0)
			{
				text.Children.Add(new TextBlock { Text = "⚠ " + string.Join(", ", city.Problems.Select(problem => problem.Text)), FontSize = 14, Foreground = problemBrush, TextWrapping = TextWrapping.Wrap });
			}

			Button row = EditorUi.Button(city.Name, () => this.openCity(city.ID), EditorUi.ItemBrush);
			row.Content = text;
			row.Height = double.NaN;
			row.Padding = new Thickness(14, 10);
			row.HorizontalAlignment = HorizontalAlignment.Stretch;
			row.HorizontalContentAlignment = HorizontalAlignment.Left;
			AutomationProperties.SetHelpText(row, string.Join(". ", new[] { $"Size {city.Size}", production, numbers }.Concat(city.Problems.Select(problem => problem.Text))));

			if (!EnhancementSettings.IsOn(Enhancement.BuildQueue))
				return row;

			Button queue = EditorUi.Button((city.QueueLength == 0) ? "Queue" : $"Queue ({city.QueueLength})", () => this.openQueue(city.ID));
			AutomationProperties.SetName(queue, $"Queue of {city.Name}");
			queue.Height = double.NaN;
			queue.VerticalAlignment = VerticalAlignment.Stretch;
			DockPanel.SetDock(queue, Dock.Right);

			return new DockPanel { Children = { queue, row } };
		}
	}
}
