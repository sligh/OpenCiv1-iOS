using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv1.Enhancements;

namespace OpenCiv1.UI
{
	/// <summary>
	/// What a city builds one after the other. Each change goes to the game, which answers with the new page
	/// </summary>
	public class QueueView : UserControl
	{
		private enum ItemKind { Improvements, Units, Wonders }

		private readonly Action close;
		private readonly Action<int, int[]> change;
		private readonly ScrollViewer scroll = new();
		private QueuePage? page = null;
		private ItemKind kind = ItemKind.Improvements;

		public QueueView(Action close, Action<int, int[]> change)
		{
			this.close = close;
			this.change = change;
			this.Background = EditorUi.WindowBrush;
			this.Content = this.scroll;
		}

		/// <param name="page">Null while the game still calculates it</param>
		public void Show(QueuePage? page)
		{
			if (page == null || page.CityID != this.page?.CityID)
			{
				this.kind = ItemKind.Improvements;
				this.scroll.Offset = default;
			}

			this.page = page;
			Update();
		}

		private void Update()
		{
			StackPanel list = new() { MaxWidth = 760, Margin = new Thickness(16, 12, 16, 40), Spacing = 6 };
			DockPanel header = new();
			Button back = EditorUi.Button("‹ Cities", this.close);

			DockPanel.SetDock(back, Dock.Left);
			header.Children.Add(back);
			header.Children.Add(new TextBlock { Text = (this.page == null) ? "Build queue" : $"{this.page.CityName} builds", FontSize = 24, FontWeight = FontWeight.Bold, Foreground = Brushes.White, Margin = new Thickness(12, 6), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
			list.Children.Add(header);
			this.scroll.Content = list;

			if (this.page is not QueuePage page)
			{
				list.Children.Add(EditorUi.Text("One moment, please."));
				return;
			}

			int[] items = page.Items.Select(item => item.ID).ToArray();

			list.Children.Add(CreateRow($"Now: {page.Current.Name}", FormatTurns(page.Current.Turns)));

			for (int i = 0; i < items.Length; i++)
			{
				int index = i;
				List<Button> buttons = new();

				if (i > 0)
				{
					buttons.Add(CreateButton("▲", $"{page.Items[i].Name} earlier", () => Change(Move(items, index, index - 1))));
				}

				buttons.Add(CreateButton("✕", $"Remove {page.Items[i].Name}", () => Change(items.Where((_, position) => position != index))));
				list.Children.Add(CreateRow($"{i + 1}. {page.Items[i].Name}", FormatTurns(page.Items[i].Turns), buttons.ToArray()));
			}

			list.Children.Add(EditorUi.Text((items.Length == 0) ? "Nothing comes after it yet. Choose something below." :
				(page.Items[^1].IsUnit) ? $"The city goes on with {page.Items[^1].Name} until you choose something else." : "Then the game asks you again."));

			list.Children.Add(EditorUi.Heading("Add"));

			if (items.Length >= BuildQueues.MaximumLength)
			{
				list.Children.Add(EditorUi.Text("The queue is full."));
				return;
			}

			list.Children.Add(EditorUi.Choice(new[] { (ItemKind.Improvements, "Buildings"), (ItemKind.Units, "Units"), (ItemKind.Wonders, "Wonders") }, this.kind, value => { this.kind = value; Update(); }));

			BuildItem[] choices = page.Choices.Where(item => (item.IsUnit ? ItemKind.Units : item.IsWonder ? ItemKind.Wonders : ItemKind.Improvements) == this.kind).ToArray();

			foreach (BuildItem item in choices)
			{
				Button button = EditorUi.Button(item.Name, () => Change(items.Append(item.ID)), EditorUi.ItemBrush);
				button.Content = CreateText("+ " + item.Name, FormatTurns(item.Turns));
				button.Height = double.NaN;
				button.MinHeight = 48;
				button.Padding = new Thickness(14, 6);
				button.HorizontalAlignment = HorizontalAlignment.Stretch;
				button.HorizontalContentAlignment = HorizontalAlignment.Left;
				AutomationProperties.SetName(button, $"Add {item.Name}, {FormatTurns(item.Turns)}");
				list.Children.Add(button);
			}

			if (choices.Length == 0)
			{
				list.Children.Add(EditorUi.Text("This city can't build any of them now."));
			}
		}

		private void Change(IEnumerable<int> items)
		{
			if (this.page != null)
			{
				this.change(this.page.CityID, items.ToArray());
			}
		}

		private static IEnumerable<int> Move(int[] items, int from, int to)
		{
			List<int> list = items.ToList();
			int item = list[from];

			list.RemoveAt(from);
			list.Insert(to, item);

			return list;
		}

		private static string FormatTurns(int turns) => (turns == 0) ? "no shields for it" : (turns == 1) ? "1 turn" : $"{turns} turns";

		private static Button CreateButton(string text, string name, Action action)
		{
			Button button = EditorUi.Button(text, action);
			AutomationProperties.SetName(button, name);

			return button;
		}

		private static StackPanel CreateText(string title, string details) => new()
		{
			VerticalAlignment = VerticalAlignment.Center,
			Children =
			{
				new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis },
				new TextBlock { Text = details, FontSize = 13, Foreground = EditorUi.SecondaryTextBrush }
			}
		};

		private static Control CreateRow(string title, string details, params Button[] buttons)
		{
			StackPanel right = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

			right.Children.AddRange(buttons);
			DockPanel.SetDock(right, Dock.Right);

			return new Border { Background = EditorUi.PanelBrush, CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 6), MinHeight = 52, Child = new DockPanel { Children = { right, CreateText(title, details) } } };
		}
	}
}
