using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using OpenCiv1.Editor;
using OpenCiv1.Enhancements;
using OpenCiv1.Multiplayer;
using OpenCiv1.Scenarios;

namespace OpenCiv1.UI
{
	/// <summary>
	/// The multiplayer screens: the list of games, new games on this device or through the server, and the state of an online game
	/// </summary>
	public class MultiplayerView : UserControl
	{
		private static readonly TimeSpan GamePollTime = TimeSpan.FromSeconds(5);
		private static readonly TimeSpan ChatPollTime = TimeSpan.FromSeconds(3);
		private static readonly TimeSpan ListPollTime = TimeSpan.FromSeconds(20);
		// The web hosting of the server limits the computing time, so ask less often when nothing happens
		private static readonly TimeSpan SlowPollTime = TimeSpan.FromSeconds(30);
		private static readonly TimeSpan FastPollDuration = TimeSpan.FromMinutes(3);

		/// <summary>The names of the game with 'random' and 'Earth' first</summary>
		private record MapChoice(string Name, string Path, Scenario? Scenario = null);
		private static readonly MapChoice randomMap = new("Random", "");
		private static readonly MapChoice earthMap = new(MultiplayerEntry.EarthMapName, "");

		private static readonly Lazy<(string Nation, string Leader)[]> nations = new(() =>
			new GameData().Nations.Select(nation => ((nation.Nation.Length > 0) ? nation.Nation : nation.Nationality + "s", nation.Leader)).ToArray());

		private readonly Action close;
		private readonly Action<MultiplayerSession> play;
		private readonly Action askForNotifications;

		private readonly Panel page = new();
		private readonly Panel dialog = new() { IsVisible = false, Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)) };
		private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };

		// The visible page, shown again after a game
		private Action showPage;
		private MultiplayerEntry? openEntry = null;
		private bool listOpen = false;
		private ChatView? openChat = null;
		private DateTime nextPoll = DateTime.MinValue;
		// The last time a page was opened or the visible game has changed
		private DateTime lastChange = DateTime.UtcNow;
		private bool polling = false;
		private string connectionError = "";
		// The game was just started here, continue with the first turn if it belongs to this player
		private bool playAfterStart = false;
		// What the page shows, it's only rebuilt when that changes
		private string shownState = "";

		// The last name and password, for the next game
		private static string PlayerName { get => ReadText("name.txt"); set => WriteText("name.txt", value); }
		private static string Password { get => ReadText("password.txt"); set => WriteText("password.txt", value); }

		/// <summary>
		/// What the player has already typed in the original game counts here too, until it's changed
		/// </summary>
		private static string FindFile(string file)
		{
			string path = Path.Combine(MultiplayerEntry.MainFolder, file);
#if EXPANDED
			string original = Path.Combine(Path.GetDirectoryName(OpenCiv1Game.MainPath)!, "Multiplayer", file);

			if (!File.Exists(path) && File.Exists(original))
				return original;
#endif

			return path;
		}

		private static string ReadText(string file)
		{
			try
			{
				string path = FindFile(file);

				return File.Exists(path) ? File.ReadAllText(path).Trim() : "";
			}
			catch (IOException)
			{
				return "";
			}
		}

		private static void WriteText(string file, string text)
		{
			Directory.CreateDirectory(MultiplayerEntry.MainFolder);
			EditorFiles.Replace(Path.Combine(MultiplayerEntry.MainFolder, file), path => File.WriteAllText(path, text));
		}

		private static readonly string[] passwordWords = { "tiger", "river", "castle", "garden", "silver", "planet", "forest", "rocket", "harbor", "violin", "copper", "island",
			"falcon", "marble", "candle", "winter", "bridge", "pepper", "wizard", "desert", "anchor", "lemon", "hammer", "comet", "saddle", "tunnel", "meadow", "pirate", "coral", "walnut", "beacon", "velvet" };

		private static string SuggestPassword()
		{
			string Word() => passwordWords[System.Security.Cryptography.RandomNumberGenerator.GetInt32(passwordWords.Length)];

			return $"{Word()}-{Word()}-{System.Security.Cryptography.RandomNumberGenerator.GetInt32(10, 100)}";
		}

		private static string ServerFile => FindFile("server.txt");

		/// <summary>Another server can be used by writing its address to 'Multiplayer/server.txt'. Empty if there is none</summary>
		private static string ServerAddress
		{
			get
			{
				return File.Exists(ServerFile) ? File.ReadAllText(ServerFile).Trim() : OnlineClient.DefaultAddress;
			}
		}

		/// <summary>
		/// Asks for the server first if the app was built without one
		/// </summary>
		private void WithServer(Action action)
		{
			if (ServerAddress.Length > 0)
			{
				// This page isn't shown again
				this.showPage = ShowList;
				action();
				return;
			}

			string address = "";

			this.listOpen = false;
			this.openEntry = null;
			this.showPage = () => WithServer(action);
			ShowPage("Game server", "Back", ShowList, new List<Control>
			{
				EditorUi.Text("Online games need a small server that passes the turns on. Ask the person who runs yours for the address. How to set one up is described in server/README.md of the source code."),
				EditorUi.LiveTextInput("Address", "", 200, value => address = value),
				EditorUi.Button("Continue", () =>
				{
					string text = address.Trim();

					if (!text.Contains("://"))
					{
						text = "https://" + text;
					}

					if (!Uri.TryCreate(text.TrimEnd('/') + "/", UriKind.Absolute, out Uri? uri) || uri.Scheme is not ("https" or "http") || uri.Host.Length == 0)
					{
						ShowDialog("This isn't an address", "It looks like games.example.org", ("OK", EditorUi.AccentBrush, () => { }));
						return;
					}

					Directory.CreateDirectory(MultiplayerEntry.MainFolder);
					File.WriteAllText(ServerFile, uri.AbsoluteUri);
					WithServer(action);
				}, EditorUi.AccentBrush)
			});
		}

		/// <param name="play">Starts the engine, afterwards Open is called again</param>
		/// <param name="askForNotifications">Called when an online game was created or joined</param>
		public MultiplayerView(Action close, Action<MultiplayerSession> play, Action askForNotifications)
		{
			this.close = close;
			this.play = play;
			this.askForNotifications = askForNotifications;
			this.showPage = ShowList;
			this.Background = EditorUi.WindowBrush;
			this.Content = new Panel { Children = { this.page, this.dialog } };
			this.timer.Tick += (_, _) => { if (DateTime.UtcNow >= this.nextPoll) { Poll(); } };
		}

		/// <summary>
		/// Shows the last page again, also after a game
		/// </summary>
		public void Open()
		{
			this.nextPoll = DateTime.MinValue;
			this.lastChange = DateTime.UtcNow;
			this.shownState = "";
			this.timer.Start();
			this.showPage();
		}

		/// <summary>
		/// Stops asking the server while something else is on the screen
		/// </summary>
		public void Suspend() => this.timer.Stop();

		/// <summary>
		/// The app is on the screen again, the page and what was typed stay
		/// </summary>
		public void Resume()
		{
			this.nextPoll = DateTime.MinValue;
			this.lastChange = DateTime.UtcNow;
			this.timer.Start();
		}

		private void Close()
		{
			Suspend();
			this.showPage = ShowList;
			this.close();
		}

		private void Play(MultiplayerSession session)
		{
			Suspend();
			this.play(session);
		}

		#region Page
		private void ShowPage(string title, string backText, Action back, IEnumerable<Control> controls)
		{
			this.openChat = null;

			StackPanel list = new() { MaxWidth = 760, Margin = new Thickness(16, 12, 16, 40), Spacing = 6 };

			DockPanel header = new();
			Button backButton = EditorUi.Button("‹ " + backText, back);
			DockPanel.SetDock(backButton, Dock.Left);
			header.Children.Add(backButton);
			header.Children.Add(new TextBlock { Text = title, FontSize = 24, FontWeight = FontWeight.Bold, Foreground = Brushes.White, Margin = new Thickness(12, 6), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
			list.Children.Add(header);
			list.Children.AddRange(controls);

			Vector offset = (this.page.Children.FirstOrDefault() as ScrollViewer)?.Offset ?? new Vector();
			ScrollViewer viewer = new() { Content = list };

			this.page.Children.Clear();
			this.page.Children.Add(viewer);
			viewer.Offset = offset;
		}

		private void ShowDialog(string title, string text, params (string Text, IBrush? Brush, Action Action)[] buttons)
		{
			StackPanel panel = new() { Spacing = 12 };
			panel.Children.Add(new TextBlock { Text = title, FontSize = 20, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap });
			panel.Children.Add(EditorUi.Text(text));

			WrapPanel row = new() { HorizontalAlignment = HorizontalAlignment.Right };

			foreach ((string buttonText, IBrush? brush, Action action) in buttons)
			{
				row.Children.Add(EditorUi.Button(buttonText, () => { HideDialog(); action(); }, brush));
			}

			panel.Children.Add(row);

			this.dialog.Children.Clear();
			this.dialog.Children.Add(new Border
			{
				Child = panel, Background = EditorUi.PanelBrush, CornerRadius = new CornerRadius(14), Padding = new Thickness(22), Margin = new Thickness(24, 40),
				MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
			});
			this.dialog.IsVisible = true;
		}

		private void HideDialog()
		{
			this.dialog.IsVisible = false;
			this.dialog.Children.Clear();
		}

		private void ShowError(Exception e) => ShowDialog("That didn't work", e.Message, ("OK", EditorUi.AccentBrush, () => { }));

		/// <summary>
		/// Runs something that takes time, nothing can be touched meanwhile
		/// </summary>
		private async void Work(string text, Func<Task> action)
		{
			ShowDialog(text, "One moment, please.");

			try
			{
				await action();
				HideDialog();
			}
			catch (Exception e) when (e is OnlineException or IOException or InvalidDataException or ArgumentException or FormatException or UnauthorizedAccessException)
			{
				ShowError(e);
			}
		}
		#endregion

		#region List of games
		private void ShowList()
		{
			this.openEntry = null;
			this.listOpen = true;
			this.showPage = ShowList;
			this.shownState = "";

			List<Control> controls = new()
			{
				EditorUi.Heading("New game"),
				EditorUi.Row(
					EditorUi.Button("On this device", () => ShowSetup(false), EditorUi.AccentBrush),
					EditorUi.Button("Online", () => WithServer(() => ShowSetup(true)), EditorUi.AccentBrush),
					EditorUi.Button("Join with a code", () => WithServer(ShowJoin), EditorUi.AccentBrush)),
				EditorUi.Text("On this device, you pass it on after each turn. Online, everybody plays on an own iPad or iPhone, in the same room or far away, and the game waits for each player.")
			};

			List<MultiplayerEntry> entries = MultiplayerEntry.List();

			// The app was closed before the first save of a new game
			foreach (MultiplayerEntry entry in entries.Where(entry => !entry.IsOnline && !entry.HasGame).ToArray())
			{
				entry.Delete();
				entries.Remove(entry);
			}

			foreach ((string title, bool online, Func<MultiplayerEntry, bool> filter) in new (string, bool, Func<MultiplayerEntry, bool>)[] {
				("Active now", true, IsActive),
				("Online games", true, entry => !IsActive(entry) && !IsOver(entry)),
				("Finished online games", true, IsOver),
				("Games on this device", false, _ => true) })
			{
				MultiplayerEntry[] group = entries.Where(entry => entry.IsOnline == online && filter(entry)).ToArray();

				if (group.Length == 0)
					continue;

				controls.Add(EditorUi.Heading(title));

				foreach (MultiplayerEntry entry in group)
				{
					controls.Add(online ?
						EditorUi.ListItem(entry.Name, DescribeOnline(entry), () => ShowGame(entry), NamedButton("Remove", $"Remove {entry.Name}", () => ConfirmLeave(entry))) :
						EditorUi.ListItem(entry.Name, DescribeLocal(entry), () => PlayLocal(entry), EditorUi.Button("Delete", () => ConfirmDelete(entry))));
				}
			}

			ShowPage("Multiplayer", "Start", Close, controls);
		}

		private static Button NamedButton(string text, string name, Action action)
		{
			Button button = EditorUi.Button(text, action);
			Avalonia.Automation.AutomationProperties.SetName(button, name);

			return button;
		}

		private static bool IsOver(MultiplayerEntry entry) => entry.Gone || entry.State is { Finished: true };

		/// <summary>Another player has the game or the app open</summary>
		private static bool IsActive(MultiplayerEntry entry) => !IsOver(entry) && entry.State is OnlineState state && state.Others.Any(player => OnlineTurn.IsPresent(player, state.Now));

		private static string DescribeTurn(int turn, int year) => $"{EditorFiles.FormatYear(year)}, turn {turn + 1}";

		private static string DescribeLocal(MultiplayerEntry entry)
		{
			MultiplayerInfo? info = MultiplayerEntry.ReadInfo(entry.GamePath);

			if (info == null)
				return "The game can't be read";

			string players = string.Join(", ", info.Seats.Select(seat => seat.IsHuman ? seat.Name : $"{seat.Name} (computer)"));

			return $"{(info.Finished ? info.Result.Replace('\n', ' ') : $"Next: {info.CurrentSeat?.Name}")}, {DescribeTurn(info.Turn, info.Year)} - {players}";
		}

		private static string DescribeOnline(MultiplayerEntry entry)
		{
			OnlineState? state = entry.State;

			if (entry.Gone)
				return "This game doesn't exist any more";
			if (state == null)
				return "";

			int unread = entry.UnreadMessages.Count();
			List<string> news = state.Finished ? new() : state.Others.Select(player => OnlineTurn.DescribePresence(player, state.Now)).Where(text => text.Length > 0).ToList();

			if (unread > 0)
			{
				news.Insert(0, DescribeUnread(unread));
			}

			return DescribeProgress(entry, state) + ((news.Count > 0) ? "\n" + string.Join(" · ", news) : "");
		}

		private static string DescribeUnread(int count) => (count == 1) ? "1 new message" : $"{count} new messages";

		private static string DescribeProgress(MultiplayerEntry entry, OnlineState state)
		{
			if (state.InLobby)
				return $"{(entry.HasOutbox ? "Not sent yet" : "Not started")}, {state.Players.Count} of up to {state.Civilizations} players";
			if (state.Finished)
				return $"Finished: {state.Result.Replace('\n', ' ')}";

			string status = entry.IsWatching ? $"Watching, turn of {state.Actor?.Name}" : entry.HasOutbox ? "Your turn is not sent yet" : state.CanSkip ? $"{state.Actor?.Name} takes too long" : state.YourTurn ? "Your turn" : $"Waiting for {state.Actor?.Name}";

			return $"{status}, {DescribeTurn(state.Turn, state.Year)}";
		}

		private void PlayLocal(MultiplayerEntry entry)
		{
			try
			{
				Play(entry.CreateLocalSession(null));
			}
			catch (IOException e)
			{
				ShowError(e);
			}
		}

		private void ConfirmDelete(MultiplayerEntry entry) => ShowDialog($"Delete {entry.Name}?", "The game can't be restored.",
			("Cancel", null, () => { }), ("Delete", EditorUi.DangerBrush, () => { entry.Delete(); ShowList(); }));
		#endregion

		#region New game
		private MultiplayerSetup setup = new();
		private bool setupOnline = false;
		private string setupPassword = "";
		private MapChoice map = randomMap;
		private bool nationsChosen = false;
		// What the server can do, null as long as it isn't known
		private IReadOnlyList<string>? serverFeatures = null;
		private StackPanel turnTimePanel = new();
		private static readonly (int, string)[] turnTimes = { (0, "No limit"), (24, "1 day"), (48, "2 days"), (72, "3 days"), (168, "1 week") };

		private static int GetPlayerID(int nationalityID) => nationalityID & 7;

		private void ShowSetup(bool online)
		{
			this.setupOnline = online;
			this.map = randomMap;
			this.nationsChosen = false;
			this.setup = new MultiplayerSetup { Name = online ? "Online game" : "Our game", Rules = GameRules.LoadForNewGames() };
			this.setupPassword = (Password.Length > 0) ? Password : SuggestPassword();
			AddPlayer(PlayerName);

			if (!online)
			{
				AddPlayer("");
			}

			this.showPage = ShowSetupPage;
			ShowSetupPage();

			if (online && this.serverFeatures == null)
			{
				LoadFeatures();
			}
		}

		private void FillTurnTime()
		{
			this.turnTimePanel.Children.Clear();

			if (this.setupOnline)
			{
				Control time = EditorUi.Select("Time for a turn", turnTimes, this.setup.TurnHours, value => { this.setup.TurnHours = value; FillTurnTime(); });

				// It's always there, so nothing moves under the finger when the server answers. Older servers have no limit
				time.IsEnabled = this.serverFeatures?.Contains("limit") ?? false;
				this.turnTimePanel.Children.Add(time);

				if (this.setup.TurnHours > 0)
				{
					this.turnTimePanel.Children.Add(EditorUi.Text("When somebody takes longer, the others can let the computer play that turn. It only builds and defends, and the player continues with the next turn."));
				}
			}
		}

		private async void LoadFeatures()
		{
			try
			{
				this.serverFeatures = await new OnlineClient(ServerAddress).GetFeaturesAsync();

				// The player may be typing, so the rest of the page stays as it is
				FillTurnTime();
			}
			catch (OnlineException e)
			{
				Console.WriteLine($"Features of the server: {e.Message}");
			}
		}

		/// <summary>
		/// Prepares a new game with a scenario
		/// </summary>
		public void OpenScenario(Scenario scenario, int nationalityID, bool online)
		{
			Open();

			if (online && ServerAddress.Length == 0)
			{
				WithServer(() => OpenScenario(scenario, nationalityID, online));
				return;
			}

			ShowSetup(online);
			this.setup.Name = scenario.Name;
			SelectMap(new MapChoice(scenario.MapName, "", scenario));

			// The other one gets the opponent
			(int first, int second) = scenario.Duel;
			int other = (GetPlayerID(nationalityID) == GetPlayerID(second)) ? first : second;

			this.setup.Players[0].NationalityID = nationalityID;

			if (this.setup.Players.Count > 1)
			{
				this.setup.Players[1].NationalityID = other;
			}

			this.nationsChosen = true;
			ShowSetupPage();
		}

		private void AddPlayer(string name)
		{
			int nationality = GetNationChoices(this.map.Scenario, this.setup.Players.Select(player => GetPlayerID(player.NationalityID)))[0].Item1;

			this.setup.Players.Add(new MultiplayerPlayerSetup { NationalityID = nationality, Name = name });
		}

		private static List<(int, string)> GetNationChoices(Scenario? scenario, IEnumerable<int> usedPlayerIDs)
		{
			HashSet<int> used = usedPlayerIDs.ToHashSet();

			if (scenario != null)
				return scenario.Nations.Where(nation => !used.Contains(nation.PlayerID)).Select(nation => (nation.NationalityID, nation.Nation)).ToList();

			return Enumerable.Range(1, 15).Where(id => id != 8 && !used.Contains(GetPlayerID(id))).Select(id => (id, nations.Value[id].Nation)).ToList();
		}

		/// <summary>
		/// Only the nations of a scenario can be played in it
		/// </summary>
		private void SelectMap(MapChoice map)
		{
			this.map = map;

			if (map.Scenario is Scenario scenario)
			{
				MultiplayerPlayerSetup[] players = this.setup.Players.Take(scenario.CivilizationCount).ToArray();

				this.setup.Players.Clear();

				if (!this.nationsChosen)
				{
					(int first, int second) = scenario.Duel;

					for (int i = 0; i < players.Length; i++)
					{
						// The third one and the others get what is left
						players[i].NationalityID = (i == 0) ? first : (i == 1) ? second : 0;
					}
				}

				foreach (MultiplayerPlayerSetup player in players)
				{
					List<(int ID, string)> choices = GetNationChoices(scenario, this.setup.Players.Select(other => GetPlayerID(other.NationalityID)));

					if (choices.All(choice => choice.ID != player.NationalityID))
					{
						player.NationalityID = choices[0].ID;
					}

					this.setup.Players.Add(player);
				}

				this.setup.CivilizationCount = scenario.CivilizationCount;
				this.setup.DifficultyLevel = scenario.DefaultDifficulty;
			}

			ShowSetupPage();
		}

		private void ShowSetupPage()
		{
			this.listOpen = false;
			this.openEntry = null;

			MultiplayerSetup setup = this.setup;
			List<Control> controls = new()
			{
				EditorUi.LiveTextInput("Name of the game", setup.Name, 40, value => setup.Name = value),
				EditorUi.Heading(this.setupOnline ? "You" : "Players")
			};

			for (int i = 0; i < setup.Players.Count; i++)
			{
				MultiplayerPlayerSetup player = setup.Players[i];
				string label = this.setupOnline ? "Your name" : $"Player {i + 1}" + ((setup.Rules.Teams == TeamRule.TwoTeams) ? $", team {setup.Rules.GetTeam(i)}" : "");

				Grid row = new() { ColumnDefinitions = new ColumnDefinitions("3*,2*,Auto") };
				Control name = EditorUi.LiveTextInput(label, player.Name, MultiplayerGame.MaximumNameLength, value => player.Name = value);
				Control nation = EditorUi.Select("", GetNationChoices(this.map.Scenario, setup.Players.Where(other => other != player).Select(other => GetPlayerID(other.NationalityID))), player.NationalityID,
					value => { player.NationalityID = value; this.nationsChosen = true; ShowSetupPage(); });
				Avalonia.Automation.AutomationProperties.SetName(nation, $"{label} nation");
				Grid.SetColumn(nation, 1);
				row.Children.Add(name);
				row.Children.Add(nation);

				if (!this.setupOnline && setup.Players.Count > 2)
				{
					Button remove = EditorUi.Button("✕", () => { setup.Players.Remove(player); ShowSetupPage(); });
					Avalonia.Automation.AutomationProperties.SetName(remove, $"Remove player {i + 1}");
					Grid.SetColumn(remove, 2);
					row.Children.Add(remove);
				}

				controls.Add(row);
			}

			if (!this.setupOnline && setup.Players.Count < (this.map.Scenario?.CivilizationCount ?? 7))
			{
				controls.Add(EditorUi.Button("Add a player", () => { AddPlayer(""); setup.CivilizationCount = Math.Max(setup.CivilizationCount, setup.Players.Count); ShowSetupPage(); }));
			}

			if (this.setupOnline)
			{
				controls.Add(EditorUi.Heading("Password"));
				controls.Add(EditorUi.LiveTextInput("Password", this.setupPassword, OnlineClient.MaximumPasswordLength, value => this.setupPassword = value));
				controls.Add(EditorUi.Text("The others need it to join, together with a short code. Your device remembers it for the next games. Choose one you don't use for anything else."));
			}

			int minimum = Math.Max(2, setup.Players.Count);
			List<MapChoice> maps = new() { randomMap, earthMap };
			maps.AddRange(Scenario.All.Select(scenario => new MapChoice(scenario.MapName, "", scenario)));
			maps.AddRange(EditorFiles.ListMaps().Select(file => new MapChoice(file.Title, file.Path)));

			controls.Add(EditorUi.Heading("World"));
			controls.Add(EditorUi.Select("Difficulty", EditorFiles.DifficultyNames.Select((name, i) => (i, name)).ToList(), setup.DifficultyLevel, value => setup.DifficultyLevel = value));
			controls.Add(EditorUi.Select("Map", maps.Select(map => (map, map.Name)).ToList(), this.map, SelectMap));

			if (this.map.Scenario is Scenario scenario)
			{
				controls.Add(EditorUi.Text(scenario.Description));
				controls.Add(EditorUi.Text(scenario.DescribePlayers()));
			}
			else
			{
				controls.Add(EditorUi.Select("Civilizations", Enumerable.Range(minimum, 8 - minimum).Select(count => (count, count.ToString())).ToList(), setup.CivilizationCount, value => setup.CivilizationCount = value));
			}

			this.turnTimePanel = new() { Spacing = 6 };
			FillTurnTime();
			controls.Add(this.turnTimePanel);
			controls.Add(EditorUi.Heading("House rules"));
			controls.AddRange(RulesControls.Create(setup.Rules, ShowSetupPage, true));
			controls.Add(EditorUi.Text(this.setupOnline ?
				"The computer plays the civilizations nobody has joined. You start the game when everybody is there." :
				"The computer plays the civilizations without a person."));
			controls.Add(EditorUi.Button(this.setupOnline ? "Create the game" : "Start", FinishSetup, EditorUi.AccentBrush));

			ShowPage(this.setupOnline ? "New online game" : "New game on this device", "Back", ShowList, controls);
		}

		private string GetName(MultiplayerPlayerSetup player) => (player.Name.Length > 0) ? player.Name : (this.map.Scenario?.GetNation(player.NationalityID)?.Leader ?? nations.Value[player.NationalityID].Leader);

		private static string GetNationName(string mapName, int nationalityID) =>
			Scenario.Find(mapName)?.GetNation(nationalityID)?.Nation ?? nations.Value[Math.Clamp(nationalityID, 1, 15)].Nation;

		private void FinishSetup()
		{
			MultiplayerSetup setup = this.setup;

			if (setup.Name.Length == 0)
			{
				setup.Name = "Game";
			}

			if (setup.Players[0].Name.Length > 0)
			{
				PlayerName = setup.Players[0].Name;
			}

			foreach (MultiplayerPlayerSetup player in setup.Players)
			{
				player.Name = GetName(player);
			}

			if (this.setupOnline)
			{
				if (this.setupPassword.Length < OnlineClient.MinimumPasswordLength)
				{
					ShowDialog("The password is too short", $"Please use at least {OnlineClient.MinimumPasswordLength} characters.", ("OK", EditorUi.AccentBrush, () => { }));
					return;
				}

				Work("Creating the game", async () =>
				{
					MultiplayerEntry entry = await MultiplayerEntry.CreateOnlineAsync(ServerAddress, setup, this.map.Name, this.map.Path, this.setupPassword);
					Password = this.setupPassword;
					this.askForNotifications();
					ShowGame(entry);
				});
				return;
			}

			try
			{
				setup.EarthMap = this.map == earthMap;
				setup.Scenario = this.map.Scenario;
				setup.Map = (this.map.Path.Length > 0) ? CustomMap.Load(this.map.Path) : null;

				MultiplayerEntry entry = MultiplayerEntry.Create(setup.Name);
				entry.SaveEntry();
				this.showPage = ShowList;
				Play(entry.CreateLocalSession(setup));
			}
			catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException)
			{
				ShowError(e);
			}
		}
		#endregion

		#region Join
		private string joinCode = "";
		private string joinPassword = "";
		private OnlineState? joinState = null;
		private readonly MultiplayerPlayerSetup joinPlayer = new();

		private void ShowJoin()
		{
			this.joinCode = "";
			this.joinState = null;
			this.joinPassword = Password;
			this.joinPlayer.Name = PlayerName;
			this.showPage = ShowJoinPage;
			ShowJoinPage();
		}

		private void ShowJoinPage()
		{
			this.listOpen = false;
			this.openEntry = null;

			List<Control> controls = new()
			{
				EditorUi.Text("Ask the player who created the game for the code and the password. A code for watching is longer and needs no password."),
				EditorUi.LiveTextInput("Code", this.joinCode, 20, value => { this.joinCode = value.ToUpperInvariant(); this.joinState = null; }, LookUpCode),
				EditorUi.LiveTextInput("Password", this.joinPassword, OnlineClient.MaximumPasswordLength, value => { this.joinPassword = value; this.joinState = null; }, LookUpCode)
			};

			if (this.joinState is OnlineState state)
			{
				List<(int, string)> choices = GetNationChoices(Scenario.Find(state.MapName), state.Players.Select(player => player.Id));

				if (choices.All(choice => choice.Item1 != this.joinPlayer.NationalityID))
				{
					this.joinPlayer.NationalityID = choices.FirstOrDefault().Item1;
				}

				controls.Add(EditorUi.Heading(state.Name));
				controls.Add(EditorUi.Text($"{EditorFiles.DifficultyNames[Math.Clamp(state.Difficulty, 0, 4)]}, map: {state.MapName}. Players: {string.Join(", ", state.Players.Select(player => DescribePlayer(state, player)))}"));

				if (!state.Rules.IsOriginal())
				{
					controls.Add(EditorUi.Text(RulesControls.Describe(state.Rules)));
				}

				if (Scenario.IsMapName(state.MapName) && Scenario.Find(state.MapName) == null)
				{
					controls.Add(EditorUi.Text("This version of the app doesn't have the scenario. Please update it first."));
				}
				else if (!state.InLobby || state.Players.Count >= state.Civilizations)
				{
					controls.Add(EditorUi.Text(state.InLobby ? "There is no free place in this game." : "This game has already started."));
				}
				else
				{
					controls.Add(EditorUi.LiveTextInput("Your name", this.joinPlayer.Name, MultiplayerGame.MaximumNameLength, value => this.joinPlayer.Name = value));
					controls.Add(EditorUi.Select("Nation", choices, this.joinPlayer.NationalityID, value => this.joinPlayer.NationalityID = value));
					controls.Add(EditorUi.Button("Join", () => { if (this.joinState == null) { LookUpCode(); } else { Join(); } }, EditorUi.AccentBrush));
				}
			}
			else
			{
				controls.Add(EditorUi.Button("Continue", LookUpCode, EditorUi.AccentBrush));
			}

			ShowPage("Join a game", "Back", ShowList, controls);
		}

		private void LookUpCode()
		{
			if (this.joinCode.Length == 0 || this.dialog.IsVisible)
				return;

			this.joinState = null;

			if (OnlineClient.SplitWatchCode(this.joinCode, out _, out _))
			{
				Work("Looking for the game", async () => ShowGame(await MultiplayerEntry.WatchAsync(ServerAddress, this.joinCode)));
				return;
			}

			Work("Looking for the game", async () =>
			{
				this.joinState = await new OnlineClient(ServerAddress).LookAsync(this.joinCode, this.joinPassword);
				ShowJoinPage();
			});
		}

		private void Join() => Work("Joining the game", async () =>
		{
			if (this.joinPlayer.Name.Length > 0)
			{
				PlayerName = this.joinPlayer.Name;
			}

			MultiplayerEntry entry = await MultiplayerEntry.JoinAsync(ServerAddress, this.joinCode, GetName(this.joinPlayer), this.joinPlayer.NationalityID, this.joinPassword);

			if (this.joinPassword.Length > 0)
			{
				Password = this.joinPassword;
			}

			this.askForNotifications();
			ShowGame(entry);
		});
		#endregion

		#region Online game
		private static string DescribePlayer(OnlineState state, OnlinePlayer player) => $"{player.Name} ({GetNationName(state.MapName, player.Nation)})";

		private static string FormatCode(string code) => (code.Length == 8) ? $"{code[..4]}-{code[4..]}" : code;

		private void ShowGame(MultiplayerEntry entry)
		{
			this.listOpen = false;
			this.openEntry = entry;
			this.connectionError = "";
			this.playAfterStart = false;
			this.nextPoll = DateTime.MinValue;
			this.shownState = "";
			this.showPage = () => ShowGamePage(entry);
			ShowGamePage(entry);
		}

		private void ShowGamePage(MultiplayerEntry entry)
		{
			OnlineState state = entry.State!;
			int unread = entry.UnreadMessages.Count();
			string shown = $"{state.Revision} {entry.HasGame} {entry.HasLook} {entry.HasOutbox} {this.connectionError} {state.CanReplace} {state.CanSkip} {state.TimeLeft / 3600} {state.Chat != null} {unread} {string.Join("|", state.Players.Select(player => OnlineTurn.DescribePresence(player, state.Now)))}";

			if (this.shownState == shown)
				return;

			this.shownState = shown;
			this.lastChange = DateTime.UtcNow;

			bool host = state.You?.Host ?? false;
			List<Control> controls = new();

			if (this.connectionError.Length > 0)
			{
				controls.Add(EditorUi.Text(this.connectionError));
			}

			if (entry.HasOutbox)
			{
				controls.Add(EditorUi.Heading(state.InLobby ? "The new world is being sent" : "Your turn is being sent"));
				controls.Add(EditorUi.Text("It's safe on this device, and sent as soon as the server can be reached."));
			}
			else if (state.InLobby && entry.IsWatching)
			{
				controls.Add(EditorUi.Heading("The game hasn't started yet"));
				controls.Add(EditorUi.Text("You can watch as soon as it starts."));
			}
			else if (state.InLobby)
			{
				controls.Add(EditorUi.Heading("Code for the other players"));
				controls.Add(new SelectableTextBlock { Text = FormatCode(state.Code), FontSize = 40, FontWeight = FontWeight.Bold, Foreground = Brushes.White, Margin = new Thickness(2) });

				if (entry.Password.Length > 0 && state.Code.Length < 8)
				{
					controls.Add(new SelectableTextBlock { Text = $"Password: {entry.Password}", FontSize = 20, Foreground = Brushes.White, Margin = new Thickness(2) });
				}

				controls.Add(EditorUi.Text("They choose Multiplayer, 'Join with a code' in their app."));

				if (host && state.Players.Count > 1)
				{
					controls.Add(EditorUi.Button("Start the game", () => ConfirmStart(entry), EditorUi.AccentBrush));
				}
				else
				{
					controls.Add(EditorUi.Text(host ? "You can start the game when at least one player has joined." : $"Waiting for {state.Players.Find(player => player.Host)?.Name} to start the game."));
				}
			}
			else if (state.Finished)
			{
				controls.Add(EditorUi.Heading("The game is finished"));
				controls.Add(EditorUi.Text(state.Result));
				controls.Add(EditorUi.Button("Show the result", () => PlayTurn(entry), EditorUi.AccentBrush));
			}
			else if (entry.IsWatching)
			{
				OnlinePlayer[] people = state.Players.Where(player => !player.Left).ToArray();

				controls.Add(EditorUi.Heading("You are watching"));
				controls.Add(EditorUi.Text($"{state.Actor?.Name} has the turn. You see the world with the eyes of one player, and can't change anything."));

				if (people.All(player => player.Id != entry.PlayerID))
				{
					entry.PlayerID = people.FirstOrDefault()?.Id ?? entry.PlayerID;
				}

				controls.Add(EditorUi.Select("Watch", people.Select(player => (player.Id, player.Name)).ToList(), entry.PlayerID, value => { entry.PlayerID = value; entry.SaveEntry(); }));
				controls.Add(EditorUi.Button("Open the game", () => Look(entry), EditorUi.AccentBrush));
			}
			else if (state.You == null || state.You.Left)
			{
				controls.Add(EditorUi.Heading("The computer plays for you"));
				controls.Add(EditorUi.Text("You have left this game, or another player has replaced you."));
			}
			else if (state.YourTurn)
			{
				controls.Add(EditorUi.Heading("It's your turn"));
				controls.Add(EditorUi.Text("Press 'End turn' in the game when you are finished. Then the game goes to the next player. You can stay, look around and wait for your next turn."));
				controls.Add(EditorUi.Button((entry.HasGame && entry.Version == state.Version) ? "Continue your turn" : "Play", () => PlayTurn(entry), EditorUi.AccentBrush));
			}
			else
			{
				controls.Add(EditorUi.Heading($"Waiting for {state.Actor?.Name}"));
				controls.Add(EditorUi.Text($"{state.Actor?.Name} has to play the turn on their own device. You can wait here or in the game."));

				controls.Add(EditorUi.Button("Open the game", () => Look(entry), EditorUi.AccentBrush));
				controls.Add(EditorUi.Text("Look around in your world, and begin your turn there as soon as it arrives."));

				if (state.CanSkip)
				{
					controls.Add(EditorUi.Text($"{state.Actor?.Name} has taken longer than {DescribeHours(state.Limit)}. The computer can play this turn, so the game goes on. {state.Actor?.Name} stays in the game."));
					controls.Add(EditorUi.Button("Let the computer play this turn", () => ConfirmSkip(entry)));
				}
			}

			if (state.Chat != null && (state.Others.Any() || entry.Chat.Messages.Count > 0))
			{
				controls.Add(EditorUi.Heading("Messages"));

				if (entry.Chat.Messages.LastOrDefault() is OnlineMessage last)
				{
					controls.Add(EditorUi.Text($"{((last.From == entry.PlayerID) ? "You" : last.Name)}: {last.Text}"));
				}

				controls.Add(NamedButton((unread > 0) ? DescribeUnread(unread) : "Write or read messages", "Messages", () => ShowChat(entry)));

				if (unread > 0)
				{
					((Button)controls[^1]).Background = EditorUi.AccentBrush;
				}
			}

			controls.Add(EditorUi.Heading("Players"));

			foreach (OnlinePlayer player in state.Players.OrderBy(player => player.Id))
			{
				string details = string.Join(", ", new[] { player.You ? "you" : "", (state.Rules.Teams == TeamRule.TwoTeams) ? $"team {state.Rules.GetTeam(state.Players.IndexOf(player))}" : "", player.Host ? "created the game" : "", player.Left ? "replaced by the computer" : "", player.Actor ? "has the turn" : "", player.You ? "" : OnlineTurn.DescribePresence(player, state.Now).Replace(player.Name + " ", "") }.Where(text => text.Length > 0));
				DockPanel row = new() { MinHeight = 44 };

				if (state.CanReplace && !player.You && !player.Left)
				{
					Button replace = EditorUi.Button("Replace", () => ConfirmReplace(entry, player));
					Avalonia.Automation.AutomationProperties.SetName(replace, $"Replace {player.Name}");
					DockPanel.SetDock(replace, Dock.Right);
					row.Children.Add(replace);
				}

				row.Children.Add(new TextBlock { Text = DescribePlayer(state, player) + (details.Length > 0 ? $" - {details}" : ""), FontSize = 16, Foreground = Brushes.White, Margin = new Thickness(2), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
				controls.Add(row);
			}

			controls.Add(EditorUi.Text($"{EditorFiles.DifficultyNames[Math.Clamp(state.Difficulty, 0, 4)]}, {state.Civilizations} civilizations, map: {state.MapName}" + (state.InLobby ? "" : $", {DescribeTurn(state.Turn, state.Year)}")));

			if (!state.Rules.IsOriginal())
			{
				controls.Add(EditorUi.Text(RulesControls.Describe(state.Rules)));
			}

			if (state.Limit > 0)
			{
				controls.Add(EditorUi.Text($"Time for a turn: {DescribeHours(state.Limit)}." + (!state.Playing || state.Overdue ? "" : $" {(state.YourTurn ? "You have" : $"{state.Actor?.Name} has")} {DescribeHours((int)(state.TimeLeft / 3600))} left.")));
			}

			if (host && state.Watch != null && !state.Finished)
			{
				controls.Add(EditorUi.Heading("Watching"));

				if (state.Watch.Length > 0)
				{
					controls.Add(new SelectableTextBlock { Text = $"{FormatCode(state.Code)}-{state.Watch}", FontSize = 20, Foreground = Brushes.White, Margin = new Thickness(2) });
					controls.Add(EditorUi.Text("With this code others can watch the game, with 'Join with a code'. They see everything the players see, so only give it to people who don't tell."));
					controls.Add(EditorUi.Button("Stop watching", () => Work("Removing the code", () => ChangeWatchers(entry, false))));
				}
				else
				{
					controls.Add(EditorUi.Button("Let others watch", () => Work("Making a code", () => ChangeWatchers(entry, true))));
				}
			}

			controls.Add(EditorUi.Button((state.InLobby && host) ? "Cancel this game" : (state.Playing && state.You is { Left: false }) ? "Leave the game" : "Remove from the list", () => ConfirmLeave(entry), EditorUi.DangerBrush));

			ShowPage(entry.Name, "Games", ShowList, controls);
		}

		private void ShowChat(MultiplayerEntry entry)
		{
			ChatView chat = new(entry);

			this.listOpen = false;
			this.openEntry = entry;
			this.nextPoll = DateTime.MinValue;
			this.lastChange = DateTime.UtcNow;
			this.showPage = () => ShowChat(entry);
			ShowPage("Messages", entry.Name, () => ShowGame(entry), new[] { chat });
			this.openChat = chat;
		}

		private void ConfirmStart(MultiplayerEntry entry) => ShowDialog("Start the game?", $"Nobody can join afterwards. {entry.State!.Players.Count} people play: {string.Join(", ", entry.State.Players.Select(player => player.Name))}.",
			("Wait", null, () => { }), ("Start", EditorUi.AccentBrush, () =>
			{
				try
				{
					MultiplayerSession session = entry.CreateStartSession();
					this.playAfterStart = true;
					Play(session);
				}
				catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException)
				{
					ShowError(e);
				}
			}));

		private async Task ChangeWatchers(MultiplayerEntry entry, bool on)
		{
			await entry.InviteWatchersAsync(on);
			HideDialog();
			ShowGame(entry);
		}

		private static string DescribeHours(int hours) => (hours >= 48) ? $"{hours / 24} days{((hours % 24 > 0) ? $" and {hours % 24} hours" : "")}" : (hours == 24) ? "1 day" : (hours == 1) ? "1 hour" : (hours == 0) ? "less than an hour" : $"{hours} hours";

		private void ConfirmSkip(MultiplayerEntry entry) => ShowDialog("Let the computer play?", $"It plays one turn for {entry.State!.Actor?.Name}: it builds and defends, but doesn't attack anybody.",
			("Wait", null, () => { }), ("Play this turn", EditorUi.AccentBrush, () => Work("Loading the game", async () =>
			{
				MultiplayerSession session = await entry.CreateSkipSessionAsync();
				HideDialog();
				this.playAfterStart = true;
				Play(session);
			})));

		private void ConfirmReplace(MultiplayerEntry entry, OnlinePlayer player) => ShowDialog($"Replace {player.Name}?", $"The computer plays for the {GetNationName(entry.State!.Map, player.Nation)} from now on. {player.Name} can't come back.",
			("Cancel", null, () => { }), ("Replace", EditorUi.DangerBrush, () => Work("Replacing the player", async () => { await entry.ReplaceAsync(player.Id); this.nextPoll = DateTime.MinValue; })));

		private void ConfirmLeave(MultiplayerEntry entry)
		{
			if (entry.Gone || entry.State is not OnlineState state)
			{
				entry.Delete();
				ShowList();
				return;
			}

			bool playing = state.Playing && state.You is { Left: false };
			string text = (state.InLobby && state.You is { Host: true }) ? "The game is deleted for everybody." :
				playing ? "The computer continues for you, and you can't come back." : "The game is removed from this device.";
			List<(string, IBrush?, Action)> buttons = new()
			{
				("Stay", null, () => { }),
				(playing ? "Leave" : "Remove", EditorUi.DangerBrush, () => Work("Leaving the game", async () => { await entry.LeaveAsync(); ShowList(); }))
			};

			if (playing && state.You!.Host)
			{
				text += " You created this game, so you can also delete it for everybody.";
				buttons.Add(("Delete for everybody", EditorUi.DangerBrush, () => Work("Deleting the game", async () => { await entry.DeleteForAllAsync(); ShowList(); })));
			}

			ShowDialog($"Remove {entry.Name}?", text, buttons.ToArray());
		}

		private void PlayTurn(MultiplayerEntry entry) => Work("Loading the game", async () =>
		{
			MultiplayerSession session = await entry.CreateTurnSessionAsync();
			HideDialog();
			Play(session);
		});

		private void Look(MultiplayerEntry entry) => Work("Loading the game", async () =>
		{
			MultiplayerSession session = await entry.CreateLookSessionAsync();
			HideDialog();
			Play(session);
		});

		/// <summary>
		/// Asks the server for news of the visible game or of all games in the list
		/// </summary>
		private async void Poll()
		{
			if (this.polling || this.dialog.IsVisible || (this.openEntry == null && !this.listOpen))
				return;

			this.polling = true;
			MultiplayerEntry? entry = this.openEntry;

			try
			{
				if (entry != null)
				{
					await Refresh(entry);
				}
				else
				{
					List<MultiplayerEntry> entries = MultiplayerEntry.List().Where(item => item.IsOnline && !IsOver(item)).ToList();
					string before = string.Join("|", entries.Select(DescribeOnline));

					foreach (MultiplayerEntry item in entries)
					{
						try
						{
							await item.RefreshAsync("online");
						}
						catch (Exception e) when (e is OnlineException or IOException)
						{ }
					}

					if (this.listOpen && this.timer.IsEnabled && !this.dialog.IsVisible && string.Join("|", entries.Select(DescribeOnline)) != before)
					{
						ShowList();
					}
				}
			}
			finally
			{
				this.polling = false;

				// Another page was opened in the meantime
				if (this.openEntry == entry)
				{
					this.nextPoll = DateTime.UtcNow + ((DateTime.UtcNow - this.lastChange > FastPollDuration) ? SlowPollTime : (this.openChat != null) ? ChatPollTime : (entry != null) ? GamePollTime : ListPollTime);
				}
			}
		}

		private async Task Refresh(MultiplayerEntry entry)
		{
			string error = "";
			OnlineException? refused = null;

			try
			{
				await entry.RefreshAsync("open");
			}
			catch (OnlineException e)
			{
				error = e.Message;
				refused = e.Temporary ? null : e;
			}
			catch (IOException e)
			{
				error = e.Message;
			}

			// The game could have been left or started while waiting for the answer
			if (this.openEntry != entry || !this.timer.IsEnabled)
				return;

			this.connectionError = error;

			if (this.openChat != null)
			{
				if (entry.UnreadMessages.Any())
				{
					this.lastChange = DateTime.UtcNow;
				}

				this.openChat.UpdateMessages();
			}
			else
			{
				ShowGamePage(entry);
			}

			if (this.playAfterStart && (refused != null || !entry.HasOutbox))
			{
				this.playAfterStart = false;

				if (refused == null && entry.State!.Playing && !this.dialog.IsVisible)
				{
					if (entry.State.YourTurn)
					{
						PlayTurn(entry);
					}
					else
					{
						Look(entry);
					}

					return;
				}
			}

			if (refused != null && !this.dialog.IsVisible)
			{
				if (refused.Type is "game" or "key")
				{
					ShowDialog("The game doesn't exist any more", "It was cancelled, or nobody has played it for a long time.",
						("Keep", null, ShowList), ("Remove from the list", EditorUi.AccentBrush, () => { entry.Delete(); ShowList(); }));
				}
				else
				{
					ShowError(refused);
				}
			}
		}
		#endregion
	}
}
