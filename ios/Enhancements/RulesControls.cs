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
		public static IEnumerable<Control> Create(GameRules rules, Action changed)
		{
			yield return EditorUi.Select("Nuclear weapons", new[] { (false, "Original"), (true, "Not in this game") }, rules.NoNuclearWeapons, value => { rules.NoNuclearWeapons = value; changed(); });
			yield return EditorUi.Select("End of the game", GameRules.TurnLimits.Select(turns => (turns, (turns == 0) ? "Original" : $"After {turns} turns")).ToList(), rules.TurnLimit, value => { rules.TurnLimit = value; changed(); });
			yield return EditorUi.Select("Peaceful start", GameRules.PeaceLengths.Select(turns => (turns, (turns == 0) ? "Original" : $"No attacks for {turns} turns")).ToList(), rules.PeaceTurns, value => { rules.PeaceTurns = value; changed(); });
			yield return EditorUi.Select("Computer players", new[] { (false, "Original"), (true, "Stronger") }, rules.SmartOpponents, value => { rules.SmartOpponents = value; changed(); });
		}

		public static string Describe(GameRules rules) => rules.IsOriginal() ? "The original rules." : $"House rules: {string.Join(", ", rules.Describe())}.";
	}
}
