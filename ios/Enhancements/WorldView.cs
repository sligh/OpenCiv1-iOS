using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv1.Enhancements;
using OpenCiv1.Graphics;

namespace OpenCiv1.UI
{
	/// <summary>
	/// The map of the running game that can be zoomed and moved with the fingers, instead of the original picture
	/// </summary>
	public class WorldView : UserControl
	{
		private static readonly IBrush ownBrush = new SolidColorBrush(Color.FromArgb(200, 24, 70, 130));
		private static readonly IBrush otherBrush = new SolidColorBrush(Color.FromArgb(200, 70, 50, 50));

		public readonly MapCanvas Canvas = new();
		private readonly TextBlock unitText = new() { FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
		private readonly TextBlock playerText = new() { FontSize = 14, Foreground = EditorUi.SecondaryTextBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0) };
		private GPoint? activeCell = null;

		/// <summary>The first picture was received</summary>
		public bool HasPicture { get; private set; } = false;

		/// <param name="touch">A cell, and true if it was held</param>
		/// <param name="openMenu">The key that opens a menu of the game</param>
		public WorldView(Action<GPoint, bool> touch, Action showOriginal, Action<int> openMenu)
		{
			WrapPanel menus = new() { IsVisible = false, HorizontalAlignment = HorizontalAlignment.Right };

			foreach ((string name, int key) in new[] { ("Game", 0x2200), ("Orders", 0x1800), ("Advisors", 0x1e00), ("World", 0x1100), ("Civilopedia", 0x2e00) })
			{
				Button menu = EditorUi.Button(name, () => { menus.IsVisible = false; openMenu(key); });
				menu.Focusable = false;
				menus.Children.Add(menu);
			}

			Button showMenus = EditorUi.Button("Menus", () => menus.IsVisible = !menus.IsVisible);
			showMenus.Height = 32;
			showMenus.Focusable = false;
			DockPanel.SetDock(showMenus, Dock.Right);

			Button original = EditorUi.Button("Original view", showOriginal);
			original.Height = 32;
			original.Focusable = false;
			DockPanel.SetDock(original, Dock.Right);
			DockPanel.SetDock(this.playerText, Dock.Right);

			Border bar = new() { Background = EditorUi.PanelBrush, Height = 40, Padding = new Thickness(10, 0, 4, 0), Child = new DockPanel { Children = { original, showMenus, this.playerText, this.unitText } } };
			DockPanel.SetDock(bar, Dock.Top);

			// Two lines on a phone, otherwise the unit is cut off
			this.SizeChanged += (_, e) =>
			{
				bool narrow = e.NewSize.Width < 600;

				DockPanel.SetDock(this.playerText, narrow ? Dock.Bottom : Dock.Right);
				this.playerText.Margin = narrow ? new Thickness(0, 0, 0, 3) : new Thickness(10, 0);
				this.playerText.FontSize = narrow ? 12 : 14;
				this.unitText.FontSize = narrow ? 14 : 15;
			};

			this.Canvas.CellTapped += cell => touch(cell, false);
			this.Canvas.CellHeld += cell => touch(cell, true);
			this.Content = new DockPanel { Children = { bar, new Panel { Children = { this.Canvas, new Border { Background = EditorUi.PanelBrush, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Child = menus } } } } };
		}

		/// <summary>
		/// Another game starts
		/// </summary>
		public void Reset()
		{
			this.HasPicture = false;
			this.activeCell = null;
		}

		/// <returns>True if something is new</returns>
		public bool Update(WorldMap map)
		{
			if (map.Take(this.Canvas.UpdatePicture) is not WorldPage page)
				return false;

			this.Canvas.Labels = page.Cities.Select(city => (city.Cell, city.Name, city.Own ? ownBrush : otherBrush)).ToArray();
			this.Canvas.Selection = page.ActiveCell;
			this.unitText.Text = page.UnitText;
			this.playerText.Text = page.PlayerText;

			if (!this.HasPicture)
			{
				this.HasPicture = true;

				GPoint? firstCell = page.ActiveCell ?? page.Cities.Where(city => city.Own).Select(city => (GPoint?)city.Cell).FirstOrDefault();

				if (firstCell is GPoint start)
				{
					this.Canvas.CenterOn(start);
				}
			}
			else if (page.ActiveCell is GPoint cell && page.ActiveCell != this.activeCell)
			{
				// Only when it's another cell, so the player can look around while a unit waits
				this.Canvas.ShowCell(cell);
			}

			this.activeCell = page.ActiveCell;

			return true;
		}
	}
}
