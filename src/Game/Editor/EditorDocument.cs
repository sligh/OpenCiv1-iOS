using OpenCiv1.Enhancements;
using OpenCiv1.Graphics;

namespace OpenCiv1.Editor
{
	/// <summary>
	/// A map or a saved game opened in the editor.
	/// Uses an own instance of the game, which is never started, to read, draw and write the data
	/// </summary>
	public partial class EditorDocument
	{
		private const int MaximumUndoCount = 60;

		public const int Width = MapAnalysis.Width;
		public const int Height = MapAnalysis.Height;

		public readonly OpenCiv1Game Game;

		/// <summary>Only a map, without civilizations</summary>
		public readonly bool IsMap;

		public string Name = "";
		public string Description = "";

		/// <summary>Where the document was opened or saved, null for a new one</summary>
		public EditorFile? File { get; private set; } = null;

		/// <summary>Start positions of the players 1 to 7, used only for maps</summary>
		public GPoint[] StartPositions = CreateEmptyStartPositions();

		private GameData Data => this.Game.GameData;
		private MapManagement Map => this.Game.MapManagement;

		private EditorDocument(bool isMap)
		{
			this.IsMap = isMap;
			this.Game = new OpenCiv1Game(null!);

			// Show and use the actual state of the map instead of what the player knows, never saved to the preferences
			this.Game.GlobalPreferences.Debug.DebugMode = true;
			this.Game.MapInitAndIntro.ShowStory = false;

			for (int i = 1; i < 3; i++)
			{
				this.Game.Graphics.AllocateScreen(i);
			}

			this.Game.StartGameMenu.LoadGameBitmaps();
			this.Game.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(0, 0, 0, "SP257.PIC", true);
			this.Game.Var_aa_Screen0_Rectangle.ScreenID = 0;
			this.Game.Var_aa_Screen0_Rectangle.FontID = 1;
			this.Map.CreateNewEmptyMap();
		}

		private static GPoint[] CreateEmptyStartPositions() => Enumerable.Repeat(OpenCiv1Game.InvalidPosition, 8).ToArray();

		#region Open and save
		public static EditorDocument Open(EditorFile file)
		{
			EditorDocument document = (file.Kind == EditorFileKind.Map) ? FromMap(CustomMap.Load(file.Path)) : FromSave(file.Path);

			document.isDraft = file.Path == EditorFiles.DraftPath;

			if (file.Kind != EditorFileKind.Save || document.isDraft)
			{
				CustomMapInfo? info = CustomMap.ReadInfo(file.Path);

				document.Name = document.isDraft ? info?.Name ?? "" : file.Title;
				document.Description = info?.Description ?? "";
			}

			document.File = file.ReadOnly ? null : file;
			document.MarkSaved();

			if (document.isDraft)
			{
				// Ask before it's closed, there is no other copy
				document.saved = null;
			}

			return document;
		}

		/// <summary>
		/// Only to look at the game of a file, not to change it. That works with large worlds too
		/// </summary>
		public static EditorDocument OpenToRead(EditorFile file)
		{
#if EXPANDED
			if (file.Kind != EditorFileKind.Map)
			{
				byte[] save = System.IO.File.ReadAllBytes(EditorFiles.GetSavePath(file.Path));

				if (EditorFiles.IsValidSave(save) && GBitmap.FromPICFile(file.Path, true) is GBitmap map && map.Width == GameData.LargeWidth * 4 && map.Height == GameData.LargeHeight * 4)
				{
					EditorDocument document = new(false) { Name = file.Title };

					document.Game.LoadAndSave.LoadGame(save, map);

					if (!document.Data.IsLargeWorld || document.Data.HumanPlayerID < 0 || document.Data.HumanPlayerID > 7)
						throw new EditorException("This is not a valid saved game.");

					return document;
				}
			}

#endif
			return Open(file);
		}

		public static EditorDocument FromMap(CustomMap map)
		{
			EditorDocument document = new(true);
			document.LoadMap(map);
			document.MarkSaved();

			return document;
		}

		public static EditorDocument NewMap(string name)
		{
			EditorDocument document = new(true) { Name = name };
			document.Data.RandomSeed = (ushort)document.Game.GameRNG.Next(0x8000);
			document.MarkSaved();

			return document;
		}

		/// <summary>
		/// A game without civilizations on this map, they are added with the functions of the editor
		/// </summary>
		public static EditorDocument NewGame(CustomMap map, int seed)
		{
			EditorDocument document = new(false);

			map.Seed = (ushort)(seed & 0x7fff);
			document.LoadMap(map);
			document.Game.StartGameMenu.InitCommonGameData();
			document.Data.ActiveCivilizations = 1;
			document.Data.HumanPlayerID = 0;
			document.Data.NextPlayerHistoryRankingTurn += (short)document.Game.GameRNG.Next(50);

			for (int i = 0; i < 8; i++)
			{
				Player player = document.Data.Players[i];

				player.GovernmentType = GovernmentTypeEnum.Despotism;
				player.TaxRate = 4;
				player.ScienceTaxRate = 4;
				player.ContactPlayerCount = -1;
				player.ResearchTechnologyID = -1;
				Array.Fill(player.TechnologyAcquiredFrom, (short)-1);

				foreach (Unit unit in player.Units)
				{
					unit.UnitType = UnitTypeEnum.None;
				}
			}

			document.Game.StartGameMenu.InitPlayerData(0);
			document.pathsOutdated = true;
			document.MarkSaved();

			return document;
		}

		/// <summary>
		/// Calculates what is only needed when the game continues
		/// </summary>
		public void UpdateForGame() => UpdatePaths();

		/// <summary>
		/// The game for OpenCiv1Game.StartupGame, this document must not be used afterwards
		/// </summary>
		public (byte[] Save, GBitmap Map) CreateStartupGame()
		{
			UpdatePaths();

			return (WriteSave(), this.Data.Map);
		}

		private void LoadMap(CustomMap map)
		{
			this.Map.CreateNewEmptyMap();
			map.CopyTo(this.Game);
			this.Name = map.Name;
			this.Description = map.Description;
			this.StartPositions = map.StartPositions.ToArray();
			MapAnalysis.Recalculate(this.Game, true);
		}

		private static EditorDocument FromSave(string mapPath)
		{
			byte[] save = System.IO.File.ReadAllBytes(EditorFiles.GetSavePath(mapPath));
			GBitmap? map = GBitmap.FromPICFile(mapPath, true);

#if EXPANDED
			if (EditorFiles.IsValidSave(save) && map != null && map.Width == GameData.LargeWidth * 4)
			{
				throw new EditorException("The editor can't open games with a large world yet.");
			}

#endif
			if (!EditorFiles.IsValidSave(save) || map == null || map.Width != 320 || map.Height != 200)
			{
				throw new EditorException("This is not a valid saved game.");
			}

			EditorDocument document = new(false);
			document.Restore(new Snapshot("", save, map.Pixels.ToArray(), CreateEmptyStartPositions(), "", ""));

			if (document.Data.HumanPlayerID < 0 || document.Data.HumanPlayerID > 7)
			{
				throw new EditorException("This is not a valid saved game.");
			}

			document.MarkSaved();

			return document;
		}

		/// <summary>
		/// Creates a map from the terrain of this document
		/// </summary>
		public CustomMap CreateMap()
		{
			CustomMap map = CustomMap.FromGame(this.Game);
			map.Name = this.Name;
			map.Description = this.Description;
			map.StartPositions = this.StartPositions.ToArray();

			return map;
		}

		/// <summary>
		/// Saves the document. An existing saved game is copied to the backup folder first
		/// </summary>
		public void Save(EditorFile file)
		{
			if (file.ReadOnly)
				throw new EditorException("This file can't be changed.");

			if ((file.Kind == EditorFileKind.Map) != this.IsMap)
				throw new EditorException(this.IsMap ? "A map can't be saved as a saved game." : "Use 'Save the terrain as a map' for this.");

			if (this.IsMap)
			{
				CreateMap().Save(file.Path);
			}
			else
			{
				UpdatePaths();
				EditorFiles.Backup(file.Path);

				byte[] save = WriteSave();

				if (!EditorFiles.IsSaveLength(save.Length))
					throw new InvalidDataException($"The saved game has an unexpected length of {save.Length} bytes.");

				EditorFiles.Replace(file.Path, path => this.Data.Map.SaveToPIC(path, false));
				EditorFiles.Replace(EditorFiles.GetSavePath(file.Path), path => System.IO.File.WriteAllBytes(path, save));

				if (file.Kind == EditorFileKind.Scenario)
				{
					CustomMap.WriteInfo(file.Path, new CustomMapInfo { Name = this.Name, Description = this.Description, Seed = this.Data.RandomSeed });
				}
			}

			this.File = file;
			MarkSaved();
			DiscardDraft();
		}

		private void UpdatePaths()
		{
			if (this.pathsOutdated)
			{
				MapAnalysis.RecalculatePaths(this.Game);
				this.pathsOutdated = false;
			}
		}

		// The draft contains the changes of this document, and not of one that was open earlier
		private bool isDraft = false;

		public void DiscardDraft()
		{
			if (this.isDraft)
			{
				EditorFiles.DeleteDraft();
				this.isDraft = false;
			}
		}

		/// <summary>
		/// Keeps the unsaved changes in case the app is closed
		/// </summary>
		public void SaveDraft()
		{
			if (this.pending != null || !this.Modified)
				return;

			if (!this.isDraft)
			{
				// The changes of another document which were never restored
				EditorFiles.Backup(EditorFiles.DraftPath);
				this.isDraft = true;
			}

			// Each file is replaced only after the new one is complete
			Directory.CreateDirectory(EditorFiles.BackupFolder);

			if (this.IsMap)
			{
				CreateMap().Save(EditorFiles.DraftPath);
				System.IO.File.Delete(EditorFiles.GetSavePath(EditorFiles.DraftPath));
			}
			else
			{
				UpdatePaths();
				CustomMap.WriteInfo(EditorFiles.DraftPath, new CustomMapInfo { Name = this.Name, Description = this.Description, Seed = this.Data.RandomSeed });
				EditorFiles.Replace(EditorFiles.DraftPath, path => this.Data.Map.SaveToPIC(path, false));
				EditorFiles.Replace(EditorFiles.GetSavePath(EditorFiles.DraftPath), path => System.IO.File.WriteAllBytes(path, WriteSave()));
			}
		}

		private byte[] WriteSave()
		{
			MemoryStream stream = new(EditorFiles.SaveLength);
			this.Game.LoadAndSave.WriteGameData(stream);

			return stream.ToArray();
		}
		#endregion

		#region Undo
		private record Snapshot(string Action, byte[] Save, byte[] Map, GPoint[] StartPositions, string Name, string Description)
		{
			public bool HasSameData(Snapshot other) => this.Name == other.Name && this.Description == other.Description &&
				this.StartPositions.SequenceEqual(other.StartPositions) && this.Map.AsSpan().SequenceEqual(other.Map) && this.Save.AsSpan().SequenceEqual(other.Save);
		}

		private readonly List<Snapshot> undo = new();
		private readonly List<Snapshot> redo = new();
		private Snapshot? pending = null;
		private Snapshot? saved = null;

		// The changes of the current action
		private bool terrainChanged = false;
		private bool coastChanged = false;

		// Calculated when the game is saved
		private bool pathsOutdated = false;
		private bool pathsChanged = false;

		/// <summary>The description of the last action which can be undone, or null</summary>
		public string? UndoAction => this.undo.Count > 0 ? this.undo[^1].Action : null;

		public string? RedoAction => this.redo.Count > 0 ? this.redo[^1].Action : null;

		public bool Modified => this.saved == null || !TakeSnapshot("").HasSameData(this.saved);

		private void MarkSaved() => this.saved = TakeSnapshot("");

		private Snapshot TakeSnapshot(string action) =>
			new(action, WriteSave(), this.Data.Map.Pixels.ToArray(), this.StartPositions.ToArray(), this.Name, this.Description);

		private void Restore(Snapshot snapshot)
		{
			GBitmap map = new(320, 200);
			snapshot.Map.CopyTo(map.Pixels, 0);
			this.Data.Map = map;

			this.Game.LoadAndSave.ReadGameData(new MemoryStream(snapshot.Save));
			this.StartPositions = snapshot.StartPositions.ToArray();
			this.Name = snapshot.Name;
			this.Description = snapshot.Description;
		}

		/// <summary>
		/// Starts an action which consists of several steps, for example painting while the finger moves
		/// </summary>
		public void Begin(string action)
		{
			if (this.pending != null)
			{
				Commit();
			}

			this.pending = TakeSnapshot(action);
			this.terrainChanged = false;
			this.coastChanged = false;
		}

		/// <summary>
		/// Finishes the action and recalculates everything that depends on the changed data
		/// </summary>
		/// <returns>True if something has changed</returns>
		public bool Commit()
		{
			Snapshot? before = this.pending;

			if (before == null)
				return false;

			if (this.terrainChanged)
			{
				MapAnalysis.Recalculate(this.Game, this.coastChanged);
				this.pathsOutdated |= this.coastChanged;
				this.pathsChanged |= this.coastChanged;
				UpdateCitySurroundings();
			}

			this.pending = null;

			if (before.HasSameData(TakeSnapshot("")))
				return false;

			this.undo.Add(before);
			this.redo.Clear();

			if (this.undo.Count > MaximumUndoCount)
			{
				this.undo.RemoveAt(0);
			}

			return true;
		}

		public void Cancel()
		{
			if (this.pending != null)
			{
				Restore(this.pending);
				this.pending = null;
			}
		}

		/// <summary>
		/// Does a complete action. If it fails, everything stays as it was
		/// </summary>
		public bool Edit(string action, Action change)
		{
			Begin(action);

			try
			{
				change();
				return Commit();
			}
			catch
			{
				Cancel();
				throw;
			}
		}

		public void Undo() => Exchange(this.undo, this.redo);

		public void Redo() => Exchange(this.redo, this.undo);

		private void Exchange(List<Snapshot> source, List<Snapshot> destination)
		{
			Commit();

			if (source.Count > 0)
			{
				Snapshot snapshot = source[^1];
				source.RemoveAt(source.Count - 1);
				destination.Add(TakeSnapshot(snapshot.Action));
				Restore(snapshot);

				// The snapshot could be older than the last calculation
				this.pathsOutdated = this.pathsChanged;
			}
		}
		#endregion

		#region Drawing
		public const int CellSize = 16;

		/// <summary>The whole map in the graphics of the game, 32 bit colors</summary>
		public readonly int[] Picture = new int[Width * CellSize * Height * CellSize];

		private int[]? cellStates = null;

		/// <summary>
		/// Draws the cells which have changed since the last call
		/// </summary>
		/// <returns>The changed cells, null if the whole picture has changed</returns>
		public List<GPoint>? Draw()
		{
			int[] states = GetCellStates();
			bool[] changed = new bool[Width * Height];
			bool all = this.cellStates == null;

			for (int i = 0; i < states.Length; i++)
			{
				if (all || states[i] != this.cellStates![i])
				{
					// Coasts, rivers and roads also depend on the adjacent cells
					for (int dy = -1; dy <= 1; dy++)
					{
						int y = (i / Width) + dy;

						for (int dx = -1; dx <= 1 && y >= 0 && y < Height; dx++)
						{
							changed[(y * Width) + this.Map.AdjustXPosition((i % Width) + dx)] = true;
						}
					}
				}
			}

			this.cellStates = states;

			List<GPoint> cells = new();
			GBitmap screen = this.Game.Graphics.Screens.GetValueByKey(0);
			int[] palette = Enumerable.Range(0, 256).Select(i => (int)(screen.Palette[(byte)i].ToUInt32() | 0xff000000)).ToArray();

			// The game draws the roads as they are known to the player, show the actual ones
			byte[] map = this.Data.Map.Pixels;
			byte[] original = map.ToArray();

			for (int y = 100; y < 200; y++)
			{
				Array.Copy(map, y * 320, map, (y * 320) + 80, 80);
			}

			for (int i = 0; i < changed.Length; i++)
			{
				if (changed[i])
				{
					int x = i % Width;
					int y = i / Width;

					this.Game.Var_d4cc_MapViewX = x;
					this.Game.Var_d75e_MapViewY = y;
					this.Map.DrawCellWithUnit(x, y);

					for (int row = 0; row < CellSize; row++)
					{
						int source = ((8 + row) * screen.Width) + 80;
						int destination = (((y * CellSize) + row) * Width * CellSize) + (x * CellSize);

						for (int column = 0; column < CellSize; column++)
						{
							this.Picture[destination + column] = palette[screen.Pixels[source + column]];
						}
					}

					cells.Add(new GPoint(x, y));
				}
			}

			original.CopyTo(map, 0);

			return all ? null : cells;
		}

		private int[] GetCellStates()
		{
			int[] states = new int[Width * Height];

			for (int i = 0; i < states.Length; i++)
			{
				int x = i % Width;
				int y = i / Width;
				TerrainTypeEnum terrainType = this.Map.GetTerrainType(x, y);

				states[i] = HashCode.Combine((int)terrainType, (int)this.Map.GetVisibleTerrainImprovements(x, y), this.Map.GetCellActiveUnitPlayerID(x, y),
					this.Map.CellHasSpecialResource(x, y), this.Map.CellHasMinorTribeHut(x, y, terrainType));
			}

			if (!this.IsMap)
			{
				foreach (City city in this.Data.Cities)
				{
					if (city.Status != CityStatusEnum.Invalid && IsValid(city.Position))
					{
						int i = (city.Position.Y * Width) + city.Position.X;

						states[i] = HashCode.Combine(states[i], city.PlayerID, city.ActualSize, (int)city.Status, city.FirstFortifiedCityUnits[0],
							city.HasImprovement(ImprovementEnum.CityWalls));
					}
				}

				for (int playerID = 0; playerID < 8; playerID++)
				{
					for (int i = 0; i < 128; i++)
					{
						Unit unit = this.Data.Players[playerID].Units[i];

						if (unit.UnitType != UnitTypeEnum.None && IsValid(unit.Position))
						{
							int cell = (unit.Position.Y * Width) + unit.Position.X;

							states[cell] = HashCode.Combine(states[cell], playerID, i, (int)unit.UnitType, (int)unit.Status, unit.NextUnitID, unit.GoToDestination.X != -1,
								this.Data.HumanPlayerID);
						}
					}
				}
			}

			return states;
		}
		#endregion

		private static bool IsValid(GPoint position) => position.X >= 0 && position.X < Width && position.Y >= 0 && position.Y < Height;
	}
}
