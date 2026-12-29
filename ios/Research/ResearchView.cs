using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using OpenCiv1.Editor;
using OpenCiv1.Research;

namespace OpenCiv1.UI
{
	/// <summary>
	/// Shows how the advances depend on each other, finds the quickest way to the ones the player wants, and saves the goals as plans
	/// </summary>
	public class ResearchView : UserControl
	{
		private enum GoalKind { Advance, Unit, Building, Wonder, Government }

		private const int NewGame = -1;

		private static ResearchTree Tree => ResearchTree.Instance;

		private readonly Action close;
		private readonly ResearchCanvas canvas = new();
		private readonly TextBlock title = new() { FontSize = 20, FontWeight = FontWeight.Bold, Foreground = Brushes.White, Margin = new Thickness(10, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
		private readonly TextBlock legend = new() { FontSize = 13, Foreground = EditorUi.SecondaryTextBrush, TextWrapping = TextWrapping.Wrap };
		private readonly ScrollViewer panelScroll = new();
		private readonly Button backButton;

		private ResearchPlans plans = new();
		private ResearchState start = new();
		private string startText = "";
		// Advances the player wants to try, in addition to the known ones
		private UInt128 assumed = 0;
		private int difficulty = 1;
		private int slot = NewGame;

		// The plan that is shown. It isn't in the list before it's saved
		private ResearchPlan plan = new();
		private List<ResearchStep> path = new();
		private int selected = -1;
		private GoalKind goalKind = GoalKind.Wonder;
		private string message = "";

		// Only in a running game
		private string? game = null;
		private int[]? choices = null;
		private Action<int>? research = null;

		/// <param name="close">Returns to the start screen or to the game</param>
		public ResearchView(Action close)
		{
			this.close = close;
			this.Background = EditorUi.WindowBrush;

			this.backButton = EditorUi.Button("‹ Start", () => this.close());
			DockPanel.SetDock(this.backButton, Dock.Left);
			Border toolbar = new() { Background = EditorUi.PanelBrush, Padding = new Thickness(6, 4), Child = new DockPanel { Children = { this.backButton, this.title } } };

			StackPanel zoomButtons = new()
			{
				HorizontalAlignment = HorizontalAlignment.Right,
				VerticalAlignment = VerticalAlignment.Top,
				Margin = new Thickness(6),
				Opacity = 0.85,
				Children =
				{
					EditorUi.Button("+", () => this.canvas.Zoom(1.4)),
					EditorUi.Button("−", () => this.canvas.Zoom(1 / 1.4)),
					EditorUi.Button("⤢", this.canvas.ShowAll)
				}
			};

			Border legendArea = new() { Child = this.legend, Background = EditorUi.PanelBrush, Padding = new Thickness(10, 5) };
			Grid.SetRow(legendArea, 1);
			Grid mapArea = new() { RowDefinitions = new RowDefinitions("*,Auto"), Children = { this.canvas, zoomButtons, legendArea } };
			Border panel = new() { Background = EditorUi.WindowBrush, Child = this.panelScroll };
			Grid content = new() { Children = { mapArea, panel } };
			Grid.SetRow(content, 1);

			// The plan is next to the map in landscape and below it in portrait
			this.SizeChanged += (_, e) =>
			{
				bool wide = e.NewSize.Width > e.NewSize.Height;

				content.ColumnDefinitions = new ColumnDefinitions(wide ? $"*,{((e.NewSize.Width < 1000) ? 330 : 390)}" : "*");
				content.RowDefinitions = new RowDefinitions(wide ? "*" : "*,*");
				Grid.SetColumn(panel, wide ? 1 : 0);
				Grid.SetRow(panel, wide ? 0 : 1);
				legendArea.IsVisible = e.NewSize.Height >= 600;
			};

			this.canvas.Tapped += technology => Select(technology, false);

			// Accept a typed text as soon as something else is touched
			AddHandler(PointerPressedEvent, (_, e) =>
			{
				if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox box && !(e.Source is Visual visual && (visual == box || box.IsVisualAncestorOf(visual))))
				{
					Focus();
				}
			}, RoutingStrategies.Tunnel, true);

			this.Focusable = true;
			this.legend.Text = "✓ known   blue with number: the way to your goals   ★ goal   orange: in research   light border: can be researched next";
			this.Content = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Children = { toolbar, content } };
		}

		#region Start
		/// <summary>
		/// Opens the page without a running game
		/// </summary>
		public void Open()
		{
			if (this.game != null)
			{
				this.assumed = 0;
			}

			this.game = null;
			this.choices = null;
			this.research = null;
			((TextBlock)this.backButton.Content!).Text = "‹ Start";
			AutomationProperties.SetName(this.backButton, "‹ Start");
			LoadPlans(null);
			LoadStart();
			Refresh();
			this.canvas.ShowAll();
		}

		/// <summary>
		/// Opens the page for the current turn of a game
		/// </summary>
		/// <param name="game">Identifies the player and the game, which remembers its plan</param>
		/// <param name="description">The civilization and the year</param>
		/// <param name="choices">The advances which can be chosen now, or null at any other time</param>
		/// <param name="research">Chooses one of them</param>
		public void OpenGame(string game, string description, ResearchState state, int[]? choices, Action<int> research)
		{
			this.game = game;
			this.choices = choices;
			this.research = research;
			this.assumed = 0;
			this.start = state;
			this.startText = description;
			((TextBlock)this.backButton.Content!).Text = "‹ Game";
			AutomationProperties.SetName(this.backButton, "‹ Game");
			LoadPlans(game);
			Refresh();

			if (this.path.Count > 0)
			{
				this.canvas.CenterOn(this.path[0].Technology);
			}
			else
			{
				this.canvas.ShowAll();
			}
		}

		private void LoadPlans(string? game)
		{
			string name = this.plan.Name;

			this.plans = ResearchPlans.Load();
			this.plan = ((game != null) ? this.plans.GetFollowed(game) : null) ?? this.plans.Find(name) ?? ((this.plan.Name.Length == 0) ? this.plan : new ResearchPlan());
			this.selected = -1;
			this.message = "";
		}

		/// <summary>
		/// Reads what the player knows from the selected saved game
		/// </summary>
		private void LoadStart()
		{
			EditorFile? file = (this.slot == NewGame) ? null : EditorFiles.ListSaves().FirstOrDefault(item => item.Slot == this.slot);

			if (file != null)
			{
				try
				{
					EditorDocument document = EditorDocument.OpenToRead(file);

					this.start = ResearchState.FromGame(document.Game, document.HumanPlayerID);
					this.startText = file.Details;

					try
					{
						this.start.Science = document.CalculateScience(document.HumanPlayerID);
					}
					catch (Exception e)
					{
						// The player can enter it
						Console.WriteLine(e);
					}

					return;
				}
				catch (Exception e) when (e is IOException or InvalidDataException or EditorException or UnauthorizedAccessException or ArgumentException or IndexOutOfRangeException)
				{
					this.message = $"This game can't be read: {e.Message}";
				}
			}

			this.slot = NewGame;
			this.start = new ResearchState { Difficulty = this.difficulty };
			this.startText = "";
		}
		#endregion

		#region Goals
		private ResearchState State => this.start.With(this.assumed);

		private List<int> Goals => this.plan.GetGoals();

		private bool IsSaved => this.plans.Plans.Contains(this.plan);

		private void SetGoals(IEnumerable<int> goals)
		{
			this.plan.SetGoals(goals);
			this.message = "";
			SavePlans(false);
			Refresh();
		}

		private void ToggleGoal(int technology) =>
			SetGoals(this.Goals.Contains(technology) ? this.Goals.Where(goal => goal != technology) : this.Goals.Append(technology));

		/// <param name="always">Also if the shown plan isn't in the list</param>
		private void SavePlans(bool always)
		{
			if (!always && !this.IsSaved)
				return;

			try
			{
				this.plans.Save();
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
				this.message = $"The plans can't be saved: {e.Message}";
			}
		}

		private void SavePlan(string name)
		{
			if (this.Goals.Count == 0)
				return;

			if (name.Trim().Length == 0)
			{
				name = string.Join(", ", this.Goals.Select(Tree.GetName));
			}

			this.plans.Rename(this.plan, name);

			if (!this.IsSaved)
			{
				this.plans.Plans.Add(this.plan);
			}

			this.message = $"\"{this.plan.Name}\" is saved.";
			SavePlans(true);
			Refresh();
		}

		private void ShowPlan(ResearchPlan plan)
		{
			this.plan = plan;
			this.message = "";
			Refresh();
		}
		#endregion

		#region Page
		private void Select(int technology, bool center)
		{
			this.selected = technology;

			if (center && technology != -1)
			{
				this.canvas.CenterOn(technology);
			}

			Refresh();
			this.panelScroll.Offset = default;
		}

		private void Refresh()
		{
			ResearchState state = this.State;

			this.path = ResearchPlanner.CreatePath(state, this.Goals);
			this.title.Text = (this.startText.Length > 0) ? $"Advances: {this.startText}" : "Advances";
			this.canvas.Known = state.Known;
			this.canvas.Researching = state.Researching;
			this.canvas.Selected = this.selected;
			this.canvas.Goals = this.Goals;
			this.canvas.Path = this.path.Select(step => step.Technology).ToArray();
			this.canvas.InvalidateVisual();

			StackPanel panel = new() { Spacing = 4, Margin = new Thickness(10, 4, 10, 40) };

			if (this.message.Length > 0)
			{
				panel.Children.Add(new Border { Background = EditorUi.ItemBrush, CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 6), Child = EditorUi.Text(this.message) });
			}

			if (this.selected != -1)
			{
				AddDetails(panel, state);
			}
			else
			{
				AddPlan(panel, state);
			}

			this.panelScroll.Content = panel;
		}

		private string FormatTurn(int turn)
		{
			int original = this.start.Rules.GetOriginalTurn(turn);

			return $"turn {turn}, {EditorFiles.FormatYear(Math.Max(GameEngine.GetYear(original), (original >= 200) ? 1 : -4000))}";
		}

		private static string Plural(int count, string text) => $"{count} {text}{((count == 1) ? "" : "s")}";

		private void AddDetails(StackPanel panel, ResearchState state)
		{
			int technology = this.selected;
			bool known = ResearchTree.Contains(state.Known, technology);
			bool goal = this.Goals.Contains(technology);
			int missing = ResearchTree.List(ResearchPlanner.GetMissing(state, new[] { technology })).Count();

			panel.Children.Add(EditorUi.Button("‹ Plan", () => Select(-1, false)));
			panel.Children.Add(new TextBlock { Text = Tree.GetName(technology), FontSize = 22, FontWeight = FontWeight.Bold, Foreground = Brushes.White, Margin = new Thickness(2), TextWrapping = TextWrapping.Wrap });

			ResearchStep? step = this.path.FirstOrDefault(item => item.Technology == technology);
			string status = known ? (ResearchTree.Contains(this.start.Known, technology) ? "You know this." : "You assume that you have this.") :
				(technology == state.Researching) ? "In research now." :
				(missing == 1) ? "Can be researched next." : $"{Plural(missing, "advance")} away, with this one.";

			if (step is { Turn: > 0 })
			{
				status += $" In your plan about {FormatTurn(step.Turn)}.";
			}

			panel.Children.Add(EditorUi.Text(status));

			if (this.choices != null && this.choices.Contains(technology))
			{
				panel.Children.Add(EditorUi.Button("Research this now", () => this.research?.Invoke(technology), EditorUi.AccentBrush));
			}
			else if (this.choices != null && missing == 1 && !known)
			{
				panel.Children.Add(EditorUi.Text("The game leaves this one out of the list today. It's back when the next advance is chosen."));
			}

			List<Control> buttons = new();

			if (!known || goal)
			{
				buttons.Add(EditorUi.Button(goal ? "★ Remove this goal" : "★ Make this a goal", () => ToggleGoal(technology), goal ? EditorUi.ButtonBrush : EditorUi.AccentBrush));
			}

			if (!ResearchTree.Contains(this.start.Known, technology))
			{
				// With everything it needs, and without everything that needs it
				buttons.Add(EditorUi.Toggle("What if I had it?", known, value =>
				{
					this.assumed = value ? this.assumed | (Tree.GetClosure(technology) & ~this.start.Known) :
						ResearchTree.List(this.assumed).Where(item => !ResearchTree.Contains(Tree.GetClosure(item), technology)).Aggregate(UInt128.Zero, (set, item) => set | ResearchTree.Bit(item));
					Refresh();
				}));
			}

			panel.Children.Add(EditorUi.Row(buttons.ToArray()));

			AddList(panel, "Units", Tree.GetUnits(technology));
			AddList(panel, "Buildings", Tree.GetBuildings(technology));
			AddList(panel, "Wonders", Tree.GetWonders(technology));
			AddList(panel, "Government", ResearchTree.GetGovernments(technology));

			if (ResearchTree.GetEffect(technology).Length > 0)
			{
				panel.Children.Add(EditorUi.Text(ResearchTree.GetEffect(technology)));
			}

			AddList(panel, "Ends the effect of", Tree.GetCancelledWonders(technology), "as soon as any civilization has it");
			AddList(panel, "Can't be built any more", Tree.GetRetiredUnits(technology));
			AddLinks(panel, "Needs", Tree.GetRequired(technology), state);
			AddLinks(panel, "Leads to", Tree.GetLeadsTo(technology), state);
		}

		private static void AddList(StackPanel panel, string heading, IEnumerable<string> names, string note = "")
		{
			string text = string.Join(", ", names);

			if (text.Length > 0)
			{
				panel.Children.Add(EditorUi.Heading(heading));
				panel.Children.Add(new TextBlock { Text = text + ((note.Length > 0) ? $", {note}" : ""), FontSize = 15, Foreground = Brushes.White, Margin = new Thickness(2, 0), TextWrapping = TextWrapping.Wrap });
			}
		}

		private void AddLinks(StackPanel panel, string heading, IReadOnlyList<int> technologies, ResearchState state)
		{
			if (technologies.Count == 0)
				return;

			panel.Children.Add(EditorUi.Heading(heading));
			panel.Children.Add(EditorUi.Row(technologies.Select(item => (Control)EditorUi.Button((ResearchTree.Contains(state.Known, item) ? "✓ " : "") + Tree.GetName(item), () => Select(item, true))).ToArray()));
		}

		private void AddPlan(StackPanel panel, ResearchState state)
		{
			if (this.game == null)
			{
				List<(int, string)> starts = new() { (NewGame, "A new game") };
				starts.AddRange(EditorFiles.ListSaves().Select(file => (file.Slot, $"{file.Title}: {file.Details}")));
				panel.Children.Add(EditorUi.Select("Start from", starts, this.slot, value => { this.slot = value; this.assumed = 0; this.message = ""; LoadStart(); Refresh(); }));

				if (this.slot == NewGame)
				{
					panel.Children.Add(EditorUi.Select("Difficulty", EditorFiles.DifficultyNames.Select((name, i) => (i, name)).ToList(), this.difficulty, value => { this.difficulty = value; this.start.Difficulty = value; Refresh(); }));
				}
			}

			if (this.plans.Plans.Count > 0)
			{
				List<(ResearchPlan?, string)> items = this.plans.Plans.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).Select(item => ((ResearchPlan?)item, item.Name)).ToList();
				items.Add((null, "New plan"));
				panel.Children.Add(EditorUi.Select("Plan", items, this.IsSaved ? this.plan : null, value => ShowPlan(value ?? new ResearchPlan())));
			}

			if (this.assumed != 0)
			{
				panel.Children.Add(EditorUi.Text($"You assume that you also have {string.Join(", ", ResearchTree.List(this.assumed).Select(Tree.GetName))}."));
				panel.Children.Add(EditorUi.Button("Only what I really know", () => { this.assumed = 0; Refresh(); }));
			}

			AddGoals(panel, state);
			AddPath(panel, state);
			AddSaving(panel);
		}

		private void AddGoals(StackPanel panel, ResearchState state)
		{
			List<int> goals = this.Goals;

			panel.Children.Add(EditorUi.Heading("Goals"));

			if (goals.Count == 0)
			{
				panel.Children.Add(EditorUi.Text("Tap an advance on the map, or choose here what you want to have."));
			}

			for (int i = 0; i < goals.Count; i++)
			{
				int index = i;
				int goal = goals[i];
				ResearchStep? step = this.path.FirstOrDefault(item => item.Technology == goal);
				string details = ResearchTree.Contains(state.Known, goal) ? "Reached" :
					(step is { Turn: > 0 }) ? $"Step {this.path.IndexOf(step) + 1}, {FormatTurn(step.Turn)}" : (step != null) ? $"Step {this.path.IndexOf(step) + 1}" : "";
				List<Control> buttons = new();

				if (index > 0)
				{
					Button up = EditorUi.Button("↑", () => SetGoals(goals.Select((item, j) => (j == index - 1) ? goal : (j == index) ? goals[index - 1] : item)));
					AutomationProperties.SetName(up, $"{Tree.GetName(goal)} earlier");
					buttons.Add(up);
				}

				Button remove = EditorUi.Button("✕", () => ToggleGoal(goal));
				AutomationProperties.SetName(remove, $"Remove {Tree.GetName(goal)}");
				buttons.Add(remove);
				panel.Children.Add(EditorUi.ListItem($"★ {Tree.GetName(goal)}", details, () => Select(goal, true), buttons.ToArray()));
			}

			if (goals.Count > 1)
			{
				panel.Children.Add(EditorUi.Text("The order decides what you get first. The time for everything together stays about the same."));
			}

			panel.Children.Add(EditorUi.Choice(Enum.GetValues<GoalKind>().Select(kind => (kind, kind.ToString())), this.goalKind, value => { this.goalKind = value; Refresh(); }));

			Func<int, IEnumerable<string>> getNames = this.goalKind switch
			{
				GoalKind.Unit => Tree.GetUnits,
				GoalKind.Building => Tree.GetBuildings,
				GoalKind.Wonder => Tree.GetWonders,
				GoalKind.Government => ResearchTree.GetGovernments,
				_ => technology => new[] { Tree.GetName(technology) }
			};

			(int, string)[] items = Enumerable.Range(0, ResearchTree.Count).Where(technology => !ResearchTree.Contains(state.Known, technology) && !goals.Contains(technology))
				.SelectMany(technology => getNames(technology).Select(name => (technology, (this.goalKind == GoalKind.Advance) ? name : $"{name} ({Tree.GetName(technology)})"))).OrderBy(item => item.Item2, StringComparer.OrdinalIgnoreCase).ToArray();

			// Several names can belong to the same advance, so the position is the value
			panel.Children.Add((items.Length == 0) ? EditorUi.Text("You have everything of this kind, or it's already in the plan.") :
				EditorUi.Select("Add a goal", items.Select((item, i) => (i, item.Item2)).ToArray(), -1, value => ToggleGoal(items[value].Item1)));
		}

		private void AddPath(StackPanel panel, ResearchState state)
		{
			if (this.path.Count == 0)
			{
				if (this.Goals.Count > 0)
				{
					panel.Children.Add(EditorUi.Text("All goals of this plan are reached."));
				}

				return;
			}

			ResearchStep last = this.path[^1];

			panel.Children.Add(EditorUi.Heading($"Quickest way: {Plural(this.path.Count, "advance")}" + ((last.Turn > 0) ? $", about {Plural(last.Turn - state.Turn, "turn")}" : "")));
			panel.Children.Add(EditorUi.Number("Science per turn", state.Science, 0, 9999, 1, value => { this.start.Science = value; Refresh(); }));
			panel.Children.Add(EditorUi.Text((state.Science > 0) ? "An estimate for this science. It grows with your cities, so it can be quicker." : (this.game != null) ? "The turns are shown as soon as all your cities have worked for one turn. You can also enter the science." :
				"Enter the science of your cities to see the turns. It's in the trade report of the game."));

			for (int i = 0; i < this.path.Count; i++)
			{
				ResearchStep step = this.path[i];
				string unlocks = string.Join(", ", Tree.GetUnlocks(step.Technology));
				string details = ((step.Turn > 0) ? $"{FormatTurn(step.Turn)}" : $"{step.Cost} science") +
					((step.Technology == state.Researching) ? ", in research now" : step.IsDetour ? ", not needed, but the game doesn't offer a needed one here" : (unlocks.Length > 0) ? $": {unlocks}" : "");

				panel.Children.Add(EditorUi.ListItem($"{i + 1}. {Tree.GetName(step.Technology)}{(step.IsGoal ? " ★" : "")}", details, () => Select(step.Technology, true)));
			}

			string[] ends = this.path.SelectMany(step => Tree.GetCancelledWonders(step.Technology).Select(name => $"{name} ({Tree.GetName(step.Technology)})")).ToArray();
			string[] retired = this.path.SelectMany(step => Tree.GetRetiredUnits(step.Technology).Select(name => $"{name} ({Tree.GetName(step.Technology)})")).ToArray();

			if (ends.Length + retired.Length > 0)
			{
				panel.Children.Add(EditorUi.Heading("Side effects"));

				if (ends.Length > 0)
				{
					panel.Children.Add(EditorUi.Text($"These wonders stop working: {string.Join(", ", ends)}."));
				}

				if (retired.Length > 0)
				{
					panel.Children.Add(EditorUi.Text($"These units can't be built any more: {string.Join(", ", retired)}."));
				}
			}
		}

		private void AddSaving(StackPanel panel)
		{
			if (this.Goals.Count == 0 && !this.IsSaved)
				return;

			string name = this.plan.Name;

			panel.Children.Add(EditorUi.Heading(this.IsSaved ? "This plan" : "Save as a plan"));

			if (this.game != null)
			{
				bool followed = this.IsSaved && this.plans.GetFollowed(this.game) == this.plan;

				panel.Children.Add(EditorUi.Toggle("Follow in this game", followed, value =>
				{
					if (value)
					{
						if (!this.IsSaved)
						{
							SavePlan(name);
						}

						this.plans.Followed[this.game!] = this.plan.Name;
						this.message = "When the game asks for the next advance, the button with the star chooses it.";
					}
					else
					{
						this.plans.Followed.Remove(this.game!);
						this.message = "";
					}

					SavePlans(true);
					Refresh();
				}));
			}

			if (this.IsSaved)
			{
				panel.Children.Add(EditorUi.TextInput("Name", name, ResearchPlan.MaximumNameLength, value =>
				{
					if (value.Trim().Length > 0)
					{
						SavePlan(value);
					}
					else
					{
						Refresh();
					}
				}));
				panel.Children.Add(EditorUi.Text("Changes are saved immediately."));
				panel.Children.Add(EditorUi.Row(
					EditorUi.Button("Copy", () =>
					{
						ResearchPlan copy = new() { Goals = this.plan.Goals.ToList() };
						this.plan = copy;
						SavePlan(name);
					}),
					EditorUi.Button("Share", () =>
					{
						try
						{
							Sharing.Send(SharedFile.Create(this.plan));
						}
						catch (Exception e) when (e is IOException or UnauthorizedAccessException)
						{
							this.message = $"The plan can't be shared: {e.Message}";
							Refresh();
						}
					}),
					new HoldButton("Hold to delete", () => true, () =>
					{
						this.plans.Delete(this.plan);
						SavePlans(true);
						ShowPlan(new ResearchPlan());
					}) { Height = 44, MinWidth = 130, FontSize = 15, Margin = new Thickness(2), CornerRadius = new CornerRadius(8), HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center }));
			}
			else
			{
				panel.Children.Add(EditorUi.LiveTextInput("Name", "", ResearchPlan.MaximumNameLength, value => name = value, () => SavePlan(name)));
				panel.Children.Add(EditorUi.Button("Save plan", () => SavePlan(name), EditorUi.AccentBrush));
			}
		}
		#endregion
	}
}
