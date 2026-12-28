using OpenCiv1.Enhancements;

namespace OpenCiv1.Research
{
	/// <summary>
	/// What a player knows at the moment
	/// </summary>
	public class ResearchState
	{
		public UInt128 Known = 0;

		/// <summary>The number the game uses for the costs. It isn't always the number of known advances, a new game begins with 1</summary>
		public int Count = 1;

		/// <summary>-1 if the player has to choose</summary>
		public int Researching = -1;
		public int Progress = 0;
		public int Difficulty = 0;
		public int Turn = 1;

		/// <summary>Advances get more expensive after 1 AD if one civilization is far ahead</summary>
		public int ExtraCost = 0;

		/// <summary>The length of the game changes the costs</summary>
		public GameRules Rules = new();

		/// <summary>0 if it isn't known</summary>
		public int Science = 0;

		/// <summary>Advances that any civilization has discovered</summary>
		public UInt128 Discovered = 0;

		public static ResearchState FromGame(OpenCiv1Game game, int playerID)
		{
			GameData data = game.GameData;
			Player player = data.Players[playerID];
			ResearchState state = new()
			{
				Count = player.DiscoveredTechnologyCount,
				Researching = (player.ResearchTechnologyID is >= 0 and < ResearchTree.Count) ? player.ResearchTechnologyID : -1,
				Progress = player.ResearchProgress,
				Difficulty = data.DifficultyLevel,
				Turn = data.TurnCount,
				ExtraCost = game.Var_d2de,
				Rules = game.Rules,
				Science = game.GetSciencePerTurn(playerID)
			};

			for (int i = 0; i < ResearchTree.Count; i++)
			{
				if (game.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, (TechnologyAdvanceEnum)i))
				{
					state.Known |= ResearchTree.Bit(i);
				}

				if ((data.TechnologyFirstDiscoveredBy[i] & 7) != 0)
				{
					state.Discovered |= ResearchTree.Bit(i);
				}
			}

			return state;
		}

		/// <summary>The same with some more advances</summary>
		public ResearchState With(UInt128 technologies)
		{
			ResearchState state = (ResearchState)MemberwiseClone();
			int added = ResearchTree.List(technologies & ~this.Known).Count();

			state.Known |= technologies;
			state.Count += added;

			if (state.Researching != -1 && ResearchTree.Contains(state.Known, state.Researching))
			{
				state.Researching = -1;
			}

			return state;
		}
	}

	public class ResearchStep
	{
		public int Technology;
		public bool IsGoal = false;

		/// <summary>Not needed for a goal: it's already in research, or the game doesn't offer anything that is needed</summary>
		public bool IsDetour = false;

		public int Cost = 0;

		/// <summary>When it's finished, or -1 if the science isn't known</summary>
		public int Turn = -1;
	}

	/// <summary>
	/// Finds the order of the advances. The price depends only on how many a player already has, so the smallest set of
	/// advances is always the quickest. The order decides which goal comes first, and it has to work around the
	/// advances which the game leaves out when it asks for the next one
	/// </summary>
	public static class ResearchPlanner
	{
		private const int ChristianEraTurn = 200;
		private const int MaximumTurn = 2000;

		private static ResearchTree Tree => ResearchTree.Instance;

		/// <summary>
		/// The advances the game offers, see GameEngine.F0_1ade_1584_SelectNextResearchField
		/// </summary>
		public static List<int> GetChoices(UInt128 known, int count, int difficulty)
		{
			List<int> choices = new();

			for (int i = 0; i < ResearchTree.Count; i++)
			{
				if (Tree.IsAvailable(known, i) && (choices.Count <= 1 || (i - count) % 3 != 0 || difficulty == 0))
				{
					choices.Add(i);
				}
			}

			return choices;
		}

		/// <summary>
		/// The points needed for the next advance, see CityWorker.F0_1d12_0045_ProcessCityState
		/// </summary>
		public static int GetCost(int count, int difficulty, int extraCost, int turn, GameRules? rules = null)
		{
			rules ??= new GameRules();

			return ((rules.GetOriginalTurn(turn) < ChristianEraTurn) ? 1 : 2) * (rules.AdjustResearchCost(count * Math.Max((difficulty * 2) + 6 + extraCost, 11 - count)) + 1);
		}

		/// <summary>
		/// Everything the goals need and the player doesn't know. A known advance needs nothing more, a player can get it
		/// from another civilization without the ones before it
		/// </summary>
		public static UInt128 GetMissing(ResearchState state, IEnumerable<int> goals)
		{
			UInt128 missing = 0;

			void Add(int technology)
			{
				if (ResearchTree.Contains(state.Known | missing, technology))
					return;

				missing |= ResearchTree.Bit(technology);

				foreach (int required in Tree.GetRequired(technology))
				{
					Add(required);
				}
			}

			foreach (int goal in goals)
			{
				Add(goal);
			}

			return missing;
		}

		/// <param name="goals">The most important one first</param>
		public static List<ResearchStep> CreatePath(ResearchState state, IReadOnlyList<int> goals)
		{
			List<ResearchStep> path = new();
			UInt128 missing = GetMissing(state, goals);

			if (missing == 0)
				return path;

			List<int> order = new();
			UInt128 known = state.Known;
			int count = state.Count;

			// The research can't be changed before it's finished
			if (state.Researching != -1)
			{
				order.Add(state.Researching);
				known |= ResearchTree.Bit(state.Researching);
				count++;
			}

			UInt128[] needed = goals.Select(goal => GetMissing(state, new[] { goal })).ToArray();
			int start = order.Count;

			// As few advances as possible which aren't needed. The last attempt always finds a way
			foreach (int detours in new[] { 0, 1, 2, 3, ResearchTree.Count })
			{
				HashSet<UInt128> failed = new();
				int attempts = (detours == ResearchTree.Count) ? int.MaxValue : 20000;

				order.RemoveRange(start, order.Count - start);

				if (FindOrder(known, count, state.Difficulty, missing, needed, detours, order, failed, ref attempts))
					break;
			}

			foreach (int technology in order)
			{
				path.Add(new ResearchStep { Technology = technology, IsGoal = goals.Contains(technology), IsDetour = !ResearchTree.Contains(missing, technology) });
			}

			AddTurns(state, path);

			return path;
		}

		private static bool FindOrder(UInt128 known, int count, int difficulty, UInt128 missing, UInt128[] needed, int detours, List<int> order, HashSet<UInt128> failed, ref int attempts)
		{
			if ((missing & ~known) == 0)
				return true;

			// The number of detours follows from the known advances, so these are enough to recognize a situation
			if (attempts-- <= 0 || failed.Contains(known))
				return false;

			List<int> choices = GetChoices(known, count, difficulty);
			IEnumerable<int> candidates = needed.SelectMany(set => choices.Where(choice => ResearchTree.Contains(set & missing, choice)).OrderBy(choice => Tree.Columns[choice])).Distinct();

			if (detours > 0)
			{
				candidates = candidates.Concat(choices.Where(choice => !ResearchTree.Contains(missing, choice)).OrderBy(choice => Tree.Columns[choice]));
			}

			foreach (int choice in candidates)
			{
				bool detour = !ResearchTree.Contains(missing, choice);

				order.Add(choice);

				if (FindOrder(known | ResearchTree.Bit(choice), count + 1, difficulty, missing, needed, detours - (detour ? 1 : 0), order, failed, ref attempts))
					return true;

				order.RemoveAt(order.Count - 1);
			}

			failed.Add(known);

			return false;
		}

		/// <summary>
		/// Estimates when each step is finished if the science stays the same
		/// </summary>
		private static void AddTurns(ResearchState state, List<ResearchStep> path)
		{
			int turn = state.Turn;
			int count = state.Count;
			// Without a choice the game starts at 0 again
			int progress = (state.Researching == -1) ? 0 : state.Progress;

			foreach (ResearchStep step in path)
			{
				// It's twice as fast for a Chieftain if another civilization has it already
				int science = state.Science * ((state.Difficulty == 0 && ResearchTree.Contains(state.Discovered, step.Technology)) ? 2 : 1);

				step.Cost = GetCost(count, state.Difficulty, state.ExtraCost, turn, state.Rules);

				while (science > 0 && turn < MaximumTurn)
				{
					turn++;

					if (state.Rules.GetOriginalTurn(turn) >= ChristianEraTurn && state.Rules.GetOriginalTurn(turn - 1) < ChristianEraTurn)
					{
						progress *= 2;
					}

					progress += science;
					step.Cost = GetCost(count, state.Difficulty, state.ExtraCost, turn, state.Rules);

					if (progress >= step.Cost)
					{
						step.Turn = turn;
						break;
					}
				}

				progress = 0;
				count++;
			}
		}
	}
}
