using OpenCiv1.Editor;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace OpenCiv1.Enhancements
{
	public enum TeamRule
	{
		None,
		/// <summary>All people against the computer</summary>
		Together,
		/// <summary>The first, third... player against the second, fourth...</summary>
		TwoTeams
	}

	/// <summary>
	/// How many turns the 6000 years take. Only Civilization Expanded has a choice
	/// </summary>
	public enum GameLength
	{
		Standard,
		/// <summary>Half as many turns, with twice as many years in each</summary>
		Short,
		/// <summary>Three turns in place of two</summary>
		Long
	}

	/// <summary>
	/// Changes of the original rules. They are chosen before a game starts, stored with it, and stay the same until it ends
	/// </summary>
	public class GameRules
	{
		public static readonly int[] TurnLimits = { 0, 50, 100, 150, 200, 300, 400 };
		public static readonly int[] PeaceLengths = { 0, 20, 40, 60, 100 };
		public const int MaximumTurns = 1000;

		/// <summary>Nobody can build the Manhattan Project or nuclear weapons</summary>
		public bool NoNuclearWeapons { get; set; }
		/// <summary>The game ends after this number of turns, 0 for the original end</summary>
		public int TurnLimit { get; set; }
		/// <summary>The civilizations can't attack each other in the first turns</summary>
		public int PeaceTurns { get; set; }
		/// <summary>The computer players defend and attack better, see <see cref="Enhancements.SmartOpponents"/></summary>
		public bool SmartOpponents { get; set; }
		/// <summary>People who win together, only in games with several people</summary>
		public TeamRule Teams { get; set; }
		/// <summary>Always the original one outside of Civilization Expanded</summary>
		public GameLength Length { get; set; }
#if EXPANDED
		/// <summary>A choice for new games on this device. A game stores the size of its world itself</summary>
		[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
		public bool LargeWorld { get; set; }
		/// <summary>Also only for new games. Null is the usual one: open in a large world, closed in one with the original size</summary>
		[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
		public bool? OpenPoles { get; set; }

		[JsonIgnore]
		public WorldInfo World => this.LargeWorld ? new(GameData.LargeWidth, GameData.LargeHeight, this.OpenPoles ?? true) :
			new(GameData.NormalWidth, GameData.NormalHeight, this.OpenPoles ?? false);
#endif
		/// <summary>The turn the game was started in, scenarios don't start with turn 0</summary>
		public int StartTurn { get; set; }

		public bool IsOriginal() => !this.NoNuclearWeapons && this.TurnLimit == 0 && this.PeaceTurns == 0 && !this.SmartOpponents && this.Length == GameLength.Standard && this.Teams == TeamRule.None;

		public GameRules StartAt(int turn) => IsOriginal() ? new() :
			new() { NoNuclearWeapons = this.NoNuclearWeapons, TurnLimit = this.TurnLimit, PeaceTurns = this.PeaceTurns, SmartOpponents = this.SmartOpponents, Length = this.Length, Teams = this.Teams, StartTurn = turn };

		/// <param name="index">The position in the list of people, or -1 for the computer</param>
		/// <returns>1 or 2, or 0 without a team</returns>
		public int GetTeam(int index) => (index < 0) ? 0 : this.Teams switch
		{
			TeamRule.Together => 1,
			TeamRule.TwoTeams => 1 + (index % 2),
			_ => 0
		};

		/// <summary>The first turn that isn't played any more, or -1</summary>
		public int GetEndTurn() => (this.TurnLimit > 0) ? this.StartTurn + this.TurnLimit : -1;

		public int GetPeaceTurnsLeft(int turn) => (this.PeaceTurns > 0) ? Math.Max(0, this.StartTurn + this.PeaceTurns - turn) : 0;

		/// <summary>The turn of the original game with the same year</summary>
		public int GetOriginalTurn(int turn) => this.Length switch
		{
			GameLength.Short => (turn <= this.StartTurn) ? turn : this.StartTurn + ((turn - this.StartTurn) * 2),
			GameLength.Long => (turn <= this.StartTurn) ? turn : this.StartTurn + (((turn - this.StartTurn) * 2) / 3),
			_ => turn
		};

		/// <summary>
		/// How far the leading civilization is ahead of its time. After 1 AD this makes all advances more expensive
		/// </summary>
		public int GetResearchLead(int technologyCount, int turn) =>
			((technologyCount * Limits.OriginalTechnologies) / Limits.Technologies) - (GetOriginalTurn(turn) / 9);

		/// <summary>
		/// The points for the next advance. Civilization Expanded has a quarter more advances in the same time
		/// </summary>
		public int AdjustResearchCost(int cost)
		{
#if EXPANDED
			return Math.Max(1, (cost * ExpandedRules.ResearchPercent[(int)this.Length]) / 100);
#else
			return cost;
#endif
		}

		/// <summary>
		/// The barbarians don't keep the peace
		/// </summary>
		public bool IsPeace(int turn, int playerID, int otherPlayerID) => playerID != otherPlayerID && playerID > 0 && otherPlayerID > 0 && GetPeaceTurnsLeft(turn) > 0;

		public IEnumerable<string> Describe()
		{
			if (this.Length == GameLength.Short) yield return "a short game";
			if (this.Length == GameLength.Long) yield return "a long game";
			if (this.NoNuclearWeapons) yield return "no nuclear weapons";
			if (this.TurnLimit > 0) yield return $"{this.TurnLimit} turns";
			if (this.PeaceTurns > 0) yield return $"peace for {this.PeaceTurns} turns";
			if (this.SmartOpponents) yield return "stronger computer players";
			if (this.Teams == TeamRule.Together) yield return "the people play together against the computer";
			if (this.Teams == TeamRule.TwoTeams) yield return "two teams";
		}

		#region Online games
		private static readonly Regex nameSuffix = new(@"^(.*) \[X?(N)?(?:T([0-9]{1,4}))?(?:P([0-9]{1,4}))?(S)?(?:G([12]))?(?:L([12]))?\]$", RegexOptions.CultureInvariant);

		/// <summary>The server only takes this many characters</summary>
		private const int MaximumNameLength = 60;

		/// <summary>
		/// The server only knows the name of the map, so everybody who joins learns the rules from it
		/// </summary>
		public string AddTo(string mapName)
		{
			if (IsOriginal() && !Limits.Expanded)
				return mapName;

			string suffix = $" [{(Limits.Expanded ? "X" : "")}{(this.NoNuclearWeapons ? "N" : "")}{(this.TurnLimit > 0 ? $"T{this.TurnLimit}" : "")}{(this.PeaceTurns > 0 ? $"P{this.PeaceTurns}" : "")}{(this.SmartOpponents ? "S" : "")}{(this.Teams != TeamRule.None ? $"G{(int)this.Teams}" : "")}{(this.Length != GameLength.Standard ? $"L{(int)this.Length}" : "")}]";

			return mapName.Substring(0, Math.Min(mapName.Length, MaximumNameLength - suffix.Length)) + suffix;
		}

		/// <summary>True if this is the name from a game of Civilization Expanded</summary>
		public static bool IsExpanded(string text) => nameSuffix.IsMatch(text) && text.LastIndexOf(" [X") == text.LastIndexOf(" [");

		public static (string MapName, GameRules Rules) Split(string text)
		{
			Match match = nameSuffix.Match(text);

			// A map of a player could be called 'Island []'
			if (!match.Success || (!IsExpanded(text) && !match.Groups[2].Success && !match.Groups[3].Success && !match.Groups[4].Success && !match.Groups[5].Success && !match.Groups[6].Success && !match.Groups[7].Success))
				return (text, new());

			return (match.Groups[1].Value, new GameRules
			{
				NoNuclearWeapons = match.Groups[2].Success,
				TurnLimit = match.Groups[3].Success ? int.Parse(match.Groups[3].Value) : 0,
				PeaceTurns = match.Groups[4].Success ? int.Parse(match.Groups[4].Value) : 0,
				SmartOpponents = match.Groups[5].Success,
				Teams = match.Groups[6].Success ? (TeamRule)int.Parse(match.Groups[6].Value) : TeamRule.None,
				Length = match.Groups[7].Success ? (GameLength)int.Parse(match.Groups[7].Value) : GameLength.Standard
			});
		}
		#endregion

		/// <summary>
		/// The rules can come from another device
		/// </summary>
		public void Validate()
		{
			if (this.TurnLimit is < 0 or > MaximumTurns || this.PeaceTurns is < 0 or > MaximumTurns || this.StartTurn is < 0 or > short.MaxValue || !Enum.IsDefined(this.Teams) || !Enum.IsDefined(this.Length))
				throw new InvalidDataException("The rules of the game are damaged.");
		}

		#region The rules for new games on this device
		private static string FilePath => Path.Combine(OpenCiv1Game.MainPath, "Rules.json");

		public static GameRules LoadForNewGames()
		{
			try
			{
				if (File.Exists(FilePath) && JsonSerializer.Deserialize<GameRules>(File.ReadAllText(FilePath)) is GameRules rules)
				{
					rules.Validate();
					return rules;
				}
			}
			catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or InvalidDataException)
			{
				Console.WriteLine($"{FilePath}: {e.Message}");
			}

			return new();
		}

		public void SaveForNewGames() => EditorFiles.Replace(FilePath, path => File.WriteAllText(path, JsonSerializer.Serialize(this)));
		#endregion
	}
}
