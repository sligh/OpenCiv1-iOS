using OpenCiv1.Graphics;

namespace OpenCiv1.Editor
{
	/// <summary>
	/// Calculates the map layers which depend on the terrain: continents, oceans, paths and city sites
	/// </summary>
	public static class MapAnalysis
	{
		public const int Width = 80;
		public const int Height = 50;

		/// <summary>
		/// The original game adds the polar caps after the continents are numbered, so they are not a part of any continent
		/// </summary>
		public static bool IsPolarCap(TerrainTypeEnum terrainType, int y, int height = Height) =>
			(y < height / 25 || y >= height - (height / 25)) && (terrainType == TerrainTypeEnum.Arctic || terrainType == TerrainTypeEnum.Tundra);

		private static bool IsLand(OpenCiv1Game game, int x, int y)
		{
			TerrainTypeEnum terrainType = game.MapManagement.GetTerrainType(x, y);

			return terrainType != TerrainTypeEnum.Water && (game.GameData.OpenPoles || !IsPolarCap(terrainType, y, game.GameData.MapHeight));
		}

		/// <summary>
		/// Numbers the continents and oceans. The largest 14 have own numbers, the remaining ones share the number 15.
		/// The same as in the original game, the areas are not connected over the map edge. Only open poles connect them
		/// </summary>
		public static void CalculateGroups(OpenCiv1Game game)
		{
			int Width = game.GameData.MapWidth, Height = game.GameData.MapHeight;

			int[] groups = new int[Width * Height];
			List<(bool Land, int Size)> areas = new() { (false, 0) };
			Stack<int> cells = new();

			for (int start = 0; start < groups.Length; start++)
			{
				if (groups[start] != 0)
					continue;

				bool land = IsLand(game, start % Width, start / Width);
				int size = 0;
				int id = areas.Count;

				groups[start] = id;
				cells.Push(start);

				while (cells.Count > 0)
				{
					int cell = cells.Pop();
					size++;

					for (int dy = -1; dy <= 1; dy++)
					{
						for (int dx = -1; dx <= 1; dx++)
						{
							int x = (cell % Width) + dx;
							int y = (cell / Width) + dy;

							if (game.GameData.OpenPoles)
							{
								x = game.MapManagement.AdjustXPosition(x);
								game.MapManagement.WrapPoles(ref x, ref y);
							}

							if (x >= 0 && x < Width && y >= 0 && y < Height && groups[(y * Width) + x] == 0 && IsLand(game, x, y) == land)
							{
								groups[(y * Width) + x] = id;
								cells.Push((y * Width) + x);
							}
						}
					}
				}

				areas.Add((land, size));
			}

			int[] numbers = new int[areas.Count];

			foreach (bool land in new bool[] { true, false })
			{
				Continent[] sizes = land ? game.GameData.Continents : game.GameData.Oceans;
				int[] ordered = Enumerable.Range(1, areas.Count - 1).Where(id => areas[id].Land == land).OrderByDescending(id => areas[id].Size).ToArray();

				for (int i = 0; i < ordered.Length; i++)
				{
					numbers[ordered[i]] = Math.Min(i + 1, 15);
				}

				for (int i = 1; i < 15; i++)
				{
					sizes[i].Size = (short)((i <= ordered.Length) ? areas[ordered[i - 1]].Size : 0);
				}

				sizes[0].Size = 0;
				sizes[15].Size = 1;
			}

			for (int i = 0; i < groups.Length; i++)
			{
				game.MapManagement.SetGroupID(i % Width, i / Width, numbers[groups[i]]);
			}
		}

		private static TerrainTypeEnum[,] RemovePolarCaps(MapManagement map)
		{
			int Width = map.Width, Height = map.Height;

			TerrainTypeEnum[,] caps = new TerrainTypeEnum[Width, Height];

			for (int x = 0; x < Width; x++)
			{
				for (int y = 0; y < Height; y++)
				{
					TerrainTypeEnum terrainType = map.GetTerrainType(x, y);
					caps[x, y] = TerrainTypeEnum.Invalid;

					if (IsPolarCap(terrainType, y, map.Height))
					{
						caps[x, y] = terrainType;
						map.SetTerrainType(x, y, TerrainTypeEnum.Water);
					}
				}
			}

			return caps;
		}

		private static void RestorePolarCaps(MapManagement map, TerrainTypeEnum[,] caps)
		{
			int Width = map.Width, Height = map.Height;

			for (int x = 0; x < Width; x++)
			{
				for (int y = 0; y < Height; y++)
				{
					if (caps[x, y] != TerrainTypeEnum.Invalid)
					{
						map.SetTerrainType(x, y, caps[x, y]);
					}
				}
			}
		}

		/// <summary>
		/// Recalculates the land connections used by the computer players. This takes much longer than the rest
		/// </summary>
		public static void RecalculatePaths(OpenCiv1Game game)
		{
			TerrainTypeEnum[,] caps = RemovePolarCaps(game.MapManagement);

			game.MapInitAndIntro.ConstructLandPathArray();
			RestorePolarCaps(game.MapManagement, caps);
		}

		/// <summary>
		/// Recalculates everything that depends on the terrain, except the paths. The land owned by the players is preserved
		/// </summary>
		/// <param name="includingGroups">Not necessary if no cell changed between land and water</param>
		public static void Recalculate(OpenCiv1Game game, bool includingGroups)
		{
			MapManagement map = game.MapManagement;
			int Width = map.Width, Height = map.Height;
			TerrainTypeEnum[,] caps = game.GameData.OpenPoles ? new TerrainTypeEnum[0, 0] : RemovePolarCaps(map);
			int[,] owners = new int[Width, Height];

			for (int x = 0; x < Width; x++)
			{
				for (int y = 0; y < Height; y++)
				{
					owners[x, y] = map.GetPlayerLandOwnership(x, y);
				}
			}

			if (includingGroups)
			{
				int[,] oldGroups = new int[Width, Height];

				for (int x = 0; x < Width; x++)
				{
					for (int y = 0; y < Height; y++)
					{
						oldGroups[x, y] = map.GetGroupID(x, y);
					}
				}

				CalculateGroups(game);
				MoveContinentStrategies(game, oldGroups);
			}

			game.MapInitAndIntro.CalculateBuildSites();

			if (!game.GameData.OpenPoles)
			{
				RestorePolarCaps(map, caps);
			}

			for (int x = 0; x < Width; x++)
			{
				for (int y = 0; y < Height; y++)
				{
					// 1 to 7 is the owner, 8 is near a city, the higher values are the free building sites
					map.SetPlayerLandOwnership(x, y, IsOwned(owners[x, y]) ? owners[x, y] : map.GetBuildLocationScore(x, y));
				}
			}

			foreach (City city in game.GameData.Cities)
			{
				if (city.Status != CityStatusEnum.Invalid)
				{
					MarkCitySurroundings(game, city);
				}
			}
		}

		/// <summary>
		/// The computer players don't build cities next to the existing ones
		/// </summary>
		public static void MarkCitySurroundings(OpenCiv1Game game, City city)
		{
			for (int i = 21; i < 45; i++)
			{
				int x = game.MapManagement.AdjustXPosition(city.Position.X + game.MoveDirections[i].X);
				int y = city.Position.Y + game.MoveDirections[i].Y;
				game.MapManagement.WrapPoles(ref x, ref y);

				if (game.MapManagement.ValidateMapCoordinates(x, y) && game.MapManagement.GetPlayerLandOwnership(x, y) > 7)
				{
					game.MapManagement.SetPlayerLandOwnership(x, y, 8);
				}
			}
		}

		private static bool IsOwned(int owner) => owner >= 1 && owner <= 7;

		/// <summary>
		/// The players remember a strategy for each continent, follow the continents to their new numbers
		/// </summary>
		private static void MoveContinentStrategies(OpenCiv1Game game, int[,] oldGroups)
		{
			int Width = game.GameData.MapWidth, Height = game.GameData.MapHeight;

			int[,] overlaps = new int[16, 16];

			for (int x = 0; x < Width; x++)
			{
				for (int y = 0; y < Height; y++)
				{
					if (IsLand(game, x, y))
					{
						overlaps[game.MapManagement.GetGroupID(x, y) & 0xf, oldGroups[x, y] & 0xf]++;
					}
				}
			}

			foreach (Player player in game.GameData.Players)
			{
				UnitStrategyTypeEnum[] strategies = player.Continents.Select(continent => continent.Strategy).ToArray();

				for (int i = 1; i < 15; i++)
				{
					int best = Enumerable.Range(0, 16).MaxBy(old => overlaps[i, old]);

					player.Continents[i].Strategy = (overlaps[i, best] > 0) ? strategies[best] : UnitStrategyTypeEnum.Settle;
				}
			}
		}

		/// <summary>
		/// Chooses the start positions which are not set: on good land, far away from the other players
		/// </summary>
		public static void FillStartPositions(OpenCiv1Game game, GPoint[] positions)
		{
			int Width = game.GameData.MapWidth, Height = game.GameData.MapHeight;

			MapManagement map = game.MapManagement;
			List<GPoint> land = new(), villages = new();

			for (int y = 0; y < Height; y++)
			{
				for (int x = 0; x < Width; x++)
				{
					TerrainTypeEnum terrainType = map.GetTerrainType(x, y);

					if (terrainType != TerrainTypeEnum.Water && terrainType != TerrainTypeEnum.Arctic)
					{
						(map.CellHasMinorTribeHut(x, y, terrainType) ? villages : land).Add(new GPoint(x, y));
					}
				}
			}

			if (land.Count == 0)
			{
				land = villages;
			}

			if (land.Count == 0)
			{
				throw new InvalidOperationException("The map has no land where a civilization can start.");
			}

			for (int i = 1; i < 8; i++)
			{
				if (positions[i].X != -1)
					continue;

				GPoint[] others = positions.Where((position, index) => index != 0 && index != i && position.X != -1).ToArray();

				positions[i] = land.MaxBy(cell =>
				{
					int distance = others.Length > 0 ? others.Min(other => map.GetDistance(cell, other)) : 12;

					return (Math.Min(distance, 12) * 4) + (map.GetBuildLocationScore(cell.X, cell.Y) * 2) +
						Math.Min((int)game.GameData.Continents[map.GetGroupID(cell)].BuildSiteCount, 32) + game.GameRNG.Next(8);
				});
			}
		}
	}
}
