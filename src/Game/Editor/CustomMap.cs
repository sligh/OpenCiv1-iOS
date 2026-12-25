using OpenCiv1.Graphics;
using System.Text.Json;

namespace OpenCiv1.Editor
{
	/// <summary>
	/// The part of a custom map that doesn't fit in the map picture
	/// </summary>
	public class CustomMapInfo
	{
		public string Name { get; set; } = "";
		public string Description { get; set; } = "";

		/// <summary>Determines the position of special resources and huts</summary>
		public int Seed { get; set; } = 0;

		/// <summary>The start position of each player, -1 if the game should choose it</summary>
		public int[] StartX { get; set; } = CreateEmpty();
		public int[] StartY { get; set; } = CreateEmpty();

		private static int[] CreateEmpty() => Enumerable.Repeat(-1, 8).ToArray();
	}

	/// <summary>
	/// A map made in the map editor: terrain, improvements and start positions
	/// </summary>
	public class CustomMap
	{
		public string Name = "";
		public string Description = "";
		public ushort Seed = 0;
		public GPoint[] StartPositions = Enumerable.Repeat(OpenCiv1Game.InvalidPosition, 8).ToArray();

		/// <summary>The start positions for the current game, without the missing ones</summary>
		public GPoint[] GameStartPositions = new GPoint[8];

		private readonly TerrainTypeEnum[,] terrain = new TerrainTypeEnum[MapAnalysis.Width, MapAnalysis.Height];
		private readonly TerrainImprovementFlagsEnum[,] improvements = new TerrainImprovementFlagsEnum[MapAnalysis.Width, MapAnalysis.Height];

		public static CustomMap FromTerrain(TerrainTypeEnum[,] terrain)
		{
			CustomMap map = new();
			Array.Copy(terrain, map.terrain, terrain.Length);

			return map;
		}

		public static CustomMap FromGame(OpenCiv1Game game)
		{
			CustomMap map = new() { Seed = game.GameData.RandomSeed };

			map.ForEachCell((x, y) =>
			{
				map.terrain[x, y] = game.MapManagement.GetTerrainType(x, y);
				// The cities are not a part of the map
				map.improvements[x, y] = game.MapManagement.GetVisibleTerrainImprovements(x, y) & ~TerrainImprovementFlagsEnum.City;
			});

			return map;
		}

		private void ForEachCell(Action<int, int> action)
		{
			for (int y = 0; y < MapAnalysis.Height; y++)
			{
				for (int x = 0; x < MapAnalysis.Width; x++)
				{
					action(x, y);
				}
			}
		}

		/// <summary>
		/// Copies the terrain, improvements and seed to an empty map of the game
		/// </summary>
		public void CopyTo(OpenCiv1Game game)
		{
			game.GameData.RandomSeed = this.Seed;

			ForEachCell((x, y) =>
			{
				game.MapManagement.SetTerrainType(x, y, this.terrain[x, y]);
				game.GameData.Map.SetPixel(x, y + 100, (byte)((int)this.improvements[x, y] & 0xf));
				game.GameData.Map.SetPixel(x, y + 150, (byte)((int)this.improvements[x, y] >> 4));
			});
		}

		/// <summary>
		/// Removes or restores the polar caps
		/// </summary>
		public void SetPolarCaps(MapManagement map, bool present)
		{
			ForEachCell((x, y) =>
			{
				if (MapAnalysis.IsPolarCap(this.terrain[x, y], y))
				{
					map.SetTerrainType(x, y, present ? this.terrain[x, y] : TerrainTypeEnum.Water);
				}
			});
		}

		public void FillStartPositions(OpenCiv1Game game)
		{
			this.GameStartPositions = this.StartPositions.ToArray();
			MapAnalysis.FillStartPositions(game, this.GameStartPositions);
		}

		/// <param name="path">Path of the .MAP file</param>
		public void Save(string path)
		{
			GBitmap bitmap = new(320, 200);

			ForEachCell((x, y) =>
			{
				bitmap.SetPixel(x, y, (byte)pixelValues[(int)this.terrain[x, y]]);
				bitmap.SetPixel(x, y + 100, (byte)((int)this.improvements[x, y] & 0xf));
				bitmap.SetPixel(x, y + 150, (byte)((int)this.improvements[x, y] >> 4));
			});

			CustomMapInfo info = new()
			{
				Name = this.Name,
				Description = this.Description,
				Seed = this.Seed,
				StartX = this.StartPositions.Select(position => position.X).ToArray(),
				StartY = this.StartPositions.Select(position => position.Y).ToArray()
			};

			EditorFiles.Replace(path, temporaryPath => bitmap.SaveToPIC(temporaryPath, false));
			WriteInfo(path, info);
		}

		public static CustomMap Load(string path)
		{
			GBitmap bitmap = GBitmap.FromPICFile(path, true) ?? throw new InvalidDataException($"Can't read the map '{Path.GetFileName(path)}'.");

			if (bitmap.Width != 320 || bitmap.Height != 200)
			{
				throw new InvalidDataException($"'{Path.GetFileName(path)}' is not a Civilization map.");
			}

			CustomMap map = new() { Name = Path.GetFileNameWithoutExtension(path) };

			map.ForEachCell((x, y) =>
			{
				int terrainType = Array.IndexOf(pixelValues, bitmap.GetPixel(x, y));

				map.terrain[x, y] = (terrainType >= 0) ? (TerrainTypeEnum)terrainType : TerrainTypeEnum.Water;

				if (map.terrain[x, y] != TerrainTypeEnum.Water)
				{
					map.improvements[x, y] = (TerrainImprovementFlagsEnum)((bitmap.GetPixel(x, y + 100) & 0xf) | ((bitmap.GetPixel(x, y + 150) & 0xf) << 4)) &
						~TerrainImprovementFlagsEnum.City;
				}
			});

			CustomMapInfo? info = ReadInfo(path);

			if (info != null)
			{
				map.Name = string.IsNullOrWhiteSpace(info.Name) ? map.Name : info.Name;
				map.Description = info.Description ?? "";
				map.Seed = (ushort)info.Seed;

				for (int i = 1; i < 8 && i < info.StartX?.Length && i < info.StartY?.Length; i++)
				{
					if (info.StartX[i] >= 0 && info.StartX[i] < MapAnalysis.Width && info.StartY[i] >= 0 && info.StartY[i] < MapAnalysis.Height)
					{
						map.StartPositions[i] = new GPoint(info.StartX[i], info.StartY[i]);
					}
				}
			}

			return map;
		}

		public static void WriteInfo(string path, CustomMapInfo info) =>
			EditorFiles.Replace(EditorFiles.GetInfoPath(path), temporaryPath => File.WriteAllText(temporaryPath, JsonSerializer.Serialize(info)));

		public static CustomMapInfo? ReadInfo(string path)
		{
			try
			{
				string infoPath = EditorFiles.GetInfoPath(path);

				return File.Exists(infoPath) ? JsonSerializer.Deserialize<CustomMapInfo>(File.ReadAllText(infoPath)) : null;
			}
			catch (Exception e) when (e is JsonException or IOException)
			{
				// The map is usable without it
				return null;
			}
		}

		// In the order of TerrainTypeEnum
		private static readonly byte[] pixelValues = { 14, 6, 10, 2, 12, 13, 7, 15, 3, 11, 1, 9 };
	}
}
