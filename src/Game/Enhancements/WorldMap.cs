using OpenCiv1.Editor;
using OpenCiv1.Graphics;
using OpenCiv1.UI;

namespace OpenCiv1.Enhancements
{
	/// <param name="Cells">The changed cells of the picture, null for all of them</param>
	/// <param name="Cities">The cities the player knows</param>
	/// <param name="ActiveCell">The unit that waits for orders</param>
	public record WorldPage(List<GPoint>? Cells, IReadOnlyList<(GPoint Cell, string Name, bool Own)> Cities, GPoint? ActiveCell, string UnitText, string PlayerText);

	/// <summary>
	/// The whole world as the player knows it, drawn by the game itself for a map that can be zoomed. The game thread draws it
	/// on a screen of its own while the game waits for orders, so the normal picture and the game don't notice it.
	/// Touches go to the game as clicks on its normal map
	/// </summary>
	public class WorldMap
	{
		private int Width => this.parent.GameData.MapWidth;
		private int Height => this.parent.GameData.MapHeight;
		public const int CellSize = EditorDocument.CellSize;
		private const int ScreenID = 9;

		private readonly OpenCiv1Game parent;
		private readonly object pageLock = new();
		private int[] picture = Array.Empty<int>();
		private int pictureWidth = 0;
		private int[]? cellStates = null;
		private int statesPlayerID = -1;

		// What the page hasn't got yet
		private WorldPage? page = null;
		private bool allChanged = true;
		private readonly HashSet<GPoint> changedCells = new();

		private volatile bool active = false;
		private volatile bool outdated = true;
		private readonly Queue<(GPoint Cell, bool Hold)> touches = new();

		public WorldMap(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		/// <summary>Somebody looks at the map. Otherwise nothing is drawn</summary>
		public bool Active
		{
			get => this.active;
			set
			{
				if (value && !this.active)
				{
					lock (this.pageLock)
					{
						this.allChanged = true;
						this.touches.Clear();
					}

					this.outdated = true;
				}

				this.active = value;

				if (!value)
				{
					lock (this.pageLock)
					{
						this.page = null;
					}
				}
			}
		}

		/// <summary>
		/// Called by the game when the player has done something
		/// </summary>
		public void SetOutdated() => this.outdated = true;

		public bool HasRequest
		{
			get
			{
				if (!this.active)
					return false;

				lock (this.pageLock)
				{
					return this.outdated || this.touches.Count > 0;
				}
			}
		}

		/// <param name="hold">Like the right mouse button: moves the unit one cell, or explains the terrain</param>
		public void Touch(GPoint cell, bool hold)
		{
			lock (this.pageLock)
			{
				this.touches.Enqueue((cell, hold));
			}
		}

		/// <summary>
		/// Gives the changes since the last call, on the thread of the screens
		/// </summary>
		public WorldPage? Take(Action<int[], int, List<GPoint>?> updatePicture)
		{
			lock (this.pageLock)
			{
				if (this.page is not WorldPage result)
					return null;

				updatePicture(this.picture, this.pictureWidth / CellSize, result.Cells);
				this.page = null;
				this.allChanged = false;
				this.changedCells.Clear();

				return result;
			}
		}

		/// <summary>
		/// Called by the game while it waits for orders
		/// </summary>
		public void HandleRequests(int playerID, int unitID)
		{
			if (!this.active)
				return;

			(GPoint Cell, bool Hold)? touch = null;

			lock (this.pageLock)
			{
				if (this.touches.Count > 0)
				{
					touch = this.touches.Dequeue();
				}
			}

			if (touch != null)
			{
				Click(playerID, touch.Value.Cell, touch.Value.Hold);
			}
			else if (this.outdated)
			{
				this.outdated = false;
				Draw(playerID, unitID);
			}
		}

		/// <summary>
		/// The game only knows clicks on its own picture, so the cell has to be in it
		/// </summary>
		private void Click(int playerID, GPoint cell, bool hold)
		{
			if (!this.parent.PlayerTurn.F0_1403_4508_ValidateMapCoordinates(cell.X, cell.Y))
			{
				this.parent.MapManagement.DrawVisibleMap(playerID, cell.X - 7, cell.Y - 6);
			}

			GPoint corner = this.parent.MapManagement.GetScreenPosition(cell.X, cell.Y);
			GPoint position = new(corner.X + 8, corner.Y + 8);

			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				this.parent.MouseEvents.Add(new MouseEvent(position, hold ? MouseButtonsEnum.Right : MouseButtonsEnum.Left));
				this.parent.MouseEvents.Add(new MouseEvent(position, MouseButtonsEnum.None));
			}
		}

		private bool IsVisible(int x, int y) => this.parent.GlobalPreferences.Debug.DebugMode ||
			(this.parent.GameData.MapVisibility[x, y] & (0x1 << this.parent.GameData.HumanPlayerID)) != 0;

		private void Draw(int playerID, int unitID)
		{
			GameData data = this.parent.GameData;
			MapManagement map = this.parent.MapManagement;
			int Width = this.Width, Height = this.Height;
			int[] states = GetCellStates();
			bool all = this.picture.Length != Width * CellSize * Height * CellSize || this.cellStates == null || this.statesPlayerID != data.HumanPlayerID;
			bool[] changed = new bool[Width * Height];

			for (int i = 0; i < states.Length; i++)
			{
				if (all || states[i] != this.cellStates![i])
				{
					// Coasts, rivers, roads and the edge of the known world also depend on the adjacent cells
					for (int dy = -1; dy <= 1; dy++)
					{
						int y = (i / Width) + dy;

						for (int dx = -1; dx <= 1 && y >= 0 && y < Height; dx++)
						{
							changed[(y * Width) + map.AdjustXPosition((i % Width) + dx)] = true;
						}
					}
				}
			}

			this.cellStates = states;
			this.statesPlayerID = data.HumanPlayerID;

			// The functions of the game draw at the position in its picture
			int viewX = this.parent.Var_d4cc_MapViewX, viewY = this.parent.Var_d75e_MapViewY;
			int screenID = this.parent.Var_aa_Screen0_Rectangle.ScreenID, fontID = this.parent.Var_aa_Screen0_Rectangle.FontID;
			List<GPoint> cells = new();

			if (!this.parent.Graphics.Screens.ContainsKey(ScreenID))
			{
				this.parent.Graphics.AllocateScreen(ScreenID);
			}

			GBitmap screen = this.parent.Graphics.Screens.GetValueByKey(ScreenID);
			GBitmap mainScreen = this.parent.Graphics.Screens.GetValueByKey(0);
			int[] palette = Enumerable.Range(0, 256).Select(i => (int)(mainScreen.Palette[(byte)i].ToUInt32() | 0xff000000)).ToArray();

			lock (this.pageLock)
			{
				if (this.picture.Length != Width * CellSize * Height * CellSize)
				{
					this.picture = new int[Width * CellSize * Height * CellSize];
					this.pictureWidth = Width * CellSize;
				}

				try
				{
					this.parent.Var_aa_Screen0_Rectangle.ScreenID = ScreenID;
					this.parent.Var_aa_Screen0_Rectangle.FontID = 1;

					using (map.KeepVisibleCities())
					{
						for (int i = 0; i < changed.Length; i++)
						{
							if (!changed[i])
								continue;

							int x = i % Width, y = i / Width;
							bool visible = IsVisible(x, y);

							if (visible)
							{
								this.parent.Var_d4cc_MapViewX = x;
								this.parent.Var_d75e_MapViewY = y;
								map.DrawCellWithUnit(x, y);
							}

							for (int row = 0; row < CellSize; row++)
							{
								int source = ((8 + row) * screen.Width) + 80;
								int destination = (((y * CellSize) + row) * Width * CellSize) + (x * CellSize);

								for (int column = 0; column < CellSize; column++)
								{
									this.picture[destination + column] = visible ? palette[screen.Pixels[source + column]] : unchecked((int)0xff000000);
								}
							}

							cells.Add(new GPoint(x, y));
						}
					}
				}
				finally
				{
					this.parent.Var_aa_Screen0_Rectangle.ScreenID = screenID;
					this.parent.Var_aa_Screen0_Rectangle.FontID = fontID;
					this.parent.Var_d4cc_MapViewX = viewX;
					this.parent.Var_d75e_MapViewY = viewY;
				}

				this.allChanged |= all;
				this.changedCells.UnionWith(cells);
				this.page = CreatePage(playerID, unitID);
			}
		}

		private WorldPage CreatePage(int playerID, int unitID)
		{
			GameData data = this.parent.GameData;
			Player player = data.Players[data.HumanPlayerID];
			List<(GPoint, string, bool)> cities = new();

			foreach (City city in data.Cities)
			{
				if (city.Status != CityStatusEnum.Invalid && IsVisible(city.Position.X, city.Position.Y) && (city.PlayerID == data.HumanPlayerID || city.VisibleSize > 0))
				{
					cities.Add((city.Position, this.parent.Actions.F0_2459_08c6_GetCityName(city.ID).TrimEnd('\0', ' '), city.PlayerID == data.HumanPlayerID));
				}
			}

			GPoint? activeCell = null;
			string unitText = "";

			if (unitID is >= 0 and < 128 && data.Players[playerID].Units[unitID] is { UnitType: not UnitTypeEnum.None } unit)
			{
				activeCell = unit.Position;
				unitText = $"{data.Units[(int)unit.UnitType].Name}{((unit.Status & UnitStatusEnum.Veteran) != UnitStatusEnum.None ? ", veteran" : "")}, moves {FormatMoves(unit.RemainingMoves)}, " +
					data.Terrains[(int)this.parent.MapManagement.GetTerrainType(unit.Position.X, unit.Position.Y)].Name;
			}
			else if (unitID >= 128)
			{
				unitText = "End of the turn";
			}

			return new(this.allChanged ? null : this.changedCells.ToList(), cities, activeCell, unitText, $"{this.parent.GameEngine.YearToString(data.Year)}, {player.Coins} coins");
		}

		/// <summary>The game counts thirds of a move</summary>
		private static string FormatMoves(int moves) => (moves % 3 == 0) ? $"{moves / 3}" : (moves < 3) ? $"{moves}/3" : $"{moves / 3} {moves % 3}/3";

		/// <summary>
		/// A number for everything that's visible in a cell
		/// </summary>
		private int[] GetCellStates()
		{
			GameData data = this.parent.GameData;
			MapManagement map = this.parent.MapManagement;
			int Width = this.Width, Height = this.Height;
			int[] states = new int[Width * Height];
			int[] cityStates = new int[Width * Height];

			foreach (City city in data.Cities)
			{
				if (city.Status != CityStatusEnum.Invalid && map.ValidateMapCoordinates(city.Position.X, city.Position.Y))
				{
					cityStates[(city.Position.Y * Width) + city.Position.X] = HashCode.Combine(city.PlayerID, (int)city.ActualSize, (int)city.VisibleSize, city.Status & CityStatusEnum.CivilDisorder,
						city.FirstFortifiedCityUnits[0] != -1, city.HasImprovement(ImprovementEnum.CityWalls));
				}
			}

			for (int i = 0; i < states.Length; i++)
			{
				int x = i % Width, y = i / Width;

				if (!IsVisible(x, y))
					continue;

				TerrainTypeEnum terrainType = map.GetTerrainType(x, y);
				int unitID = map.GetCellActiveUnitID(x, y);
				int unitState = 0;

				if (unitID != -1)
				{
					int owner = map.GetCellActiveUnitPlayerID(x, y);
					Unit unit = data.Players[owner].Units[unitID];

					unitState = HashCode.Combine(owner, unitID, unit.UnitType, unit.Status, unit.NextUnitID, unit.VisibleByPlayer & (0x1 << data.HumanPlayerID), unit.GoToDestination.X != -1);
				}

				states[i] = HashCode.Combine((int)terrainType, (int)map.GetTerrainImprovements(x, y), (int)map.GetVisibleTerrainImprovements(x, y), map.CellHasSpecialResource(x, y),
					map.CellHasMinorTribeHut(x, y, terrainType), unitState, cityStates[i], this.parent.Var_dcfc) | 1;
			}

			return states;
		}
	}
}
