using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using OpenCiv1.Editor;
using OpenCiv1.Graphics;

namespace OpenCiv1.UI
{
	/// <summary>
	/// The map and saved game editor: a list of files, or the map with a panel of tools.
	/// All changes are made by EditorDocument, this class only shows it
	/// </summary>
	public partial class EditorView : UserControl
	{
		private enum Tab { Map, Starts, World, Units, Cities, Civilizations, Fog, Game }

		private readonly Action close;
		private readonly Action<int> playSave;
		private readonly Action<CustomMap> playMap;

		private readonly Panel home = new();
		private readonly Grid editor;
		private readonly Panel dialog = new() { IsVisible = false, Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)) };

		private readonly MapCanvas canvas = new();
		private readonly WrapPanel tabs = new() { Margin = new Thickness(4, 4, 4, 0) };
		private readonly ScrollViewer panelScroll = new() { Padding = new Thickness(6, 0, 14, 20) };
		private readonly Border panel;
		private readonly TextBlock title = new() { FontSize = 16, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0), TextTrimming = TextTrimming.CharacterEllipsis };
		private readonly TextBlock cellInfo = new() { FontSize = 13, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };
		private readonly TextBlock message = new() { FontSize = 15, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };
		private readonly Border messageArea;
		private readonly DispatcherTimer messageTimer = new() { Interval = TimeSpan.FromSeconds(5) };
		private readonly Button undoButton;
		private readonly Button redoButton;

		private EditorDocument? document = null;
		private Tab tab = Tab.Map;

		// The panel is not replaced while a finger is down, otherwise the pressed button would disappear
		private bool pointerDown = false;
		private bool panelOutdated = false;

		private EditorDocument Document => this.document ?? throw new InvalidOperationException("No document is open");

		/// <param name="close">Returns to the start screen</param>
		/// <param name="playSave">Starts the saved game from the slot</param>
		/// <param name="playMap">Starts a new game on the map</param>
		public EditorView(Action close, Action<int> playSave, Action<CustomMap> playMap)
		{
			this.close = close;
			this.playSave = playSave;
			this.playMap = playMap;
			this.Background = EditorUi.WindowBrush;
			this.Focusable = true;

			this.undoButton = EditorUi.Button("↶ Undo", () => { this.Document.Undo(); ShowDocument(); });
			this.redoButton = EditorUi.Button("↷ Redo", () => { this.Document.Redo(); ShowDocument(); });

			StackPanel leftButtons = new() { Orientation = Orientation.Horizontal, Children = { EditorUi.Button("‹ Files", CloseDocument) } };
			StackPanel rightButtons = new()
			{
				Orientation = Orientation.Horizontal,
				Children =
				{
					this.undoButton, this.redoButton, EditorUi.Button("View", ShowViewDialog), EditorUi.Button("Check", ShowCheckDialog),
					EditorUi.Button("Save", ShowSaveDialog), EditorUi.Button("Play", Play, EditorUi.AccentBrush)
				}
			};
			DockPanel.SetDock(leftButtons, Dock.Left);
			// Can be moved sideways where the screen is too narrow
			ScrollViewer rightArea = new() { Content = rightButtons, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
			DockPanel.SetDock(rightArea, Dock.Right);

			Border toolbar = new() { Background = EditorUi.PanelBrush, Padding = new Thickness(6, 4), Child = new DockPanel { Children = { leftButtons, rightArea, this.title } } };

			StackPanel zoomButtons = new()
			{
				HorizontalAlignment = HorizontalAlignment.Right,
				VerticalAlignment = VerticalAlignment.Top,
				Margin = new Thickness(8),
				Opacity = 0.85,
				Children = { EditorUi.Button("+", () => this.canvas.Zoom(1.5)), EditorUi.Button("−", () => this.canvas.Zoom(1 / 1.5)), EditorUi.Button("⤢", this.canvas.ShowAll) }
			};
			Avalonia.Automation.AutomationProperties.SetName(zoomButtons.Children[0], "Zoom in");
			Avalonia.Automation.AutomationProperties.SetName(zoomButtons.Children[1], "Zoom out");
			Avalonia.Automation.AutomationProperties.SetName(zoomButtons.Children[2], "Show the whole map");

			this.messageArea = new Border
			{
				Child = this.message,
				Background = new SolidColorBrush(Color.FromArgb(235, 90, 60, 20)),
				CornerRadius = new CornerRadius(8),
				Padding = new Thickness(14, 10),
				Margin = new Thickness(60, 10),
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Top,
				IsVisible = false,
				IsHitTestVisible = false
			};
			this.messageTimer.Tick += (_, _) => HideMessage();

			Border infoArea = new() { Child = this.cellInfo, Background = EditorUi.PanelBrush, Padding = new Thickness(10, 5), MinHeight = 28 };
			Grid.SetRow(infoArea, 1);
			Grid mapArea = new() { RowDefinitions = new RowDefinitions("*,Auto"), Children = { this.canvas, zoomButtons, this.messageArea, infoArea } };

			DockPanel.SetDock(this.tabs, Dock.Top);
			this.panel = new Border { Background = EditorUi.WindowBrush, Child = new DockPanel { Children = { this.tabs, this.panelScroll } } };

			Grid content = new() { Children = { mapArea, this.panel } };
			Grid.SetRow(content, 1);
			this.editor = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Children = { toolbar, content }, IsVisible = false };

			// The tools are next to the map in landscape and below it in portrait
			this.SizeChanged += (_, e) =>
			{
				bool wide = e.NewSize.Width > e.NewSize.Height;

				((TextBlock)this.undoButton.Content!).Text = (e.NewSize.Width < 600) ? "↶" : "↶ Undo";
				((TextBlock)this.redoButton.Content!).Text = (e.NewSize.Width < 600) ? "↷" : "↷ Redo";
				content.ColumnDefinitions = new ColumnDefinitions(wide ? "*,390" : "*");
				content.RowDefinitions = new RowDefinitions(wide ? "*" : "5*,4*");
				Grid.SetColumn(this.panel, wide ? 1 : 0);
				Grid.SetRow(this.panel, wide ? 0 : 1);
			};

			this.canvas.CellTapped += this.Canvas_Tapped;
			this.canvas.StrokeStarted += this.Canvas_StrokeStarted;
			this.canvas.StrokeMoved += this.Canvas_StrokeMoved;
			this.canvas.StrokeEnded += this.Canvas_StrokeEnded;
			this.canvas.StrokeCancelled += this.Canvas_StrokeCancelled;

			// Accept a typed text as soon as something else is touched
			AddHandler(PointerPressedEvent, (_, e) =>
			{
				this.pointerDown = true;

				if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox box && !IsInside(e.Source as Visual, box))
				{
					Focus();
				}
			}, RoutingStrategies.Tunnel, true);

			AddHandler(PointerReleasedEvent, (_, _) => OnPointerUp(), RoutingStrategies.Tunnel, true);
			AddHandler(PointerCaptureLostEvent, (_, _) => OnPointerUp(), RoutingStrategies.Bubble, true);

			this.Content = new Panel { Children = { this.home, this.editor, this.dialog } };
		}

		private static bool IsInside(Visual? visual, Visual container)
		{
			while (visual != null && visual != container)
			{
				visual = Avalonia.VisualTree.VisualExtensions.GetVisualParent(visual);
			}

			return visual != null;
		}

		private void OnPointerUp()
		{
			this.pointerDown = false;

			if (this.panelOutdated)
			{
				Dispatcher.UIThread.Post(() =>
				{
					if (this.panelOutdated)
					{
						ShowPanel();
					}
				});
			}
		}

		#region Changes
		/// <summary>
		/// Makes a change which can be undone, and shows the reason if it's not possible
		/// </summary>
		private bool Apply(string name, Action change)
		{
			bool changed = false;

			this.Document.ResetSkippedCellCount();
			HideMessage();

			try
			{
				changed = this.Document.Edit(name, change);
				ShowSkippedCells();
			}
			catch (EditorException e)
			{
				ShowMessage(e.Message);
			}
			catch (Exception e)
			{
				ShowMessage($"This change failed: {e.Message}");
				Console.WriteLine(e);
			}

			ShowDocument();

			return changed;
		}

		private void ShowSkippedCells()
		{
			if (this.Document.SkippedCellCount > 0)
			{
				ShowMessage("The cells with cities or units can't be changed between land and water.");
			}
		}

		private void HideMessage()
		{
			this.messageTimer.Stop();
			this.messageArea.IsVisible = false;
		}

		private void ShowMessage(string text)
		{
			this.message.Text = text;
			this.messageArea.IsVisible = true;
			this.messageTimer.Stop();
			this.messageTimer.Start();
		}

		/// <summary>
		/// Shows everything after a change
		/// </summary>
		private void ShowDocument()
		{
			ShowMap();
			ShowPanel();

			this.undoButton.IsEnabled = this.Document.UndoAction != null;
			this.redoButton.IsEnabled = this.Document.RedoAction != null;

			string name = this.Document.Name.Length > 0 ? this.Document.Name : this.Document.File?.Title ?? "Saved game";
			this.title.Text = this.Document.IsMap ? name :
				$"{name}: {this.Document.GetPlayerName(this.Document.HumanPlayerID)}, {EditorFiles.FormatYear(this.Document.Game.GameData.Year)}";
		}

		private void ShowMap()
		{
			this.canvas.UpdatePicture(this.Document.Picture, this.Document.Draw());
			ShowOverlays();
			ShowCellInfo();
		}

		private void ShowPanel()
		{
			if (this.pointerDown)
			{
				this.panelOutdated = true;
				return;
			}

			this.panelOutdated = false;

			(Tab, string)[] items = this.Document.IsMap ?
				new[] { (Tab.Map, "Map"), (Tab.Starts, "Starts"), (Tab.World, "World") } :
				new[] { (Tab.Map, "Map"), (Tab.Units, "Units"), (Tab.Cities, "Cities"), (Tab.Civilizations, "Civs"), (Tab.Fog, "Fog"), (Tab.Game, "Game") };

			this.tabs.Children.Clear();

			foreach ((Tab value, string text) in items)
			{
				Button button = EditorUi.Button(text, () => SelectTab(value), (value == this.tab) ? EditorUi.AccentBrush : EditorUi.PanelBrush);
				button.Padding = new Thickness(9, 0);
				this.tabs.Children.Add(button);
			}

			Vector offset = this.panelScroll.Offset;

			this.panelScroll.Content = this.tab switch
			{
				Tab.Map => CreateMapPanel(),
				Tab.Starts => CreateStartsPanel(),
				Tab.World => CreateWorldPanel(),
				Tab.Units => CreateUnitsPanel(),
				Tab.Cities => CreateCitiesPanel(),
				Tab.Civilizations => CreateCivilizationsPanel(),
				Tab.Fog => CreateFogPanel(),
				_ => CreateGamePanel()
			};

			// The new content has no size yet
			this.panelScroll.UpdateLayout();
			this.panelScroll.Offset = offset;
			UpdateCanvasMode();
		}

		private void SelectTab(Tab newTab)
		{
			this.tab = newTab;
			this.moveSource = null;
			this.panelScroll.Offset = default;
			ShowOverlays();
			ShowPanel();
		}
		#endregion

		#region View
		private enum Overlay { None, Continents, CitySites, Owners }

		private Overlay overlay = Overlay.None;
		private bool showNames = true;

		private static readonly Color[] groupColors = Enumerable.Range(0, 16).Select(i => HsvColor.ToRgb(i * 137 % 360, 0.9, 1, 0.55)).ToArray();

		public Color GetPlayerColor(int playerID)
		{
			OpenCiv1Game game = this.Document.Game;
			Color color = game.Graphics.Screens.GetValueByKey(0).Palette[(byte)game.Array_1946_PlayerColours[playerID]];

			return Color.FromRgb(color.R, color.G, color.B);
		}

		private void ShowOverlays()
		{
			EditorDocument document = this.Document;

			if (this.tab == Tab.Fog)
			{
				this.canvas.UpdateOverlay(cell => document.IsVisible(this.fogPlayerID, cell) ? Colors.Transparent : Color.FromArgb(175, 0, 0, 0));
			}
			else
			{
				Color[] playerColors = Enumerable.Range(0, 8).Select(GetPlayerColor).Select(color => Color.FromArgb(130, color.R, color.G, color.B)).ToArray();

				this.canvas.UpdateOverlay(this.overlay switch
				{
					Overlay.Continents => cell => groupColors[document.GetGroup(cell) & 0xf],
					Overlay.CitySites => cell => (document.GetSiteValue(cell) is int value && value > 0) ? Color.FromArgb(150, (byte)(255 - ((value - 8) * 36)), (byte)((value - 8) * 36), 0) : Colors.Transparent,
					Overlay.Owners => cell => (document.GetLandOwner(cell) is int owner && owner >= 0) ? playerColors[owner] : Colors.Transparent,
					_ => null
				});
			}

			if (document.IsMap)
			{
				this.canvas.LabelsInsideCells = true;
				this.canvas.Labels = Enumerable.Range(1, 7).Where(i => document.StartPositions[i].X != -1)
					.Select(i => (document.StartPositions[i], i.ToString(), (IBrush)new SolidColorBrush((i == this.startPlayerID && this.tab == Tab.Starts) ? Color.FromRgb(40, 96, 160) : Color.FromRgb(150, 40, 40)))).ToArray();
			}
			else
			{
				IBrush background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0));
				this.canvas.LabelsInsideCells = false;
				this.canvas.Labels = !this.showNames ? Array.Empty<(GPoint, string, IBrush)>() :
					document.GetCities().Select(city => (city.Position, document.GetCityName(city.ID), background)).ToArray();
			}

			this.canvas.Selection = this.selectedCell;
			this.canvas.InvalidateVisual();
		}

		private void ShowViewDialog()
		{
			void Change(Action change)
			{
				change();
				ShowOverlays();
				ShowViewDialog();
			}

			ShowDialog("View", null, EditorUi.Stack(
				EditorUi.Row(
					EditorUi.Toggle("Grid", this.canvas.ShowGrid, value => Change(() => this.canvas.ShowGrid = value)),
					EditorUi.Toggle("Small map", this.canvas.ShowMiniMap, value => Change(() => this.canvas.ShowMiniMap = value)),
					EditorUi.Toggle("City names", this.showNames, value => Change(() => this.showNames = value))),
				EditorUi.Heading("Colors on the map"),
				EditorUi.Choice(new[] { (Overlay.None, "None"), (Overlay.Continents, "Continents"), (Overlay.CitySites, "City sites"), (Overlay.Owners, "Land owners") },
					this.overlay, value => Change(() => this.overlay = value)),
				EditorUi.Text("City sites: green is the best place for a city, red the worst. The computer players use these values.")),
				("Close", EditorUi.AccentBrush, HideDialog));
		}

		private void ShowCellInfo()
		{
			if (this.selectedCell is not GPoint cell)
			{
				this.cellInfo.Text = "Two fingers move and zoom the map. Tap a cell to see its details.";
				return;
			}

			EditorDocument document = this.Document;
			List<string> parts = new() { $"{cell.X}, {cell.Y}", GetTerrainName(document.GetTerrain(cell)) };

			foreach ((TerrainImprovementFlagsEnum flag, string name) in improvementNames.Prepend((TerrainImprovementFlagsEnum.City, "City")))
			{
				if (document.GetImprovements(cell).HasFlag(flag))
				{
					parts.Add(name.ToLowerInvariant());
				}
			}

			if (document.HasResource(cell))
				parts.Add("special resource");

			if (document.HasHut(cell))
				parts.Add("hut");

			if (document.GetTerrain(cell) != TerrainTypeEnum.Water)
				parts.Add($"continent {document.GetGroup(cell)}");

			if (document.GetSiteValue(cell) > 0)
				parts.Add($"city site {document.GetSiteValue(cell) - 7} of 8");

			if (!document.IsMap && document.GetLandOwner(cell) is int owner && owner >= 0)
				parts.Add($"land of the {document.GetPlayerName(owner)}");

			if (!document.IsMap && document.GetUnitsAt(cell) is { Count: > 0 } units)
				parts.Add($"{document.GetPlayerName(units[0].PlayerID)}: {string.Join(", ", units.GroupBy(item => item.Unit.UnitType).Select(group => $"{group.Count()} {GetUnitName(group.Key)}"))}");

			this.cellInfo.Text = string.Join(" · ", parts);
		}
		#endregion

		#region Dialogs
		private void ShowDialog(string title, string? text, Control? content, params (string Text, IBrush? Brush, Action Action)[] buttons)
		{
			StackPanel stack = new() { Spacing = 12 };
			stack.Children.Add(new TextBlock { Text = title, FontSize = 21, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap });

			if (!string.IsNullOrEmpty(text))
			{
				stack.Children.Add(new TextBlock { Text = text, FontSize = 15, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap });
			}

			if (content != null)
			{
				stack.Children.Add(content);
			}

			WrapPanel buttonPanel = new() { HorizontalAlignment = HorizontalAlignment.Right };

			foreach ((string buttonText, IBrush? brush, Action action) in buttons)
			{
				buttonPanel.Children.Add(EditorUi.Button(buttonText, action, brush));
			}

			stack.Children.Add(buttonPanel);

			this.dialog.Children.Clear();
			this.dialog.Children.Add(new Border
			{
				Child = new ScrollViewer { Content = stack, Padding = new Thickness(0, 0, 8, 0) },
				Background = EditorUi.PanelBrush,
				CornerRadius = new CornerRadius(14),
				Padding = new Thickness(20),
				Margin = new Thickness(20, 30),
				MaxWidth = 560,
				HorizontalAlignment = HorizontalAlignment.Center,
				// The on-screen keyboard covers the lower part
				VerticalAlignment = VerticalAlignment.Top
			});
			this.dialog.IsVisible = true;
		}

		private void HideDialog()
		{
			this.dialog.IsVisible = false;
			this.dialog.Children.Clear();
			Focus();
		}

		private void Confirm(string title, string text, string buttonText, Action action) =>
			ShowDialog(title, text, null, ("Cancel", null, HideDialog), (buttonText, EditorUi.DangerBrush, () => { HideDialog(); action(); }));

		private void AskText(string title, string value, int maximumLength, string buttonText, Action<string> action)
		{
			TextBox box = new() { Text = value, MaxLength = maximumLength, FontSize = 17, MinHeight = 44, MinWidth = 320 };
			Avalonia.Automation.AutomationProperties.SetName(box, title);

			void Accept()
			{
				string text = box.Text?.Trim() ?? "";

				if (text.Length > 0)
				{
					HideDialog();
					action(text);
				}
			}

			box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Accept(); } };
			ShowDialog(title, null, box, ("Cancel", null, HideDialog), (buttonText, EditorUi.AccentBrush, Accept));
			box.Focus();
			box.SelectAll();
		}
		#endregion
	}
}
