using OpenCiv1.Enhancements;
using OpenCiv1.Graphics;
using IRB.RNG;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenCiv1.Multiplayer
{
	/// <summary>
	/// A civilization that is, or was, controlled by a person
	/// </summary>
	public class MultiplayerSeat
	{
		public int PlayerID;
		public string Name = "";
		public string Nation = "";

		/// <summary>False after the civilization was destroyed, or was given to the computer</summary>
		public bool IsHuman = true;
	}

	/// <summary>
	/// The part of a multiplayer game that can be shown without loading the game
	/// </summary>
	public class MultiplayerInfo
	{
		public string Name = "";
		public int Turn = 0;
		public int Year = 0;

		/// <summary>The player whose turn it is</summary>
		public int CurrentPlayerID = 0;
		public bool TurnStarted = false;
		public bool Finished = false;
		public string Result = "";
		public List<MultiplayerSeat> Seats = new();

		public MultiplayerSeat? GetSeat(int playerID) => this.Seats.Find(seat => seat.PlayerID == playerID);

		public MultiplayerSeat? CurrentSeat => GetSeat(this.CurrentPlayerID);
	}

	/// <summary>
	/// Something that happened while it wasn't the turn of the player
	/// </summary>
	public record MultiplayerReport(MenuBoxReportTypeEnum Style, string Text);

	public enum ProposalType
	{
		Peace,
		Embassies,
		Technology
	}

	/// <summary>
	/// An offer of a human player to another one
	/// </summary>
	public class MultiplayerProposal
	{
		public ProposalType Type;
		public int FromPlayerID;
		public int ToPlayerID;

		/// <summary>Offered technology, or -1</summary>
		public int OfferedTechnology = -1;
		/// <summary>Technology wanted in return, or -1</summary>
		public int WantedTechnology = -1;
		/// <summary>Coins wanted in return</summary>
		public int WantedCoins = 0;
	}

	/// <summary>
	/// Everything about a multiplayer game that isn't a part of the original saved game
	/// </summary>
	public enum MultiplayerMoveType
	{
		Move,
		Attack,
		City
	}

	/// <summary>
	/// Something a player saw while another one was playing
	/// </summary>
	public class MultiplayerMove
	{
		public MultiplayerMoveType Type;
		public int PlayerID;
		public int UnitID;
		public UnitTypeEnum UnitType = UnitTypeEnum.None;
		public GPoint From;
		public GPoint To;
		/// <summary>The defender, or the old owner of a city</summary>
		public int OtherPlayerID;
		public int OtherUnitID;
		public UnitTypeEnum OtherUnitType = UnitTypeEnum.None;
		/// <summary>The attacker has won</summary>
		public bool Won;
		public string Text = "";

		public void Write(BinaryWriter writer)
		{
			writer.Write((byte)this.Type);
			writer.Write((byte)this.PlayerID);
			writer.Write((byte)this.UnitID);
			writer.Write((sbyte)this.UnitType);
			writer.Write((byte)this.From.X);
			writer.Write((byte)this.From.Y);
			writer.Write((byte)this.To.X);
			writer.Write((byte)this.To.Y);
			writer.Write((byte)this.OtherPlayerID);
			writer.Write((byte)this.OtherUnitID);
			writer.Write((sbyte)this.OtherUnitType);
			writer.Write(this.Won);
			writer.Write(this.Text);
		}

		/// <summary>
		/// The data comes from another device, so nothing in it is trusted
		/// </summary>
		public static MultiplayerMove Read(BinaryReader reader)
		{
			MultiplayerMove move = new()
			{
				Type = (MultiplayerMoveType)MultiplayerState.CheckRange(reader.ReadByte(), 0, 2),
				PlayerID = MultiplayerState.CheckRange(reader.ReadByte(), 0, 7),
				UnitID = MultiplayerState.CheckRange(reader.ReadByte(), 0, 127),
				UnitType = (UnitTypeEnum)MultiplayerState.CheckRange(reader.ReadSByte(), -1, Limits.Units - 1),
				From = ReadPosition(reader),
				To = ReadPosition(reader),
				OtherPlayerID = MultiplayerState.CheckRange(reader.ReadByte(), 0, 7),
				OtherUnitID = MultiplayerState.CheckRange(reader.ReadByte(), 0, 127),
				OtherUnitType = (UnitTypeEnum)MultiplayerState.CheckRange(reader.ReadSByte(), -1, Limits.Units - 1),
				Won = reader.ReadBoolean(),
				Text = reader.ReadString()
			};

			if ((move.Type != MultiplayerMoveType.City && move.UnitType == UnitTypeEnum.None) ||
				(move.Type == MultiplayerMoveType.Attack && move.OtherUnitType == UnitTypeEnum.None))
				throw new InvalidDataException("The game is damaged.");

			return move;
		}

		private static GPoint ReadPosition(BinaryReader reader)
		{
			int x = MultiplayerState.CheckRange(reader.ReadByte(), 0, MultiplayerState.MapWidth - 1);

			return new GPoint(x, MultiplayerState.CheckRange(reader.ReadByte(), 0, MultiplayerState.MapHeight - 1));
		}

		public bool IsSame(MultiplayerMove other) => this.Type == other.Type && this.PlayerID == other.PlayerID && this.UnitID == other.UnitID &&
			this.UnitType == other.UnitType && this.From == other.From && this.To == other.To && this.OtherPlayerID == other.OtherPlayerID &&
			this.OtherUnitID == other.OtherUnitID && this.OtherUnitType == other.OtherUnitType && this.Won == other.Won && this.Text == other.Text;
	}

	/// <summary>
	/// Moves on their way to the players who wait with the game open
	/// </summary>
	public static class LiveMoves
	{
		public static byte[] Write(IEnumerable<(int PlayerID, MultiplayerMove Move)> moves)
		{
			MemoryStream stream = new();
			using BinaryWriter writer = new(stream, Encoding.UTF8);

			foreach ((int playerID, MultiplayerMove move) in moves)
			{
				writer.Write((byte)playerID);
				move.Write(writer);
			}

			return stream.ToArray();
		}

		/// <summary>
		/// Reads the moves this player could see. The data always ends with a complete move
		/// </summary>
		public static List<MultiplayerMove> Read(byte[] data, int playerID)
		{
			List<MultiplayerMove> moves = new();
			using MemoryStream stream = new(data, false);
			using BinaryReader reader = new(stream, Encoding.UTF8);

			while (stream.Position < stream.Length)
			{
				int witness = reader.ReadByte();
				MultiplayerMove move = MultiplayerMove.Read(reader);

				if (witness == playerID)
				{
					moves.Add(move);
				}
			}

			return moves;
		}
	}

	public class MultiplayerState
	{
		public const int MapWidth = 80;
		public const int MapHeight = 50;

		private static readonly byte[] fileID = Encoding.ASCII.GetBytes("OCIVMP01");
		// Older versions of the app don't know the rules, and must not play such a game
		private static readonly byte[] fileIDWithRules = Encoding.ASCII.GetBytes("OCIVMP02");
		private static readonly byte[] fileIDWithTeams = Encoding.ASCII.GetBytes("OCIVMP03");
		// The games of Civilization Expanded
		private static readonly byte[] fileIDExpanded = Encoding.ASCII.GetBytes("OCIVMP04");
		private const int MaximumFileSize = 4 * 1024 * 1024;
		private const int MaximumReports = 200;
		private const int MaximumMoves = 500;

		public readonly MultiplayerInfo Info = new();

		/// <summary>Terrain improvements known to each player, the game itself stores only one set</summary>
		public readonly byte[][] KnownImprovements = NewArrays<byte>(MapWidth * MapHeight);
		/// <summary>City sizes known to each player</summary>
		public readonly sbyte[][] KnownCitySizes = NewArrays<sbyte>(128);
		public readonly List<MultiplayerReport>[] Reports = NewLists<MultiplayerReport>();
		/// <summary>Leaders that want to talk to the player</summary>
		public readonly List<int>[] Meetings = NewLists<int>();
		/// <summary>Cities that need a decision of the player</summary>
		public readonly List<int>[] CitiesToVisit = NewLists<int>();
		public readonly List<MultiplayerProposal> Proposals = new();
		/// <summary>What each player saw since the own last turn</summary>
		public readonly List<MultiplayerMove>[] Moves = NewLists<MultiplayerMove>();

		private static T[][] NewArrays<T>(int length)
		{
			T[][] arrays = new T[8][];

			for (int i = 0; i < arrays.Length; i++)
			{
				arrays[i] = new T[length];
			}

			return arrays;
		}

		private static List<T>[] NewLists<T>()
		{
			List<T>[] lists = new List<T>[8];

			for (int i = 0; i < lists.Length; i++)
			{
				lists[i] = new();
			}

			return lists;
		}

		public void AddReport(int playerID, MenuBoxReportTypeEnum style, string text)
		{
			// The names of the original game can end with spaces
			text = Regex.Replace(text.Trim('\n', ' '), " +(?=[ .!:\\n]|$)", "");

			if (text.Length > 0 && this.Reports[playerID].Count < MaximumReports)
			{
				this.Reports[playerID].Add(new(style, text));
			}
		}

		public void AddMove(int playerID, MultiplayerMove move)
		{
			// The latest ones are the most interesting
			if (this.Moves[playerID].Count >= MaximumMoves)
			{
				this.Moves[playerID].RemoveAt(0);
			}

			this.Moves[playerID].Add(move);
		}

		/// <summary>
		/// Writes the state together with the game
		/// </summary>
		public byte[] Save(OpenCiv1Game game)
		{
			GameData data = game.GameData;
			MemoryStream stream = new();

			this.Info.Turn = data.TurnCount;
			this.Info.Year = data.Year;

			stream.Write(Limits.Expanded ? fileIDExpanded : (game.Rules.Teams != TeamRule.None) ? fileIDWithTeams : game.Rules.IsOriginal() ? fileID : fileIDWithRules);

			using (BinaryWriter writer = new(stream, Encoding.UTF8, true))
			{
				WriteInfo(writer);
			}

			using (GZipStream zip = new(stream, CompressionLevel.Optimal, true))
			using (BinaryWriter writer = new(zip, Encoding.UTF8))
			{
				MemoryStream saveStream = new();
				game.LoadAndSave.WriteGameData(saveStream);
				writer.Write((int)saveStream.Length);
				writer.Write(saveStream.ToArray());

				for (int y = 0; y < 200; y++)
				{
					for (int x = 0; x < 320; x++)
					{
						writer.Write(data.Map.GetPixel(x, y));
					}
				}

				// The next device continues with random numbers that depend on this one,
				// so opening the same turn again doesn't change what happens
				int seed = game.GameRNG.Next(int.MaxValue);
				writer.Write(seed);
				game.GameRNG = new MT19937(seed);

				writer.Write(game.Var_d2de);
				writer.Write(game.Var_8078);

				// The original saved game contains these values only for one human player
				foreach (Player player in data.Players)
				{
					writer.Write(player.ResearchTechnologyID);
					writer.Write(player.FutureTechnologyCount);
					writer.Write(player.SpaceshipSuccessRate);
					writer.Write(player.PalaceBuildCount);

					for (int i = 0; i < player.PalaceLevels.Length; i++)
					{
						writer.Write(player.PalaceLevels[i]);
						writer.Write(player.PalaceTypes[i]);
					}
				}

				for (int i = 0; i < 8; i++)
				{
					writer.Write(this.KnownImprovements[i]);

					foreach (sbyte size in this.KnownCitySizes[i])
					{
						writer.Write(size);
					}

					writer.Write(this.Reports[i].Count);

					foreach (MultiplayerReport report in this.Reports[i])
					{
						writer.Write((int)report.Style);
						writer.Write(report.Text);
					}

					WriteNumbers(writer, this.Meetings[i]);
					WriteNumbers(writer, this.CitiesToVisit[i]);
				}

				writer.Write(this.Proposals.Count);

				foreach (MultiplayerProposal proposal in this.Proposals)
				{
					writer.Write((int)proposal.Type);
					writer.Write(proposal.FromPlayerID);
					writer.Write(proposal.ToPlayerID);
					writer.Write(proposal.OfferedTechnology);
					writer.Write(proposal.WantedTechnology);
					writer.Write(proposal.WantedCoins);
				}

				// Older versions of the app don't read any further
				foreach (List<MultiplayerMove> moves in this.Moves)
				{
					writer.Write(moves.Count);

					foreach (MultiplayerMove move in moves)
					{
						move.Write(writer);
					}
				}
			}

			return stream.ToArray();
		}

		/// <summary>
		/// Reads only the information for a list of games
		/// </summary>
		public static MultiplayerInfo ReadInfo(byte[] file)
		{
			MultiplayerState state = new();

			using MemoryStream stream = new(file, false);
			state.ReadHeader(stream);

			return state.Info;
		}

		/// <summary>
		/// Reads the state and the game. The file can come from another device, so nothing in it is trusted
		/// </summary>
		public static MultiplayerState Load(OpenCiv1Game game, byte[] file)
		{
			GameData data = game.GameData;
			MultiplayerState state = new();

			using MemoryStream stream = new(file, false);
			state.ReadHeader(stream);

			using GZipStream zip = new(stream, CompressionMode.Decompress);
			MemoryStream content = new();
			byte[] buffer = new byte[65536];
			int count;

			while ((count = zip.Read(buffer, 0, buffer.Length)) > 0)
			{
				if (content.Length + count > MaximumFileSize)
					throw new InvalidDataException("The game is too large.");

				content.Write(buffer, 0, count);
			}

			content.Position = 0;

			using BinaryReader reader = new(content, Encoding.UTF8);

			byte[] save = ReadBytes(reader, CheckRange(reader.ReadInt32(), 1, MaximumFileSize));
			byte[] map = ReadBytes(reader, 320 * 200);

			game.MapManagement.CreateNewEmptyMap();

			for (int y = 0; y < 200; y++)
			{
				for (int x = 0; x < 320; x++)
				{
					data.Map.SetPixel(x, y, map[(y * 320) + x]);
				}
			}

			game.LoadAndSave.ReadGameData(new MemoryStream(save, false));
			game.LoadAndSave.ValidateLoadedGameData();

			game.GameRNG = new MT19937(reader.ReadInt32());

			game.Var_d2de = reader.ReadInt32();
			game.Var_8078 = reader.ReadInt32();

			foreach (Player player in data.Players)
			{
				player.ResearchTechnologyID = (short)CheckRange(reader.ReadInt16(), -1, Limits.AllTechnologies - 1);
				player.FutureTechnologyCount = reader.ReadInt16();
				player.SpaceshipSuccessRate = reader.ReadInt16();
				player.PalaceBuildCount = reader.ReadInt16();

				for (int i = 0; i < player.PalaceLevels.Length; i++)
				{
					player.PalaceLevels[i] = reader.ReadInt16();
					player.PalaceTypes[i] = reader.ReadInt16();
				}
			}

			for (int i = 0; i < 8; i++)
			{
				ReadBytes(reader, MapWidth * MapHeight).CopyTo(state.KnownImprovements[i], 0);

				for (int j = 0; j < data.Cities.Length; j++)
				{
					state.KnownCitySizes[i][j] = reader.ReadSByte();
				}

				int reportCount = CheckRange(reader.ReadInt32(), 0, MaximumReports);

				for (int j = 0; j < reportCount; j++)
				{
					state.Reports[i].Add(new((MenuBoxReportTypeEnum)CheckRange(reader.ReadInt32(), -1, 6), reader.ReadString()));
				}

				ReadNumbers(reader, state.Meetings[i], 1, 7);
				ReadNumbers(reader, state.CitiesToVisit[i], 0, 127);
			}

			int proposalCount = CheckRange(reader.ReadInt32(), 0, 1000);

			for (int i = 0; i < proposalCount; i++)
			{
				state.Proposals.Add(new()
				{
					Type = (ProposalType)CheckRange(reader.ReadInt32(), 0, 2),
					FromPlayerID = CheckRange(reader.ReadInt32(), 1, 7),
					ToPlayerID = CheckRange(reader.ReadInt32(), 1, 7),
					OfferedTechnology = CheckRange(reader.ReadInt32(), -1, Limits.AllTechnologies - 2),
					WantedTechnology = CheckRange(reader.ReadInt32(), -1, Limits.AllTechnologies - 2),
					WantedCoins = CheckRange(reader.ReadInt32(), 0, 30000)
				});
			}

			// Games of older versions end here
			for (int i = 0; i < 8 && content.Position < content.Length; i++)
			{
				int moveCount = CheckRange(reader.ReadInt32(), 0, MaximumMoves);

				for (int j = 0; j < moveCount; j++)
				{
					state.Moves[i].Add(MultiplayerMove.Read(reader));
				}
			}

			return state;
		}

		private void WriteInfo(BinaryWriter writer)
		{
			writer.Write(this.Info.Name);
			writer.Write(this.Info.Turn);
			writer.Write(this.Info.Year);
			writer.Write(this.Info.CurrentPlayerID);
			writer.Write(this.Info.TurnStarted);
			writer.Write(this.Info.Finished);
			writer.Write(this.Info.Result);
			writer.Write(this.Info.Seats.Count);

			foreach (MultiplayerSeat seat in this.Info.Seats)
			{
				writer.Write(seat.PlayerID);
				writer.Write(seat.Name);
				writer.Write(seat.Nation);
				writer.Write(seat.IsHuman);
			}
		}

		private void ReadHeader(Stream stream)
		{
			using BinaryReader reader = new(stream, Encoding.UTF8, true);

			byte[] id = reader.ReadBytes(fileID.Length);

			if (Limits.Expanded != id.AsSpan().SequenceEqual(fileIDExpanded))
				throw new InvalidDataException(Limits.Expanded ? "This is a game of the original Civilization." : SaveFormat.WrongGame);

			if (!Limits.Expanded && !id.AsSpan().SequenceEqual(fileID) && !id.AsSpan().SequenceEqual(fileIDWithRules) && !id.AsSpan().SequenceEqual(fileIDWithTeams))
				throw new InvalidDataException("This is not a multiplayer game of this version.");

			this.Info.Name = reader.ReadString();
			this.Info.Turn = reader.ReadInt32();
			this.Info.Year = reader.ReadInt32();
			this.Info.CurrentPlayerID = CheckRange(reader.ReadInt32(), 0, 7);
			this.Info.TurnStarted = reader.ReadBoolean();
			this.Info.Finished = reader.ReadBoolean();
			this.Info.Result = reader.ReadString();

			int seatCount = CheckRange(reader.ReadInt32(), 1, 7);

			for (int i = 0; i < seatCount; i++)
			{
				this.Info.Seats.Add(new()
				{
					PlayerID = CheckRange(reader.ReadInt32(), 1, 7),
					Name = reader.ReadString(),
					Nation = reader.ReadString(),
					IsHuman = reader.ReadBoolean()
				});
			}
		}

		internal static int CheckRange(int value, int minimum, int maximum) =>
			(value >= minimum && value <= maximum) ? value : throw new InvalidDataException("The game is damaged.");

		private static byte[] ReadBytes(BinaryReader reader, int count)
		{
			byte[] bytes = reader.ReadBytes(count);

			return (bytes.Length == count) ? bytes : throw new EndOfStreamException("The game is incomplete.");
		}

		private static void WriteNumbers(BinaryWriter writer, List<int> numbers)
		{
			writer.Write(numbers.Count);
			numbers.ForEach(writer.Write);
		}

		private static void ReadNumbers(BinaryReader reader, List<int> numbers, int minimum, int maximum)
		{
			int count = CheckRange(reader.ReadInt32(), 0, 128);

			for (int i = 0; i < count; i++)
			{
				numbers.Add(CheckRange(reader.ReadInt32(), minimum, maximum));
			}
		}
	}
}
