using OpenCiv1.Editor;
using System.Text.Json;

namespace OpenCiv1.Research
{
	/// <summary>
	/// The goals of a player. The way to them depends on the game, so it isn't stored
	/// </summary>
	public class ResearchPlan
	{
		public const int MaximumNameLength = 40;

		public string Name { get; set; } = "";

		/// <summary>The names from TechnologyAdvanceEnum, the most important one first</summary>
		public List<string> Goals { get; set; } = new();

		public List<int> GetGoals() => this.Goals.Select(name => Enum.TryParse(name, out TechnologyAdvanceEnum technology) ? (int)technology : -1)
			.Where(technology => technology is >= 0 and < ResearchTree.Count).Distinct().ToList();

		public void SetGoals(IEnumerable<int> goals) => this.Goals = goals.Select(goal => ((TechnologyAdvanceEnum)goal).ToString()).ToList();
	}

	/// <summary>
	/// The saved plans, and which one is followed in which game
	/// </summary>
	public class ResearchPlans
	{
		public List<ResearchPlan> Plans { get; set; } = new();

		/// <summary>The name of the plan for each game</summary>
		public Dictionary<string, string> Followed { get; set; } = new();

		private static string FilePath => Path.Combine(OpenCiv1Game.MainPath, "Plans.json");

		public static ResearchPlans Load()
		{
			try
			{
				if (File.Exists(FilePath))
				{
					ResearchPlans plans = JsonSerializer.Deserialize<ResearchPlans>(File.ReadAllText(FilePath)) ?? new ResearchPlans();

					plans.Plans = (plans.Plans ?? new()).Where(plan => plan is { Name: not null, Goals: not null }).ToList();
					plans.Followed ??= new();

					return plans;
				}
			}
			catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
			{
				Console.WriteLine($"{FilePath}: {e.Message}");

				// Saving a plan would replace the file
				try
				{
					File.Copy(FilePath, FilePath + ".damaged", true);
				}
				catch (Exception e1) when (e1 is IOException or UnauthorizedAccessException) { }
			}

			return new ResearchPlans();
		}

		public void Save() => EditorFiles.Replace(FilePath, path => File.WriteAllText(path, JsonSerializer.Serialize(this)));

		public ResearchPlan? Find(string name) => this.Plans.FirstOrDefault(plan => string.Equals(plan.Name, name, StringComparison.OrdinalIgnoreCase));

		public ResearchPlan? GetFollowed(string game) => this.Followed.TryGetValue(game, out string? name) ? Find(name) : null;

		/// <summary>The name with a number if there is already another plan with this name</summary>
		public string GetFreeName(string name, ResearchPlan? plan)
		{
			name = name.Trim();
			name = (name.Length > ResearchPlan.MaximumNameLength) ? name[..ResearchPlan.MaximumNameLength].Trim() : name;
			string free = name;

			for (int i = 2; Find(free) is ResearchPlan other && other != plan; i++)
			{
				string number = $" {i}";
				free = name[..Math.Min(name.Length, ResearchPlan.MaximumNameLength - number.Length)] + number;
			}

			return free;
		}

		public void Rename(ResearchPlan plan, string name)
		{
			string oldName = plan.Name;

			plan.Name = GetFreeName(name, plan);

			foreach (string game in this.Followed.Where(item => item.Value == oldName).Select(item => item.Key).ToArray())
			{
				this.Followed[game] = plan.Name;
			}
		}

		public void Delete(ResearchPlan plan)
		{
			this.Plans.Remove(plan);

			foreach (string game in this.Followed.Where(item => item.Value == plan.Name).Select(item => item.Key).ToArray())
			{
				this.Followed.Remove(game);
			}
		}

		/// <summary>
		/// The advance to choose now for the plan of this game
		/// </summary>
		/// <returns>-1 without a plan, or if the game doesn't offer anything from it</returns>
		public int GetNext(string game, ResearchState state)
		{
			ResearchStep? step = (GetFollowed(game) is ResearchPlan plan) ? ResearchPlanner.CreatePath(state, plan.GetGoals()).FirstOrDefault() : null;

			return (step == null || step.IsDetour) ? -1 : step.Technology;
		}
	}
}
