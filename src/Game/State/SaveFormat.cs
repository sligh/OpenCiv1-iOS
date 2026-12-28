using System.Text;

namespace OpenCiv1
{
	/// <summary>
	/// The original game and Civilization Expanded have different numbers of units, buildings and advances, so their saved games
	/// can't be the same. The ones of Expanded start with a header. Expanded can also read the original ones
	/// </summary>
	public static class SaveFormat
	{
		private static readonly byte[] expandedHeader = Encoding.ASCII.GetBytes("OCIVEXP1");

		public const string WrongGame = "This is a game of Civilization Expanded.";

		public static bool IsExpanded(ReadOnlySpan<byte> start) => start.StartsWith(expandedHeader);

		/// <returns>True for a game of Expanded, the stream is after the header then. Otherwise it stays where it was</returns>
		public static bool ReadHeader(Stream reader)
		{
			long position = reader.Position;
			byte[] start = new byte[expandedHeader.Length];
			reader.ReadAtLeast(start, start.Length, false);

			if (IsExpanded(start))
				return Limits.Expanded ? true : throw new InvalidDataException(WrongGame);

			reader.Position = position;

			return false;
		}

#if EXPANDED
		public static int HeaderLength => expandedHeader.Length;

		public static void WriteHeader(Stream writer) => writer.Write(expandedHeader);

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
		public static int HeaderLength => 0;

		public static void WriteHeader(Stream writer)
		{ }
#endif
	}
}
