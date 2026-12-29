using OpenCiv1.Graphics;

namespace OpenCiv1.Editor
{
	public partial class EditorDocument
	{
		/// <summary>The number of cells which could not be changed in the current action, because of a city or units</summary>
		public int SkippedCellCount { get; private set; } = 0;

		public void ResetSkippedCellCount() => this.SkippedCellCount = 0;

		public TerrainTypeEnum GetTerrain(GPoint cell) => this.Map.GetTerrainType(cell);

		public TerrainImprovementFlagsEnum GetImprovements(GPoint cell) => this.Map.GetVisibleTerrainImprovements(cell.X, cell.Y);

		private bool IsHumanVisible(int x, int y) => !this.IsMap && (this.Data.MapVisibility[x, y] & (1 << this.Data.HumanPlayerID)) != 0;

		#region Selecting cells
		/// <summary>
		/// The cells under a square brush, continues over the left and right map edge
		/// </summary>
		public IEnumerable<GPoint> GetBrushCells(GPoint center, int size)
		{
			for (int dy = -(size / 2); dy <= size / 2; dy++)
			{
				for (int dx = -(size / 2); dx <= size / 2; dx++)
				{
					if (center.Y + dy >= 0 && center.Y + dy < Height)
					{
						yield return new GPoint(this.Map.AdjustXPosition(center.X + dx), center.Y + dy);
					}
				}
			}
		}

		/// <param name="to">The horizontal position can be outside of the map if the line crosses its edge</param>
		public IEnumerable<GPoint> GetLineCells(GPoint from, GPoint to, int size)
		{
			int steps = Math.Max(1, Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y)));

			for (int i = 0; i <= steps; i++)
			{
				int x = (int)Math.Round(from.X + ((to.X - from.X) * (double)i / steps));
				int y = (int)Math.Round(from.Y + ((to.Y - from.Y) * (double)i / steps));

				foreach (GPoint cell in GetBrushCells(new GPoint(x, y), size))
				{
					yield return cell;
				}
			}
		}

		public IEnumerable<GPoint> GetRectangleCells(GPoint from, GPoint to)
		{
			for (int y = Math.Max(0, Math.Min(from.Y, to.Y)); y <= Math.Min(Height - 1, Math.Max(from.Y, to.Y)); y++)
			{
				for (int x = Math.Min(from.X, to.X); x <= Math.Max(from.X, to.X) && x < Math.Min(from.X, to.X) + Width; x++)
				{
					yield return new GPoint(this.Map.AdjustXPosition(x), y);
				}
			}
		}

		/// <summary>
		/// The connected cells with the same terrain
		/// </summary>
		public List<GPoint> GetAreaCells(GPoint start)
		{
			TerrainTypeEnum terrainType = GetTerrain(start);
			bool[,] visited = new bool[Width, Height];
			List<GPoint> cells = new() { start };
			visited[start.X, start.Y] = true;

			for (int i = 0; i < cells.Count; i++)
			{
				foreach ((int dx, int dy) in new (int, int)[] { (0, -1), (1, 0), (0, 1), (-1, 0) })
				{
					int x = this.Map.AdjustXPosition(cells[i].X + dx);
					int y = cells[i].Y + dy;
					this.Map.WrapPoles(ref x, ref y);

					if (y >= 0 && y < Height && !visited[x, y] && this.Map.GetTerrainType(x, y) == terrainType)
					{
						visited[x, y] = true;
						cells.Add(new GPoint(x, y));
					}
				}
			}

			return cells;
		}
		#endregion

		#region Terrain and improvements
		/// <summary>
		/// Changes the terrain. Land can't be flooded, or water filled, below a city or units
		/// </summary>
		public void SetTerrain(IEnumerable<GPoint> cells, TerrainTypeEnum terrainType)
		{
			bool[]? occupied = null;

			foreach (GPoint cell in cells)
			{
				TerrainTypeEnum oldTerrainType = GetTerrain(cell);

				if (oldTerrainType == terrainType)
					continue;

				bool coastChange = (oldTerrainType == TerrainTypeEnum.Water) != (terrainType == TerrainTypeEnum.Water);

				if (coastChange)
				{
					occupied ??= GetOccupiedCells();

					if (occupied[(cell.Y * Width) + cell.X])
					{
						this.SkippedCellCount++;
						continue;
					}
				}

				this.Map.SetTerrainType(cell.X, cell.Y, terrainType);
				this.terrainChanged = true;
				this.coastChanged |= coastChange || MapAnalysis.IsPolarCap(oldTerrainType, cell.Y) != MapAnalysis.IsPolarCap(terrainType, cell.Y);

				TerrainImprovementFlagsEnum improvements = GetImprovements(cell);

				if (terrainType == TerrainTypeEnum.Water)
				{
					improvements = TerrainImprovementFlagsEnum.None;
				}
				else
				{
					if (!CanIrrigate(terrainType))
						improvements &= ~TerrainImprovementFlagsEnum.Irrigation;

					if (!CanMine(terrainType))
						improvements &= ~TerrainImprovementFlagsEnum.Mines;
				}

				WriteImprovements(cell, improvements);
				UpdateMiniMap(cell);
			}
		}

		private bool[] GetOccupiedCells()
		{
			bool[] occupied = new bool[Width * Height];

			if (!this.IsMap)
			{
				foreach (GPoint position in this.Data.Cities.Where(city => city.Status != CityStatusEnum.Invalid).Select(city => city.Position).Concat(
					this.Data.Players.SelectMany(player => player.Units).Where(unit => unit.UnitType != UnitTypeEnum.None).Select(unit => unit.Position)))
				{
					if (IsValid(position))
					{
						occupied[(position.Y * Width) + position.X] = true;
					}
				}
			}

			return occupied;
		}

		// -1 if not possible, a positive value is the terrain it changes to
		public bool CanIrrigate(TerrainTypeEnum terrainType) => this.Data.TerrainModifications[(int)terrainType].IrrigationEffect < -1;

		public bool CanMine(TerrainTypeEnum terrainType) => this.Data.TerrainModifications[(int)terrainType].MiningEffect < -1;

		private void WriteImprovements(GPoint cell, TerrainImprovementFlagsEnum improvements)
		{
			this.Data.Map.SetPixel(cell.X, cell.Y + 100, (byte)((int)improvements & 0xf));
			this.Data.Map.SetPixel(cell.X, cell.Y + 150, (byte)(((int)improvements >> 4) & 0xf));

			if (IsHumanVisible(cell.X, cell.Y))
			{
				this.Map.UpdateVisibleCellStatus(cell.X, cell.Y);
			}
		}

		private void UpdateMiniMap(GPoint cell)
		{
			if (!this.IsMap)
			{
				this.Map.SetMiniMapCell(cell.X, cell.Y, !IsHumanVisible(cell.X, cell.Y) ? 0 : (GetTerrain(cell) == TerrainTypeEnum.Water) ? 1 : 2);
			}
		}

		/// <summary>
		/// Adds an improvement to the cells where it's possible
		/// </summary>
		public void AddImprovement(IEnumerable<GPoint> cells, TerrainImprovementFlagsEnum improvement)
		{
			foreach (GPoint cell in cells)
			{
				TerrainTypeEnum terrainType = GetTerrain(cell);
				TerrainImprovementFlagsEnum improvements = GetImprovements(cell);
				bool city = improvements.HasFlag(TerrainImprovementFlagsEnum.City);

				if (terrainType == TerrainTypeEnum.Water)
					continue;

				switch (improvement)
				{
					case TerrainImprovementFlagsEnum.Irrigation:
						if (!CanIrrigate(terrainType))
							continue;

						improvements &= ~TerrainImprovementFlagsEnum.Mines;
						break;

					case TerrainImprovementFlagsEnum.Mines:
						if (!CanMine(terrainType) || city)
							continue;

						improvements &= ~TerrainImprovementFlagsEnum.Irrigation;
						break;

					case TerrainImprovementFlagsEnum.RailRoad:
						improvements |= TerrainImprovementFlagsEnum.Road;
						break;

					case TerrainImprovementFlagsEnum.Fortress:
					case TerrainImprovementFlagsEnum.Pollution:
						if (city)
							continue;

						break;
				}

				WriteImprovements(cell, improvements | improvement);
			}

			if (improvement == TerrainImprovementFlagsEnum.Pollution)
			{
				UpdatePollutionCount();
			}
		}

		/// <summary>
		/// Removes the improvements, a city always keeps its road
		/// </summary>
		public void RemoveImprovements(IEnumerable<GPoint> cells, TerrainImprovementFlagsEnum improvements)
		{
			foreach (GPoint cell in cells)
			{
				TerrainImprovementFlagsEnum current = GetImprovements(cell);
				TerrainImprovementFlagsEnum removed = improvements;

				if (removed.HasFlag(TerrainImprovementFlagsEnum.Road))
				{
					removed |= TerrainImprovementFlagsEnum.RailRoad;
				}

				removed &= ~TerrainImprovementFlagsEnum.City;

				if (current.HasFlag(TerrainImprovementFlagsEnum.City))
				{
					removed &= ~TerrainImprovementFlagsEnum.Road;
				}

				if ((current & removed) != TerrainImprovementFlagsEnum.None)
				{
					WriteImprovements(cell, current & ~removed);
				}
			}

			if (improvements.HasFlag(TerrainImprovementFlagsEnum.Pollution))
			{
				UpdatePollutionCount();
			}
		}

		private void UpdatePollutionCount()
		{
			if (!this.IsMap)
			{
				this.Data.PollutedSquareCount = (short)AllCells().Count(cell => GetImprovements(cell).HasFlag(TerrainImprovementFlagsEnum.Pollution));
			}
		}

		public static IEnumerable<GPoint> AllCells()
		{
			for (int y = 0; y < Height; y++)
			{
				for (int x = 0; x < Width; x++)
				{
					yield return new GPoint(x, y);
				}
			}
		}
		#endregion

		#region Whole map
		private void RequireMap()
		{
			if (!this.IsMap)
				throw new EditorException("This is possible only for a map without cities and units.");
		}

		/// <summary>
		/// Replaces the map with a random one, each value is 0, 1 or 2
		/// </summary>
		public void GenerateRandomMap(int landMass, int temperature, int climate, int age, int seed)
		{
			RequireMap();

			this.Game.Var_7ef6_PlanetLandMass = landMass;
			this.Game.Var_7ef8_PlanetTemperature = temperature;
			this.Game.Var_7efa_PlanetClimate = climate;
			this.Game.Var_7efc_PlanetAge = age;
			this.Game.Var_d76a_EarthMap = false;
			GenerateMap(seed);
		}

		public void LoadEarthMap()
		{
			RequireMap();

			this.Game.Var_d76a_EarthMap = true;
			GenerateMap(this.Data.RandomSeed);
			this.Game.Var_d76a_EarthMap = false;
		}

		private void GenerateMap(int seed)
		{
			this.Data.RandomSeed = (ushort)(seed & 0x7fff);

			// The game counts the continents starting with zero
			foreach (Continent continent in this.Data.Continents.Concat(this.Data.Oceans))
			{
				continent.Size = 0;
				continent.BuildSiteCount = 0;
			}

			// The game loads the graphics after the map is generated, here it would erase them
			byte[] graphics = this.Game.Graphics.Screens.GetValueByKey(2).Pixels;
			byte[] savedGraphics = graphics.ToArray();

			this.Game.MapInitAndIntro.GenerateNewMap();
			savedGraphics.CopyTo(graphics, 0);
			this.Game.Var_aa_Screen0_Rectangle.ScreenID = 0;
			this.StartPositions = CreateEmptyStartPositions();

			// Without the parts that belong to a running game
			CustomMap map = CreateMap();
			LoadMap(map);
		}

		public void Clear(TerrainTypeEnum terrainType)
		{
			RequireMap();
			RemoveImprovements(AllCells(), (TerrainImprovementFlagsEnum)0xff);
			SetTerrain(AllCells(), terrainType);
		}

		/// <summary>
		/// Adds the polar caps like on the maps of the original game
		/// </summary>
		public void AddPolarCaps()
		{
			SetTerrain(AllCells().Where(cell => cell.Y == 0 || cell.Y == Height - 1), TerrainTypeEnum.Arctic);

			for (int i = 0; i < 20; i++)
			{
				foreach (int y in new int[] { 0, 1, Height - 2, Height - 1 })
				{
					SetTerrain(new GPoint[] { new(this.Game.GameRNG.Next(Width), y) }, TerrainTypeEnum.Tundra);
				}
			}
		}

		public void FlipHorizontally() => Transform((x, y) => new GPoint(Width - 1 - x, y));

		public void FlipVertically() => Transform((x, y) => new GPoint(x, Height - 1 - y));

		/// <summary>
		/// Moves the map sideways, what leaves at one edge comes back at the other one
		/// </summary>
		public void Shift(int distance) => Transform((x, y) => new GPoint(this.Map.AdjustXPosition(x + distance), y));

		private void Transform(Func<int, int, GPoint> move)
		{
			RequireMap();

			(GPoint Cell, TerrainTypeEnum Terrain, TerrainImprovementFlagsEnum Improvements)[] cells =
				AllCells().Select(cell => (cell, GetTerrain(cell), GetImprovements(cell))).ToArray();

			foreach ((GPoint cell, TerrainTypeEnum terrain, TerrainImprovementFlagsEnum improvements) in cells)
			{
				GPoint destination = move(cell.X, cell.Y);

				this.Map.SetTerrainType(destination.X, destination.Y, terrain);
				WriteImprovements(destination, improvements);
			}

			this.StartPositions = this.StartPositions.Select(position => position.X == -1 ? position : move(position.X, position.Y)).ToArray();
			this.terrainChanged = true;
			this.coastChanged = true;
		}

		/// <summary>
		/// Changes the positions of the special resources and huts
		/// </summary>
		public void SetSeed(int seed)
		{
			this.Data.RandomSeed = (ushort)(seed & 0x7fff);
			// The resources count for the city sites
			this.terrainChanged = true;
		}

		public int Seed => this.Data.RandomSeed;

		/// <param name="cell">Null removes the position, the game chooses it</param>
		public void SetStartPosition(int playerID, GPoint? cell)
		{
			if (cell is GPoint position)
			{
				if (GetTerrain(position) == TerrainTypeEnum.Water)
					throw new EditorException("A civilization has to start on land.");

				if (Enumerable.Range(1, 7).Any(i => i != playerID && this.StartPositions[i] == position))
					throw new EditorException("Another civilization already starts here.");
			}

			this.StartPositions[playerID] = cell ?? OpenCiv1Game.InvalidPosition;
		}

		public void FillStartPositions()
		{
			MapAnalysis.FillStartPositions(this.Game, this.StartPositions);
		}

		public void ClearStartPositions() => this.StartPositions = CreateEmptyStartPositions();
		#endregion

		#region Fog of war
		public bool IsVisible(int playerID, GPoint cell) => (this.Data.MapVisibility[cell.X, cell.Y] & (1 << playerID)) != 0;

		/// <summary>
		/// Shows or hides the cells for one player
		/// </summary>
		public void SetVisibility(IEnumerable<GPoint> cells, int playerID, bool visible)
		{
			HashSet<int> cityCells = this.Data.Cities.Where(city => city.Status != CityStatusEnum.Invalid && city.PlayerID != this.Data.HumanPlayerID)
				.Select(city => (city.Position.Y * Width) + city.Position.X).ToHashSet();

			foreach (GPoint cell in cells)
			{
				if (visible)
				{
					this.Data.MapVisibility[cell.X, cell.Y] |= (ushort)(1 << playerID);
				}
				else
				{
					this.Data.MapVisibility[cell.X, cell.Y] &= (ushort)~(1 << playerID);
				}

				if (playerID == this.Data.HumanPlayerID)
				{
					UpdateHumanKnowledge(cell);

					if (cityCells.Contains((cell.Y * Width) + cell.X))
					{
						City city = this.Data.Cities[GetCityID(cell)];
						city.VisibleSize = visible ? city.ActualSize : (sbyte)0;
					}
				}
			}
		}

		private void UpdateHumanKnowledge(GPoint cell)
		{
			if (IsHumanVisible(cell.X, cell.Y))
			{
				this.Map.UpdateVisibleCellStatus(cell.X, cell.Y);
			}
			else
			{
				this.Data.Map.SetPixel(cell.X + 80, cell.Y + 100, 0);
				this.Data.Map.SetPixel(cell.X + 80, cell.Y + 150, 0);
			}

			UpdateMiniMap(cell);
		}

		/// <summary>
		/// A hut exists only on certain cells, which depend on the seed. It disappears after it's explored
		/// </summary>
		public void SetHutExplored(GPoint cell, bool explored)
		{
			if (explored)
			{
				this.Data.MapVisibility[cell.X, cell.Y] |= 1;
			}
			else
			{
				this.Data.MapVisibility[cell.X, cell.Y] &= 0xfffe;
			}
		}

		public bool HasHut(GPoint cell) => this.Map.CellHasMinorTribeHut(cell.X, cell.Y, GetTerrain(cell));

		public bool HasResource(GPoint cell) => this.Map.CellHasSpecialResource(cell.X, cell.Y);
		#endregion

		#region Information for the overlays
		/// <summary>The number of the continent or ocean, 15 for all small ones</summary>
		public int GetGroup(GPoint cell) => this.Map.GetGroupID(cell);

		/// <summary>The value of a city site from 8 to 15, or 0 if the cell isn't suitable</summary>
		public int GetSiteValue(GPoint cell) => this.Map.GetBuildLocationScore(cell.X, cell.Y);

		/// <returns>The player who owns the land, or -1</returns>
		public int GetLandOwner(GPoint cell)
		{
			int owner = this.Map.GetPlayerLandOwnership(cell.X, cell.Y);

			return (owner >= 1 && owner <= 7) ? owner : -1;
		}
		#endregion
	}
}
