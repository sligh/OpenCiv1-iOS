using OpenCiv1.Editor;
using OpenCiv1.Enhancements;
using OpenCiv1.Scenarios;
using System.Collections.Concurrent;

namespace OpenCiv1.Multiplayer
{
	public enum MultiplayerSaveType
	{
		/// <summary>The turn of a player on this device isn't finished</summary>
		Progress,
		/// <summary>What the player saw at the end of the turn, for looking at it while the others play</summary>
		LookBack,
		/// <summary>The turn of a player on another device begins, or the game is finished</summary>
		HandOver
	}

	public class MultiplayerPlayerSetup
	{
		/// <summary>1 to 7 or 9 to 15. The three lowest bits are the ID of the player, so they must be different for each player</summary>
		public int NationalityID;
		public string Name = "";
	}

	public class MultiplayerSetup
	{
		public string Name = "";
		public int DifficultyLevel = 1;
		/// <summary>People and computer players together, 2 to 7</summary>
		public int CivilizationCount = 5;
		public bool EarthMap = false;
		public CustomMap? Map = null;
		/// <summary>A prepared world instead of a new one</summary>
		public Scenario? Scenario = null;
		public List<MultiplayerPlayerSetup> Players = new();
		public GameRules Rules = new();
		/// <summary>After this time the others can let the computer play the turn of somebody, 0 without a limit. Only online</summary>
		public int TurnHours = 0;
	}

	/// <summary>
	/// Tells the engine to start or continue a multiplayer game, and gives the results back.
	/// Save is called on the game thread
	/// </summary>
	public class MultiplayerSession
	{
		/// <summary>A new game, or null to continue one</summary>
		public MultiplayerSetup? Setup = null;
		public byte[]? File = null;

		/// <summary>IDs of the players on this device, or null for all of them</summary>
		public HashSet<int>? LocalPlayers = null;

		/// <summary>Players that are replaced by the computer</summary>
		public HashSet<int> ReplacedPlayers = new();

		/// <summary>The computer plays one turn for this player, who took too long. Then the game goes to the next player</summary>
		public int SkippedPlayer = 0;

		/// <summary>Nothing is changed or saved</summary>
		public bool LookOnly = false;

		/// <summary>The player stays in the game after the turn, looks around and waits for the next one</summary>
		public bool StayOpen = false;

		/// <summary>The stored game this session belongs to</summary>
		public MultiplayerEntry? Entry = null;

		/// <summary>While waiting: the next turn has arrived, the player can begin it</summary>
		public volatile bool TurnReady = false;

		/// <summary>While waiting: the player wants to begin this turn now</summary>
		public volatile MultiplayerSession? Next = null;

		/// <summary>What the players on other devices could see just now</summary>
		public readonly ConcurrentQueue<(int PlayerID, MultiplayerMove Move)> OutgoingMoves = new();

		/// <summary>What the player on this device sees while waiting</summary>
		public readonly ConcurrentQueue<MultiplayerMove> IncomingMoves = new();

		/// <summary>The last time the player touched the map. The map isn't moved away then</summary>
		public long LastTouch = 0;

		public Action<byte[], MultiplayerInfo, MultiplayerSaveType> Save = (_, _, _) => { };

		public bool IsLocal(int playerID) => this.LocalPlayers == null || this.LocalPlayers.Contains(playerID);
	}
}
