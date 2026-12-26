using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace OpenCiv1.Enhancements
{
	/// <summary>
	/// What the format of the original game has no room for. It's added after the end of a saved game, where the original doesn't read any more.
	/// A game without enhancements doesn't have it, and its file is the same as before
	/// </summary>
	public class SaveExtension
	{
		private static readonly byte[] fileID = Encoding.ASCII.GetBytes("OCIVEXT1");
		private const int CurrentVersion = 1;
		public const int MaximumLength = 256 * 1024;

		/// <summary>Files with a higher number need a newer app</summary>
		public int Version { get; set; } = CurrentVersion;
		public GameRules? Rules { get; set; }
		public List<BuildQueue>? Queues { get; set; }
		/// <summary>Automatic settlers, the number of the player times 128 plus the one of the unit</summary>
		public List<int>? Settlers { get; set; }
		public Mission? Mission { get; set; }

		public static void Write(Stream stream, OpenCiv1Game game)
		{
			List<BuildQueue> queues = game.BuildQueues.GetAll();

			List<int> settlers = game.AutoSettlers.GetAll();

			if (game.Rules.IsOriginal() && queues.Count == 0 && settlers.Count == 0 && game.Mission == null)
				return;

			byte[] data = JsonSerializer.SerializeToUtf8Bytes(new SaveExtension { Rules = game.Rules.IsOriginal() ? null : game.Rules, Queues = (queues.Count == 0) ? null : queues, Settlers = (settlers.Count == 0) ? null : settlers, Mission = game.Mission });
			byte[] length = new byte[4];

			BinaryPrimitives.WriteInt32LittleEndian(length, data.Length);
			stream.Write(fileID);
			stream.Write(length);
			stream.Write(data);
		}

		public static void Read(Stream stream, OpenCiv1Game game)
		{
			byte[] buffer = new byte[MaximumLength + 1];
			int length = stream.ReadAtLeast(buffer, buffer.Length, false);
			SaveExtension? extension = Parse(buffer.AsSpan(0, length));

			game.Rules = extension?.Rules ?? new();
			game.BuildQueues.SetAll(extension?.Queues);
			game.AutoSettlers.SetAll(extension?.Settlers);
			game.Mission = extension?.Mission;
		}

		/// <summary>
		/// Checks the part of a file after the original saved game
		/// </summary>
		public static bool IsValid(ReadOnlySpan<byte> data)
		{
			try
			{
				Parse(data);
				return true;
			}
			catch (InvalidDataException)
			{
				return false;
			}
		}

		private static SaveExtension? Parse(ReadOnlySpan<byte> data)
		{
			// Other programs could have added something of their own
			if (data.Length < fileID.Length + 4 || !data.StartsWith(fileID))
				return null;

			int length = BinaryPrimitives.ReadInt32LittleEndian(data[fileID.Length..]);

			if (length < 0 || length != data.Length - fileID.Length - 4)
				throw new InvalidDataException("The rules of the game are damaged.");

			SaveExtension extension;

			try
			{
				extension = JsonSerializer.Deserialize<SaveExtension>(data[(fileID.Length + 4)..]) ?? throw new InvalidDataException("The rules of the game are damaged.");
			}
			catch (JsonException)
			{
				throw new InvalidDataException("The rules of the game are damaged.");
			}

			// Without its rules the game would be a different one
			if (extension.Version > CurrentVersion)
				throw new InvalidDataException("This game needs a newer version of the app.");

			extension.Rules?.Validate();
			extension.Mission?.Validate();

			return extension;
		}
	}
}
