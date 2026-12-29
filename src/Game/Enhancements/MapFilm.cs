using OpenCiv1.Editor;
using OpenCiv1.Graphics;
using System.IO.Compression;
using System.Text.Json;

namespace OpenCiv1.Enhancements
{
	/// <summary>
	/// The history of a game on the map, from the records the original keeps for its replay
	/// </summary>
	public class MapFilm
	{
		public enum EventKind
		{
			/// <summary>Only a text</summary>
			News,
			Founded,
			Captured,
			Destroyed
		}

		/// <param name="Weight">The most important text is shown if there are several at the same time</param>
		public record FilmEvent(int Turn, EventKind Kind, int PlayerID, int X, int Y, string Text, int Weight);

		/// <summary>A city that was there from the start, in a scenario. The first owner isn't known if it was captured</summary>
		public record FilmCity(int PlayerID, int X, int Y);

		public const int Width = 320, Height = 224;

		private const int MapTop = 12;
		/// <summary>The large world of Civilization Expanded has smaller cells</summary>
		private int CellSize => Width / this.MapWidth;
		private const int MaximumPictures = 160;
		private const int UnknownPlayer = 8;
		/// <summary>The same as in the replay of the original</summary>
		private const int TerritoryDistance = 5;

		/// <summary>0xRRGGBB: background, sea, coast, land, hills, unknown, text, dark, then the land and the cities of the players</summary>
		public static readonly IReadOnlyList<int> Colors = new[]
		{
			0x14141a, 0x1f3d63, 0x2a5180, 0x4a5a3a, 0x5d5f4d, 0x24242c, 0xffffff, 0x000000,
			0xa33a32, 0xb9b9b9, 0x3f9a45, 0x3a56c4, 0xb9a02e, 0x2f9ea3, 0xa0489b, 0xb5692a, 0x6b6b72, 0x9a9aa5,
			0xff7b70, 0xffffff, 0x8cf28f, 0x93aaff, 0xfff07a, 0x8ff5f8, 0xff9df8, 0xffc07a, 0xaaaab2
		};

		private const int Unknown = 5, White = 6, Black = 7, LandColors = 8, GrayText = 17, CityColors = 18;

		public string Title { get; set; } = "";
		public int MapWidth { get; set; } = GameData.NormalWidth;
		public int MapHeight { get; set; } = GameData.NormalHeight;
		public int PlayerID { get; set; }
		public int StartTurn { get; set; }
		public int EndTurn { get; set; }
		/// <summary>For each cell 0 for unknown, or the color of the terrain</summary>
		public byte[] Cells { get; set; } = Array.Empty<byte>();
		/// <summary>The number of the continent for each cell</summary>
		public byte[] Groups { get; set; } = Array.Empty<byte>();
		public string[] Nations { get; set; } = Array.Empty<string>();
		/// <summary>The year depends on the length of the game</summary>
		public GameRules Rules { get; set; } = new();
		public List<FilmCity> Cities { get; set; } = new();
		public List<FilmEvent> Events { get; set; } = new();

		/// <summary>Whether there is more to see than the map</summary>
		public bool HasHistory() => this.EndTurn > this.StartTurn && this.Events.Any(item => item.Kind != EventKind.News);

		#region From a game
		/// <param name="wholeWorld">Only when the game has ended, otherwise it would tell what the player can't know</param>
		public static MapFilm Create(OpenCiv1Game game, bool wholeWorld)
		{
			GameData data = game.GameData;
			Player player = data.Players[data.HumanPlayerID];
			MapFilm film = new()
			{
				PlayerID = data.HumanPlayerID,
				Title = $"{Clean(player.Name)} of the {Clean(player.Nation)}",
				EndTurn = data.TurnCount,
				MapWidth = data.MapWidth,
				MapHeight = data.MapHeight,
				Cells = new byte[data.MapWidth * data.MapHeight],
				Groups = new byte[data.MapWidth * data.MapHeight],
				Nations = data.Players.Select(item => Clean(item.Nation)).ToArray()
			};

			for (int y = 0; y < data.MapHeight; y++)
			{
				for (int x = 0; x < data.MapWidth; x++)
				{
					if (wholeWorld || (data.MapVisibility[x, y] & (1 << data.HumanPlayerID)) != 0)
					{
						film.Cells[(y * data.MapWidth) + x] = game.MapManagement.GetTerrainType(x, y) switch
						{
							TerrainTypeEnum.Water => 1,
							TerrainTypeEnum.Hills or TerrainTypeEnum.Mountains or TerrainTypeEnum.Arctic => 4,
							_ => 3
						};
						film.Groups[(y * data.MapWidth) + x] = (byte)game.MapManagement.GetGroupID(x, y);
					}
				}
			}

			film.Rules = game.Rules;
			film.ReadEvents(game, wholeWorld);
			film.StartTurn = film.Events.Where(item => item.Kind != EventKind.News).Select(item => item.Turn).DefaultIfEmpty(data.TurnCount).Min();

			foreach (City city in data.Cities.Where(city => city.Status != CityStatusEnum.Invalid && film.IsKnown(city.Position.X, city.Position.Y)))
			{
				// Without a record of its foundation it belongs to a scenario
				if (!film.Events.Any(item => item.X == city.Position.X && item.Y == city.Position.Y && item.Kind != EventKind.News))
				{
					film.Cities.Add(new(city.PlayerID, city.Position.X, city.Position.Y));
				}
			}

			foreach (IGrouping<(int X, int Y), FilmEvent> place in film.Events.Where(item => item.Kind != EventKind.News).GroupBy(item => (item.X, item.Y)))
			{
				if (place.First().Kind != EventKind.Founded)
				{
					film.Cities.Add(new(UnknownPlayer, place.Key.X, place.Key.Y));
				}
			}

			return film;
		}

		private static string Clean(string text) => text.TrimEnd('\0', ' ');

		private bool IsKnown(int x, int y) => x >= 0 && x < MapWidth && y >= 0 && y < MapHeight && this.Cells[(y * MapWidth) + x] != 0;

		/// <summary>
		/// The records are described in <see cref="Replay.DisplayGameReplay"/>
		/// </summary>
		private void ReadEvents(OpenCiv1Game game, bool wholeWorld)
		{
			GameData data = game.GameData;
			byte[] records = data.ReplayData;
			int length = Math.Min((int)data.ReplayDataLength, records.Length), position = 0;

			string Nation(int playerID) => (playerID >= 0 && playerID < 8) ? this.Nations[playerID] : "Somebody";

			while (position + 2 < length)
			{
				int type = records[position] >> 4, turn = ((records[position] & 0xf) << 8) | records[position + 1];
				int size = type switch { 1 or 9 or 12 => 4, 2 or 3 => 1, 5 or 6 or 8 or 10 or 13 => 2, 11 => 3, _ => -1 };

				position += 2;

				// A damaged game still has the events before
				if (size == -1 || position + size > length)
					break;

				byte a = records[position], b = (size > 1) ? records[position + 1] : (byte)0;

				switch (type)
				{
					case 1:
					case 9:
						int x = records[position + 2], y = records[position + 3], playerID = (sbyte)a;

						if (IsKnown(x, y) && playerID < 8)
						{
							string city = (b < data.CityNames.Length) ? Clean(data.CityNames[b]) : "A city";
							EventKind kind = (playerID < 0) ? EventKind.Destroyed : (type == 9) ? EventKind.Captured : EventKind.Founded;

							this.Events.Add(new(turn, kind, playerID, x, y, kind switch
							{
								EventKind.Destroyed => $"{city} destroyed",
								EventKind.Captured => $"{Nation(playerID)} capture {city}",
								_ => $"{Nation(playerID)} found {city}"
							}, (kind == EventKind.Founded) ? 1 : 4));
						}
						break;

					case 2:
					case 3:
						if (wholeWorld || a >> 4 == data.HumanPlayerID || (a & 0xf) == data.HumanPlayerID)
						{
							AddNews(turn, $"{Nation(a >> 4)} {((type == 2) ? "declare war on" : "make peace with")} {Nation(a & 0xf)}", 2);
						}
						break;

					case 10:
						// Everybody is told about wonders
						if (b < data.Wonders.Length)
						{
							AddNews(turn, $"{Nation((sbyte)a)} build {((b < 8) ? "the " : "")}{Clean(data.Wonders[b].Name)}", 3);
						}
						break;

					case 13:
						AddNews(turn, ((sbyte)b < 0) ? $"{Nation((sbyte)a)} died out" : $"{Nation((sbyte)a)} destroyed by {Nation((sbyte)b)}", 5);
						break;
				}

				position += size;
			}
		}

		private void AddNews(int turn, string text, int weight) => this.Events.Add(new(turn, EventKind.News, -1, 0, 0, text, weight));
		#endregion

		#region Pictures
		/// <summary>
		/// Draws all pictures one after the other
		/// </summary>
		/// <param name="add">Gets the pixels, and the time in hundredths of a second. The array is used again</param>
		public void Draw(GFont font, Action<byte[], int> add)
		{
			GBitmap picture = new(Width, Height);
			Dictionary<(int X, int Y), int> cities = new();

			foreach (FilmCity city in this.Cities)
			{
				cities[(city.X, city.Y)] = city.PlayerID;
			}

			int step = Math.Max(1, (int)Math.Ceiling((this.EndTurn - this.StartTurn + 1) / (double)MaximumPictures));
			// A short game isn't over in a second
			int time = Math.Clamp(1500 / Math.Max(1, (this.EndTurn - this.StartTurn + step) / step), 8, 40);
			int next = 0, newsWeight = 0, newsPictures = 0;
			string news = "";
			bool changed = true;

			for (int turn = this.StartTurn; ; turn = Math.Min(this.EndTurn, turn + step))
			{
				HashSet<(int, int)> marked = new();

				// The text stays long enough to read it
				if (++newsPictures * time > 100)
				{
					newsWeight = 0;
				}

				for (; next < this.Events.Count && this.Events[next].Turn <= turn; next++)
				{
					FilmEvent item = this.Events[next];

					switch (item.Kind)
					{
						case EventKind.Founded:
						case EventKind.Captured:
							cities[(item.X, item.Y)] = item.PlayerID;
							marked.Add((item.X, item.Y));
							changed = true;
							break;

						case EventKind.Destroyed:
							cities.Remove((item.X, item.Y));
							changed = true;
							break;
					}

					if (item.Weight > newsWeight)
					{
						news = item.Text;
						newsWeight = item.Weight;
						newsPictures = 0;
					}
				}

				bool last = turn >= this.EndTurn;
				DrawTexts(picture, font, turn, last ? this.Title : news, cities);

				if (changed)
				{
					DrawMap(picture, cities, marked);
				}

				// The marks disappear in the next picture
				changed = marked.Count > 0;
				add(picture.Pixels.ToArray(), last ? 400 : time);

				if (last)
					return;
			}
		}

		private static int Measure(GFont font, string text) => text.Sum(ch => (font.Characters.ContainsKey(ch) ? font.Characters.GetValueByKey(ch) : font.Characters.GetValueByKey('?')).Width + font.CharacterWidthSpacing);

		private static void DrawText(GBitmap picture, GFont font, string text, int x, int y, int maximumWidth, int color)
		{
			while (text.Length > 0 && Measure(font, text) > maximumWidth)
			{
				text = text[..^1];
			}

			picture.DrawString(text, font, new GRectangle(x, y, maximumWidth, 9), (byte)color, 0, PixelWriteModeEnum.Normal);
		}

		private void DrawTexts(GBitmap picture, GFont font, int turn, string news, Dictionary<(int X, int Y), int> cities)
		{
			picture.FillRectangle(new GRectangle(0, 0, Width, MapTop), 0, PixelWriteModeEnum.Normal);
			picture.FillRectangle(new GRectangle(0, MapTop + (MapHeight * CellSize), Width, Height - MapTop - (MapHeight * CellSize)), 0, PixelWriteModeEnum.Normal);

			int year = GameEngine.GetYear(this.Rules.GetOriginalTurn(turn));
			DrawText(picture, font, $"{Math.Abs(year)} {((year < 0) ? "BC" : "AD")}", 4, 3, 50, White);
			DrawText(picture, font, news, 58, 3, Width - 62, GrayText);

			int x = 4;

			foreach (IGrouping<int, int> nation in cities.Values.Where(playerID => playerID is > 0 and < 8).GroupBy(playerID => playerID).OrderByDescending(group => group.Key == this.PlayerID).ThenByDescending(group => group.Count()).ThenBy(group => group.Key))
			{
				string text = $"{this.Nations[nation.Key]} {nation.Count()}";
				int width = Measure(font, text);

				if (x + 9 + width > Width)
					break;

				picture.FillRectangle(new GRectangle(x, Height - 9, 6, 6), (byte)(CityColors + nation.Key), PixelWriteModeEnum.Normal);
				DrawText(picture, font, text, x + 9, Height - 9, width, White);
				x += width + 17;
			}
		}

		private void DrawMap(GBitmap picture, Dictionary<(int X, int Y), int> cities, HashSet<(int, int)> marked)
		{
			for (int y = 0; y < MapHeight; y++)
			{
				for (int x = 0; x < MapWidth; x++)
				{
					int cell = this.Cells[(y * MapWidth) + x], color = (cell == 0) ? Unknown : (cell == 1 && IsCoast(x, y)) ? 2 : cell;

					if (cell > 1)
					{
						int best = TerritoryDistance + 1, owner = -1;

						foreach (KeyValuePair<(int X, int Y), int> city in cities)
						{
							int horizontal = Math.Abs(city.Key.X - x), distance = Math.Max(Math.Min(horizontal, MapWidth - horizontal), Math.Abs(city.Key.Y - y));

							// The smaller number decides, so the borders don't jump
							if ((distance < best || (distance == best && owner != -1 && city.Value < owner)) && this.Groups[(city.Key.Y * MapWidth) + city.Key.X] == this.Groups[(y * MapWidth) + x])
							{
								best = distance;
								owner = city.Value;
							}
						}

						if (owner >= 0)
						{
							color = LandColors + owner;
						}
					}

					picture.FillRectangle(new GRectangle(x * CellSize, MapTop + (y * CellSize), CellSize, CellSize), (byte)color, PixelWriteModeEnum.Normal);
				}
			}

			foreach (KeyValuePair<(int X, int Y), int> city in cities)
			{
				int left = city.Key.X * CellSize, top = MapTop + (city.Key.Y * CellSize);

				if (this.CellSize < 4)
				{
					// There is no space for a border
					picture.FillRectangle(new GRectangle(left, top, CellSize, CellSize), (byte)(marked.Contains(city.Key) ? White : CityColors + city.Value), PixelWriteModeEnum.Normal);
					continue;
				}

				picture.FillRectangle(new GRectangle(left, top, CellSize, CellSize), (byte)(marked.Contains(city.Key) ? White : Black), PixelWriteModeEnum.Normal);
				picture.FillRectangle(new GRectangle(left + 1, top + 1, CellSize - 2, CellSize - 2), (byte)(CityColors + city.Value), PixelWriteModeEnum.Normal);
			}
		}

		private bool IsCoast(int x, int y)
		{
			for (int i = 0; i < 9; i++)
			{
				int otherX = (x + (i % 3) - 1 + MapWidth) % MapWidth, otherY = y + (i / 3) - 1;

				if (otherY >= 0 && otherY < MapHeight && this.Cells[(otherY * MapWidth) + otherX] > 1)
					return true;
			}

			return false;
		}
		#endregion

		#region Files
		private const int MaximumFiles = 50;

		private static string Folder => Path.Combine(OpenCiv1Game.MainPath, "Films");

		/// <summary>
		/// Keeps the film of a finished game, the game itself isn't stored any more
		/// </summary>
		/// <returns>The name for the statistics</returns>
		public string Store(DateTime time)
		{
			string name = $"{time:yyyy-MM-dd HHmmss}.film";

			Directory.CreateDirectory(Folder);
			EditorFiles.Replace(Path.Combine(Folder, name), path => File.WriteAllBytes(path, Write()));

			foreach (string old in Directory.GetFiles(Folder, "*.film").Order(StringComparer.Ordinal).SkipLast(MaximumFiles))
			{
				File.Delete(old);
			}

			return name;
		}

		private static string? GetPath(string name) => (name.Length > 0 && Path.GetFileName(name) == name && File.Exists(Path.Combine(Folder, name))) ? Path.Combine(Folder, name) : null;

		public static bool Exists(string? name) => GetPath(name ?? "") != null;

		public static MapFilm Load(string name) => Read(File.ReadAllBytes(GetPath(name) ?? throw new FileNotFoundException("The film isn't there any more.")));

		public byte[] CreateGif(GFont font)
		{
			const int scale = 2;
			GifWriter writer = new(Width * scale, Height * scale, Colors);
			byte[] large = new byte[Width * scale * Height * scale];

			Draw(font, (pixels, time) =>
			{
				for (int i = 0; i < large.Length; i++)
				{
					large[i] = pixels[(i / (Width * scale) / scale * Width) + (i % (Width * scale) / scale)];
				}

				writer.AddPicture(large, time);
			});

			return writer.Finish();
		}

		public byte[] Write()
		{
			using MemoryStream stream = new();

			using (GZipStream zip = new(stream, CompressionLevel.Optimal))
			{
				JsonSerializer.Serialize(zip, this);
			}

			return stream.ToArray();
		}

		public static MapFilm Read(byte[] data)
		{
			try
			{
				using GZipStream zip = new(new MemoryStream(data), CompressionMode.Decompress);
				MapFilm film = JsonSerializer.Deserialize<MapFilm>(zip) ?? throw new InvalidDataException("The film is empty.");

				bool normal = film.MapWidth == GameData.NormalWidth && film.MapHeight == GameData.NormalHeight;
#if EXPANDED
				normal |= film.MapWidth == GameData.LargeWidth && film.MapHeight == GameData.LargeHeight;
#endif

				if (!normal || film.Cells?.Length != film.MapWidth * film.MapHeight || film.Groups?.Length != film.Cells.Length || film.Nations?.Length != 8 || film.Rules == null || film.Cities == null || film.Events == null ||
					film.EndTurn < film.StartTurn || film.EndTurn > short.MaxValue || film.StartTurn < 0 || film.Cells.Any(cell => cell > 4) ||
					film.Cities.Any(city => city.PlayerID is < 0 or > UnknownPlayer || !film.IsKnown(city.X, city.Y)) ||
					film.Events.Any(item => item.Kind != EventKind.News && ((item.PlayerID is < 0 or > 7 && item.Kind != EventKind.Destroyed) || !film.IsKnown(item.X, item.Y))))
					throw new InvalidDataException("The film is damaged.");

				return film;
			}
			catch (JsonException e)
			{
				throw new InvalidDataException("The film is damaged.", e);
			}
		}
		#endregion
	}
}
