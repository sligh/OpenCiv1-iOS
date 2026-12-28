using Avalonia.Controls;
using OpenCiv1.Enhancements;

namespace OpenCiv1.UI
{
	/// <summary>
	/// The house rules, on every page where a game can be started
	/// </summary>
	public static class RulesControls
	{
		/// <param name="changed">The rules were changed and the page should be shown again</param>
		/// <param name="people">Several people play this game</param>
		public static IEnumerable<Control> Create(GameRules rules, Action changed, bool people = false)
		{
#if EXPANDED
			yield return EditorUi.Select("Length of the game", new[] { (GameLength.Short, "Short, 325 turns"), (GameLength.Standard, "Standard, 650 turns"), (GameLength.Long, "Long, 975 turns") }, rules.Length, value => { rules.Length = value; changed(); });
#endif
			yield return EditorUi.Select("Nuclear weapons", new[] { (false, "Original"), (true, "Not in this game") }, rules.NoNuclearWeapons, value => { rules.NoNuclearWeapons = value; changed(); });
			yield return EditorUi.Select("End of the game", GameRules.TurnLimits.Select(turns => (turns, (turns == 0) ? "Original" : $"After {turns} turns")).ToList(), rules.TurnLimit, value => { rules.TurnLimit = value; changed(); });
			yield return EditorUi.Select("Peaceful start", GameRules.PeaceLengths.Select(turns => (turns, (turns == 0) ? "Original" : $"No attacks for {turns} turns")).ToList(), rules.PeaceTurns, value => { rules.PeaceTurns = value; changed(); });
			yield return EditorUi.Select("Computer players", new[] { (false, "Original"), (true, "Stronger") }, rules.SmartOpponents, value => { rules.SmartOpponents = value; changed(); });

			if (people)
			{
				yield return EditorUi.Select("Teams", new[] { (TeamRule.None, "Everybody alone"), (TeamRule.Together, "Together against the computer"), (TeamRule.TwoTeams, "Two teams") }, rules.Teams, value => { rules.Teams = value; changed(); });

				if (rules.Teams != TeamRule.None)
				{
					yield return EditorUi.Text(((rules.Teams == TeamRule.TwoTeams) ? "The first and the third player are a team, the second and the fourth, and so on. " : "") +
						"Allies can't attack each other, see the same parts of the world, have embassies, and win together.");
				}
			}
		}

		public static string Describe(GameRules rules) => rules.IsOriginal() ? "The original rules." : $"House rules: {string.Join(", ", rules.Describe())}.";
	}
}
