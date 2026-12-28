using OpenCiv1.Editor;
using OpenCiv1.Graphics;
using OpenCiv1.Research;
using OpenCiv1.Scenarios;

namespace OpenCiv1.Tests
{
	public static partial class Program
	{
		private static UInt128 Set(params TechnologyAdvanceEnum[] technologies) => technologies.Aggregate(UInt128.Zero, (set, item) => set | ResearchTree.Bit((int)item));

		/// <summary>
		/// Every step must be possible in the game, and only the needed advances are researched
		/// </summary>
		private static void CheckPath(ResearchState state, int[] goals, string text)
		{
			List<ResearchStep> path = ResearchPlanner.CreatePath(state, goals);
			UInt128 missing = ResearchPlanner.GetMissing(state, goals);
			UInt128 known = state.Known;
			int count = state.Count;

			for (int i = 0; i < path.Count; i++)
			{
				int technology = path[i].Technology;

				Expect((i == 0 && technology == state.Researching) || ResearchPlanner.GetChoices(known, count, state.Difficulty).Contains(technology), $"{text}: step {i + 1} isn't offered");
				Expect(path[i].IsDetour == !ResearchTree.Contains(missing, technology), $"{text}: step {i + 1} is needed or not");
				Expect(!path[i].IsDetour || technology == state.Researching ||
					state.Difficulty != 0, $"{text}: a Chieftain is always offered everything");
				known |= ResearchTree.Bit(technology);
				count++;
			}

			Expect((missing & ~known) == 0, $"{text}: a goal is missing");
			Expect(path.Select(step => step.Technology).Distinct().Count() == path.Count, $"{text}: something is researched twice");
			Expect(path.Count - path.Count(step => step.IsDetour) == ResearchTree.List(missing).Count(), $"{text}: wrong number of steps");
		}

		private static void TestResearchPath()
		{
			ResearchTree tree = ResearchTree.Instance;

			// Alphabet, Code of Laws, Ceremonial Burial, Monarchy
			List<ResearchStep> monarchy = ResearchPlanner.CreatePath(new ResearchState(), new[] { (int)TechnologyAdvanceEnum.Monarchy });
			Expect(monarchy.Count == 4 && monarchy[3] is { IsGoal: true, Technology: (int)TechnologyAdvanceEnum.Monarchy }, "Wrong way to Monarchy");
			Expect(ResearchPlanner.CreatePath(new ResearchState { Known = Set(TechnologyAdvanceEnum.Monarchy) }, new[] { (int)TechnologyAdvanceEnum.Monarchy }).Count == 0, "It's already known");

			// The first goal comes first
			foreach (int[] goals in new[] { new[] { 42, 5 }, new[] { 5, 42 } })
			{
				List<ResearchStep> path = ResearchPlanner.CreatePath(new ResearchState(), goals);
				Expect(path.Count == 5 && path.First(step => step.IsGoal).Technology == goals[0], "The order of the goals is ignored");
			}

			// Research that has already begun is finished first, even if it isn't needed
			List<ResearchStep> begun = ResearchPlanner.CreatePath(new ResearchState { Researching = (int)TechnologyAdvanceEnum.Pottery, Count = 2, Difficulty = 0 }, new[] { 0 });
			Expect(begun.Count == 2 && begun[0] is { IsDetour: true, Technology: (int)TechnologyAdvanceEnum.Pottery }, "The current research is forgotten");

			// 12 points with one advance, 2 per turn and nothing left over: 6 turns. After 1 AD everything costs twice as much
			List<ResearchStep> turns = ResearchPlanner.CreatePath(new ResearchState { Science = 2, Turn = 10, Difficulty = 0 }, new[] { 0 });
			Expect(turns[0] is { Cost: 11, Turn: 16 } || Limits.Expanded, $"Costs {turns[0].Cost}, turn {turns[0].Turn}");
			Expect(ResearchPlanner.GetCost(10, 2, 0, 100) == 101 && ResearchPlanner.GetCost(10, 2, 0, 200) == 202 && ResearchPlanner.GetCost(10, 2, 3, 200) == 262 || Limits.Expanded, "Wrong costs");
			Expect(ResearchPlanner.CreatePath(new ResearchState(), new[] { 0 })[0].Turn == -1, "The turn can't be known without science");

			Random random = new(5);
			System.Diagnostics.Stopwatch time = new();
			long longest = 0;
			int detours = 0, paths = 0;

			for (int i = 0; i < 1500; i++)
			{
				ResearchState state = new() { Difficulty = random.Next(5), Count = random.Next(1, 4), Science = random.Next(40), Turn = random.Next(1, 400) };
				int[] known = Enumerable.Range(0, random.Next(5)).Select(_ => random.Next(ResearchTree.Count)).ToArray();
				state = state.With(known.Aggregate(UInt128.Zero, (set, item) => set | tree.GetClosure(item)));

				if (random.Next(3) == 0)
				{
					// From another civilization, without the ones before it
					state = state.With(ResearchTree.Bit(random.Next(ResearchTree.Count)));
				}

				int[] available = ResearchPlanner.GetChoices(state.Known, state.Count, 0).ToArray();
				state.Researching = (random.Next(2) == 0 || available.Length == 0) ? -1 : available[random.Next(available.Length)];
				int[] goals = Enumerable.Range(0, random.Next(1, 6)).Select(_ => random.Next(ResearchTree.Count)).Distinct().ToArray();

				time.Restart();
				List<ResearchStep> path = ResearchPlanner.CreatePath(state, goals);
				longest = Math.Max(longest, time.ElapsedMilliseconds);
				detours += path.Count(step => step.IsDetour && step.Technology != state.Researching);
				paths++;
				CheckPath(state, goals, $"random path {i}");
			}

			Console.WriteLine($"         {paths} paths, {detours} advances that weren't needed, {longest} ms at most");
			Expect(longest < 2000, "It takes too long");

			// Lines go to the right, and no two advances share a place
			Expect(Enumerable.Range(0, ResearchTree.Count).All(i => tree.GetRequired(i).All(required => tree.Columns[required] < tree.Columns[i])), "Wrong columns");
			Expect(Enumerable.Range(0, ResearchTree.Count).Select(i => (tree.Columns[i], tree.Rows[i])).Distinct().Count() == ResearchTree.Count, "Two advances have the same place");
		}

		/// <summary>
		/// The list of the planner is the one of the game, and the host can choose from it
		/// </summary>
		private static void TestResearchChoices(EditorFile save)
		{
			Random random = new(3);
			EditorDocument document = EditorDocument.Open(save);
			OpenCiv1Game game = document.Game;
			int playerID = document.HumanPlayerID;
			Player player = game.GameData.Players[playerID];

			OpenCiv1.UI.EditBox.AcceptDefault = true;

			for (int i = 0; i < 60; i++)
			{
				document.SetAllTechnologies(playerID, false);

				for (int j = random.Next(6); j > 0; j--)
				{
					document.SetTechnology(playerID, (TechnologyAdvanceEnum)random.Next(ResearchTree.Count), true);
				}

				// Also without the Settlers' advice window, which only a Chieftain gets
				game.GameData.DifficultyLevel = (short)random.Next(1, 5);
				player.DiscoveredTechnologyCount += (short)random.Next(3);
				player.ResearchTechnologyID = -1;

				ResearchState state = ResearchState.FromGame(game, playerID);
				List<int> expected = ResearchPlanner.GetChoices(state.Known, state.Count, state.Difficulty);

				if (expected.Count == 0)
					continue;

				int choice = expected[random.Next(expected.Count)];
				Exception? error = null;
				Thread thread = new(() =>
				{
					try { game.GameEngine.F0_1ade_1584_SelectNextResearchField(playerID, 0); }
					catch (Exception e) { error = e; }
				}, 16 * 1024 * 1024) { IsBackground = true };
				thread.Start();

				DateTime end = DateTime.Now.AddSeconds(20);
				bool compared = false;

				while (thread.IsAlive)
				{
					Expect(DateTime.Now < end, "The game doesn't continue");

					lock (OpenCiv1Game.KeyboardAndMouseLock)
					{
						if (game.ResearchChoices is int[] choices && !compared)
						{
							Expect(choices.SequenceEqual(expected), $"The game offers {string.Join(" ", choices)} instead of {string.Join(" ", expected)}");
							compared = true;
							game.ResearchSelection = choice;
						}

						if (game.Keys.Count == 0)
						{
							game.Keys.Enqueue(0xd);
						}
					}

					Thread.Sleep(1);
				}

				Expect(error == null, $"{error}");
				Expect(compared && player.ResearchTechnologyID == choice, $"The game researches {player.ResearchTechnologyID} instead of {choice}");
				Expect(game.ResearchChoices == null, "The menu is still open");
				game.Keys.Clear();
			}
		}

		private static void TestResearchPlans()
		{
			ResearchPlans plans = new();
			ResearchPlan plan = new() { Name = "Early wonders" };
			plan.SetGoals(new[] { (int)TechnologyAdvanceEnum.Literacy, (int)TechnologyAdvanceEnum.Masonry });
			plans.Plans.Add(plan);
			plans.Followed["Caesar/Romans"] = plan.Name;
			plans.Save();

			ResearchPlans loaded = ResearchPlans.Load();
			Expect(loaded.Plans.Count == 1 && loaded.Plans[0].GetGoals().SequenceEqual(plan.GetGoals()), "The plan is different");
			Expect(loaded.GetNext("Caesar/Romans", new ResearchState()) is (int)TechnologyAdvanceEnum.Alphabet, "Wrong next advance");
			Expect(loaded.GetNext("Hannibal/Carthage", new ResearchState()) == -1, "Another game follows the plan");

			loaded.Rename(loaded.Plans[0], "Library");
			Expect(loaded.GetFollowed("Caesar/Romans") == loaded.Plans[0], "The plan isn't followed after it was renamed");
			Expect(loaded.GetFreeName("LIBRARY", null) == "LIBRARY 2" && loaded.GetFreeName(new string('x', 60), null).Length == ResearchPlan.MaximumNameLength, "Wrong name");
			loaded.Delete(loaded.Plans[0]);
			Expect(loaded.Plans.Count == 0 && loaded.Followed.Count == 0, "Not deleted");

			// Names that don't exist are ignored, and a damaged file is kept
			Expect(new ResearchPlan { Goals = { "Alphabet", "Telepathy", "NewFutureTechnology", "Alphabet" } }.GetGoals().Count == 1, "Wrong goals");
			string path = Path.Combine(WorkFolder, "Plans.json");
			File.WriteAllText(path, "{ \"Plans\": [ ");
			Expect(ResearchPlans.Load().Plans.Count == 0 && File.Exists(path + ".damaged"), "The damaged file is lost");
			File.Delete(path);
			File.Delete(path + ".damaged");
		}

		private static void TestScience(EditorFile save)
		{
			EditorDocument document = EditorDocument.Open(save);
			int playerID = document.HumanPlayerID;

			document.SetTaxes(playerID, 10, 0);
			int none = document.CalculateScience(playerID);
			document.SetTaxes(playerID, 0, 10);
			int all = document.CalculateScience(playerID);

			Console.WriteLine($"         {none} science without a rate, {all} with 100%");
			Expect(all > none && all > 0, "The science doesn't depend on the rate");
		}

		/// <summary>
		/// Plays a game and always chooses the next advance of the plan
		/// </summary>
		private static void TestFollowPlan()
		{
			Scenario scenario = Scenario.All.First(item => item.Name == "Rome and Carthage");
			EditorDocument document = scenario.Create(GetPlayers(scenario.Nations[0].NationalityID), 2);
			int playerID = document.HumanPlayerID;

			// So it's fast enough for a test
			document.SetTaxes(playerID, 0, 10);
			document.SetAllTechnologies(playerID, false);

			OpenCiv1.UI.EditBox.AcceptDefault = true;
			OpenCiv1Game game = new(null!) { StartupGame = document.CreateStartupGame() };
			game.GlobalPreferences.Debug.FastMode = true;
			Exception? error = null;
			Thread thread = new(() =>
			{
				try { game.Start(); }
				catch (Exception e) { error = e; }
			}, 16 * 1024 * 1024) { IsBackground = true };
			thread.Start();

			ResearchPlans plans = new();
			ResearchPlan plan = new() { Name = "Republic" };
			plan.SetGoals(new[] { (int)TechnologyAdvanceEnum.TheRepublic, (int)TechnologyAdvanceEnum.Monarchy });
			plans.Plans.Add(plan);
			plans.Followed["test"] = plan.Name;

			int[] keys = { 0x20, 0xd, 0x20, 0x1b, 0x20 };
			int[]? answered = null;
			List<int> chosen = new();
			List<int> science = new();
			List<string> estimates = new();
			int chosenTurn = 0, expectedTurn = 0;
			DateTime end = DateTime.Now.AddSeconds(40);

			for (int i = 0; DateTime.Now < end && error == null && chosen.Count < 6; i++)
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					if (game.ResearchChoices is int[] choices)
					{
						if (choices != answered)
						{
							ResearchState state = ResearchState.FromGame(game, game.GameData.HumanPlayerID);
							int next = plans.GetNext("test", state);

							if (chosen.Count > 0)
							{
								Expect(ResearchTree.Contains(state.Known, chosen[^1]), $"{chosen[^1]} was chosen, but isn't known");
								estimates.Add($"{((expectedTurn > 0) ? expectedTurn - chosenTurn : "?")}/{state.Turn - chosenTurn}");
							}

							// The first menu appears when only some of the cities have worked
							Expect(chosen.Count > 0 || state.Science == 0, "An incomplete turn is used for the estimate");
							List<ResearchStep> path = ResearchPlanner.CreatePath(state, plan.GetGoals());
							Expect(next != -1 && choices.Contains(next), $"The game doesn't offer the next advance {next}");
							chosen.Add(next);
							science.Add(state.Science);
							chosenTurn = state.Turn;
							expectedTurn = path[0].Turn;
							answered = choices;
							game.ResearchSelection = next;
						}

						if (game.Keys.Count == 0)
						{
							game.Keys.Enqueue(0xd);
						}
					}
					else if (game.Keys.Count == 0)
					{
						game.Keys.Enqueue(keys[i % keys.Length]);
					}
				}

				Thread.Sleep(1);
			}

			game.OnApplicationExit();
			thread.Join(5000);
			Expect(error == null || error is ApplicationExitException, $"The game crashed: {error}");
			Console.WriteLine($"         {string.Join(", ", chosen.Select(ResearchTree.Instance.GetName))}; science {string.Join(" ", science)}; turns estimated/needed {string.Join(" ", estimates)}");
			Expect(chosen.Count >= 4, $"Only {chosen.Count} advances were chosen");
		}
	}
}
