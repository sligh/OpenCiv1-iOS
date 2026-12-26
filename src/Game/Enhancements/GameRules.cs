using OpenCiv1.Editor;
using System.Text.Json;

namespace OpenCiv1.Enhancements
{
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
		/// <summary>The turn the game was started in, scenarios don't start with turn 0</summary>
		public int StartTurn { get; set; }

		public bool IsOriginal() => !this.NoNuclearWeapons && this.TurnLimit == 0 && this.PeaceTurns == 0;

		public GameRules StartAt(int turn) => IsOriginal() ? new() :
			new() { NoNuclearWeapons = this.NoNuclearWeapons, TurnLimit = this.TurnLimit, PeaceTurns = this.PeaceTurns, StartTurn = turn };

		/// <summary>The first turn that isn't played any more, or -1</summary>
		public int GetEndTurn() => (this.TurnLimit > 0) ? this.StartTurn + this.TurnLimit : -1;

		public int GetPeaceTurnsLeft(int turn) => (this.PeaceTurns > 0) ? Math.Max(0, this.StartTurn + this.PeaceTurns - turn) : 0;

		/// <summary>
		/// The barbarians don't keep the peace
		/// </summary>
		public bool IsPeace(int turn, int playerID, int otherPlayerID) => playerID != otherPlayerID && playerID > 0 && otherPlayerID > 0 && GetPeaceTurnsLeft(turn) > 0;

		public IEnumerable<string> Describe()
		{
			if (this.NoNuclearWeapons) yield return "no nuclear weapons";
			if (this.TurnLimit > 0) yield return $"{this.TurnLimit} turns";
			if (this.PeaceTurns > 0) yield return $"peace for {this.PeaceTurns} turns";
		}

		/// <summary>
		/// The rules can come from another device
		/// </summary>
		public void Validate()
		{
			if (this.TurnLimit is < 0 or > MaximumTurns || this.PeaceTurns is < 0 or > MaximumTurns || this.StartTurn is < 0 or > short.MaxValue)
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
