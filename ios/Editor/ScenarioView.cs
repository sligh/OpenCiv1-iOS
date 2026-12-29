using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using OpenCiv1.Editor;
using OpenCiv1.Enhancements;
using OpenCiv1.Graphics;
using OpenCiv1.Multiplayer;
using OpenCiv1.Scenarios;
using System.Runtime.InteropServices;

namespace OpenCiv1.UI
{
	/// <summary>
	/// The scenarios of the app, the ones made in the editor and the saved games. They are started from here
	/// </summary>
	public class ScenarioView : UserControl
	{
		private const int PictureWidth = EditorDocument.Width * EditorDocument.CellSize;
		private const int PictureHeight = EditorDocument.Height * EditorDocument.CellSize;

		private readonly Action close;
		private readonly Action<int> playSave;
		private readonly Action<(byte[] Save, GBitmap Map)> playGame;
		private readonly Action<Scenario, int, bool> playWithOthers;
		private readonly Action openReceived;
		private readonly Action? showReceived;

		// The page is shown again after a game
		private Action showPage;

		// The choices for the open scenario
		private int nationalityID = 1;
		private int difficulty = 1;
		private string leaderName = "";

		/// <param name="close">Returns to the start screen</param>
		/// <param name="playSave">Continues the saved game from the slot</param>
		/// <param name="playGame">Starts a game that isn't in a slot</param>
		/// <param name="playWithOthers">Prepares a multiplayer game with the scenario and the own nation, online or on this device</param>
		/// <param name="openReceived">Lets the player choose a file from somebody else</param>
		/// <param name="showReceived">Shows the files that were added to the received ones</param>
		public ScenarioView(Action close, Action<int> playSave, Action<(byte[] Save, GBitmap Map)> playGame, Action<Scenario, int, bool> playWithOthers, Action openReceived, Action? showReceived = null)
		{
			this.close = close;
			this.playSave = playSave;
			this.playGame = playGame;
			this.playWithOthers = playWithOthers;
			this.openReceived = openReceived;
			this.showReceived = showReceived;
			this.showPage = ShowList;
			this.Background = EditorUi.WindowBrush;
		}

		public void Open() => this.showPage();

		private void ShowPage(string title, string backText, Action back, IEnumerable<Control> controls)
		{
			StackPanel list = new() { MaxWidth = 760, Margin = new Thickness(16, 12, 16, 40), Spacing = 6 };
			DockPanel header = new();
			Button backButton = EditorUi.Button("‹ " + backText, back);

			DockPanel.SetDock(backButton, Dock.Left);
			header.Children.Add(backButton);
			header.Children.Add(new TextBlock { Text = title, FontSize = 24, FontWeight = FontWeight.Bold, Foreground = Brushes.White, Margin = new Thickness(12, 6), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
			list.Children.Add(header);
			list.Children.AddRange(controls);
			this.Content = new ScrollViewer { Content = list };
		}

		private void ShowList()
		{
			this.showPage = ShowList;

			List<Control> controls = new();

			if (EnhancementSettings.IsOn(Enhancement.Campaign))
			{
				AddCampaign(controls);
			}

			controls.Add(EditorUi.Heading("Scenarios"));

			foreach (Scenario scenario in Scenario.All)
			{
				controls.Add(EditorUi.ListItem(scenario.Name, scenario.Summary, () => OpenScenario(scenario)));
			}

			controls.Add(EditorUi.Heading("Your scenarios"));
			AddFiles(controls, EditorFiles.ListScenarios(), "Open a saved game in the Map & Save Editor and save it as a scenario, then it can be started from here as often as you like.", file =>
				Try(() => ShowFile(file)));

			controls.Add(EditorUi.Heading("Saved games"));
			AddFiles(controls, EditorFiles.ListSaves(), "There are no saved games yet.", file => this.playSave(file.Slot));

#if EXPANDED
			controls.Add(EditorUi.Heading("From the original game"));
			controls.Add(EditorUi.Text("Continue one of your original games with the new rules. It's copied, the original game keeps it as it is."));

			foreach (EditorFile file in EditorFiles.ListOriginalSaves())
			{
				controls.Add(EditorUi.ListItem(file.Title, file.Details, () => Try(() =>
				{
					ReceivedFiles.Add(SharedFile.Create(file));
					this.showReceived?.Invoke();
				}, "copied")));
			}

#endif
			controls.Add(EditorUi.Heading("From a friend"));
			controls.Add(EditorUi.Text("A shared file opens by itself when you tap it, for example in Messages. You can also choose it here, or the two files of a saved game from the original game."));
			controls.Add(EditorUi.Button("Open a shared file…", this.openReceived));

			ShowPage("Scenarios & Saves", "Start", this.close, controls);
		}

		private void AddFiles(List<Control> controls, List<EditorFile> files, string emptyText, Action<EditorFile> open)
		{
			foreach (EditorFile file in files)
			{
				Button share = EditorUi.Button("Share", () => Try(() => Sharing.Send(SharedFile.Create(file)), "shared"));
				AutomationProperties.SetName(share, $"Share {file.Title}");
				controls.Add(EditorUi.ListItem(file.Title, file.Details.Length > 0 ? file.Details : file.Modified.ToString("g"), () => open(file), (EnhancementSettings.IsOn(Enhancement.Films) && file.Kind == EditorFileKind.Save) ? new Control[] { CreateFilmButton(file), share } : new Control[] { share }));
			}

			if (files.Count == 0)
			{
				controls.Add(EditorUi.Text(emptyText));
			}
		}

		private Button CreateFilmButton(EditorFile file)
		{
			Button button = EditorUi.Button("Film", () => Try(() =>
			{
				MapFilm film = MapFilm.Create(EditorDocument.OpenToRead(file).Game, false);

				if (!film.HasHistory())
					throw new EditorException("not enough has happened in this game yet.");

				this.showPage = ShowList;
				ShowPage(film.Title, "Back", ShowList, new Control[]
				{
					new FilmPlayer(film),
					EditorUi.Text("This is the part of the world you know. When the game has ended, the statistics have a film of the whole world.")
				});
			}, "shown"));

			AutomationProperties.SetName(button, $"Film of {file.Title}");

			return button;
		}

		/// <summary>
		/// Shows the list with a message if a file can't be used
		/// </summary>
		private void Try(Action action, string verb = "started")
		{
			try
			{
				action();
			}
			catch (Exception e) when (e is IOException or InvalidDataException or EditorException or UnauthorizedAccessException or ArgumentException or IndexOutOfRangeException)
			{
				this.showPage = ShowList;
				ShowPage("Scenarios & Saves", "Back", ShowList, new Control[] { EditorUi.Text($"This can't be {verb}: {e.Message}") });
			}
		}

		#region Campaign
		private static string DescribeMedal(int medal) => (medal > 0) ? $"{Mission.MedalNames[medal]} medal" : "No medal yet";

		private void AddCampaign(List<Control> controls)
		{
			Dictionary<string, MissionResult> results = MissionResults.Load();
			WeeklyChallenge week = WeeklyChallenge.Get(DateTime.Now);
			string best = results.TryGetValue(week.ID, out MissionResult? result) ? $"Your best: {result.Value} points{(result.Medal > 0 ? $", {Mission.MedalNames[result.Medal].ToLowerInvariant()}" : "")}" : "Not played yet";

			controls.Add(EditorUi.Heading("Challenge of the week"));
			controls.Add(EditorUi.ListItem($"{week.Scenario.Name}, {week.Nation.Nation}", $"{EditorFiles.DifficultyNames[week.Difficulty]}. {best}", () => OpenWeek(week)));
			controls.Add(EditorUi.Heading($"Campaign, {Scenario.All.Count(scenario => results.TryGetValue(scenario.Name, out MissionResult? item) && item.Medal > 0)} of {Scenario.All.Count} medals"));

			for (int i = 0; i < Scenario.All.Count; i++)
			{
				Scenario scenario = Scenario.All[i];

				if (Campaign.IsOpen(i, results))
				{
					controls.Add(EditorUi.ListItem($"{i + 1}. {scenario.Name}", DescribeMedal(results.TryGetValue(scenario.Name, out result) ? Math.Clamp(result.Medal, 0, 3) : 0), () => OpenScenario(scenario, true)));
				}
				else
				{
					controls.Add(EditorUi.Text($"{i + 1}. {scenario.Name}, opens with a medal in number {i}"));
				}
			}
		}

		/// <summary>
		/// Nothing can be chosen, so everybody has the same game
		/// </summary>
		private void OpenWeek(WeeklyChallenge week) => Try(() =>
		{
			EditorDocument document = week.Create();
			Control picture = CreatePicture(document);
			string goal = document.Game.Mission!.DescribeGoal();

			void Show()
			{
				(picture.Parent as Panel)?.Children.Remove(picture);
				ShowPage("Challenge of the week", "Back", ShowList, new Control[]
				{
					picture,
					EditorUi.Text($"{week.Scenario.Name}, as the {week.Nation.Nation}, {EditorFiles.DifficultyNames[week.Difficulty]}. {week.Scenario.Summary}"),
					EditorUi.Text($"Your goal in 50 turns: {goal}. People count 2 points, cities 5, advances 3 and wonders 20."),
					EditorUi.Text("Everybody has the same world, nation and difficulty this week, and the original rules. Compare your points with your friends. The next challenge comes on Monday."),
					EditorUi.Button("Start", () => Try(() => this.playGame(week.Create().CreateStartupGame())), EditorUi.AccentBrush)
				});
			}

			this.showPage = Show;
			Show();
		});
		#endregion

		#region Included scenarios
		private void OpenScenario(Scenario scenario, bool campaign = false)
		{
			this.nationalityID = scenario.Nations[0].NationalityID;
			this.difficulty = scenario.DefaultDifficulty;
			Try(() =>
			{
				Control picture = CreatePicture(scenario.Create(new[] { new MultiplayerPlayerSetup { NationalityID = this.nationalityID } }, this.difficulty));

				this.showPage = () => ShowScenario(scenario, picture, campaign);
				ShowScenario(scenario, picture, campaign);
			});
		}

		private void ShowScenario(Scenario scenario, Control picture, bool campaign)
		{
			// The picture is used again when the page is rebuilt
			(picture.Parent as Panel)?.Children.Remove(picture);

			TextBlock note = EditorUi.Text("");

			void ShowNote()
			{
				ScenarioNation nation = scenario.GetNation(this.nationalityID)!;
				note.Text = nation.Note;
				note.IsVisible = nation.Note.Length > 0;
			}

			ShowNote();
			List<Control> controls = new()
			{
				picture,
				EditorUi.Text(scenario.Description),
				EditorUi.Text(scenario.DescribePlayers()),
				EditorUi.Heading("You"),
				EditorUi.Select("Nation", scenario.Nations.Select(nation => (nation.NationalityID, nation.Nation)).ToList(), this.nationalityID, value => { this.nationalityID = value; ShowNote(); }),
				note,
				EditorUi.LiveTextInput("Your name", this.leaderName, MultiplayerGame.MaximumNameLength, value => this.leaderName = value),
				EditorUi.Select("Difficulty", EditorFiles.DifficultyNames.Select((name, i) => (i, name)).ToList(), this.difficulty, value => this.difficulty = value),
				EditorUi.Text(RulesControls.Describe(GameRules.LoadForNewGames())),
				EditorUi.Button("Start", () => Try(() => StartScenario(scenario, campaign)), EditorUi.AccentBrush)
			};

			if (campaign)
			{
				controls.Insert(2, EditorUi.Text($"Campaign: {Campaign.DescribeGoal(scenario)} {DescribeMedal(MissionResults.GetMedal(scenario.Name))}."));
			}
			else
			{
				controls.Add(EditorUi.Heading("With others"));
				controls.Add(EditorUi.Button("Together on this device", () => this.playWithOthers(scenario, this.nationalityID, false)));
				controls.Add(EditorUi.Button("Online, each on an own device", () => this.playWithOthers(scenario, this.nationalityID, true)));
			}

			ShowPage(scenario.Name, "Back", ShowList, controls);
		}

		private void StartScenario(Scenario scenario, bool campaign)
		{
			EditorDocument document = scenario.Create(new[] { new MultiplayerPlayerSetup { NationalityID = this.nationalityID, Name = this.leaderName } }, this.difficulty);

			if (campaign)
			{
				document.Game.Mission = Campaign.Create(scenario, document.Game.GameData);
			}

			StartNew(document);
		}

		/// <summary>
		/// The house rules for new games also count for scenarios, but not if the scenario has its own
		/// </summary>
		private void StartNew(EditorDocument document)
		{
			if (document.Game.Rules.IsOriginal())
			{
				document.Game.Rules = GameRules.LoadForNewGames().StartAt(document.Game.GameData.TurnCount);
			}

			this.playGame(document.CreateStartupGame());
		}
		#endregion

		#region Scenarios of the player
		private void ShowFile(EditorFile file)
		{
			EditorDocument document = EditorDocument.Open(file);
			Control picture = CreatePicture(document);
			List<Control> controls = new() { picture };

			if (document.Description.Length > 0)
			{
				controls.Add(EditorUi.Text(document.Description));
			}

			controls.Add(EditorUi.Text(file.Details));

			string[] problems = document.Check().Where(problem => problem.Serious).Select(problem => problem.Text).ToArray();

			if (problems.Length > 0)
			{
				controls.Add(EditorUi.Text($"Please repair the scenario in the editor first: {string.Join(" ", problems)}"));
			}
			else
			{
				// The file is read again, because the game changes the map
				controls.Add(EditorUi.Button("Start", () => Try(() => StartNew(EditorDocument.Open(file))), EditorUi.AccentBrush));
			}

			this.showPage = () => Try(() => ShowFile(file));
			ShowPage(file.Title, "Back", ShowList, controls);
		}
		#endregion

		/// <summary>
		/// The whole map, like in the editor
		/// </summary>
		public static Control CreatePicture(EditorDocument document)
		{
			// Two pixels for one are enough for the size of the page, and need less memory
			const int width = PictureWidth / 2, height = PictureHeight / 2;
			int[] pixels = new int[width * height];
			WriteableBitmap bitmap = new(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);

			document.Draw();

			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < width; x++)
				{
					int position = (y * 2 * PictureWidth) + (x * 2);
					uint a = (uint)document.Picture[position], b = (uint)document.Picture[position + 1], c = (uint)document.Picture[position + PictureWidth], d = (uint)document.Picture[position + PictureWidth + 1];
					uint pixel = 0;

					for (int shift = 0; shift < 32; shift += 8)
					{
						pixel |= ((((a >> shift) & 0xff) + ((b >> shift) & 0xff) + ((c >> shift) & 0xff) + ((d >> shift) & 0xff)) / 4) << shift;
					}

					pixels[(y * width) + x] = (int)pixel;
				}
			}

			using (ILockedFramebuffer buffer = bitmap.Lock())
			{
				for (int y = 0; y < height; y++)
				{
					Marshal.Copy(pixels, y * width, buffer.Address + (y * buffer.RowBytes), width);
				}
			}

			Image image = new() { Source = bitmap, Stretch = Stretch.Uniform, MaxHeight = 340, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4) };
			AutomationProperties.SetName(image, "Map");

			return image;
		}
	}
}
