using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCiv1.Editor;
using OpenCiv1.Enhancements;
using OpenCiv1.Graphics;
using OpenCiv1.Multiplayer;
using OpenCiv1.Research;
using OpenCiv1.Scenarios;
using OpenCiv1.UI;

namespace OpenCiv1.Tests
{
	public class TestApp : Application
	{
		public override void Initialize()
		{
			this.RequestedThemeVariant = ThemeVariant.Dark;
			this.Styles.Add(new FluentTheme());
		}
	}

	public static class Program
	{
		public static readonly string WorkFolder = Path.Combine(Path.GetTempPath(), "OpenCiv1EditorUiTests-" + Guid.NewGuid().ToString("N"));

		private static string? pictureFolder = null;
		private static int passed = 0;
		private static int failed = 0;
		private static int pictureCount = 0;

		private static Window window = null!;
		private static EditorView view = null!;
		private static int playedSlot = -1;
		private static CustomMap? playedMap = null;

		/// <param name="args">Folder with the original game files, folder with saved games, optional folder for the pictures</param>
		public static int Main(string[] args)
		{
			if (args.Length < 2)
			{
				Console.WriteLine("Usage: EditorUiTests <folder with the original game files> <folder with CIVIL*.SVE and CIVIL*.MAP> [folder for pictures]");
				return 2;
			}

			pictureFolder = args.Length > 2 ? args[2] : null;
			string civFolder = Path.Combine(WorkFolder, "Civ1");
			Directory.CreateDirectory(civFolder);

			try
			{
				foreach (string path in Directory.GetFiles(args[0]).Concat(Directory.GetFiles(args[1], "CIVIL*")))
				{
					File.Copy(path, Path.Combine(civFolder, Path.GetFileName(path).ToUpperInvariant()), true);
				}

				AppBuilder.Configure<TestApp>().UseSkia().UseHarfBuzz().WithInterFont().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();

				// The size of the iPad in landscape
				view = new EditorView(() => { }, slot => playedSlot = slot, map => playedMap = map);
				window = new Window { Width = 1180, Height = 820, Content = view };
				window.Show();
				view.Open();

				Run("files", TestFiles);
				Run("map tools", TestMapTools);
				Run("start positions", TestStarts);
				Run("world", TestWorld);
				Run("play map", TestPlayMap);
				Run("save map", TestSaveMap);
				Run("saved game", TestSavedGame);
				Run("save and play", TestPlaySave);
				Run("draft and backup", TestDraft);
				Run("new maps", TestNewMaps);
				Run("portrait", TestPortrait);
				Run("phone", TestPhone);
				Run("scenarios", TestScenarios);
				Run("hold button", TestHoldButton);
				Run("advances", TestResearch);
				Run("advances in the game", TestResearchInGame);
				Run("enhancements", TestEnhancements);
				Run("city list", TestCityList);
				Run("build queue", TestQueue);
				Run("map to zoom", TestZoomMap);
#if EXPANDED
				Run("large world", TestLargeWorld);
#endif
				Run("backup page", TestBackupPage);
				Run("campaign page", TestCampaignPage);
				Run("film page", TestFilmPage);
				Run("text size", TestTextSize);
				Run("readable messages", TestReadableMessages);
				Run("house rules", TestRules);
				Run("sharing", TestSharing);
				Run("presence", TestPresence);
				Run("multiplayer setup", TestMultiplayerSetup);
				Run("multiplayer scenario", TestMultiplayerScenario);
				Run("no server", TestNoServer);
				Run("online game", TestOnline);
				Run("time limit and watching", TestLimitAndWatching);
				Run("watching a turn", TestOnlineTurn);
			}
			finally
			{
				Directory.Delete(WorkFolder, true);
			}

			Console.WriteLine($"{passed} passed, {failed} failed");

			return failed == 0 ? 0 : 1;
		}

		#region Helpers
		/// <summary>The games of Expanded have a mark in the name of the map</summary>
		private static string OnlineMap(string name) => new OpenCiv1.Enhancements.GameRules().AddTo(name);

		private static void Run(string name, Action test)
		{
			// ONLY="map tools|backup page" EditorUiTests ..., many of them need the ones before
			if (Environment.GetEnvironmentVariable("ONLY") is string only && !only.Split('|').Contains(name))
				return;

			try
			{
				test();
				passed++;
				Console.WriteLine($"  ok     {name}");
			}
			catch (Exception e)
			{
				failed++;
				Console.WriteLine($"  FAILED {name}: {e}");
				Picture("failed " + name);
			}
		}

		private static void Expect(bool condition, string message)
		{
			if (!condition)
				throw new Exception(message);
		}

		private static void Update()
		{
			for (int i = 0; i < 3; i++)
			{
				Dispatcher.UIThread.RunJobs();
				AvaloniaHeadlessPlatform.ForceRenderTimerTick();
			}
		}

		private static void Wait(Func<bool> condition, string message)
		{
			DateTime end = DateTime.Now.AddSeconds(20);

			while (!condition())
			{
				Expect(DateTime.Now < end, message);
				Thread.Sleep(10);

				// Timers don't run without a real window
				foreach (OnlineTurn turn in onlineTurns)
				{
					typeof(OnlineTurn).GetMethod("Tick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(turn, null);
				}

				if (window.Content is MultiplayerView multiplayer)
				{
					typeof(MultiplayerView).GetMethod("Poll", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(multiplayer, null);
				}

				Update();
			}
		}

		private static void Picture(string name)
		{
			Update();

			if (pictureFolder != null)
			{
				using WriteableBitmap? bitmap = window.CaptureRenderedFrame();
				bitmap?.Save(Path.Combine(pictureFolder, $"ui{++pictureCount:00} {name}.png"), PngBitmapEncoderOptions.Default);
			}
		}

		private static MapCanvas Canvas => view.GetVisualDescendants().OfType<MapCanvas>().Single();

		private static EditorDocument Document => (EditorDocument)typeof(EditorView).GetField("document", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(view)!;

		private static T? Find<T>(string name) where T : Control =>
			window.GetVisualDescendants().OfType<T>().LastOrDefault(control => control.IsEffectivelyVisible && AutomationProperties.GetName(control) == name);

		private static void Click(Point point)
		{
			window.MouseMove(point);
			window.MouseDown(point, MouseButton.Left);
			window.MouseUp(point, MouseButton.Left);
			Update();
		}

		/// <summary>Touches the control where it's shown, so a covered one fails</summary>
		private static void Click(Control control)
		{
			control.BringIntoView();
			Update();

			Point center = control.TranslatePoint(new Point(Math.Min(control.Bounds.Width / 2, 60), control.Bounds.Height / 2), window)!.Value;
			Visual? hit = window.InputHitTest(center) as Visual;
			Expect(hit != null && (hit == control || control.IsVisualAncestorOf(hit)), $"'{AutomationProperties.GetName(control)}' can't be touched at {center}, there is {hit}");
			Click(center);
		}

		private static void Click(string name)
		{
			Update();
			Button? button = Find<Button>(name);
			Expect(button != null, $"There is no button '{name}'");
			Expect(button!.IsEffectivelyEnabled, $"The button '{name}' is disabled");
			Click(button);
		}

		private static void Type(string name, string text)
		{
			Update();
			TextBox? box = Find<TextBox>(name);
			Expect(box != null, $"There is no text box '{name}'");
			Click(box!);
			box!.SelectAll();
			window.KeyTextInput(text);
			window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
			Update();
		}

		private static void Choose(string name, string item)
		{
			Update();
			ComboBox? box = Find<ComboBox>(name);
			Expect(box != null, $"There is no list '{name}'");
			int index = box!.Items.Cast<string>().ToList().FindIndex(text => text.StartsWith(item));
			Expect(index != -1, $"There is no '{item}' in '{name}': {string.Join(", ", box.Items.Cast<string>())}");
			Click(box);
			Expect(box.IsDropDownOpen, $"The list '{name}' didn't open");
			box.SelectedIndex = index;
			box.IsDropDownOpen = false;
			Update();
		}

		private static Point CellPoint(GPoint cell) => Canvas.TranslatePoint(Canvas.GetCellCenter(cell), window)!.Value;

		private static void Tap(GPoint cell) => Click(CellPoint(cell));

		private static void Drag(GPoint from, GPoint to)
		{
			Point start = CellPoint(from);
			Point end = CellPoint(to);

			window.MouseMove(start);
			window.MouseDown(start, MouseButton.Left);

			for (int i = 1; i <= 10; i++)
			{
				window.MouseMove(start + ((end - start) * i / 10));
				Update();
			}

			window.MouseUp(end, MouseButton.Left);
			Update();
		}

		private static void OpenFile(string name)
		{
			Click(name);
			Wait(() => Find<Button>("‹ Files") != null, $"{name} didn't open");
			Update();
		}

		private static void Close()
		{
			Click("‹ Files");

			if (Find<Button>("Don't save") != null)
			{
				Click("Don't save");
			}
		}

		private static GPoint FindCell(Func<GPoint, bool> condition) => EditorDocument.AllCells().First(condition);

		private static bool IsWater(GPoint cell) => Document.GetTerrain(cell) == TerrainTypeEnum.Water;
		#endregion

		#region Tests
		private static void TestFiles()
		{
			Picture("files");
			OpenFile("Empty ocean");
			Expect(Document.IsMap && IsWater(new GPoint(40, 20)), "No empty map");
		}

		private static void TestMapTools()
		{
			Click("Grassland");
			Drag(new GPoint(20, 10), new GPoint(30, 10));
			Expect(Enumerable.Range(20, 11).All(x => Document.GetTerrain(new GPoint(x, 10)) == TerrainTypeEnum.Grassland), "The brush left holes");

			Click("Box");
			Click("Hills");
			Drag(new GPoint(20, 14), new GPoint(35, 25));
			Expect(Document.GetTerrain(new GPoint(20, 14)) == TerrainTypeEnum.Hills && Document.GetTerrain(new GPoint(35, 25)) == TerrainTypeEnum.Hills && IsWater(new GPoint(36, 25)), "Wrong box");

			Click("Fill");
			Click("Desert");
			Tap(new GPoint(25, 20));
			Expect(Document.GetTerrain(new GPoint(33, 24)) == TerrainTypeEnum.Desert && Document.GetTerrain(new GPoint(25, 10)) == TerrainTypeEnum.Grassland, "Wrong fill");

			Click("Line");
			Click("Railroad");
			Drag(new GPoint(20, 14), new GPoint(30, 24));
			Expect(Document.GetImprovements(new GPoint(25, 19)).HasFlag(TerrainImprovementFlagsEnum.RailRoad), "No railroad");
			Picture("map tools");

			Click("↶ Undo");
			Expect(!Document.GetImprovements(new GPoint(25, 19)).HasFlag(TerrainImprovementFlagsEnum.RailRoad), "Not undone");
			Click("↷ Redo");
			Expect(Document.GetImprovements(new GPoint(25, 19)).HasFlag(TerrainImprovementFlagsEnum.RailRoad), "Not redone");

			Click("Pick");
			Tap(new GPoint(25, 10));
			Click("Move");
			Click("Zoom in");
			Click("Zoom in");
			Point before = CellPoint(new GPoint(40, 25));
			Point center = Canvas.TranslatePoint(new Point(400, 300), window)!.Value;
			window.MouseDown(center, MouseButton.Left);
			window.MouseMove(center + new Point(-50, -40));
			window.MouseUp(center + new Point(-50, -40), MouseButton.Left);
			Update();
			Point after = CellPoint(new GPoint(40, 25));
			Expect(Math.Abs(after.X - before.X + 50) < 1 && Math.Abs(after.Y - before.Y + 40) < 1, $"The map moved from {before} to {after}");
			Picture("zoomed");
			Click("Show the whole map");
		}

		private static void TestStarts()
		{
			Click("Starts");
			Tap(new GPoint(22, 16));
			Tap(new GPoint(30, 22));
			Expect(Document.StartPositions[1] == new GPoint(22, 16) && Document.StartPositions[2] == new GPoint(30, 22), "Wrong starts");
			Tap(new GPoint(60, 25));
			Expect(Document.StartPositions[3].X == -1, "A start in the ocean");
			Picture("starts");
			Click("Remove start 2");
			Expect(Document.StartPositions[2].X == -1, "The start was not removed");
		}

		private static void TestWorld()
		{
			Click("World");
			Type("Name", "Test world");
			Expect(Document.Name == "Test world", $"Wrong name {Document.Name}");
			Click("Large");
			Click("Generate");
			Expect(EditorDocument.AllCells().Count(cell => !IsWater(cell)) > 500, "No land was generated");
			Click("Seed more");
			Picture("world");
			Click("View");
			Click("Continents");
			Click("Close");
			Picture("continents");
			Click("View");
			Click("City sites");
			Click("Close");
			Picture("city sites");
			Click("View");
			Click("None");
			Click("Close");
		}

		private static void TestPlayMap()
		{
			Click("Play");
			Expect(playedMap != null && playedMap.Name == "Test world", "The map was not started");
			Expect(EditorFiles.FindDraft() != null, "No draft");
			view.Open();
			Expect(Document.Name == "Test world", "The map was closed");
		}

		private static void TestSaveMap()
		{
			Click("Save");
			Picture("save map");
			Click("Save as a new map…");
			Click("Save");
			Expect(EditorFiles.ListMaps().Any(file => file.Title == "Test world"), "The map was not saved");
			Click("‹ Files");
			Expect(Find<Button>("Don't save") == null && Find<Button>("Test world") != null, "The map is not in the list");
			Click("More for Test world");
			Click("Rename");
			Picture("rename");
			Type("New name of the map", "Second world");
			Expect(EditorFiles.ListMaps().Single().Title == "Second world", "Not renamed");
			Click("More for Second world");
			Click("Duplicate");
			Click("Duplicate");
			Expect(EditorFiles.ListMaps().Count == 2, "Not duplicated");
			Click("More for Second world");
			Click("Delete");
			Click("Delete");
			Expect(EditorFiles.ListMaps().Single().Title == "Second world copy", "Not deleted");
			OpenFile("Second world copy");
			Close();
		}

		private static void TestSavedGame()
		{
			EditorFile save = EditorFiles.ListSaves()[0];
			OpenFile(save.Title);
			Picture("saved game");
			int human = Document.HumanPlayerID;

			// Every page of the panel has to open
			foreach (string tab in new[] { "Map", "Units", "Cities", "Civs", "Fog", "Game" })
			{
				Click(tab);
				Picture(tab);
			}

			Click("Cities");
			Click("Add");
			GPoint place = FindCell(cell => Document.GetSiteValue(cell) > 0 && Document.GetCityID(cell) == -1 && Document.GetUnitsAt(cell).Count == 0 && cell.Y is > 8 and < 40);
			int count = Document.GetCities().Count();
			Tap(place);
			Expect(Document.GetCities().Count() == count + 1, "No city was added");
			int cityID = Document.GetCityID(place);
			Type("Name", "Testville");
			Expect(Document.GetCityName(cityID) == "Testville", "Not renamed");
			Type("Size", "8");
			Expect(Document.GetCity(cityID).ActualSize == 8, $"Wrong size {Document.GetCity(cityID).ActualSize}");
			Click("Temple, off");
			Expect(Document.GetCity(cityID).HasImprovement(ImprovementEnum.Temple), "No temple");
			Click("Finish production");
			Picture("city");

			Click("Units");
			Click("Add");
			Choose("Unit", "Armor");
			GPoint land = FindCell(cell => !IsWater(cell) && Document.GetUnitsAt(cell).Count == 0 && Document.GetCityID(cell) == -1 && cell.Y is > 8 and < 40);
			int unitCount = Document.GetUnits(human).Count();
			Tap(land);
			Tap(land);
			Expect(Document.GetUnits(human).Count() == unitCount + 2, "Wrong number of units");
			Click("Select");
			Click("Veteran, off");
			Expect(Document.GetUnitsAt(land).Count(item => item.Unit.Status.HasFlag(UnitStatusEnum.Veteran)) == 1, "No veteran");
			Picture("units");
			GPoint next = FindCell(cell => !IsWater(cell) && cell != land && Document.GetUnitsAt(cell).Count == 0 && Document.GetCityID(cell) == -1 && cell.Y is > 8 and < 40);
			Click("Move all…");
			Tap(next);
			Expect(Document.GetUnitsAt(next).Count == 2 && Document.GetUnitsAt(land).Count == 0, "The units didn't move");
			Click("Delete all");
			Expect(Document.GetUnits(human).Count() == unitCount, "The units were not deleted");

			Click("Civs");
			Choose("Show", Document.GetPlayerName(human));
			Type("Money", "12345");
			Expect(Document.GetPlayer(human).Coins == 12345, "Wrong money");
			Choose("Government", "Democracy");
			Expect(Document.GetPlayer(human).GovernmentType == GovernmentTypeEnum.Democracy, "Wrong government");
			Click("Add all");
			Expect(Document.HasTechnology(human, TechnologyAdvanceEnum.Railroad), "No technologies");
			Picture("civilization");

			Click("Fog");
			Click("Reveal all");
			Expect(EditorDocument.AllCells().All(cell => Document.IsVisible(human, cell)), "Not visible");
			Click("Hide");
			Drag(new GPoint(20, 20), new GPoint(28, 20));
			Expect(!Document.IsVisible(human, new GPoint(24, 20)), "Visible");
			Picture("fog");

			Click("Game");
			Type("Turn", "150");
			Expect(Document.Game.GameData.TurnCount == 150, "Wrong turn");
			Choose("Difficulty", "Emperor");
			Expect(Document.Game.GameData.DifficultyLevel == 4, "Wrong difficulty");
			Click("Check");
			Picture("check");
			Click("Close");
		}

		private static void TestPlaySave()
		{
			Click("Play");
			Picture("save and play");
			Click("Save 1 (opened from here)");
			Expect(playedSlot == 0 && EditorFiles.ListBackups().Count == 1, "The replaced game has no backup");
			OpenFile("Save 1");
			Click("Civs");
			Type("Money", "77");
			Click("Play");
			Click("Save 3");

			if (Find<Button>("Save anyway") != null)
				throw new Exception("The check found serious problems");

			Expect(playedSlot == 2, $"Wrong slot {playedSlot}");
			EditorDocument saved = EditorDocument.Open(EditorFiles.ListSaves().Single(file => file.Slot == 2));
			Expect(saved.GetCities().Any(city => saved.GetCityName(city.ID) == "Testville"), "The change was not saved");
			Expect(Find<Button>("Random") != null, "The files are not shown");
		}

		private static void TestDraft()
		{
			OpenFile("Random");
			Click("World");
			Type("Name", "Draft world");
			view.OnBackground();

			// The app is closed and started again
			view = new EditorView(() => { }, slot => playedSlot = slot, map => playedMap = map);
			window.Content = view;
			view.Open();
			Update();
			Picture("draft");
			OpenFile("Unsaved changes");
			Expect(Document.Name == "Draft world" && Document.File == null, "The changes were not restored");
			Click("Save");
			Expect(Find<Button>("Replace Unsaved changes") == null, "The draft can't be replaced");
			Click("Save as a new map…");
			Click("Save");
			Expect(EditorFiles.FindDraft() == null, "The draft is still there");
			Close();
			Expect(Find<Button>("Draft world") != null, "Not saved");

			// Opening a backup must not start a game from it
			Click($"Show {EditorFiles.ListBackups().Count} backups");
			playedSlot = -1;
			OpenFile(EditorFiles.ListBackups()[0].Title);
			Click("Play");
			Expect(playedSlot == -1 && Find<Button>("Save 2") != null, "The backup has no slot");
			Click("Cancel");
			Close();
		}

		/// <summary>
		/// A new map can be painted at once, without choosing a tab or a tool
		/// </summary>
		private static void TestNewMaps()
		{
			foreach (string name in new[] { "Random", "Earth", "Empty ocean" })
			{
				OpenFile(name);
				Drag(new GPoint(40, 20), new GPoint(46, 20));
				Tap(new GPoint(50, 24));
				Expect(Enumerable.Range(40, 7).Select(x => new GPoint(x, 20)).Append(new GPoint(50, 24)).All(cell => Document.GetTerrain(cell) == TerrainTypeEnum.Grassland), $"{name} was not painted");
				Picture("new " + name);

				// The world tab leads back to the tiles
				Click("World");
				Click("Generate");
				Click("Edit the tiles");
				Click("Desert");
				Drag(new GPoint(40, 30), new GPoint(46, 30));
				Expect(Enumerable.Range(40, 7).All(x => Document.GetTerrain(new GPoint(x, 30)) == TerrainTypeEnum.Desert), $"{name} was not painted after generating");
				Click("No road");
				Close();
			}

			// An existing game is not changed by a touch
			OpenFile("Save 1");
			Drag(new GPoint(40, 20), new GPoint(46, 20));
			Expect(!Document.Modified, "The saved game was changed");
			Close();
		}

		private static void TestPortrait()
		{
			window.Width = 820;
			window.Height = 1180;
			Picture("portrait files");
			OpenFile("Earth");
			Picture("portrait map");
			Click("Forest");
			Drag(new GPoint(10, 30), new GPoint(16, 30));
			Expect(Document.GetTerrain(new GPoint(13, 30)) == TerrainTypeEnum.Forest, "Not painted");
			Close();
		}

		/// <summary>An iPhone in both directions</summary>
		private static void TestPhone()
		{
			foreach ((int width, int height) in new[] { (402, 780), (832, 400) })
			{
				window.Width = width;
				window.Height = height;
				Update();
				OpenFile("Earth");
				Picture($"phone map {width}");
				Click("Forest");
				Drag(new GPoint(10, 30), new GPoint(16, 30));
				Expect(Document.GetTerrain(new GPoint(13, 30)) == TerrainTypeEnum.Forest, "Not painted");
				Click("↶ Undo");
				Expect(Document.GetTerrain(new GPoint(13, 30)) != TerrainTypeEnum.Forest, "Not undone");
				Click("Check");
				Click("Close");
				playedMap = null;
				Click("Play");
				Expect(playedMap != null, "The map was not played");
				view.Open();
				Close();
			}
		}

		private static readonly List<OnlineTurn> onlineTurns = new();

		/// <summary>
		/// One player watches the turn of the other one, both have the game open
		/// </summary>
		private static void TestOnlineTurn()
		{
			using OpenCiv1.Tests.TestServer server = new();
			MultiplayerSetup setup = new() { Name = "Live", CivilizationCount = 2, Players = { new() { NationalityID = 1, Name = "Ann" } } };
			MultiplayerEntry ann = MultiplayerEntry.CreateOnlineAsync(server.Address, setup, "Random", "").Result;
			MultiplayerEntry ben = MultiplayerEntry.JoinAsync(server.Address, ann.Code, "Ben", 2).Result;

			ann.RefreshAsync().Wait();
			session = ann.CreateStartSession();
			Play();
			ann.RefreshAsync().Wait();
			ben.RefreshAsync().Wait();

			MultiplayerSession annSession = ann.CreateTurnSessionAsync().Result;
			MultiplayerSession benSession = ben.CreateLookSessionAsync().Result;
			OnlineTurn annTurn = new(annSession, () => false);
			OnlineTurn benTurn = new(benSession, () => true);
			onlineTurns.AddRange(new[] { annTurn, benTurn });

			Wait(() => benTurn.Text == "Ann's turn, turn 1 · Ann is playing now", $"Ann isn't there");
			// The player with the turn asks less often
			annTurn.Resume();
			Wait(() => annTurn.Text.StartsWith("Your turn, turn 1") && annTurn.Text.Contains("Ben is here"), "Ben isn't there");
			Expect(!benTurn.Ready, "Too early");

			MultiplayerMove move = new() { PlayerID = 1, UnitType = UnitTypeEnum.Militia, From = new GPoint(10, 11), To = new GPoint(11, 11) };
			annSession.OutgoingMoves.Enqueue((2, move));
			Wait(() => benSession.IncomingMoves.TryPeek(out MultiplayerMove? arrived) && arrived.IsSame(move), "The move isn't shown live");

			// The last moves come together with the end of the turn
			annTurn.Suspend();
			session = ann.CreateTurnSessionAsync().Result;
			Play();
			annSession.OutgoingMoves.Enqueue((2, move));
			annTurn = new(annSession, () => true);
			onlineTurns[0] = annTurn;
			Wait(() => benTurn.Ready, "Ben doesn't get the turn");
			Expect(benTurn.Text == "It's your turn!" && benSession.TurnReady, $"Wrong text {benTurn.Text}");
			Expect(benSession.IncomingMoves.Count == 2, $"{benSession.IncomingMoves.Count} moves instead of 2");
			Expect(!ann.HasOutbox && annTurn.Text.StartsWith("Ben's turn"), $"Wrong text {annTurn.Text}");
			benTurn.Begin();
			Expect(benSession.Next?.File != null && !benTurn.Ready, "The turn doesn't begin");

			annTurn.Suspend();
			benTurn.Suspend();
			onlineTurns.Clear();
			ann.LeaveAsync().Wait();
			ben.LeaveAsync().Wait();
		}

		private static void TestPresence()
		{
			OnlinePlayer player = new() { Name = "Ben", Actor = true, Activity = "playing" };

			foreach ((long seen, string text) in new[] { (0L, ""), (100000L, "Ben is playing now"), (99990L, "Ben is playing now"), (99800L, "Ben was here 3 minutes ago"), (96000L, "Ben was here 1 hour ago"), (100000L - 86400, "Ben was here 1 day ago") })
			{
				player.Seen = seen;
				Expect(OnlineTurn.DescribePresence(player, 100000) == text, $"{seen}: {OnlineTurn.DescribePresence(player, 100000)}");
			}

			player.Seen = 100000;
			player.Activity = "open";
			Expect(OnlineTurn.DescribePresence(player, 100000) == "Ben is here", "Not here");
		}

		private static MultiplayerSession? session = null;

		private static MultiplayerView ShowMultiplayer()
		{
			MultiplayerView multiplayer = new(() => { }, value => session = value, () => { });

			window.Width = 1180;
			window.Height = 820;
			window.Content = multiplayer;
			multiplayer.Open();
			Update();

			return multiplayer;
		}

		private static bool HasText(string text) => window.GetVisualDescendants().OfType<TextBlock>().Any(block => block.IsEffectivelyVisible && (block.Text ?? "").Contains(text));

		/// <summary>Plays with the space bar until the engine ends</summary>
		private static void Play()
		{
			MultiplayerSession current = session ?? throw new Exception("No game was started");
			OpenCiv1Game game = new(null!);
			Exception? error = null;

			session = null;
			// Otherwise the player waits for the next turn
			current.StayOpen = false;
			EditBox.AcceptDefault = true;
			game.GlobalPreferences.Debug.FastMode = true;
			game.Multiplayer = new MultiplayerGame(game, current);
			Thread thread = new(() =>
			{
				try
				{
					game.Start();
				}
				catch (ApplicationExitException) { }
				catch (Exception e)
				{
					error = e;
				}
			}, 16 * 1024 * 1024) { IsBackground = true };
			thread.Start();

			int[] keys = { 0x20, 0xd, 0x1b };

			for (int i = 0; i < 20000 && !thread.Join(1); )
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					if (game.Keys.Count == 0)
					{
						game.Keys.Enqueue(keys[i++ % keys.Length]);
					}
				}
			}

			EditBox.AcceptDefault = false;
			Expect(thread.Join(0), "The game doesn't end");
			Expect(error == null, $"{error}");
		}

		private static void TestMultiplayerSetup()
		{
			ShowMultiplayer();
			Picture("multiplayer");
			Click("On this device");
			Type("Name of the game", "Family");
			Type("Player 1", "Anna");
			Type("Player 2", "Ben");
			Click("Add a player");
			Type("Player 3", "Cleo");
			Click("Remove player 2");
			Choose("Player 2 nation", "Zulus");
			Click("Add a player");
			Choose("Civilizations", "4");
			Choose("Difficulty", "King");
			Choose("Map", "Earth");
			Picture("multiplayer setup");
			Click("Start");

			MultiplayerSetup setup = session?.Setup ?? throw new Exception("No game was started");
			Expect(setup is { Name: "Family", CivilizationCount: 4, DifficultyLevel: 3, EarthMap: true, Players.Count: 3 }, "Wrong setup");
			Expect(setup.Players[0].Name == "Anna" && setup.Players[1] is { Name: "Cleo", NationalityID: 10 } && setup.Players[2].Name.Length > 0, "Wrong players");
			session = null;
		}

		private static void TestMultiplayerScenario()
		{
			// The public copy has no server of its own
			Directory.CreateDirectory(MultiplayerEntry.MainFolder);
			File.WriteAllText(Path.Combine(MultiplayerEntry.MainFolder, "server.txt"), "https://games.example.org/");

			ShowMultiplayer();
			Click("On this device");
			Click("Add a player");
			Choose("Player 1 nation", "Americans");
			Choose("Map", "Scenario: Two Islands");
			Expect(Find<TextBox>("Player 3") == null && Find<Button>("Add a player") == null, "There are too many players for the islands");
			Expect(Find<ComboBox>("Player 1 nation")!.SelectedItem as string == "Americans", "The nation was changed");
			Choose("Map", "Scenario: Rome and Carthage");
			Expect(Find<ComboBox>("Civilizations") == null, "The number of civilizations can be changed");
			Click("Add a player");
			Choose("Player 2 nation", "Carthage");
			Click("Start");
			Expect(session?.Setup is { Scenario: RomeScenario, CivilizationCount: 6, Players.Count: 3, EarthMap: false }, "Wrong setup");
			Expect(session!.Setup!.Players[1].NationalityID == 2 && session.Setup.Players.All(player => session.Setup.Scenario!.GetNation(player.NationalityID) != null), "Wrong nations");
			Expect(session.Setup.Scenario!.CreateMultiplayer(session.Setup).Length > 1000, "The game can't be created");
			session = null;

			// Two people get opponents, whether they come from the page of the scenario or choose it as the map
			foreach (Scenario scenario in Scenario.All)
			{
				(int first, int second) = scenario.Duel;
				MultiplayerView view = ShowMultiplayer();
				Click("On this device");
				Choose("Map", scenario.MapName);
				Click("Start");
				Expect(session?.Setup!.Players.Select(player => player.NationalityID).SequenceEqual(new[] { first, second }) ?? false, $"{scenario.Name}: wrong opponents");
				session = null;

				view = ShowMultiplayer();
				view.OpenScenario(scenario, second, false);
				Update();
				if (scenario == Scenario.All[2]) Picture("multiplayer scenario");
				Click("Start");
				Expect(session?.Setup!.Players.Select(player => player.NationalityID).SequenceEqual(new[] { second, first }) ?? false, $"{scenario.Name}: wrong opponents from the scenario");
				Expect(session!.Setup!.Scenario == scenario && session.Setup.CivilizationCount == scenario.CivilizationCount, $"{scenario.Name}: wrong scenario");
				session = null;

				ShowMultiplayer().OpenScenario(scenario, first, true);
				Update();
				Expect(Find<Button>("Create the game") != null && Find<ComboBox>("Map")!.SelectedItem as string == scenario.MapName, $"{scenario.Name}: not prepared as online game");
			}
		}

		/// <summary>
		/// The app can be built without the address of a server
		/// </summary>
		private static void TestNoServer()
		{
			string path = Path.Combine(MultiplayerEntry.MainFolder, "server.txt");
			string? old = File.Exists(path) ? File.ReadAllText(path) : null;

			Directory.CreateDirectory(MultiplayerEntry.MainFolder);
			File.WriteAllText(path, "");

			try
			{
				ShowMultiplayer();
				Click("Join with a code");
				Expect(Find<TextBox>("Address") != null, "The app doesn't ask for the server");
				Picture("no server");
				Click("Continue");
				Expect(File.ReadAllText(path) == "", "An empty address was saved");
				Click("OK");
				Type("Address", " games.example.org ");
				Click("Continue");
				Expect(File.ReadAllText(path) == "https://games.example.org/" && Find<TextBox>("Address") == null, $"Wrong address {File.ReadAllText(path)}");

				File.WriteAllText(path, "");
				ShowMultiplayer().OpenScenario(Scenario.All[1], 1, true);
				Update();
				Type("Address", "http://192.168.1.5:8080/civ");
				Click("Continue");
				Expect(File.ReadAllText(path) == "http://192.168.1.5:8080/civ/" && Find<ComboBox>("Map")!.SelectedItem as string == Scenario.All[1].MapName, "The scenario is forgotten");
			}
			finally
			{
				if (old == null) File.Delete(path); else File.WriteAllText(path, old);
			}
		}

		private static ResearchCanvas Advances => window.GetVisualDescendants().OfType<ResearchCanvas>().Single();

		private static void TapAdvance(TechnologyAdvanceEnum technology)
		{
			Advances.CenterOn((int)technology);
			Update();
			Click(Advances.TranslatePoint(Advances.GetPosition((int)technology), window)!.Value);
		}

		private static bool Shows(string text) => window.GetVisualDescendants().OfType<TextBlock>().Any(block => block.IsEffectivelyVisible && block.Text?.Contains(text) == true);

		private static void TestResearch()
		{
			string path = Path.Combine(WorkFolder, "Plans.json");
			bool closed = false;
			ResearchView research = new(() => closed = true);
			File.Delete(path);
			window.Width = 1180;
			window.Height = 820;
			window.Content = research;
			research.Open();
			Picture("advances");

			// A goal from the map
			TapAdvance(TechnologyAdvanceEnum.Monarchy);
			Expect(Shows("4 advances away"), "The advance isn't selected");
			Picture("advance");
			Click("★ Make this a goal");
			Expect(Advances.Path.Count == 4 && Advances.Goals.Count == 1, "There is no way to the goal");
			Click("‹ Plan");

			// A goal by its name
			Click("Wonder");
			Choose("Add a goal", "Great Library");
			Expect(Advances.Goals.SequenceEqual(new[] { (int)TechnologyAdvanceEnum.Monarchy, (int)TechnologyAdvanceEnum.Literacy }), "The Great Library needs Literacy");
			Click("Literacy earlier");
			Expect(Advances.Goals[0] == (int)TechnologyAdvanceEnum.Literacy, "The order isn't changed");
			Expect(!File.Exists(path), "The plan was saved too early");
			Type("Science per turn", "12");
			Expect(Shows("about") && Shows("BC"), "There is no estimate");

			// Saved, and changed afterwards
			Type("Name", "Books");
			Expect(ResearchPlans.Load().Plans.Single() is { Name: "Books" } saved && saved.GetGoals().Count == 2, "The plan isn't saved");
			Click("Government");
			Choose("Add a goal", "Democracy");
			Expect(ResearchPlans.Load().Plans.Single().GetGoals().Count == 3, "The change isn't saved");
			Picture("plan");

			// What if
			int count = Advances.Path.Count;
			TapAdvance(TechnologyAdvanceEnum.Writing);
			Click("What if I had it?, off");
			Expect(Advances.Path.Count == count - 2 && ResearchTree.Contains(Advances.Known, (int)TechnologyAdvanceEnum.Alphabet), "The assumption has no effect");
			Click("‹ Plan");
			Click("Only what I really know");
			Expect(Advances.Path.Count == count && Advances.Known == 0, "The assumption stays");

			// Another plan, a copy, and the first one again
			Choose("Plan", "New plan");
			Expect(Advances.Goals.Count == 0, "The new plan has goals");
			Choose("Plan", "Books");
			Expect(Advances.Goals.Count == 3, "The plan isn't opened");
			Click("Copy");
			Expect(ResearchPlans.Load().Plans.Select(plan => plan.Name).SequenceEqual(new[] { "Books", "Books 2" }), "There is no copy");

			// From a saved game
			ComboBox starts = Find<ComboBox>("Start from")!;
			Choose("Start from", ((string)starts.Items[1]!)[..6]);
			Picture("plan for a saved game");
			Expect(Shows("Advances: "), "The saved game isn't shown");

			foreach ((int width, int height, string name) in new[] { (820, 1180, "portrait"), (402, 780, "phone"), (832, 402, "phone landscape") })
			{
				window.Width = width;
				window.Height = height;
				Update();
				Advances.ShowAll();
				Picture($"advances {name}");
				TapAdvance(TechnologyAdvanceEnum.Railroad);
				Expect(Find<Button>("★ Make this a goal") != null || Find<Button>("★ Remove this goal") != null || Shows("You know this"), $"Nothing is selected, {name}");
				Click("‹ Plan");
			}

			Click("‹ Start");
			Expect(closed, "The page isn't closed");
			window.Width = 1180;
			window.Height = 820;
			File.Delete(path);
		}

		private static void TestResearchInGame()
		{
			string path = Path.Combine(WorkFolder, "Plans.json");
			int chosen = -1;
			ResearchView research = new(() => { });
			ResearchState state = new() { Difficulty = 2, Science = 5, Turn = 40 };
			int[] choices = ResearchPlanner.GetChoices(state.Known, state.Count, state.Difficulty).ToArray();
			File.Delete(path);
			window.Content = research;
			research.OpenGame("Caesar/Romans", "Romans, 3200 BC", state, choices, technology => chosen = technology);
			Update();
			Expect(Find<ComboBox>("Start from") == null, "The game can't be changed here");

			TapAdvance(TechnologyAdvanceEnum.Currency);
			Click("★ Make this a goal");
			Expect(Find<Button>("Research this now") == null, "It isn't offered yet");
			Click("‹ Plan");
			Click("Follow in this game, off");
			ResearchPlans plans = ResearchPlans.Load();
			Expect(plans.GetFollowed("Caesar/Romans")?.Name == "Currency", "The plan isn't followed");
			int next = plans.GetNext("Caesar/Romans", state);
			Expect(next == (int)TechnologyAdvanceEnum.BronzeWorking, $"Wrong next advance {next}");
			Picture("advances in the game");

			TapAdvance(TechnologyAdvanceEnum.BronzeWorking);
			Click("Research this now");
			Expect(chosen == next, "Nothing was chosen");
			File.Delete(path);
		}

		private static void TestEnhancements()
		{
			bool closed = false;
			EnhancementsView page = new(() => closed = true);
			double width = window.Width;

			EnhancementSettings.SetAll(false);
			window.Content = page;
			page.Open("Start");
			Update();
			Expect(HasText("Everything is off. The game shows only what the original shows."), "The page doesn't say that it's the original game");
			Picture("enhancements off");

			foreach (EnhancementInfo info in EnhancementSettings.All)
			{
				Click($"{info.Name}, off");
				EnhancementSettings.Reload();
				Expect(EnhancementSettings.IsOn(info.Enhancement), $"{info.Name} isn't on");
				Expect(Find<Button>($"{info.Name}, on") != null, $"The switch of {info.Name} doesn't show it");
			}

			Click($"{EnhancementSettings.All[0].Name}, on");
			Expect(!EnhancementSettings.IsOn(EnhancementSettings.All[0].Enhancement) && EnhancementSettings.IsOn(EnhancementSettings.All[1].Enhancement), "The wrong one was switched off");
			Picture("enhancements");
			Click("Everything on");
			Expect(EnhancementSettings.All.All(info => EnhancementSettings.IsOn(info.Enhancement)), "Not everything is on");
			Click("Everything off");
			Expect(EnhancementSettings.All.All(info => !EnhancementSettings.IsOn(info.Enhancement)), "Not everything is off");

			window.Width = 390;
			Update();
			Picture("enhancements phone");
			window.Width = width;
			Click("‹ Start");
			Expect(closed, "The page doesn't close");
		}

		private static void TestCityList()
		{
			bool closed = false;
			int opened = -1;
			CityListView page = new(() => closed = true, cityID => opened = cityID, _ => { });
			double width = window.Width;
			Scenario scenario = Scenario.All.First(item => item.Name == "Rome and Carthage");
			EditorDocument document = scenario.Create(new MultiplayerPlayerSetup[] { new() { NationalityID = scenario.Nations[0].NationalityID, Name = "Anna" } }, 4);

			foreach (City city in document.GetCities(document.HumanPlayerID).Take(3).ToArray())
			{
				document.SetCitySize(city.ID, 10);
			}

			IReadOnlyList<CitySummary> cities = document.Game.Assistant.GetCities(document.HumanPlayerID);
			CitySummary[] problems = cities.Where(city => city.Problems.Count > 0).ToArray();
			CitySummary good = cities.First(city => city.Problems.Count == 0);

			window.Content = page;
			page.Show(null, true);
			Update();
			Expect(HasText("One moment, please."), "The page is empty while the game calculates");

			page.Show(cities, true);
			Update();
			Expect(problems.Length > 0 && problems.All(city => Find<Button>(city.Name) != null) && Find<Button>(good.Name) == null, "Not only the cities with problems are shown");
			Click($"All ({cities.Count})");
			Expect(cities.All(city => Find<Button>(city.Name) != null), "A city is missing");
			Picture("city list");

			Click("Size");
			double Top(CitySummary city) => Find<Button>(city.Name)!.TranslatePoint(new Point(), page)!.Value.Y;
			CitySummary[] sorted = cities.OrderByDescending(city => city.Size).ToArray();
			Expect(Top(sorted[0]) < Top(sorted[^1]), "The cities aren't sorted by their size");

			window.Width = 390;
			Update();
			Picture("city list phone");
			window.Width = width;
			Click(good.Name);
			Expect(opened == good.ID, "The wrong city opens");
			Click("‹ Game");
			Expect(closed, "The page doesn't close");
		}

		private static void TestQueue()
		{
			Scenario scenario = Scenario.All.First(item => item.Name == "Rome and Carthage");
			OpenCiv1Game game = scenario.Create(new MultiplayerPlayerSetup[] { new() { NationalityID = scenario.Nations[0].NationalityID, Name = "Anna" } }, 2).Game;
			int cityID = game.Assistant.GetCities(game.GameData.HumanPlayerID).First(city => city.Name == "Rome").ID, asked = -1;
			double width = window.Width;
			bool closed = false;
			QueueView page = null!;
			page = new(() => closed = true, (id, items) => { game.BuildQueues.Set(id, items); page.Show(game.BuildQueues.GetPage(id)); });
			int[] Items() => game.BuildQueues.Get(cityID).ToArray();
			BuildItem[] choices = game.BuildQueues.GetPage(cityID).Choices.ToArray();
			BuildItem building = choices.First(item => item.ID is <= -2 and >= -21), unit = choices.Last(item => item.IsUnit), wonder = choices.First(item => item.IsWonder);

			window.Content = page;
			page.Show(null);
			Update();
			Expect(HasText("One moment, please."), "The page is empty while the game calculates");
			page.Show(game.BuildQueues.GetPage(cityID));
			Update();

			string Add(BuildItem item) => $"Add {item.Name}, {(item.Turns == 1 ? "1 turn" : $"{item.Turns} turns")}";

			Click(Add(building));
			Expect(Items().SequenceEqual(new[] { building.ID }) && Find<Button>(Add(building)) == null, "The building wasn't added once");
			Click("Units");
			Click(Add(unit));
			Click(Add(unit));
			Click("Wonders");
			Click(Add(wonder));
			Expect(Items().SequenceEqual(new[] { building.ID, unit.ID, unit.ID, wonder.ID }), "The queue is wrong");
			Click($"{wonder.Name} earlier");
			Expect(Items().SequenceEqual(new[] { building.ID, unit.ID, wonder.ID, unit.ID }), "The wonder wasn't moved");
			Click($"Remove {building.Name}");
			Expect(Items().SequenceEqual(new[] { unit.ID, wonder.ID, unit.ID }), "The building wasn't removed");
			Click("Buildings");
			Picture("build queue");
			window.Width = 390;
			Update();
			Picture("build queue phone");
			window.Width = width;
			Click("‹ Back");
			Expect(closed, "The page doesn't close");

			EnhancementSettings.Set(Enhancement.BuildQueue, true);

			try
			{
				CityListView cities = new(() => { }, _ => { }, id => asked = id);
				window.Content = cities;
				cities.Show(game.Assistant.GetCities(game.GameData.HumanPlayerID), false);
				Update();
				Picture("city list with queues");
				Click("Queue of Rome");
				Expect(asked == cityID, "The queue of the wrong city opens");
			}
			finally
			{
				EnhancementSettings.SetAll(false);
			}
		}

		private sealed class PlainFolder : IBackupFolder
		{
			public string Path = "";

			public Task<(string Name, string Reference)?> ChooseAsync() => Task.FromResult<(string, string)?>(("iCloud Drive", "x"));

			public void Access(string reference, Action<string> action) => action(this.Path);
		}

		private static void TestTextSize()
		{
			(double oldWidth, double oldHeight) = (window.Width, window.Height);
			EnhancementsView page = new(() => { });
			LayoutTransformControl scaled = TextSize.Wrap(page);
			double device = 1.6;

			TextSize.GetDeviceScale = () => device;
			Expect(TextSize.GetScale(1180) == 1, "The text is larger although it's off");
			EnhancementSettings.Set(Enhancement.LargerText, true);

			try
			{
				Expect(TextSize.GetScale(1180) == 1.6 && Math.Abs(TextSize.GetScale(393) - 1.31) < 0.01 && TextSize.GetScale(280) == 1, "Wrong sizes");
				device = 0.5;
				Expect(TextSize.GetScale(1180) == 0.85, "The text gets too small");
				device = 1.6;

				foreach ((double width, double height) in new[] { (1180d, 820d), (393d, 852d) })
				{
					window.Width = width;
					window.Height = height;
					page.Open("Start");
					window.Content = scaled;
					TextSize.Apply(scaled, width);
					Update();
					Picture($"text size {width}");
					// Also the lists that open over the page
					ComboBox box = page.GetVisualDescendants().OfType<ComboBox>().Skip(1).First();
					Click(box);
					Picture($"text size list {width}");
					Expect(box.IsDropDownOpen, "The list doesn't open");
					box.IsDropDownOpen = false;
					Update();
				}

				EnhancementSettings.Set(Enhancement.LargerText, false);
				TextSize.Apply(scaled, 393);
				Expect(scaled.LayoutTransform == null, "The text stays large");
			}
			finally
			{
				EnhancementSettings.Set(Enhancement.LargerText, false);
				TextSize.GetDeviceScale = () => 1;
				window.Content = null;
				(window.Width, window.Height) = (oldWidth, oldHeight);
			}
		}

		private static void TestReadableMessages()
		{
			List<string> spoken = new();
			MessageView view = new();
			Panel panel = new() { Children = { new Border { Background = Avalonia.Media.Brushes.DarkGreen }, view } };

			MessageView.Announce = spoken.Add;
			window.Content = panel;

			// Engine and view together
			OpenCiv1Game game = EditorDocument.NewMap("").Game;
			game.Graphics.AllocateScreen(1);
			EnhancementSettings.Set(Enhancement.ReadableMessages, true);

			int Ask(string text, Action answer, int disabled = 0, bool help = false)
			{
				int result = -5;
				Thread thread = new(() => { game.Var_b276_MenuBoxDisabledOptions = disabled; result = game.MenuBoxDialog.F0_2d05_0031_ShowMenuBox(text, 60, 40, true, help, true); }, 16 * 1024 * 1024) { IsBackground = true };
				thread.Start();
				Wait(() => game.MenuBoxDialog.Message != null, "There is no message");
				view.Show(game.MenuBoxDialog.Message);
				Update();
				answer();
				Wait(() => thread.Join(0), "The game doesn't continue");
				Expect(game.MenuBoxDialog.Message == null, "The message stays");
				view.Show(null);
				Update();
				Expect(!view.IsVisible, "The message is still visible");

				return result;
			}

			try
			{
				Expect(Ask("The Zulus want\nto talk to you.\nWill you receive them?\n Yes, now\n Never\n Later\n", () =>
				{
					Expect(HasText("The Zulus want to talk to you.\nWill you receive them?") && !Find<Button>("Never")!.IsEnabled, "Wrong text");
					Picture("readable question");
					Click("Later");
				}, 2) == 2, "Wrong answer");
				Expect(spoken.SequenceEqual(new[] { "The Zulus want to talk to you. Will you receive them?. Yes, now. Later" }), $"Wrong announcement: {string.Join("|", spoken)}");
				Expect(Ask("\x7fStay?\n Yes\n No\n" + string.Concat(Enumerable.Range(1, 9).Select(i => $" {i}\n")), () => { Expect(HasText("Stay?") && !HasText("\x7f"), "There is a symbol"); Click("Close"); }) == -1, "Closing gives an answer");
				Expect(Ask("Stay?\n Yes\n No\n", () => { game.Keys.Enqueue(0x5000); game.Keys.Enqueue(0xd); }) == 1, "The keys don't work any more");

				game.MenuBoxDialog.Introduction = "Romans capture\nCarthage!\nCitizens celebrate.";
				Ask("Press any key to continue.", () =>
				{
					Expect(HasText("Romans capture\nCarthage!\nCitizens celebrate.") && !HasText("Press any key"), "The newspaper isn't readable");
					Picture("readable news");
					Click("Continue");
				});
				Expect(game.MenuBoxDialog.Introduction.Length == 0, "The newspaper comes again");
			}
			finally
			{
				EnhancementSettings.Set(Enhancement.ReadableMessages, false);
				MessageView.Announce = null;
			}

			// Without the switch there is only the original
			Thread original = new(() => game.MenuBoxDialog.F0_2d05_0031_ShowMenuBox("Stay?\n Yes\n No\n", 60, 40, true, false, true), 16 * 1024 * 1024) { IsBackground = true };
			original.Start();
			Thread.Sleep(100);
			Expect(game.MenuBoxDialog.Message == null, "There is a message although it's off");
			game.Keys.Enqueue(0xd);
			Wait(() => original.Join(0), "The original dialog doesn't end");
		}

		private static void TestFilmPage()
		{
			string statistics = Path.Combine(WorkFolder, "Statistics.json");
			string? sent = null;
			Action<string>? showFile = Sharing.ShowFile;
			ScenarioView page = new(() => { }, _ => { }, _ => { }, (_, _, _) => { }, () => { });

			Sharing.ShowFile = path => sent = path;
			window.Content = page;
			page.Open();
			Update();
			string save = EditorFiles.ListSaves().First(file => MapFilm.Create(EditorDocument.Open(file).Game, false).HasHistory()).Title;
			Expect(!HasButton($"Film of {save}"), "The film is there although it's off");
			EnhancementSettings.Set(Enhancement.Films, true);
			EnhancementSettings.Set(Enhancement.Statistics, true);

			try
			{
				page.Open();
				Update();
				page.GetVisualDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == $"Film of {save}").BringIntoView();
				Update();
				Picture("film button");
				Click($"Film of {save}");
				FilmPlayer player = page.GetVisualDescendants().OfType<FilmPlayer>().Single();
				Slider slider = player.GetVisualDescendants().OfType<Slider>().Single();
				Expect(HasButton("Pause"), "It doesn't play");
				// Timers don't run without a real window
				player.Next();
				player.Next();
				Expect(slider.Value == 2 && HasButton("Pause"), "The pictures don't change");
				while (HasButton("Pause")) { player.Next(); Update(); }
				Expect(slider.Value == slider.Maximum, "It ends too early");
				Click("Play");
				Expect(slider.Value == 0 && HasButton("Pause"), "It doesn't start again");
				slider.Value = slider.Maximum;
				Update();
				Expect(HasButton("Play"), "It plays on after the slider was moved");
				Picture("film");
				Click("Share");
				Expect(sent != null && sent.EndsWith(".gif") && File.ReadAllBytes(sent).AsSpan(0, 6).SequenceEqual("GIF89a"u8), "Nothing was shared");
				Click("‹ Back");

				// Of a finished game
				MapFilm film = MapFilm.Create(EditorDocument.Open(EditorFiles.ListSaves().First(file => file.Title == save)).Game, true);
				string name = film.Store(DateTime.Now);
				File.WriteAllText(statistics, $"[{{\"Player\":\"Anna\",\"Nation\":\"Romans\",\"Film\":\"{name}\"}},{{\"Player\":\"Ben\",\"Nation\":\"Zulus\",\"Film\":\"lost.film\"}}]");
				EnhancementsView settings = new(() => { });
				settings.Open("Start");
				window.Content = settings;
				Update();
				Expect(!HasButton("Film of Ben"), "There is no such film");
				settings.GetVisualDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == "Film of Anna").BringIntoView();
				Update();
				Click("Film of Anna");
				Expect(settings.GetVisualDescendants().OfType<FilmPlayer>().Any(), "The film of the finished game doesn't open");
				Picture("film finished");
				Click("‹ Back");
				Expect(HasButton("Film of Anna"), "The page is gone");
			}
			finally
			{
				Sharing.ShowFile = showFile;
				EnhancementSettings.Set(Enhancement.Films, false);
				EnhancementSettings.Set(Enhancement.Statistics, false);
				File.Delete(statistics);
				if (Directory.Exists(Path.Combine(WorkFolder, "Films"))) Directory.Delete(Path.Combine(WorkFolder, "Films"), true);
			}
		}

		private static void TestCampaignPage()
		{
			(byte[] Save, GBitmap Map)? started = null;
			string path = Path.Combine(WorkFolder, "Medals.json");

			ScenarioView page = new(() => { }, _ => { }, game => started = game, (_, _, _) => { }, () => { });
			window.Content = page;
			page.Open();
			Update();
			Expect(!page.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text?.Contains("Campaign") == true), "The campaign is there although it's off");
			EnhancementSettings.Set(Enhancement.Campaign, true);

			try
			{
				page.Open();
				Update();
				Picture("campaign");
				Click("1. Dawn of Civilization");
				Expect(!HasButton("Together on this device"), "A campaign is for one player");
				Picture("campaign scenario");
				page.GetVisualDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == "Start").BringIntoView();
				Click("Start");
				Expect(started != null && started.Value.Save.Length > EditorFiles.SaveLength && System.Text.Encoding.ASCII.GetString(started.Value.Save).Contains("Dawn of Civilization"), "The game has no goal");

				File.WriteAllText(path, "{\"Dawn of Civilization\":{\"Medal\":2,\"Value\":5}}");
				Click("‹ Back");
				Picture("campaign medal");
				Expect(HasButton("2. Two Islands") && !HasButton("3. Alexander and Persia"), "The next scenario isn't open");
				started = null;
				WeeklyChallenge week = WeeklyChallenge.Get(DateTime.Now);
				Click($"{week.Scenario.Name}, {week.Nation.Nation}");
				Picture("campaign week");
				page.GetVisualDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == "Start").BringIntoView();
				Click("Start");
				Expect(started != null && System.Text.Encoding.ASCII.GetString(started.Value.Save).Contains(week.ID), "The challenge has no goal");
			}
			finally
			{
				EnhancementSettings.Set(Enhancement.Campaign, false);
				File.Delete(path);
			}
		}

		private static void TestBackupPage()
		{
			string folder = Path.Combine(WorkFolder, "Backup target");
			string? sent = null;
			Action<string>? showFile = Sharing.ShowFile;

			void WaitFor(Func<bool> condition, string text)
			{
				DateTime end = DateTime.Now.AddSeconds(20);
				while (!condition()) { Expect(DateTime.Now < end, text); Thread.Sleep(20); Update(); }
				Update();
			}

			Directory.CreateDirectory(folder);
			AutoBackup.Folder = new PlainFolder { Path = folder };
			Sharing.ShowFile = path => sent = path;
			EnhancementSettings.Set(Enhancement.Statistics, true);
			File.WriteAllText(Path.Combine(WorkFolder, "Statistics.json"), "[{\"Time\":\"2026-12-01T10:00:00\",\"Player\":\"Anna\",\"Nation\":\"Romans\",\"Difficulty\":2,\"Result\":\"Conquest\",\"Year\":1620,\"Turns\":310,\"Score\":1900,\"Cities\":22,\"Wonders\":9,\"Advances\":55}," +
				"{\"Time\":\"2026-12-20T10:00:00\",\"Player\":\"Anna\",\"Nation\":\"Zulus\",\"Difficulty\":0,\"Result\":\"Destroyed\",\"Year\":-1200,\"Turns\":140}]");

			EnhancementsView page = new(() => { });
			page.Open("Start");
			window.Content = page;
			Update();
			ScrollViewer scroll = (ScrollViewer)page.Content!;
			BackupControls Controls() => page.GetVisualDescendants().OfType<BackupControls>().Single();
			void ScrollDown() { Controls().BringIntoView(); Update(); scroll.Offset = scroll.Offset + new Vector(0, 250); Rest(); }

			// A click counts only if the button doesn't move away between press and release
			void Rest()
			{
				for (int i = 0, same = 0; i < 100 && same < 5; i++)
				{
					Vector before = scroll.Offset;
					Thread.Sleep(10);
					Update();
					same = scroll.Offset == before ? same + 1 : 0;
				}
			}

			ScrollDown();
			Picture("backup off");
			Click("Choose backup folder");
			WaitFor(() => Directory.GetFiles(folder, "*.zip").Length == 1 && AutoBackup.LastTime != default && HasButton("Back up now"), "There is no backup");
			ScrollDown();
			Picture("backup on");
			Click("Send a backup");
			WaitFor(() => sent != null && HasButton("Send a backup"), "Nothing was sent");

			Controls().Open(File.ReadAllBytes(sent!));
			Update();
			ScrollDown();
			Picture("backup restore");
			Click("Cancel restore");
			Controls().Open(new byte[] { 1 });
			Update();
			Expect(HasButton("Restore a backup"), "A damaged file is a problem");
			Controls().Open(File.ReadAllBytes(sent!));
			Update();
			ScrollDown();
			Click("Restore now");
			WaitFor(() => Directory.GetFiles(Path.Combine(WorkFolder, "Backups"), "Before restore *").Length == 1 && HasButton("Restore a backup"), "Nothing was restored");
			ScrollDown();
			Click("Stop backups");
			Expect(AutoBackup.FolderName == "" && Directory.GetFiles(folder, "*.zip").Length == 1, $"It doesn't stop: '{AutoBackup.FolderName}', {string.Join(", ", Directory.GetFiles(folder).Select(Path.GetFileName))}");

			// Not during a game
			page.Open("Game", new GameRules());
			Update();
			Expect(!HasButton("Restore a backup"), "The files can be replaced during a game");

			AutoBackup.Folder = null;
			Sharing.ShowFile = showFile;
			EnhancementSettings.Set(Enhancement.Statistics, false);
			File.Delete(Path.Combine(WorkFolder, "Statistics.json"));
			Directory.Delete(Path.Combine(WorkFolder, "Backups"), true);
		}

		private static bool HasButton(string name) => window.GetVisualDescendants().OfType<Button>().Any(button => button.IsEffectivelyVisible && AutomationProperties.GetName(button) == name);

		private static void TestZoomMap()
		{
			Scenario scenario = Scenario.All.First(item => item.Name == "Rome and Carthage");
			OpenCiv1Game game = scenario.Create(new MultiplayerPlayerSetup[] { new() { NationalityID = scenario.Nations[0].NationalityID, Name = "Anna" } }, 2).Game;
			List<(GPoint Cell, bool Hold)> touches = new();
			bool original = false;
			int menuKey = 0;
			double width = window.Width;
			int playerID = game.GameData.HumanPlayerID;
			int unitID = Array.FindIndex(game.GameData.Players[playerID].Units, unit => unit.UnitType != UnitTypeEnum.None);
			GPoint active = game.GameData.Players[playerID].Units[unitID].Position;
			WorldView page = new((cell, hold) => touches.Add((cell, hold)), () => original = true, key => menuKey = key);

			game.WorldMap.Active = true;
			game.WorldMap.HandleRequests(playerID, unitID);
			// Like in the app: the picture comes first, then the page is visible
			Expect(page.Update(game.WorldMap) && page.HasPicture && !page.Update(game.WorldMap), "The picture isn't shown once");
			window.Content = page;
			Update();
			Point middle = page.Canvas.GetCellCenter(active);
			Expect(Math.Abs(middle.X - (page.Canvas.Bounds.Width / 2)) < 2 && Math.Abs(middle.Y - (page.Canvas.Bounds.Height / 2)) < 2, $"The unit isn't in the center: {middle}");
			Picture("map to zoom");

			Point Position(GPoint cell) => page.Canvas.TranslatePoint(page.Canvas.GetCellCenter(cell), window)!.Value;
			Point center = Position(active);
			window.MouseDown(center, MouseButton.Left);
			window.MouseUp(center, MouseButton.Left);
			Update();
			Expect(touches.Count == 1 && touches[0] == (active, false), "A touch has another cell");
			window.MouseDown(center, MouseButton.Left);
			page.Canvas.Hold();
			window.MouseUp(center, MouseButton.Left);
			Update();
			Expect(touches.Count == 2 && touches[1] == (active, true), "Holding a cell isn't one order");
			window.MouseDown(center, MouseButton.Left);
			window.MouseMove(center + new Point(90, 40));
			page.Canvas.Hold();
			window.MouseUp(center + new Point(90, 40), MouseButton.Left);
			Update();
			Expect(touches.Count == 2, "Moving the map gives an order");
			Expect(Math.Abs(Position(active).X - center.X - 90) < 2, "The map doesn't move");

			page.Canvas.ShowAll();
			Update();
			Picture("map to zoom all");
			window.Width = 390;
			page.Canvas.CenterOn(active);
			Update();
			Picture("map to zoom phone");
			window.Width = width;
			Click("Menus");
			Update();
			Picture("map to zoom menus");
			Click("Advisors");
			Expect(menuKey == 0x1e00 && !HasButton("Advisors"), "The menu doesn't open");
			Click("Original view");
			Expect(original, "The button doesn't work");
		}

#if EXPANDED
		private static void TestLargeWorld()
		{
			OpenCiv1Game game = EditorDocument.NewMap("").Game;
			game.GameData.SetWorld(160, 100, true);
			game.Var_d76a_EarthMap = true;
			game.MapInitAndIntro.GenerateNewMap();
			game.StartGameMenu.LoadGameBitmaps();

			List<GPoint> touches = new();
			WorldView page = new((cell, _) => touches.Add(cell), () => { }, _ => { });
			game.WorldMap.Active = true;
			game.WorldMap.HandleRequests(1, 128);
			Expect(page.Update(game.WorldMap), "There is no picture");
			window.Content = page;
			Update();
			page.Canvas.ShowAll();
			Update();
			Picture("large world map");

			foreach (GPoint cell in new GPoint[] { new(150, 40), new(20, 95), new(3, 2) })
			{
				page.Canvas.CenterOn(cell);
				Update();
				Point position = page.Canvas.TranslatePoint(page.Canvas.GetCellCenter(cell), window)!.Value;
				window.MouseDown(position, MouseButton.Left);
				window.MouseUp(position, MouseButton.Left);
				Update();
				Expect(touches.Count > 0 && touches[^1] == cell, $"The touch on {cell} has another cell");
			}

			Picture("large world pole");
		}
#endif

		private static void TestRules()
		{
			EnhancementsView page = new(() => { });
			window.Content = page;
			page.Open("Start");
			Update();
			Expect(HasText("The original rules. You choose them before a game starts. Games you have already started keep their rules."), "The rules aren't original at first");
			new GameRules { TurnLimit = 100, PeaceTurns = 20, NoNuclearWeapons = true }.SaveForNewGames();

			try
			{
				page.Open("Start");
				Update();
				Picture("house rules");
				Expect(HasText("House rules: no nuclear weapons, 100 turns, peace for 20 turns. You choose them before a game starts. Games you have already started keep their rules."), "The rules aren't shown");
				page.Open("Game", new GameRules { TurnLimit = 50 });
				Update();
				Expect(HasText("House rules: 50 turns. They stay the same until the game ends."), "The rules of the running game aren't shown");
			}
			finally
			{
				new GameRules().SaveForNewGames();
			}
		}

		private static void TestSharing()
		{
			string? sent = null;
			bool chosen = false, closed = false;
			int played = -1;
			byte[] ReadSent() => File.ReadAllBytes(sent!);

			Sharing.ShowFile = path => sent = path;
			window.Width = 1180;
			window.Height = 820;

			// Sent from the list of the saved games
			EditorFile save = EditorFiles.ListSaves()[0];
			ScenarioView scenarios = new(() => { }, _ => { }, _ => { }, (_, _, _) => { }, () => chosen = true);
			window.Content = scenarios;
			scenarios.Open();
			Click($"Share {save.Title}");
			Expect(sent != null && SharedFile.Read(ReadSent()).Title == save.Details, "The saved game wasn't sent");
			Picture("share");
			Click("Open a shared file…");
			Expect(chosen, "The file can't be chosen");
			byte[] shared = ReadSent();

			// From the editor
			sent = null;
			window.Content = view;
			view.Open();
			Click($"More for {save.Title}");
			Click("Share");
			Expect(sent != null, "The editor doesn't send the file");

			// Received: first with a free slot, then without one
			string[] slots = Enumerable.Range(0, 4).Select(EditorFiles.GetSlotPath).ToArray();
			Dictionary<string, byte[]> old = slots.SelectMany(path => new[] { path, EditorFiles.GetSavePath(path) }).Where(File.Exists).ToDictionary(path => path, File.ReadAllBytes);
			foreach (string path in slots)
			{
				File.Copy(save.Path, path + ".new", true);
				File.Copy(EditorFiles.GetSavePath(save.Path), path + ".newsave", true);
			}
			foreach (string path in slots)
			{
				File.Move(path + ".new", path, true);
				File.Move(path + ".newsave", EditorFiles.GetSavePath(path), true);
			}
			File.Delete(slots[2]);
			File.Delete(EditorFiles.GetSavePath(slots[2]));

			ReceivedView received = new(() => closed = true, slot => played = slot);
			window.Content = received;
			ReceivedFiles.Add(new[] { ("Game.openciv1", shared) });
			received.Open();
			Picture("received game");
			Click("Save as Save 3");
			Expect(File.Exists(slots[2]) && ReceivedFiles.List().Count == 0, "The game isn't stored");
			Click("Play now");
			Expect(played == 2, "The game isn't started");

			ReceivedFiles.Add(new[] { ("Game.openciv1", shared) });
			received.Open();
			Expect(Find<Button>("Save as Save 3") == null, "A used slot looks free");
			Picture("received game without a free place");
			int backups = EditorFiles.ListBackups().Count;
			Click("Replace Save 2");
			Click("Cancel");
			Expect(EditorFiles.ListBackups().Count == backups, "Cancel replaced the game");
			Click("Replace Save 2");
			Click("Replace");
			Expect(EditorFiles.ListBackups()[0].Title.EndsWith("CIVIL1"), "The replaced game isn't in the backups");
			Click("Done");
			Expect(closed, "The page isn't closed");

			// Two at once, one of them damaged, on a phone
			window.Width = 402;
			window.Height = 780;
			ResearchPlan plan = new() { Name = "Early wonders" };
			plan.SetGoals(new[] { 5, 9 });
			ReceivedFiles.Add(new[] { ("Damaged.openciv1", new byte[500]) });
			ReceivedFiles.Add(new[] { ("Plan.openciv1", SharedFile.Create(plan).Write()) });
			received.Open();
			Update();
			Expect(Shows("damaged"), "There is no message");
			Click("OK");
			Picture("received plan");
			Click("Save");
			Expect(ResearchPlans.Load().Find("Early wonders") != null, "The plan isn't stored");
			ReceivedFiles.Add(new[] { ("Game.openciv1", shared) });
			Click("Done");
			Picture("received game phone");
			Click("Don't keep it");
			Expect(ReceivedFiles.List().Count == 0, "The file is still there");
			received.ShowWaiting();
			Update();
			Expect(Find<Button>("Back to the game") != null, "The page can't be closed");

			// A plan is sent from its page
			sent = null;
			ResearchView research = new(() => { });
			window.Width = 1180;
			window.Height = 820;
			window.Content = research;
			research.Open();
			Choose("Plan", "Early wonders");
			Click("Share");
			Expect(sent != null && SharedFile.Read(ReadSent()).Plan?.Goals.Count == 2, "The plan wasn't sent");

			File.Delete(Path.Combine(WorkFolder, "Plans.json"));
			foreach (string path in slots.SelectMany(path => new[] { path, EditorFiles.GetSavePath(path) }))
			{
				File.Delete(path);
			}
			foreach ((string path, byte[] data) in old)
			{
				File.WriteAllBytes(path, data);
			}
		}

		private static void TestHoldButton()
		{
			int count = 0;
			bool allowed = true;
			HoldButton button = new("Disband", () => allowed, () => count++) { Height = 44, MinWidth = 90 };
			StackPanel panel = new() { Width = 300, Children = { button } };
			window.Content = panel;
			Update();
			Point center = button.TranslatePoint(new Point(40, 20), window)!.Value;

			void Hold(double seconds)
			{
				for (double time = 0; time < seconds; time += 0.05) button.Step(TimeSpan.FromSeconds(0.05));
				Update();
			}

			void Press() { window.MouseMove(center); window.MouseDown(center, MouseButton.Left); Update(); }
			void Release() { window.MouseUp(center, MouseButton.Left); Update(); }

			// A tap only explains what to do
			Press();
			Release();
			Expect(count == 0 && button.Content as string == "Hold…", "A tap is enough, or isn't explained");
			Hold(1.8);
			Expect(count == 0 && button.Content as string == "Disband", "The hint stays");

			// Too short
			Press();
			Hold(1.1);
			Picture("hold button");
			Release();
			Hold(2);
			Expect(count == 0, "It wasn't held long enough");

			// The finger moves away
			Press();
			Hold(1);
			window.MouseMove(center + new Point(0, 200));
			Update();
			Hold(1);
			window.MouseUp(center + new Point(0, 200), MouseButton.Left);
			Expect(count == 0, "Moving away doesn't cancel");

			// The app was stopped while the button was held
			Press();
			button.Step(TimeSpan.FromMinutes(1));
			Expect(count == 0, "The time in the background counts");
			Release();

			// Long enough, but only once until the finger is lifted
			Press();
			Hold(5);
			Expect(count == 1, $"It has acted {count} times");
			Release();
			Expect(count == 1, "It has acted again");

			allowed = false;
			Press();
			Hold(2);
			Release();
			Expect(count == 1, "It wasn't allowed");

			// The row of buttons is replaced while it's held
			allowed = true;
			Press();
			Hold(1);
			panel.Children.Clear();
			Update();
			Hold(1);
			Release();
			Expect(count == 1, "The removed button still acts");
		}

		private static void TestScenarios()
		{
			(byte[] Save, GBitmap Map)? game = null;
			int slot = -1;
			bool closed = false;
			(Scenario Scenario, int NationalityID, bool Online)? others = null;
			ScenarioView scenarios = new(() => closed = true, value => slot = value, value => game = value, (scenario, nation, online) => others = (scenario, nation, online), () => { });
			window.Content = scenarios;

			OpenCiv1Game Load()
			{
				Expect(game != null, "No game was started");
				OpenCiv1Game result = new(null!);
				for (int i = 1; i < 3; i++) result.Graphics.AllocateScreen(i);
				result.LoadAndSave.LoadGame(game!.Value.Save, game.Value.Map);
				game = null;

				return result;
			}

			foreach ((int width, int height) in new[] { (1180, 820), (402, 780), (832, 400) })
			{
				window.Width = width;
				window.Height = height;
				scenarios.Open();
				Picture($"scenarios {width}");
				Click("Rome and Carthage");
				Expect(HasText("The strongest army"), "The nation isn't described");
				Choose("Nation", "Carthage");
				Expect(HasText("Rich, with a large fleet"), "The description doesn't change");
				Type("Your name", "Hannibal");
				Choose("Difficulty", "Prince");
				Picture($"scenario {width}");
				Click("Together on this device");
				Expect(others is { Scenario: RomeScenario, NationalityID: 2, Online: false }, "The wrong game with others");
				Click("Online, each on an own device");
				Expect(others is { Scenario: RomeScenario, NationalityID: 2, Online: true }, "The wrong online game");
				Click("Start");

				GameData data = Load().GameData;
				Expect(data is { HumanPlayerID: 2, DifficultyLevel: 2, TurnCount: 187 } && data.Players[2] is { Name: "Hannibal", Nation: "Carthage" }, "The wrong game was started");

				// The same page after the game, and a new game from it
				scenarios.Open();
				Click("Start");
				Expect(Load().GameData.HumanPlayerID == 2, "The scenario can't be started again");
				Click("‹ Back");
			}

			EditorFile save = EditorFiles.ListSaves()[0];
			EditorDocument.Open(save).Save(new EditorFile { Kind = EditorFileKind.Scenario, Path = EditorFiles.GetScenarioPath("My world") });
			scenarios.Open();
			Click("My world");
			Picture("own scenario");
			Click("Start");
			Expect(Load().GameData.TurnCount == EditorDocument.Open(save).Game.GameData.TurnCount, "The own scenario wasn't started");
			Click("‹ Back");
			Click(save.Title);
			Expect(slot == save.Slot, "The saved game wasn't started");
			Click("‹ Start");
			Expect(closed, "Not closed");
		}

		private static void TestLimitAndWatching()
		{
			using TestServer server = new();
			Directory.CreateDirectory(MultiplayerEntry.MainFolder);
			File.WriteAllText(Path.Combine(MultiplayerEntry.MainFolder, "server.txt"), server.Address);

			MultiplayerView multiplayer = ShowMultiplayer();
			server.HoldAnswer = "info";
			Click("Online");
			// Nothing may move when the answer of the server arrives
			double before = Find<Button>("Create the game")!.TranslatePoint(new Point(), window)!.Value.Y;
			Expect(Find<ComboBox>("Time for a turn") is { IsEffectivelyEnabled: false }, "The answer was already there");
			server.HoldAnswer = "";
			Wait(() => Find<ComboBox>("Time for a turn") is { IsEffectivelyEnabled: true }, "There is no time limit");
			Expect(Find<Button>("Create the game")!.TranslatePoint(new Point(), window)!.Value.Y == before, "The page has moved");
			Type("Name of the game", "Fast");
			Type("Password", "tiger");
			Choose("Your name nation", "Zulus");
			Choose("Time for a turn", "1 day");
			Choose("Teams", "Two teams");
			Find<ComboBox>("Teams")!.BringIntoView();
			Picture("teams and limit");
			Click("Create the game");
			Wait(() => HasText("Code for the other players"), "The game was not created");
			Expect(HasText("Time for a turn: 1 day.") && HasText("team 1") && HasText("two teams"), "The lobby doesn't show the rules");

			MultiplayerEntry entry = MultiplayerEntry.List().Single(entry => entry.Name == "Fast");
			OnlineClient client = new(server.Address);
			(_, string key) = client.JoinAsync(entry.Code, "Ben", 1, "tiger").Result;
			Wait(() => HasText("team 2"), "The team of the other one isn't shown");
			Click("Let others watch");
			Wait(() => Find<Button>("Stop watching") != null, "There is no code for watching");
			string code = $"{entry.Code}-{client.GetStateAsync(entry.Code, entry.Key).Result.Watch}";
			Expect(window.GetVisualDescendants().OfType<SelectableTextBlock>().Any(block => block.Text == code), "The code isn't shown");
			Picture("online watch code");

			// The other one has the first turn and doesn't play
			Click("Start the game");
			Click("Start");
			Play();
			session = null;
			multiplayer.Open();
			Wait(() => session is { LookOnly: true }, "The game doesn't open");
			session = null;
			multiplayer.Open();
			Wait(() => HasText("Waiting for Ben"), "It isn't the turn of Ben");
			Expect((HasText("Ben has 23 hours left") || HasText("Ben has 1 day left")) && Find<Button>("Let the computer play this turn") == null, "Ben still has time");
			server.PassTime(entry.Code, 25);
			Wait(() => Find<Button>("Let the computer play this turn") != null, "The turn can't be skipped");
			Picture("online too late");
			Click("Let the computer play this turn");
			Click("Play this turn");
			Wait(() => session is { SkippedPlayer: 1 }, "The computer doesn't play");
			Play();
			session = null;
			multiplayer.Open();
			Wait(() => session is { LookOnly: false }, "The own turn doesn't start");
			session = null;

			// Watching on another device
			multiplayer = ShowMultiplayer();
			Click("Join with a code");
			Type("Code", code.ToLowerInvariant());
			Wait(() => HasText("You are watching"), "Can't watch");
			Choose("Watch", "Ben");
			Picture("online watching");
			Click("Open the game");
			Wait(() => session is { LookOnly: true, StayOpen: true } && session.LocalPlayers!.Single() == 1, "The game doesn't open");
			MultiplayerSession watching = session!;
			session = null;
			OnlineTurn turn = new(watching, () => true);
			onlineTurns.Add(turn);
			Wait(() => turn.Text.StartsWith("Watching Ben") && turn.Text.Contains("'s turn, turn 1"), $"Wrong text {turn.Text}");

			// The next world comes after the last moves of the old one
			MultiplayerMove move = new() { PlayerID = 2, UnitType = UnitTypeEnum.Militia, From = new GPoint(10, 11), To = new GPoint(11, 11) };
			int version = client.GetStateAsync(entry.Code, entry.Key).Result.Version;
			client.SendMovesAsync(entry.Code, entry.Key, version, LiveMoves.Write(new[] { (1, move) })).Wait();
			byte[] file = client.GetFileAsync(entry.Code, entry.Key, version).Result;
			client.SendTurnAsync(entry.Code, entry.Key, version, "next", file).Wait();
			Wait(() => watching.IncomingMoves.Count == 1, "The move doesn't arrive");
			Thread.Sleep(300);
			Update();
			Expect(watching.Next == null, "The new world is too early");
			watching.IncomingMoves.Clear();
			turn.Resume();
			Wait(() => watching.Next is { LookOnly: true }, "The new world doesn't arrive");
			turn.Suspend();
			onlineTurns.Clear();

			foreach (MultiplayerEntry item in MultiplayerEntry.List().Where(item => item.Code == entry.Code))
			{
				item.Delete();
			}
		}

		private static void TestOnline()
		{
			using TestServer server = new();
			Directory.CreateDirectory(MultiplayerEntry.MainFolder);
			File.WriteAllText(Path.Combine(MultiplayerEntry.MainFolder, "server.txt"), server.Address);

			MultiplayerView multiplayer = ShowMultiplayer();
			Click("Online");
			Expect(Find<TextBox>("Your name")?.Text == "Anna", "The name was not kept");
			Type("Name of the game", "Far away");
			Expect(Find<TextBox>("Password")?.Text?.Length > 8, "No password is suggested");
			Type("Password", "abc");
			Click("Create the game");
			Expect(HasText("The password is too short"), "The password was accepted");
			Click("OK");
			Type("Password", "tiger");
			Picture("online setup");
			Click("Create the game");
			Wait(() => HasText("Code for the other players"), "The game was not created");
			Picture("online lobby");
			Expect(Find<Button>("Start the game") == null, "A game with one player can be started");

			// Another device joins
			string code = MultiplayerEntry.List().Single(entry => entry.IsOnline).Code;
			(OnlineState state, string key) = new OnlineClient(server.Address).JoinAsync(code, "Ben", 3, "tiger").Result;
			Wait(() => Find<Button>("Start the game") != null, "The other player isn't shown");
			Click("Start the game");
			Picture("online start");
			Click("Start");
			Play();
			multiplayer.Open();
			Wait(() => session != null, "The first turn doesn't start");
			session = null;
			multiplayer.Open();
			Wait(() => HasText("It's your turn"), "The page doesn't show the turn");
			Picture("online turn");
			Click("Continue your turn");
			Wait(() => session != null, "The turn doesn't start");
			Play();
			multiplayer.Open();
			Wait(() => HasText("Waiting for Ben"), "The turn was not sent");
			Picture("online waiting");
			Click("Open the game");
			Wait(() => session is { LookOnly: true, StayOpen: true }, "Can't look around");
			session = null;
			multiplayer.Open();

			// Messages in both directions
			OnlineClient ben = new(server.Address);
			ben.SendMessageAsync(code, key, 0, "Your settlers are lost, my friend", "b1", 0).Wait();
			Wait(() => HasText("1 new message"), "The new message isn't shown");
			Click("Messages");
			Expect(HasText("Your settlers are lost, my friend"), "The message isn't shown");
			Type("Message", "We will see");
			Wait(() => ben.GetMessagesAsync(code, key, 1).Result.SingleOrDefault()?.Text == "We will see" && string.IsNullOrEmpty(Find<TextBox>("Message")?.Text), "The answer wasn't sent");
			server.Offline = true;
			Type("Message", "Lost words");
			Wait(() => HasText("Not sent"), "The error isn't shown");
			Expect(Find<TextBox>("Message")?.Text == "Lost words", "The text is lost");
			server.Offline = false;
			Click("Send");
			Wait(() => ben.GetMessagesAsync(code, key, 2).Result.Count == 1, "The message wasn't sent again");
			ben.SendMessageAsync(code, key, 1, "Psst", "b2", 0).Wait();
			Wait(() => HasText("Psst") && HasText("only to you"), "The live message isn't shown");
			Picture("messages");
			Click("‹ Far away");
			Expect(!HasText("new message"), "The messages are still new");

			// The list shows who is there
			ben.GetStateAsync(code, key, "open").Wait();
			Click("‹ Games");
			Wait(() => HasText("Active now") && HasText("Ben is here"), "Ben isn't shown in the list");
			Picture("online list");
			Click("Remove Far away");
			Expect(HasText("The computer continues for you") && Find<Button>("Delete for everybody") != null, "Wrong question");
			Picture("remove");
			Click("Stay");
			Click("Far away");

			Click("Replace Ben");
			Click("Replace");
			Wait(() => HasText("It's your turn"), "The other player was not replaced");
			Click("‹ Games");
			Expect(Find<Button>("Far away") != null && HasText("Your turn"), "The game isn't in the list");
			Picture("multiplayer list");
			Click("Far away");
			Click("Leave the game");
			Click("Leave");
			Wait(() => HasText("Multiplayer") && Find<Button>("Far away") == null, "The game is still in the list");

			// Joining with the code of another game
			(state, key) = new OnlineClient(server.Address).CreateAsync("Second", 2, 5, OnlineMap("Random"), "Dan", 1, "secret").Result;
			Click("Join with a code");
			Type("Code", "wrong");
			Wait(() => HasText("That didn't work"), "A wrong code was accepted");
			Click("OK");
			Expect(Find<TextBox>("Password")?.Text == "tiger", "The password isn't remembered");
			Type("Code", state.Code.ToLowerInvariant());
			Wait(() => HasText("That didn't work"), "A wrong password was accepted");
			Click("OK");
			Type("Password", "Secret");
			Wait(() => HasText("Second"), "The game was not found");
			Type("Your name", "Eve");
			Choose("Nation", "Aztecs");
			Picture("join");
			Click("Join");
			Wait(() => HasText("Waiting for Dan to start"), "Not joined");
			Expect(new OnlineClient(server.Address).GetStateAsync(state.Code, key).Result.Players.Any(player => player.Name == "Eve"), "The server doesn't know the player");

			// Deleted by the player who created it
			new OnlineClient(server.Address).DeleteAsync(state.Code, key).Wait();
			Wait(() => HasText("The game doesn't exist any more"), "The deleted game isn't noticed");
			Click("Keep");
			Expect(HasText("This game doesn't exist any more"), "The list doesn't show it");
			Click("Remove Second");
			Expect(!HasText("Second"), "The game is still in the list");
			(state, key) = new OnlineClient(server.Address).CreateAsync("Third", 2, 5, OnlineMap("Random"), "Dan", 1).Result;
			Click("Join with a code");
			Type("Code", state.Code);
			Wait(() => HasText("Third"), "A game without a password was not found");
			Click("Join");
			Wait(() => HasText("Waiting for Dan to start"), "Not joined");

			// No connection
			server.Offline = true;
			Wait(() => HasText("can't be reached") || HasText("unexpected answer"), "The error isn't shown");
			Picture("offline");
			multiplayer.Suspend();
		}
		#endregion
	}
}
