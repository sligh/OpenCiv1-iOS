using Avalonia.Controls;
using OpenCiv1.Enhancements;

namespace OpenCiv1.UI
{
	/// <summary>
	/// The part of the enhancements page with all finished games
	/// </summary>
	public static class StatisticsControls
	{
		private static readonly string[] difficulties = { "Chieftain", "Warlord", "Prince", "King", "Emperor" };

		public static IEnumerable<Control> Create(IReadOnlyList<FinishedGame> games, Action<string> showFilm)
		{
			if (games.Count == 0)
			{
				yield return EditorUi.Text("No game has ended yet. From now on every game you finish is counted.");
				yield break;
			}

			FinishedGame best = games.MaxBy(game => game.Rating)!;
			int victories = games.Count(game => game.IsVictory);
			string favorite = games.GroupBy(game => game.Nation).OrderByDescending(group => group.Count()).First().Key;

			yield return EditorUi.Text($"{games.Count} game{(games.Count == 1 ? "" : "s")}, {victories} won. Best rating {best.Rating}% with the {best.Nation}. " +
				$"Most played: {favorite}. {games.Sum(game => game.Turns)} turns in all.");

			foreach (FinishedGame game in games.OrderByDescending(game => game.Rating).ThenByDescending(game => game.Time).Take(50))
			{
				string difficulty = difficulties[Math.Clamp(game.Difficulty, 0, difficulties.Length - 1)];

				yield return EditorUi.Text($"{game.Rating}%   {game.Player}, {difficulty} of the {game.Nation}\n{Describe(game.Result)} in {game.YearText}, {game.Cities} cities, " +
					$"{game.Wonders} wonders, {game.Advances} advances{(game.HouseRules ? ", house rules" : "")}, {game.Time:d}");

				if (EnhancementSettings.IsOn(Enhancement.Films) && MapFilm.Exists(game.Film))
				{
					yield return EditorUi.Row(EditorUi.Button($"Film of {game.Player}", () => showFilm(game.Film!)));
				}
			}
		}

		private static string Describe(string result) => result switch
		{
			nameof(GameResult.Conquest) => "Conquered the world",
			nameof(GameResult.Spaceship) => "Reached Alpha Centauri",
			nameof(GameResult.OtherSpaceship) => "Another nation reached Alpha Centauri",
			nameof(GameResult.TimeOver) => "Time was over",
			nameof(GameResult.Retired) => "Retired",
			nameof(GameResult.Destroyed) => "Destroyed",
			_ => "Ended"
		};
	}
}
