using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCiv1.Editor;
using OpenCiv1.Enhancements;
using OpenCiv1.Graphics;
using OpenCiv1.Multiplayer;
using OpenCiv1.Research;
using OpenCiv1.Scenarios;
using System.Runtime.InteropServices;

namespace OpenCiv1.UI
{
	/// <summary>
	/// Hosts the game on a touch screen: shows the game picture, translates touches to mouse and keyboard events,
	/// and shows the dialogs as overlays
	/// </summary>
	public class GameView : UserControl
	{
		private const int ScreenWidth = 320;
		private const int ScreenHeight = 200;

		// Finger movement (in device independent pixels) that cancels a tap
		private const double TapTolerance = 24;
		private static readonly TimeSpan LongPressTime = TimeSpan.FromMilliseconds(450);

		private static readonly IBrush panelBrush = new SolidColorBrush(Color.FromRgb(28, 28, 32));
		private static readonly IBrush buttonBrush = new SolidColorBrush(Color.FromRgb(62, 62, 72));
		private static readonly IBrush readyBrush = new SolidColorBrush(Color.FromRgb(24, 72, 128));
		private static readonly IBrush newsBrush = new SolidColorBrush(Color.FromRgb(160, 92, 16));
		private static readonly IBrush accentBrush = new SolidColorBrush(Color.FromRgb(40, 96, 160));

		private readonly Image image = new() { Width = ScreenWidth, Height = ScreenHeight };
		private readonly WrapPanel orderButtons = new() { Orientation = Orientation.Horizontal };
		private readonly Panel gameArea;
		private readonly Control directionPad;
		private readonly Panel overlay = new() { IsVisible = false, Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)) };

		private readonly DispatcherTimer redrawTimer;
		private readonly DispatcherTimer longPressTimer;
		private readonly WriteableBitmap[] bitmaps = new WriteableBitmap[2];
		private readonly int[] pixels = new int[ScreenWidth * ScreenHeight];
		private int bitmapIndex = 0;

		private readonly LauncherView launcher;
		private readonly EditorView editor;
		private readonly ScenarioView scenarios;
		private readonly MultiplayerView multiplayer;
		// The advances, over the start screen or the running game
		private readonly ResearchView research;
		// Over the start screen or the running game
		private readonly EnhancementsView enhancements;
		private readonly CityListView cityList;
		private readonly QueueView queue;
		private bool queueWaits = false;
		private readonly WorldView world;
		private bool worldChosen = true;
		private DateTime worldTime = DateTime.MinValue;
		private bool cityListWaits = false;
		private bool cityListProblems = false;
		// Files from other players, above every other page
		private readonly ReceivedView received;
		private int[]? researchChoices = null;
		private int nextResearch = -1;

		// Where the current game was started
		private bool startedFromEditor = false;
		private bool startedFromScenarios = false;
		private (byte[] Save, GBitmap Map)? startupGame = null;
		private CustomMap? startupMap = null;
		private int startupSaveIndex = -1;
		private MultiplayerSession? multiplayerSession = null;

		// The bar above the picture in an online game
		private readonly TextBlock turnText = new() { FontSize = 15, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
		private readonly Button turnButton;
		private readonly Button chatButton;
		private readonly Border turnBar;
		// New messages while the game is on the screen, and all of them
		private readonly TextBlock newsText = new() { FontSize = 15, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxLines = 3, TextTrimming = TextTrimming.CharacterEllipsis };
		private readonly Border newsBar;
		private readonly Border tipBar;
		private readonly TextBlock tipText = new() { Foreground = Brushes.White, FontSize = 15, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
		private int waitingQueueCity = -1;
		private int queueFromCity = -1;
		private DateTime queueTime = DateTime.MinValue;
		private DateTime queueKeyTime = DateTime.MinValue;
		private readonly Panel chatPanel = new() { IsVisible = false, Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)) };
		private readonly MessageView message = new();
		private readonly LayoutTransformControl[] scaledPages;
		private ChatView? chatView = null;
		private int hiddenMessage = 0;
		private OnlineTurn? onlineTurn = null;
		private DateTime nextEscape = DateTime.MinValue;

		private OpenCiv1Game? game;
		private bool directionPadEnabled = true;

		// Width of the buttons beside the picture on a phone
		private const double SideWidth = 192;
		private bool phone = false;
		private bool sideControls = false;
		private string ordersKey = "";

		// Current touch
		private IPointer? touchPointer = null;
		private Point touchStart;
		private GPoint touchPosition;
		private MouseButtonsEnum lastMouseButtons = MouseButtonsEnum.None;

		public static GameView? Current { get; private set; }

		/// <param name="openOtherGame">Shows the other game, the original or Civilization Expanded</param>
		/// <param name="sendToOtherGame">Gives a received file to the other game and shows it</param>
		public GameView(Action? openOtherGame = null, Action<string>? sendToOtherGame = null)
		{
			Current = this;

			this.Background = Brushes.Black;
			this.Focusable = true;

			RenderOptions.SetBitmapInterpolationMode(this.image, BitmapInterpolationMode.None);

			for (int i = 0; i < this.bitmaps.Length; i++)
			{
				this.bitmaps[i] = new WriteableBitmap(new PixelSize(ScreenWidth, ScreenHeight), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
			}

			Viewbox viewbox = new() { Stretch = Stretch.Uniform, Child = this.image };

			// The whole area accepts touches, the ones outside of the picture are ignored
			this.world = new WorldView(TouchWorld, () => ChooseWorld(false), SendKey) { IsVisible = false };
			this.gameArea = new Panel { Background = Brushes.Black, Children = { viewbox, this.world } };
			this.gameArea.PointerPressed += this.GameArea_PointerPressed;
			this.gameArea.PointerMoved += this.GameArea_PointerMoved;
			this.gameArea.PointerReleased += this.GameArea_PointerReleased;
			this.gameArea.PointerCaptureLost += (_, _) => CancelTouch();

			this.directionPad = CreateDirectionPad();

			Border controlBar = new() { Background = panelBrush, Padding = new Thickness(8, 6), MinHeight = 60, Child = this.orderButtons };

			this.turnButton = CreateButton("Play my turn", accentBrush, () => this.onlineTurn?.Begin());
			this.turnButton.Height = 32;
			this.turnButton.Margin = new Thickness(3, 1);
			DockPanel.SetDock(this.turnButton, Dock.Right);
			this.chatButton = CreateButton("Chat", buttonBrush, ShowChat);
			this.chatButton.Height = 32;
			this.chatButton.Margin = new Thickness(3, 1);
			DockPanel.SetDock(this.chatButton, Dock.Right);
			this.turnBar = new Border { Background = panelBrush, Padding = new Thickness(10, 1), Height = 36, IsVisible = false, Child = new DockPanel { Children = { this.turnButton, this.chatButton, this.turnText } } };

			Button hideNews = CreateButton("✕", buttonBrush, () => this.hiddenMessage = this.onlineTurn?.Entry.Chat.LastID ?? 0);
			Button readNews = CreateButton("Read", accentBrush, ShowChat);
			DockPanel.SetDock(hideNews, Dock.Right);
			DockPanel.SetDock(readNews, Dock.Right);
			this.newsBar = new Border { Background = newsBrush, CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 2, 4, 2), Margin = new Thickness(8, 4), MaxWidth = 620, VerticalAlignment = VerticalAlignment.Top, IsVisible = false, ZIndex = 2, Child = new DockPanel { Children = { hideNews, readNews, this.newsText } } };

			Button hideTip = CreateButton("Got it", accentBrush, HideTip);
			DockPanel.SetDock(hideTip, Dock.Right);
			this.tipBar = new Border { Background = readyBrush, CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 4, 4, 4), Margin = new Thickness(8, 48, 8, 4), MaxWidth = 560, VerticalAlignment = VerticalAlignment.Top, IsVisible = false, ZIndex = 2, Child = new DockPanel { Children = { hideTip, this.tipText } } };

			Grid layout = new();
			layout.Children.Add(this.turnBar);
			layout.Children.Add(this.gameArea);
			layout.Children.Add(this.newsBar);
			layout.Children.Add(this.tipBar);
			this.directionPad.ZIndex = 1;
			layout.Children.Add(this.directionPad);
			layout.Children.Add(controlBar);

			layout.SizeChanged += (_, e) => ArrangeControls(layout, controlBar, e.NewSize);
			ArrangeControls(layout, controlBar, new Size(1000, 700));

			this.launcher = new LauncherView(StartOrShowSetup, () => CheckFiles(ShowMultiplayer), () => CheckFiles(ShowEditor), () => CheckFiles(ShowScenarios), () => CheckFiles(ShowResearch), ShowEnhancements, (openOtherGame == null) ? null : () => CheckFiles(() => { HideOverlay(); openOtherGame(); }));
			this.editor = new EditorView(ShowLauncher, slot => StartGameFromEditor(null, slot), map => StartGameFromEditor(map, -1)) { IsVisible = false };
			this.scenarios = new ScenarioView(ShowLauncher, slot => StartGameFromScenarios(null, slot), game => StartGameFromScenarios(game, -1), PlayScenarioWithOthers, ChooseReceivedFiles, ShowReceived) { IsVisible = false };
			this.multiplayer = new MultiplayerView(ShowLauncher, StartMultiplayerGame, TurnNotifications.Ask) { IsVisible = false };
			this.research = new ResearchView(HideResearch) { IsVisible = false };
			this.enhancements = new EnhancementsView(HideEnhancements) { IsVisible = false };
			this.cityList = new CityListView(HideCityList, OpenCity, ShowQueue) { IsVisible = false };
			this.queue = new QueueView(HideQueue, ChangeQueue) { IsVisible = false };
			this.received = new ReceivedView(HideReceived, PlayReceived, (sendToOtherGame == null) ? null : path => { HideReceived(); sendToOtherGame(path); }) { IsVisible = false };

			// The canvases of the editor and the advances have their own zoom
			this.scaledPages = new Control[] { this.message, this.launcher, this.scenarios, this.multiplayer, this.cityList, this.queue, this.enhancements, this.chatPanel, this.received, this.overlay }.Select(TextSize.Wrap).ToArray();

			Panel content = new() { Children = { layout, this.scaledPages[0], this.scaledPages[1], this.editor } };
			content.Children.AddRange(this.scaledPages.Skip(2).Take(2));
			content.Children.Add(this.research);
			content.Children.AddRange(this.scaledPages.Skip(4));
			this.Content = content;
			this.SizeChanged += (_, _) => UpdateTextSize();

			this.longPressTimer = new DispatcherTimer { Interval = LongPressTime };
			this.longPressTimer.Tick += this.LongPressTimer_Tick;

			this.redrawTimer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(20) };
			this.redrawTimer.Tick += (_, _) => { RedrawScreen(); UpdateOrders(); UpdateTurnBar(); UpdateCityList(); UpdateWorld(); UpdateTip(); UpdateWaitingQueue(); UpdateMessage(); };

			this.KeyDown += this.GameView_KeyDown;
			// Files from the last time which were not answered
			this.Loaded += (_, _) => ShowReceived();
#if DEBUG
			Automation.Start(this);
#endif
		}

#if DEBUG
		private TextBox? activeInput = null;
		private Action? activeAccept = null;

		public void SimulateTouch(GPoint position, bool longPress)
		{
			SendMouse(position, MouseButtonsEnum.None);
			SendClick(position, longPress ? MouseButtonsEnum.Right : MouseButtonsEnum.Left);
		}

		public void SimulateLaunch() => StartOrShowSetup();

		public void SimulateKey(int code) => SendKey(code);

		/// <summary>
		/// The simulator can't be rotated from a command line, so lay out the view in landscape and rotate it
		/// </summary>
		public void SimulateLandscape()
		{
			if (this.Content is Panel panel)
			{
				this.Content = null;
				// Leave out the areas under the status bar and the home indicator
				Thickness safeArea = TopLevel.GetTopLevel(this)?.InsetsManager?.SafeAreaPadding ?? new Thickness();
				panel.Width = this.Bounds.Height - safeArea.Top - safeArea.Bottom;
				panel.Height = this.Bounds.Width;
				this.Content = new LayoutTransformControl { LayoutTransform = new RotateTransform(90), Child = panel };
			}
		}

		public void SimulateText(string text)
		{
			if (this.activeInput != null && this.overlay.IsVisible)
			{
				this.activeInput.Text = text;
				this.activeAccept?.Invoke();
			}
		}

		/// <summary>Presses the last visible button with this name or text</summary>
		public void SimulateButton(string name)
		{
			Button? button = this.GetVisualDescendants().OfType<Button>().LastOrDefault(item => item.IsEffectivelyVisible && item.IsEffectivelyEnabled &&
				(Avalonia.Automation.AutomationProperties.GetName(item) == name || (item.Content as string) == name || (item.Content as TextBlock)?.Text == name));

			Console.WriteLine($"Automation: {name} {(button == null ? "isn't there" : "pressed")}");
			button?.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
		}

		public string DescribeState()
		{
			OpenCiv1Game? game = this.game;

			return game == null ? "no game" : $"sound={NSound.Player?.Active},{NSound.Player?.Enabled},{NSound.Player?.Position} launcher={this.launcher.IsVisible} editor={this.editor.IsVisible} size={this.Bounds.Size} picture={this.image.TransformToVisual(this)} turn={game.GameData.TurnCount} year={game.GameData.Year} " +
				$"orders={game.OrdersUnitID} waitingForKey={game.WaitingForKey} overlay={this.overlay.IsVisible} view={game.Var_d4cc_MapViewX},{game.Var_d75e_MapViewY} " +
				$"human={game.GameData.HumanPlayerID} units=" + string.Join(";", game.GameData.Players[Math.Max(0, (int)game.GameData.HumanPlayerID)].Units
					.Select((unit, i) => (unit, i)).Where(item => item.unit.UnitType != UnitTypeEnum.None).Take(12)
					.Select(item => $"{item.i}:{item.unit.UnitType}@{item.unit.Position.X},{item.unit.Position.Y}"));
		}
#endif

		#region Game life cycle
		private bool started = false;

		private void StartOrShowSetup() => CheckFiles(StartGame);

		/// <summary>
		/// Asks for the original game files if they are missing, and then opens a part of the app
		/// </summary>
		private void CheckFiles(Action open)
		{
			if (this.started)
				return;

			string? error = null;

			try
			{
				GameFiles.CollectFiles();
			}
			catch (Exception e)
			{
				error = e.Message;
			}

			List<string> missingFiles = GameFiles.GetMissingFiles();

			if (missingFiles.Count > 0)
			{
				ShowSetup(missingFiles, error, open);
			}
			else
			{
				open();
			}
		}

		private void ShowSetup(List<string> missingFiles, string? error, Action open)
		{
			bool allMissing = missingFiles.Count == OpenCiv1Game.RequiredResourceFiles.Length;
			string text = allMissing ?
				"This app needs the files from your own copy of the original DOS game.\n\n" +
				"Choose the folder that contains them, or copy them to the OpenCiv1 folder with the Files app or Finder and check again." :
				$"{missingFiles.Count} game files are still missing:\n{string.Join(", ", missingFiles.Take(12))}{(missingFiles.Count > 12 ? ", ..." : "")}";

			if (error != null)
			{
				text += $"\n\n{error}";
			}

			ShowOverlay("Original game files", text, null, VerticalAlignment.Center,
				("Choose folder", true, () => ImportFiles(open)),
				("Check again", false, () => CheckFiles(open)),
				("Cancel", false, HideOverlay));
		}

		private async void ImportFiles(Action open)
		{
			string? error = null;

			try
			{
				TopLevel? topLevel = TopLevel.GetTopLevel(this);

				if (topLevel != null)
				{
					IReadOnlyList<IStorageFolder> folders = await topLevel.StorageProvider.OpenFolderPickerAsync(
						new FolderPickerOpenOptions { Title = "Original game folder", AllowMultiple = false });

					if (folders.Count > 0 && await GameFiles.ImportAsync(folders[0]) == 0)
					{
						error = "No new game files were found in that folder.";
					}
				}
			}
			catch (Exception e)
			{
				error = e.Message;
			}

			List<string> missingFiles = GameFiles.GetMissingFiles();

			if (missingFiles.Count > 0)
			{
				ShowSetup(missingFiles, error, open);
			}
			else
			{
				open();
			}
		}

		private void ShowEditor()
		{
			HideOverlay();
			this.launcher.IsVisible = false;
			this.editor.IsVisible = true;
			this.editor.Open();
		}

		private void ShowScenarios()
		{
			HideOverlay();
			this.launcher.IsVisible = false;
			this.scenarios.IsVisible = true;
			this.scenarios.Open();
		}

		private void ShowMultiplayer()
		{
			HideOverlay();
			this.launcher.IsVisible = false;
			this.multiplayer.IsVisible = true;
			this.multiplayer.Open();
		}

		private void ShowResearch()
		{
			HideOverlay();
			this.launcher.IsVisible = false;
			this.research.IsVisible = true;
			this.research.Open();
		}

		private void HideResearch()
		{
			this.research.IsVisible = false;
			// The plan could have changed
			this.researchChoices = null;
			this.ordersKey = "";

			if (this.started)
			{
				Focus();
			}
			else
			{
				ShowLauncher();
			}
		}

		#region Enhancements
		private void ShowEnhancements()
		{
			CancelTouch();
			this.enhancements.Open(this.started ? "Game" : "Start", this.started ? this.game?.Rules : null,
				// Only while the game waits, so nothing changes at the same time
				(this.started && this.game is { Mission: Mission mission, OrdersUnitID: >= 0 } game) ? mission.DescribeProgress(game.GameData) : "");
			this.enhancements.IsVisible = true;
		}

		private void UpdateTextSize()
		{
			foreach (LayoutTransformControl page in this.scaledPages)
			{
				TextSize.Apply(page, this.Bounds.Width);
			}
		}

		/// <summary>
		/// The message the game waits with, when no other page is open
		/// </summary>
		private void UpdateMessage() => this.message.Show(this.started ? this.game?.MenuBoxDialog.Message : null);

		private void HideEnhancements()
		{
			this.enhancements.IsVisible = false;
			UpdateTextSize();
			this.ordersKey = "";
			this.launcher.ShowSoundSetting();

			if (this.started)
			{
				Focus();
			}
		}

		private void ShowCityList(bool onlyProblems)
		{
			if (this.game is not { OrdersUnitID: >= 0 } game)
				return;

			CancelTouch();
			// The game thread calculates them the next time it looks for orders
			game.Assistant.Request();
			this.cityListWaits = true;
			this.cityListProblems = onlyProblems;
			this.cityList.Show(null, onlyProblems);
			this.cityList.IsVisible = true;
		}

		private void UpdateCityList()
		{
			if (this.cityListWaits && this.game?.Assistant.Cities is IReadOnlyList<CitySummary> cities)
			{
				this.cityListWaits = false;
				this.cityList.Show(cities, this.cityListProblems);
			}

			if (this.queueWaits && this.game?.Assistant.Queue is QueuePage page)
			{
				this.queueWaits = false;
				this.queue.Show(page);
			}
		}

		private void ChooseWorld(bool chosen)
		{
			this.worldChosen = chosen;
			this.ordersKey = "";
		}

		private void TouchWorld(GPoint cell, bool hold)
		{
			this.onlineTurn?.Touched();

			if (this.game is { OrdersUnitID: >= 0 } game)
			{
				game.WorldMap.Touch(cell, hold);
			}
		}

		/// <summary>
		/// The map that can be zoomed is only there while the game waits for orders, everything else happens in the original picture
		/// </summary>
		private void UpdateWorld()
		{
			OpenCiv1Game? game = this.game;
			bool wanted = game != null && this.started && this.worldChosen && EnhancementSettings.IsOn(Enhancement.WorldMap);

			if (game != null)
			{
				game.WorldMap.Active = wanted;
			}

			if (wanted)
			{
				if (game!.OrdersUnitID >= 0)
				{
					this.worldTime = DateTime.Now;
				}

				this.world.Update(game.WorldMap);
			}

			// Not for the short time of a move
			bool visible = wanted && this.world.HasPicture && DateTime.Now - this.worldTime < TimeSpan.FromMilliseconds(350);

			if (visible != this.world.IsVisible)
			{
				CancelTouch();
				this.world.IsVisible = visible;
			}
		}

		private void HideTip()
		{
			if (this.game?.Assistant.Tip is GuideTip tip)
			{
				Guide.Hide(tip.ID);
				this.game.Assistant.Tip = null;
			}
		}

		private void UpdateTip()
		{
			GuideTip? tip = (this.game is { OrdersUnitID: >= 0 } game && this.started && EnhancementSettings.IsOn(Enhancement.Guide)) ? game.Assistant.Tip : null;

			if (tip != null)
			{
				this.tipText.Text = tip.Text;
			}

			this.tipBar.IsVisible = tip != null && !this.newsBar.IsVisible;
		}

		/// <summary>
		/// The game only shows the queue while it waits for orders, so the city screen is closed first and opened again later
		/// </summary>
		private void ShowQueueFromCity()
		{
			if (this.game is { OpenCityID: >= 0 } game)
			{
				this.waitingQueueCity = game.OpenCityID;
				this.queueTime = DateTime.Now;
				this.queueKeyTime = DateTime.MinValue;
			}
		}

		private void UpdateWaitingQueue()
		{
			if (this.waitingQueueCity == -1)
				return;

			OpenCiv1Game? game = this.game;

			// There can be messages in between when the city was opened by the game
			if (game == null || !this.started || DateTime.Now - this.queueTime > TimeSpan.FromSeconds(30))
			{
				this.waitingQueueCity = -1;
			}
			else if (game.OrdersUnitID >= 0)
			{
				int cityID = this.waitingQueueCity;

				this.waitingQueueCity = -1;
				CancelTouch();
				ShowQueue(cityID);
				this.queueFromCity = cityID;
			}
			else if (game.OpenCityID == this.waitingQueueCity && DateTime.Now - this.queueKeyTime > TimeSpan.FromMilliseconds(400))
			{
				this.queueKeyTime = DateTime.Now;
				SendKey(KeyMap.Escape);
			}
		}

		private void ShowQueue(int cityID)
		{
			this.queueFromCity = -1;
			this.queue.Show(null);
			this.queue.IsVisible = true;
			ChangeQueue(cityID, null);
		}

		private void ChangeQueue(int cityID, int[]? items)
		{
			this.queueWaits = true;
			this.game?.Assistant.RequestQueue(cityID, items);
		}

		private void HideQueue()
		{
			this.queueWaits = false;
			this.queue.IsVisible = false;

			if (this.queueFromCity != -1)
			{
				Focus();
				this.game?.Assistant.OpenCity(this.queueFromCity);
				return;
			}

			// It shows the number of items
			ShowCityList(this.cityListProblems);
		}

		private void HideCityList()
		{
			this.cityListWaits = false;
			this.cityList.IsVisible = false;
			Focus();
		}

		private void OpenCity(int cityID)
		{
			HideCityList();
			this.game?.Assistant.OpenCity(cityID);
		}
		#endregion

		/// <summary>
		/// Each player of a game follows an own plan. A game with one player is recognized by the leader, also after it's loaded
		/// </summary>
		private string GetResearchKey(OpenCiv1Game game)
		{
			int playerID = game.GameData.HumanPlayerID;
			Player player = game.GameData.Players[playerID];

			return (this.multiplayerSession?.Entry is MultiplayerEntry entry) ? $"{Path.GetFileName(entry.Folder)}/{playerID}" : $"{player.Name}/{player.Nation}";
		}

		private void ShowGameResearch()
		{
			OpenCiv1Game? game = this.game;

			// Only while the game waits, so it doesn't change anything at the same time
			if (game == null || (game.OrdersUnitID < 0 && game.ResearchChoices == null))
				return;

			CancelTouch();

			int playerID = game.GameData.HumanPlayerID;

			this.research.OpenGame(GetResearchKey(game), $"{game.GameData.Players[playerID].Nation}, {EditorFiles.FormatYear(game.GameData.Year)}",
				ResearchState.FromGame(game, playerID), game.ResearchChoices, technology =>
				{
					HideResearch();
					ChooseResearch(technology);
				});
			this.research.IsVisible = true;
		}

		private void ChooseResearch(int technology)
		{
			if (this.game?.ResearchChoices?.Contains(technology) == true)
			{
				this.game.ResearchSelection = technology;
				SendKey(KeyMap.Enter);
			}
		}

		private void PlayScenarioWithOthers(Scenario scenario, int nationalityID, bool online)
		{
			this.scenarios.IsVisible = false;
			this.multiplayer.IsVisible = true;
			this.multiplayer.OpenScenario(scenario, nationalityID, online);
		}

		private void StartMultiplayerGame(MultiplayerSession session)
		{
			if (this.started)
				return;

			this.multiplayerSession = session;
			this.multiplayer.IsVisible = false;
			StartGame();

			if (session.Entry != null)
			{
				this.hiddenMessage = 0;
				this.onlineTurn = new OnlineTurn(session, () => this.game?.Multiplayer?.LookOnly ?? session.LookOnly);
			}

			// The new world of an online game goes to the server before anybody plays
			if (session.LocalPlayers is { Count: 0 })
			{
				ShowOverlay("Creating the world", "One moment, please.", null, VerticalAlignment.Center);
			}
		}

		private void StartGameFromEditor(CustomMap? map, int saveIndex)
		{
			if (this.started)
				return;

			this.startedFromEditor = true;
			this.startupMap = map;
			this.startupSaveIndex = saveIndex;
			this.editor.IsVisible = false;
			StartGame();
		}

		private void StartGameFromScenarios((byte[] Save, GBitmap Map)? startupGame, int saveIndex)
		{
			if (this.started)
				return;

			this.startedFromScenarios = true;
			this.startupGame = startupGame;
			this.startupSaveIndex = saveIndex;
			this.scenarios.IsVisible = false;
			StartGame();
		}

		private void StartGame()
		{
			this.started = true;
			this.world.Reset();
			// Don't show the last picture of the previous game
			this.game = null;
			this.image.Source = null;
			this.launcher.IsVisible = false;
			HideOverlay();
			this.redrawTimer.Start();
			SoundOutput.StartGame();

			Thread thread = new(GameThread) { Name = "OpenCiv1 game thread", IsBackground = true };
			thread.Start();
		}

		private void GameThread()
		{
			string? error = null;
			OpenCiv1Game? newGame = null;

			try
			{
				newGame = new OpenCiv1Game(this) { RecoverySaves = true, NewGameRules = GameRules.LoadForNewGames(), StartupMap = this.startupMap, StartupSaveIndex = this.startupSaveIndex, StartupGame = this.startupGame };

				if (this.multiplayerSession != null)
				{
					newGame.Multiplayer = new MultiplayerGame(newGame, this.multiplayerSession);
				}

				newGame.BattleEnded = won => Dispatcher.UIThread.Post(() => Vibration.BattleEnded(won));
				this.game = newGame;
				newGame.Start();
			}
			catch (ApplicationExitException)
			{
			}
			catch (Exception e)
			{
				error = $"{e.Message}\n\nThe details are in the Exception.log file. You can continue from the last save.";
				Console.WriteLine(e);

				try
				{
					File.AppendAllText(Path.Combine(OpenCiv1Game.MainPath, "Exception.log"), $"---------------------------\n{DateTime.Now:s}\n{e}\n");
				}
				catch (IOException) { }
			}

			if (newGame != null)
			{
				newGame.CommonTools.StopGameMainTimer();
				newGame.OrdersUnitID = -1;
				newGame.GlobalPreferences.SerializeToJSON(newGame, OpenCiv1Game.MainPath);
			}

			Dispatcher.UIThread.Post(() =>
			{
				if (error == null)
				{
					CloseGame();
				}
				else
				{
					ShowOverlay("Game engine error", error, null, VerticalAlignment.Center, ("OK", true, CloseGame));
				}
			});
		}

		private void CloseGame()
		{
			bool showEditor = this.startedFromEditor;
			bool showScenarios = this.startedFromScenarios;
			bool showMultiplayer = this.multiplayerSession != null;

			SoundOutput.EndGame();
			this.redrawTimer.Stop();
			CancelTouch();
			this.started = false;
			this.message.Show(null);
			this.startedFromEditor = false;
			this.startedFromScenarios = false;
			this.startupGame = null;
			this.startupMap = null;
			this.startupSaveIndex = -1;
			this.multiplayerSession = null;
			this.onlineTurn?.Suspend();
			this.onlineTurn = null;
			this.turnBar.IsVisible = false;
			this.newsBar.IsVisible = false;
			this.research.IsVisible = false;
			this.researchChoices = null;
			this.cityList.IsVisible = false;
			this.cityListWaits = false;
			this.queue.IsVisible = false;
			this.queueWaits = false;
			this.world.IsVisible = false;
			this.enhancements.IsVisible = false;
			HideChat();

			if (showMultiplayer)
			{
				ShowMultiplayer();
			}
			else if (showEditor)
			{
				ShowEditor();
			}
			else if (showScenarios)
			{
				ShowScenarios();
			}
			else
			{
				ShowLauncher();
			}

			ShowReceived();
		}

		#region Files from other players
		/// <summary>
		/// The files the player opened with this app
		/// </summary>
		public async void Receive(IEnumerable<IStorageItem> items)
		{
			try
			{
				List<(string, byte[])> files = new();

				foreach (IStorageFile file in items.OfType<IStorageFile>())
				{
					using Stream stream = await file.OpenReadAsync();
					byte[] buffer = new byte[SharedFile.MaximumLength + 1];
					int length = await stream.ReadAtLeastAsync(buffer, buffer.Length, false);

					files.Add((file.Name, buffer[..length]));
				}

				ReceivedFiles.Add(files);

				// iOS copies the files from other apps to this folder and doesn't remove them
				string inbox = Path.Combine(OpenCiv1Game.MainPath, "Inbox");

				if (Directory.Exists(inbox))
				{
					Directory.Delete(inbox, true);
				}

				ShowReceived();
			}
			catch (Exception e)
			{
				Console.WriteLine(e);
				CancelTouch();
				this.received.ShowMessage(e.Message);
				this.received.IsVisible = true;
			}
		}

		private async void ChooseReceivedFiles()
		{
			if (TopLevel.GetTopLevel(this) is TopLevel topLevel)
			{
				IReadOnlyList<IStorageFile> files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Shared file", AllowMultiple = true });

				if (files.Count > 0)
				{
					Receive(files);
				}
			}
		}

		private void ShowReceived()
		{
			if (ReceivedFiles.List().Count == 0)
				return;

			if (this.started)
			{
				// The running game isn't disturbed
				CancelTouch();
				this.received.ShowWaiting();
				this.received.IsVisible = true;
				return;
			}

			CheckFiles(() =>
			{
				HideOverlay();
				this.received.IsVisible = true;
				this.received.Open();
			});
		}

		private void HideReceived()
		{
			this.received.IsVisible = false;

			if (this.started)
			{
				Focus();
			}
			else if (this.editor.IsVisible)
			{
				this.editor.Open();
			}
			else if (this.scenarios.IsVisible)
			{
				this.scenarios.Open();
			}
			else if (this.research.IsVisible)
			{
				this.research.Open();
			}
		}

		private void PlayReceived(int slot)
		{
			this.received.IsVisible = false;
			this.editor.IsVisible = false;
			this.multiplayer.IsVisible = false;
			this.research.IsVisible = false;
			StartGameFromScenarios(null, slot);
		}
		#endregion

		private void ShowLauncher()
		{
			HideOverlay();
			this.editor.IsVisible = false;
			this.scenarios.IsVisible = false;
			this.multiplayer.IsVisible = false;
			this.research.IsVisible = false;
			this.launcher.LoadPictures();
			this.launcher.ShowSoundSetting();
			this.launcher.IsVisible = true;
		}

		public void OnBackground()
		{
			this.redrawTimer.Stop();
			SoundOutput.Pause();
			CancelTouch();
			this.editor.OnBackground();
			this.multiplayer.Suspend();
			this.onlineTurn?.Suspend();
			TurnNotifications.Schedule();

			if (this.started && this.game != null)
			{
				this.game.RecoverySaveRequested = true;
			}

			BackupFolder.RunInBackground();
		}

		public void OnForeground()
		{
			// It could have been changed in the settings
			UpdateTextSize();

			if (this.started)
			{
				this.redrawTimer.Start();
				SoundOutput.Resume();
				this.onlineTurn?.Resume();
			}

			if (this.multiplayer.IsVisible)
			{
				this.multiplayer.Resume();
			}
		}
		#endregion

		#region Drawing
		private void RedrawScreen()
		{
			OpenCiv1Game? game = this.game;

			if (game == null)
				return;

			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				GBitmap screen = game.Graphics.Screens.GetValueByKey(0);

				if (!screen.Modified || screen.Width != ScreenWidth || screen.Height != ScreenHeight)
					return;

				for (int i = 0; i < this.pixels.Length; i++)
				{
					this.pixels[i] = (int)(screen.Palette[screen.Pixels[i]].ToUInt32() | 0xff000000);
				}

				screen.Modified = false;
			}

			WriteableBitmap bitmap = this.bitmaps[this.bitmapIndex];

			using (ILockedFramebuffer buffer = bitmap.Lock())
			{
				for (int y = 0; y < ScreenHeight; y++)
				{
					Marshal.Copy(this.pixels, y * ScreenWidth, buffer.Address + (y * buffer.RowBytes), ScreenWidth);
				}
			}

			this.image.Source = bitmap;
			this.bitmapIndex = (this.bitmapIndex + 1) % this.bitmaps.Length;
		}
		#endregion

		#region Touch, mouse and keyboard
		private void SendKey(int code)
		{
			OpenCiv1Game? game = this.game;

			if (game != null)
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					game.Keys.Enqueue(code);
				}
			}
		}

		private void SendMouse(GPoint position, params MouseButtonsEnum[] buttons)
		{
			OpenCiv1Game? game = this.game;

			if (game != null)
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					foreach (MouseButtonsEnum button in buttons)
					{
						game.MouseEvents.Add(new MouseEvent(position, button));
					}
				}
			}
		}

		/// <summary>
		/// Sends the click, or a key press if the game waits only for a key
		/// </summary>
		private void SendClick(GPoint position, MouseButtonsEnum button)
		{
			if (this.game?.WaitingForKey == true)
			{
				SendKey(KeyMap.Enter);
			}
			else
			{
				SendMouse(position, button, MouseButtonsEnum.None);
			}
		}

		private bool GetGamePosition(PointerEventArgs e, out GPoint position)
		{
			Point point = e.GetPosition(this.image);
			position = new GPoint((int)point.X, (int)point.Y);

			return point.X >= 0 && point.Y >= 0 && point.X < ScreenWidth && point.Y < ScreenHeight;
		}

		private void GameArea_PointerPressed(object? sender, PointerPressedEventArgs e)
		{
			this.onlineTurn?.Touched();
			Focus();
			e.Handled = true;

			if (!GetGamePosition(e, out GPoint position))
				return;

			if (e.Pointer.Type == PointerType.Mouse)
			{
				SendMouseState(e, position);
			}
			else if (this.touchPointer == null)
			{
				this.touchPointer = e.Pointer;
				this.touchStart = e.GetPosition(this);
				this.touchPosition = position;

				// Highlight the menu item under the finger, the click follows on release
				SendMouse(position, MouseButtonsEnum.None);
				this.longPressTimer.Start();
			}
		}

		private void GameArea_PointerMoved(object? sender, PointerEventArgs e)
		{
			if (e.Pointer.Type == PointerType.Mouse)
			{
				if (GetGamePosition(e, out GPoint position))
				{
					SendMouseState(e, position);
				}
			}
			else if (e.Pointer == this.touchPointer)
			{
				Point distance = e.GetPosition(this) - this.touchStart;

				if (Math.Abs(distance.X) > TapTolerance || Math.Abs(distance.Y) > TapTolerance)
				{
					CancelTouch();
				}
			}
		}

		private void GameArea_PointerReleased(object? sender, PointerReleasedEventArgs e)
		{
			e.Handled = true;

			if (e.Pointer.Type == PointerType.Mouse)
			{
				GetGamePosition(e, out GPoint position);
				SendMouseState(e, position);
			}
			else if (e.Pointer == this.touchPointer)
			{
				CancelTouch();
				SendClick(this.touchPosition, MouseButtonsEnum.Left);
			}
		}

		private void LongPressTimer_Tick(object? sender, EventArgs e)
		{
			if (this.touchPointer != null)
			{
				CancelTouch();
				SendClick(this.touchPosition, MouseButtonsEnum.Right);
			}
		}

		private void CancelTouch()
		{
			this.longPressTimer.Stop();
			this.touchPointer = null;
		}

		private void SendMouseState(PointerEventArgs e, GPoint position)
		{
			PointerPointProperties properties = e.GetCurrentPoint(this.image).Properties;
			MouseButtonsEnum buttons = (properties.IsLeftButtonPressed ? MouseButtonsEnum.Left : MouseButtonsEnum.None) |
				(properties.IsRightButtonPressed ? MouseButtonsEnum.Right : MouseButtonsEnum.None);

			if (buttons != MouseButtonsEnum.None && this.lastMouseButtons == MouseButtonsEnum.None && this.game?.WaitingForKey == true)
			{
				SendKey(KeyMap.Enter);
			}
			else if (buttons != this.lastMouseButtons || buttons == MouseButtonsEnum.None)
			{
				SendMouse(position, buttons);
			}

			this.lastMouseButtons = buttons;
		}

		private void GameView_KeyDown(object? sender, KeyEventArgs e)
		{
			if (this.started && !this.overlay.IsVisible && !this.chatPanel.IsVisible && !this.research.IsVisible && !this.received.IsVisible && KeyMap.Translate(e) is int code)
			{
				SendKey(code);
				e.Handled = true;
			}
		}
		#endregion

		#region Touch controls
		private static Button CreateButton(string text, IBrush background, Action action)
		{
			Button button = new()
			{
				Content = text,
				Background = background,
				Foreground = Brushes.White,
				FontSize = 16,
				MinWidth = 60,
				Height = 44,
				Margin = new Thickness(3, 2),
				Padding = new Thickness(12, 0),
				CornerRadius = new CornerRadius(8),
				Focusable = false,
				HorizontalContentAlignment = HorizontalAlignment.Center,
				VerticalContentAlignment = VerticalAlignment.Center
			};

			button.Click += (_, _) => action();

			return button;
		}

		private Control CreateDirectionPad()
		{
			(string, int)[] directions = {
				("↖", 0x4700), ("↑", 0x4800), ("↗", 0x4900),
				("←", 0x4b00), ("•", 'c'), ("→", 0x4d00),
				("↙", 0x4f00), ("↓", 0x5000), ("↘", 0x5100) };

			UniformGrid grid = new() { Rows = 3, Columns = 3, Width = 186, Height = 186 };

			foreach ((string text, int code) in directions)
			{
				Button button = CreateButton(text, buttonBrush, () => SendKey(code));
				button.Width = 58;
				button.Height = 58;
				button.MinWidth = 0;
				button.Margin = new Thickness(2);
				button.Padding = new Thickness(0);
				button.FontSize = 24;
				grid.Children.Add(button);
			}

			return new Border
			{
				Child = grid,
				Opacity = 0.72,
				Margin = new Thickness(14),
				HorizontalAlignment = HorizontalAlignment.Right,
				VerticalAlignment = VerticalAlignment.Bottom,
				IsVisible = false
			};
		}

		/// <summary>
		/// On iPad the orders are below the picture. A phone in landscape has free space beside the picture, but none to lose below it
		/// </summary>
		private void ArrangeControls(Grid layout, Border controlBar, Size size)
		{
			this.phone = Math.Min(size.Width, size.Height) < 600;
			this.sideControls = this.phone && size.Width > size.Height;

			layout.RowDefinitions = new RowDefinitions(this.sideControls ? "Auto,*" : "Auto,*,Auto");
			layout.ColumnDefinitions = new ColumnDefinitions(this.sideControls ? $"*,{SideWidth}" : "*");

			Grid.SetColumnSpan(this.turnBar, this.sideControls ? 2 : 1);
			Grid.SetRow(this.gameArea, 1);
			Grid.SetRow(this.newsBar, 1);
			Grid.SetRow(this.tipBar, 1);
			Grid.SetRow(this.directionPad, 1);
			Grid.SetRow(controlBar, this.sideControls ? 1 : 2);
			Grid.SetColumn(controlBar, this.sideControls ? 1 : 0);
			Grid.SetColumn(this.directionPad, this.sideControls ? 1 : 0);
			this.directionPad.Margin = new Thickness(this.sideControls ? 0 : 14);
			((Border)this.directionPad).Child!.Width = this.sideControls ? SideWidth : 186;
			((Border)this.directionPad).Child!.Height = this.sideControls ? 150 : 186;

			foreach (Button button in ((UniformGrid)((Border)this.directionPad).Child!).Children.OfType<Button>())
			{
				button.Width = this.sideControls ? 52 : 58;
				button.Height = this.sideControls ? 46 : 58;
			}

			// All orders fit in one row in landscape and in two rows in portrait,
			// keep the height constant so the picture doesn't move when the buttons change
			controlBar.Padding = this.sideControls ? new Thickness(2, 0) : new Thickness(8, 6);
			controlBar.MinHeight = this.sideControls ? 0 : (size.Width >= 1000) ? 60 : this.phone ? 204 : 108;
			this.ordersKey = "";
		}

		/// <summary>
		/// Shows whose turn it is in an online game
		/// </summary>
		private void UpdateTurnBar()
		{
			OnlineTurn? turn = this.onlineTurn;

			this.turnBar.IsVisible = turn != null && turn.Text.Length > 0;

			if (turn == null)
				return;

			bool ready = turn.Ready;

			this.turnText.Text = turn.Text;
			this.turnText.FontWeight = ready ? FontWeight.Bold : FontWeight.Normal;
			this.turnBar.Background = ready ? readyBrush : panelBrush;
			this.turnButton.IsVisible = ready;
			this.turnButton.Content = turn.Finished ? "Show the result" : "Play my turn";

			OnlineMessage[] unread = turn.Entry.UnreadMessages.ToArray();
			OnlineMessage? last = unread.LastOrDefault();

			this.chatButton.IsVisible = turn.CanChat;
			this.chatButton.Content = (unread.Length > 0) ? $"Chat ({unread.Length})" : "Chat";
			this.chatButton.Background = (unread.Length > 0) ? newsBrush : buttonBrush;
			this.chatView?.UpdateMessages();
			this.newsBar.IsVisible = last != null && last.Id > this.hiddenMessage && this.chatView == null && turn.CanChat;

			if (last != null)
			{
				this.newsText.Text = ((unread.Length > 1) ? $"{unread.Length} new messages. " : "") + $"{last.Name}: {last.Text}";
			}

			// The turn begins at the map, so close the city or the report that is still open
			if (this.multiplayerSession?.Next != null && this.game is { OrdersUnitID: < 0 } && DateTime.UtcNow >= this.nextEscape)
			{
				this.nextEscape = DateTime.UtcNow.AddMilliseconds(400);
				SendKey(KeyMap.Escape);
			}
		}

		/// <summary>
		/// Shows the buttons that make sense for the unit which waits for orders
		/// </summary>
		private void UpdateOrders()
		{
			OpenCiv1Game? game = this.game;
			int unitID = game?.OrdersUnitID ?? -1;
			string key = "none";
			UnitTypeEnum unitType = UnitTypeEnum.None;
			bool pillage = false;

			if (game != null && unitID >= 0)
			{
				if (unitID < 128)
				{
					Unit unit = game.GameData.Players[game.GameData.HumanPlayerID].Units[unitID];

					unitType = unit.UnitType;
					pillage = game.UnitManagement.CanPillage(unit);
					key = $"unit {unitType} {pillage}";
				}
				else
				{
					key = "end";
				}
			}

			this.directionPad.IsVisible = (this.directionPadEnabled || this.sideControls) && unitID >= 0 && unitID < 128;

			MultiplayerGame? multiplayer = game?.Multiplayer;
			bool looking = multiplayer?.LookOnly ?? false;

			if (multiplayer is { PlaybackOffered: true })
			{
				key = "offer";
			}
			else if (multiplayer is { PlaybackRunning: true })
			{
				key = "playback";
			}
			else if (looking && unitID >= 0)
			{
				key = "look";
			}

			int[]? choices = game?.ResearchChoices;

			if (choices != this.researchChoices)
			{
				this.researchChoices = choices;
				this.nextResearch = (choices == null) ? -1 : ResearchPlans.Load().GetNext(GetResearchKey(game!), ResearchState.FromGame(game!, game!.GameData.HumanPlayerID));
			}

			if (choices != null)
			{
				key = $"research {this.nextResearch}";
			}

			// The moves of the others can be repeated during the turn
			bool moves = unitID >= 0 && (multiplayer?.HasMoves ?? false);

			if (moves)
			{
				key += " moves";
			}

			// Offers to the other people
			bool offers = unitID >= 0 && game?.Multiplayer is { LookOnly: false } multiplayerGame && multiplayerGame.Info.Seats.Count(seat => seat.IsHuman) > 1;

			if (offers)
			{
				key += " offers";
			}

			int problemCount = (unitID >= 128 && EnhancementSettings.IsOn(Enhancement.TurnCheck)) ? game!.Assistant.ProblemCount : 0;
			bool cityButton = unitID >= 0 && (EnhancementSettings.IsOn(Enhancement.CityList) || EnhancementSettings.IsOn(Enhancement.BuildQueue));

			bool worldButton = unitID >= 0 && !this.worldChosen && EnhancementSettings.IsOn(Enhancement.WorldMap);

			// Only the own cities, not the ones a diplomat looks at
			bool queueButton = unitID < 0 && game is { OpenCityID: >= 0 and < 128 } cityGame && EnhancementSettings.IsOn(Enhancement.BuildQueue) &&
				cityGame.GameData.Cities[cityGame.OpenCityID].PlayerID == cityGame.GameData.HumanPlayerID && !(cityGame.Multiplayer?.LookOnly ?? false);

			if (queueButton)
			{
				key += " queue";
			}

			if (problemCount > 0)
			{
				key += $" problems {problemCount}";
			}

			if (key == this.ordersKey)
				return;

			this.ordersKey = key;
			// Three columns beside the picture, or one for the long texts
			this.orderButtons.ItemWidth = !this.sideControls ? double.NaN : (key == "offer") ? SideWidth - 4 : (SideWidth - 6) / 3;
			this.orderButtons.Children.Clear();

			if (key == "offer")
			{
				this.orderButtons.Children.Add(CreateButton("▶ Play back moves", accentBrush, () => SendKey(KeyMap.Enter)));
				AddOrder("Start my turn", KeyMap.Escape);
			}
			else if (key == "playback")
			{
				AddOrder("Skip", KeyMap.Escape);
			}
			else if (key == "look")
			{
				AddOrder("Cities", 0x3b00);
				AddOrder("Military", 0x3c00);
				AddOrder("Science", 0x4000);
				AddOrder("World", 0x4400);
				this.orderButtons.Children.Add(CreateButton("Plan", buttonBrush, ShowGameResearch));

				if (cityButton)
				{
					this.orderButtons.Children.Add(CreateButton("City list", buttonBrush, () => ShowCityList(false)));
				}

				// Ends the game, the map continues later
				AddOrder("Close", 0x1000);
			}
			else if (game != null && unitType != UnitTypeEnum.None)
			{
				UnitMovementTypeEnum movementType = game.GameData.Units[(int)unitType].MovementType;

				if (unitType.IsSettler())
				{
					if (unitType.CanFoundCities())
					{
						AddOrder("City", 'b');
					}

					AddOrder("Road", 'r');
					AddOrder("Irrigate", 'i');
					AddOrder("Mine", 'm');
					AddOrder("Clean", 'p');
					AddOrder("Fortress", 'f');

					if (EnhancementSettings.IsOn(Enhancement.AutoSettlers))
					{
						AddOrder("Auto", AutoSettlers.Key);
					}
				}
				else if (movementType == UnitMovementTypeEnum.Land)
				{
					AddOrder("Fortify", 'f');
				}
				else if (movementType == UnitMovementTypeEnum.Water)
				{
					AddOrder("Unload", 'u');
				}

				AddOrder("Go to", 'g');
				AddOrder("Sentry", 's');
				AddOrder("Wait", 'w');
				AddOrder("Skip", ' ');
				AddOrder("Home", 'h');

				// It doesn't cover the map when it's beside the picture
				if (!this.sideControls)
				{
					this.orderButtons.Children.Add(CreateButton("✥", buttonBrush, () => this.directionPadEnabled = !this.directionPadEnabled));
				}

				if (pillage)
				{
					this.orderButtons.Children.Add(CreateHoldOrder("Pillage", 'P'));
				}

				this.orderButtons.Children.Add(CreateHoldOrder("Disband", 'D'));

				// Five rows fit beside the picture, the buttons are always there at the end of the turn
				bool HasRoom() => !this.sideControls || this.orderButtons.Children.Count + (offers ? 1 : 0) + (moves ? 1 : 0) < 15;

				if (worldButton && HasRoom())
				{
					this.orderButtons.Children.Add(CreateButton("Zoom map", buttonBrush, () => ChooseWorld(true)));
				}

				if (cityButton && HasRoom())
				{
					this.orderButtons.Children.Add(CreateButton("City list", buttonBrush, () => ShowCityList(false)));
				}

				if (this.game?.Mission != null && HasRoom())
				{
					this.orderButtons.Children.Add(CreateButton("Goal", buttonBrush, ShowEnhancements));
				}

				if (HasRoom())
				{
					this.orderButtons.Children.Add(CreateButton("Plan", buttonBrush, ShowGameResearch));
				}
			}
			else if (unitID >= 128)
			{
				this.orderButtons.Children.Add(CreateButton("End turn", accentBrush, () => SendKey(KeyMap.Space)));

				if (problemCount > 0)
				{
					this.orderButtons.Children.Add(CreateButton(this.sideControls ? $"⚠ {problemCount}" : $"⚠ {problemCount} {(problemCount == 1 ? "city" : "cities")}", newsBrush, () => ShowCityList(true)));
				}

				if (worldButton)
				{
					this.orderButtons.Children.Add(CreateButton("Zoom map", buttonBrush, () => ChooseWorld(true)));
				}

				if (cityButton)
				{
					this.orderButtons.Children.Add(CreateButton("City list", buttonBrush, () => ShowCityList(false)));
				}

				this.orderButtons.Children.Add(CreateButton("Plan", buttonBrush, ShowGameResearch));
				this.orderButtons.Children.Add(CreateButton((this.game?.Mission != null) ? "Goal" : "Settings", buttonBrush, ShowEnhancements));
			}
			else
			{
				AddOrder("Back", KeyMap.Escape);
				AddOrder("▲", 0x4800);
				AddOrder("▼", 0x5000);
				AddOrder("OK", KeyMap.Enter);

				if (queueButton)
				{
					this.orderButtons.Children.Add(CreateButton("Queue", buttonBrush, ShowQueueFromCity));
				}

				if (choices != null)
				{
					if (this.nextResearch != -1)
					{
						int next = this.nextResearch;
						string name = ResearchTree.Instance.GetName(next);

						// The columns beside the picture are narrow
						this.orderButtons.Children.Add(CreateButton(this.sideControls ? "★ Next" : $"★ {name}", accentBrush, () => ChooseResearch(next)));
					}

					this.orderButtons.Children.Add(CreateButton("Plan", buttonBrush, ShowGameResearch));
				}
			}

			if (offers)
			{
				AddOrder("Offers", MultiplayerGame.DiplomacyKey);
			}

			if (moves)
			{
				AddOrder("Moves", MultiplayerGame.PlaybackKey);
			}

			if (this.sideControls)
			{
				foreach (Button button in this.orderButtons.Children.OfType<Button>())
				{
					button.MinWidth = 0;
					button.Height = 34;
					button.FontSize = 13;
					button.Padding = new Thickness(0);
					button.Margin = new Thickness(2);
					button.HorizontalAlignment = HorizontalAlignment.Stretch;
				}
			}
		}

		/// <summary>
		/// For orders that can't be undone, the game carries them out without a question
		/// </summary>
		private HoldButton CreateHoldOrder(string text, int code)
		{
			int heldUnitID = -1;

			return new HoldButton(text, () => (heldUnitID = this.game?.OrdersUnitID ?? -1) is >= 0 and < 128, () =>
			{
				// Only the unit that was active when the finger touched the button
				if (this.game?.OrdersUnitID == heldUnitID)
				{
					SendKey(code);
				}
			})
			{
				FontSize = 16,
				MinWidth = 60,
				Height = 44,
				Margin = new Thickness(3, 2),
				Padding = new Thickness(12, 0),
				CornerRadius = new CornerRadius(8),
				HorizontalContentAlignment = HorizontalAlignment.Center,
				VerticalContentAlignment = VerticalAlignment.Center
			};
		}

		private void AddOrder(string text, int code) => this.orderButtons.Children.Add(CreateButton(text, buttonBrush, () => SendKey(code)));
		#endregion

		#region Dialogs
		private void ShowChat()
		{
			if (this.onlineTurn == null)
				return;

			CancelTouch();
			this.onlineTurn.ChatOpen = true;
			this.chatView = new ChatView(this.onlineTurn.Entry);

			DockPanel header = new() { Margin = new Thickness(0, 0, 0, 8) };
			Button close = CreateButton("Close", buttonBrush, HideChat);
			DockPanel.SetDock(close, Dock.Right);
			header.Children.Add(close);
			header.Children.Add(new TextBlock { Text = "Messages", FontSize = 22, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
			DockPanel.SetDock(header, Dock.Top);

			this.chatPanel.Children.Clear();
			this.chatPanel.Children.Add(new Border
			{
				Child = new DockPanel { Children = { header, new ScrollViewer { Content = this.chatView } } },
				Background = panelBrush,
				CornerRadius = new CornerRadius(14),
				Padding = new Thickness(this.phone ? 12 : 20),
				Margin = this.phone ? new Thickness(8) : new Thickness(24, 40),
				MaxWidth = 620,
				VerticalAlignment = VerticalAlignment.Top
			});
			this.chatPanel.IsVisible = true;
		}

		private void HideChat()
		{
			if (this.chatView == null)
				return;

			if (this.onlineTurn != null)
			{
				this.onlineTurn.ChatOpen = false;
			}

			this.chatView = null;
			this.chatPanel.IsVisible = false;
			this.chatPanel.Children.Clear();
			Focus();
		}

		private void ShowOverlay(string title, string? text, Control? content, VerticalAlignment alignment, params (string Text, bool Accent, Action Action)[] buttons)
		{
			StackPanel panel = new() { Spacing = 14 };
			panel.Children.Add(new TextBlock { Text = title, FontSize = 22, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap });

			if (!string.IsNullOrEmpty(text))
			{
				panel.Children.Add(new TextBlock { Text = text, FontSize = 16, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap });
			}

			if (content != null)
			{
				panel.Children.Add(content);
			}

			StackPanel buttonPanel = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

			foreach ((string buttonText, bool accent, Action action) in buttons)
			{
				buttonPanel.Children.Add(CreateButton(buttonText, accent ? accentBrush : buttonBrush, action));
			}

			panel.Children.Add(buttonPanel);

			this.overlay.Children.Clear();
			this.overlay.Children.Add(new Border
			{
				Child = new ScrollViewer { Content = panel },
				Background = panelBrush,
				CornerRadius = new CornerRadius(14),
				Padding = new Thickness(this.phone ? 14 : 22),
				Margin = this.phone ? new Thickness(8) : new Thickness(24, 40),
				MaxWidth = 520,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = alignment
			});
			this.overlay.IsVisible = true;
		}

		private void HideOverlay()
		{
			this.overlay.IsVisible = false;
			this.overlay.Children.Clear();
			Focus();
		}

		/// <summary>
		/// Shows a message and blocks the game thread until the user chooses an answer
		/// </summary>
		public MessageBoxResult Ask(string title, string text, (string Text, MessageBoxResult Result)[] choices)
		{
			TaskCompletionSource<MessageBoxResult> result = new();

			Dispatcher.UIThread.Post(() => ShowOverlay(title, text, null, VerticalAlignment.Center,
				choices.Select((choice, index) => (choice.Text, index == 0, (Action)(() =>
				{
					HideOverlay();
					result.TrySetResult(choice.Result);
				}))).ToArray()));

			return result.Task.GetAwaiter().GetResult();
		}

		/// <summary>
		/// Asks for a text and blocks the game thread until the user confirms or cancels
		/// </summary>
		public string? AskText(string title, string? placeholderText, string? defaultValue, int maxTextLength, bool allowEmptyText)
		{
			TaskCompletionSource<string?> result = new();

			Dispatcher.UIThread.Post(() =>
			{
				TextBox input = new() { Text = defaultValue, PlaceholderText = placeholderText, FontSize = 18, MinWidth = 280, MaxLength = Math.Max(0, maxTextLength) };

				void Close(string? value)
				{
					HideOverlay();
					result.TrySetResult(value);
				}

				void Accept()
				{
					string value = input.Text?.Trim() ?? "";

					if (allowEmptyText || value.Length > 0)
					{
						Close(value);
					}
				}

#if DEBUG
				this.activeInput = input;
				this.activeAccept = Accept;
#endif

				input.KeyDown += (_, e) =>
				{
					if (e.Key == Key.Enter)
					{
						e.Handled = true;
						Accept();
					}
				};

				// At the top, so the on-screen keyboard doesn't cover it
				ShowOverlay(title, null, input, VerticalAlignment.Top, ("Cancel", false, () => Close(null)), ("OK", true, Accept));

				input.Focus();
				input.CaretIndex = input.Text?.Length ?? 0;
			});

			return result.Task.GetAwaiter().GetResult();
		}
		#endregion
	}
}
