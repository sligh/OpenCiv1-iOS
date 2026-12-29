using System.Text;

namespace OpenCiv1
{
	/// <summary>The size of a world, and whether it goes on behind its poles</summary>
	public readonly record struct WorldInfo(int Width, int Height, bool OpenPoles)
	{
		public static readonly WorldInfo Normal = new(GameData.NormalWidth, GameData.NormalHeight, false);

		public bool IsLarge => this.Width > GameData.NormalWidth;

#if EXPANDED
		public bool IsValid => (this.Width == GameData.NormalWidth && this.Height == GameData.NormalHeight) || (this.Width == GameData.LargeWidth && this.Height == GameData.LargeHeight);

		public int CityCount => this.IsLarge ? GameData.LargeCityCount : GameData.NormalCityCount;

		/// <summary>The bytes a saved game has more than one with the normal size: the size, the cities and what is known of the map</summary>
		public int AdditionalSaveLength => (this == Normal) ? 0 : 3 + ((this.CityCount - GameData.NormalCityCount) * City.SaveLength) + ((this.Width * this.Height) - (GameData.NormalWidth * GameData.NormalHeight));
#endif
	}

	/// <summary>
	/// The original game and Civilization Expanded have different numbers of units, buildings and advances, so their saved games
	/// can't be the same. The ones of Expanded start with a header. Expanded can also read the original ones
	/// </summary>
	public static class SaveFormat
	{
		private static readonly byte[] expandedHeader = Encoding.ASCII.GetBytes("OCIVEXP");
		private const int HeaderLength = 8;

		public const string WrongGame = "This is a game of Civilization Expanded.";

		public static bool IsExpanded(ReadOnlySpan<byte> start) => start.StartsWith(expandedHeader);

		/// <param name="world">The size of the world in this game</param>
		/// <returns>True for a game of Expanded, the stream is after the header then. Otherwise it stays where it was</returns>
		public static bool ReadHeader(Stream reader, out WorldInfo world)
		{
			long position = reader.Position;
			byte[] start = new byte[HeaderLength];
			int length = reader.ReadAtLeast(start, start.Length, false);

			world = WorldInfo.Normal;

			if (length == HeaderLength && IsExpanded(start))
			{
				if (!Limits.Expanded)
					throw new InvalidDataException(WrongGame);

#if EXPANDED
				switch ((char)start[^1])
				{
					case '1':
						return true;

					case '2':
						byte[] size = new byte[3];
						reader.ReadExactly(size);
						world = new(size[0], size[1], (size[2] & 1) != 0);

						if (!world.IsValid || size[2] > 1)
							throw new InvalidDataException("This game is damaged.");

						return true;

					default:
						throw new InvalidDataException("This game is from a newer version.");
				}
#endif
			}

			reader.Position = position;

			return false;
		}

#if EXPANDED
		/// <summary>
		/// A game with the size and the poles of the original has the first format, so nothing changes for it
		/// </summary>
		public static void WriteHeader(Stream writer, GameData data)
		{
			WorldInfo world = new(data.MapWidth, data.MapHeight, data.OpenPoles);

			writer.Write(expandedHeader);
			writer.WriteByte((byte)((world == WorldInfo.Normal) ? '1' : '2'));

			if (world != WorldInfo.Normal)
			{
				writer.WriteByte((byte)world.Width);
				writer.WriteByte((byte)world.Height);
				writer.WriteByte((byte)(world.OpenPoles ? 1 : 0));
			}
		}

		/// <summary>
		/// Continues an original game with the new rules. The places for the future technologies follow after the new advances now
		/// </summary>
		public static void ConvertOriginal(GameData data)
		{
			const int count = Limits.OriginalAllTechnologies - Limits.OriginalTechnologies;

			for (int i = count - 1; i >= 0; i--)
			{
				int from = Limits.OriginalTechnologies + i, to = Limits.Technologies + i;

				(data.TechnologyFirstDiscoveredBy[to], data.TechnologyFirstDiscoveredBy[from]) = (data.TechnologyFirstDiscoveredBy[from], (short)0);

				foreach (Player player in data.Players)
				{
					(player.TechnologyAcquiredFrom[to], player.TechnologyAcquiredFrom[from]) = (player.TechnologyAcquiredFrom[from], (short)-1);

					if ((player.DiscoveredTechnologyFlags[from / 16] & (1 << (from % 16))) != 0)
					{
						player.DiscoveredTechnologyFlags[from / 16] &= (ushort)~(1 << (from % 16));
						player.DiscoveredTechnologyFlags[to / 16] |= (ushort)(1 << (to % 16));
					}

					if (player.ResearchTechnologyID == from)
					{
						player.ResearchTechnologyID = (short)to;
					}
				}
			}

			for (int i = Limits.OriginalWonders + 1; i < data.WonderCityID.Length; i++)
			{
				data.WonderCityID[i] = -1;
			}

			foreach (Player player in data.Players)
			{
				for (int i = Limits.OriginalAllTechnologies; i < Limits.Technologies; i++)
				{
					player.TechnologyAcquiredFrom[i] = -1;
					data.TechnologyFirstDiscoveredBy[i] = 0;
				}
			}

			UnitDefinition[] latest = new GameData().Units;

			// They are followed by the new ones
			data.Units[(int)UnitTypeEnum.Fighter].CancelTechnology = latest[(int)UnitTypeEnum.Fighter].CancelTechnology;
			data.Units[(int)UnitTypeEnum.Bomber].CancelTechnology = latest[(int)UnitTypeEnum.Bomber].CancelTechnology;
		}
#else
		public static void WriteHeader(Stream writer, GameData data)
		{ }
#endif
	}
}
