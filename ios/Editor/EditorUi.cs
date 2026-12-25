using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Layout;
using Avalonia.Media;

namespace OpenCiv1.UI
{
	/// <summary>
	/// The controls used by the editor, large enough for a finger
	/// </summary>
	public static class EditorUi
	{
		public static readonly IBrush WindowBrush = new SolidColorBrush(Color.FromRgb(14, 14, 18));
		public static readonly IBrush PanelBrush = new SolidColorBrush(Color.FromRgb(28, 28, 32));
		public static readonly IBrush ButtonBrush = new SolidColorBrush(Color.FromRgb(62, 62, 72));
		public static readonly IBrush ItemBrush = new SolidColorBrush(Color.FromRgb(42, 42, 48));
		public static readonly IBrush AccentBrush = new SolidColorBrush(Color.FromRgb(40, 96, 160));
		public static readonly IBrush DangerBrush = new SolidColorBrush(Color.FromRgb(140, 44, 44));
		public static readonly IBrush SecondaryTextBrush = new SolidColorBrush(Color.FromRgb(180, 180, 190));

		public static Button Button(string text, Action action, IBrush? background = null)
		{
			Button button = new()
			{
				Content = new TextBlock { Text = text, FontSize = 15, TextTrimming = TextTrimming.CharacterEllipsis },
				Background = background ?? ButtonBrush,
				Foreground = Brushes.White,
				Height = 44,
				MinWidth = 44,
				Margin = new Thickness(2),
				Padding = new Thickness(11, 0),
				CornerRadius = new CornerRadius(8),
				Focusable = false,
				HorizontalContentAlignment = HorizontalAlignment.Center,
				VerticalContentAlignment = VerticalAlignment.Center
			};

			AutomationProperties.SetName(button, text);
			button.Click += (_, _) => action();

			return button;
		}

		/// <summary>
		/// A row of buttons, the selected one is highlighted
		/// </summary>
		public static Control Choice<T>(IEnumerable<(T Value, string Text)> items, T selected, Action<T> select)
		{
			WrapPanel panel = new();

			foreach ((T value, string text) in items)
			{
				panel.Children.Add(Button(text, () => select(value), EqualityComparer<T>.Default.Equals(value, selected) ? AccentBrush : ButtonBrush));
			}

			return panel;
		}

		public static Control Toggle(string text, bool value, Action<bool> change)
		{
			Button button = Button((value ? "✓ " : "") + text, () => change(!value), value ? AccentBrush : ButtonBrush);
			AutomationProperties.SetName(button, $"{text}, {(value ? "on" : "off")}");

			return button;
		}

		public static TextBlock Heading(string text) =>
			new() { Text = text, FontSize = 16, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, Margin = new Thickness(2, 12, 2, 2), TextWrapping = TextWrapping.Wrap };

		public static TextBlock Text(string text) =>
			new() { Text = text, FontSize = 14, Foreground = SecondaryTextBrush, Margin = new Thickness(2), TextWrapping = TextWrapping.Wrap };

		public static Control Row(params Control[] controls)
		{
			WrapPanel panel = new();
			panel.Children.AddRange(controls);

			return panel;
		}

		private static Control Labeled(string label, Control control)
		{
			Grid grid = new() { ColumnDefinitions = new ColumnDefinitions("112,*"), Margin = new Thickness(2) };
			grid.Children.Add(new TextBlock { Text = label, FontSize = 14, Foreground = SecondaryTextBrush, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
			Grid.SetColumn(control, 1);
			grid.Children.Add(control);

			return grid;
		}

		public static Control Select<T>(string label, IReadOnlyList<(T Value, string Text)> items, T selected, Action<T> select)
		{
			ComboBox box = new()
			{
				ItemsSource = items.Select(item => item.Text).ToArray(),
				SelectedIndex = items.ToList().FindIndex(item => EqualityComparer<T>.Default.Equals(item.Value, selected)),
				HorizontalAlignment = HorizontalAlignment.Stretch,
				MinHeight = 44,
				FontSize = 15,
				MaxDropDownHeight = 480
			};

			AutomationProperties.SetName(box, label);

			box.SelectionChanged += (_, _) =>
			{
				if (box.SelectedIndex >= 0)
				{
					select(items[box.SelectedIndex].Value);
				}
			};

			return (label.Length == 0) ? box : Labeled(label, box);
		}

		public static Control TextInput(string label, string value, int maximumLength, Action<string> change)
		{
			TextBox box = CreateTextBox(label, value, maximumLength);
			bool done = false;

			void Accept()
			{
				// Losing the focus also happens when the panel is replaced after Enter
				if (!done && (box.Text ?? "") != value)
				{
					done = true;
					change(box.Text ?? "");
				}
			}

			box.LostFocus += (_, _) => Accept();
			box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Accept(); } };

			return Labeled(label, box);
		}

		/// <summary>
		/// A text that is used immediately, for pages which aren't built again with each change
		/// </summary>
		public static Control LiveTextInput(string label, string value, int maximumLength, Action<string> change, Action? accept = null)
		{
			TextBox box = CreateTextBox(label, value, maximumLength);

			// Also raised for the first text
			box.TextChanged += (_, _) =>
			{
				string text = (box.Text ?? "").Trim();

				if (text != value)
				{
					value = text;
					change(text);
				}
			};
			box.KeyDown += (_, e) => { if (e.Key == Key.Enter && accept != null) { e.Handled = true; accept(); } };

			return Labeled(label, box);
		}

		private static TextBox CreateTextBox(string name, string value, int maximumLength)
		{
			TextBox box = new() { Text = value, MaxLength = maximumLength, FontSize = 15, MinHeight = 44, VerticalContentAlignment = VerticalAlignment.Center };
			AutomationProperties.SetName(box, name);

			return box;
		}

		/// <summary>
		/// A number with buttons to change it, and which can also be typed
		/// </summary>
		public static Control Number(string label, int value, int minimum, int maximum, int step, Action<int> change)
		{
			TextBox box = CreateTextBox(label, value.ToString(), 7);
			bool done = false;

			box.MinWidth = 0;
			box.TextAlignment = TextAlignment.Center;
			TextInputOptions.SetContentType(box, TextInputContentType.Number);

			void Set(int newValue)
			{
				newValue = Math.Clamp(newValue, minimum, maximum);

				if (!done && newValue != value)
				{
					done = true;
					change(newValue);
				}
				else if (!done)
				{
					box.Text = value.ToString();
				}
			}

			int Typed() => int.TryParse(box.Text, out int typed) ? typed : value;

			box.LostFocus += (_, _) => Set(Typed());
			box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Set(Typed()); } };

			Button less = Button("−", () => Set(Typed() - step));
			Button more = Button("+", () => Set(Typed() + step));
			AutomationProperties.SetName(less, $"{label} less");
			AutomationProperties.SetName(more, $"{label} more");

			Grid grid = new() { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
			Grid.SetColumn(box, 1);
			Grid.SetColumn(more, 2);
			grid.Children.AddRange(new Control[] { less, box, more });

			return Labeled(label, grid);
		}

		public static StackPanel Stack(params Control[] controls)
		{
			StackPanel panel = new() { Spacing = 2 };
			panel.Children.AddRange(controls);

			return panel;
		}

		/// <summary>
		/// A row of a list with a title and a description
		/// </summary>
		public static Control ListItem(string title, string details, Action action, params Control[] buttons)
		{
			StackPanel text = new()
			{
				VerticalAlignment = VerticalAlignment.Center,
				Children = { new TextBlock { Text = title, FontSize = 16, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis } }
			};

			if (details.Length > 0)
			{
				text.Children.Add(new TextBlock { Text = details, FontSize = 13, Foreground = SecondaryTextBrush, TextTrimming = TextTrimming.CharacterEllipsis });
			}

			Button main = Button(title, action, ItemBrush);
			main.Content = text;
			main.Height = double.NaN;
			main.MinHeight = 56;
			main.HorizontalAlignment = HorizontalAlignment.Stretch;
			main.HorizontalContentAlignment = HorizontalAlignment.Left;

			DockPanel row = new();
			StackPanel right = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
			right.Children.AddRange(buttons);
			DockPanel.SetDock(right, Dock.Right);
			row.Children.Add(right);
			row.Children.Add(main);

			return row;
		}
	}
}
