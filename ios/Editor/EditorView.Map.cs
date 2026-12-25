using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv1.Editor;
using OpenCiv1.Graphics;

namespace OpenCiv1.UI
{
	public partial class EditorView
	{
		private enum Tool { Move, Brush, Line, Rectangle, Fill, Pick }

		private static readonly (TerrainTypeEnum Type, string Name, Color Color)[] terrainNames =
		{
			(TerrainTypeEnum.Water, "Ocean", Color.FromRgb(50, 60, 150)), (TerrainTypeEnum.Grassland, "Grassland", Color.FromRgb(70, 130, 40)), (TerrainTypeEnum.Plains, "Plains", Color.FromRgb(130, 130, 60)),
			(TerrainTypeEnum.River, "River", Color.FromRgb(60, 110, 170)), (TerrainTypeEnum.Forest, "Forest", Color.FromRgb(20, 85, 25)), (TerrainTypeEnum.Hills, "Hills", Color.FromRgb(100, 105, 50)),
			(TerrainTypeEnum.Mountains, "Mountains", Color.FromRgb(110, 105, 105)), (TerrainTypeEnum.Desert, "Desert", Color.FromRgb(170, 145, 80)), (TerrainTypeEnum.Swamp, "Swamp", Color.FromRgb(50, 85, 85)),
			(TerrainTypeEnum.Jungle, "Jungle", Color.FromRgb(25, 100, 65)), (TerrainTypeEnum.Tundra, "Tundra", Color.FromRgb(110, 120, 105)), (TerrainTypeEnum.Arctic, "Arctic", Color.FromRgb(140, 155, 170))
		};

		private static string GetTerrainName(TerrainTypeEnum type) => terrainNames.FirstOrDefault(item => item.Type == type).Name ?? type.ToString();

		private static readonly (TerrainImprovementFlagsEnum Flag, string Name)[] improvementNames =
		{
			(TerrainImprovementFlagsEnum.Road, "Road"), (TerrainImprovementFlagsEnum.RailRoad, "Railroad"), (TerrainImprovementFlagsEnum.Irrigation, "Irrigation"),
			(TerrainImprovementFlagsEnum.Mines, "Mine"), (TerrainImprovementFlagsEnum.Fortress, "Fortress"), (TerrainImprovementFlagsEnum.Pollution, "Pollution")
		};

		private static readonly TerrainImprovementFlagsEnum AllImprovements = improvementNames.Aggregate(TerrainImprovementFlagsEnum.None, (flags, item) => flags | item.Flag);

		private Tool tool = Tool.Move;
		private int brushSize = 1;

		// What the tool paints: a terrain, or an improvement which is added or removed
		private TerrainTypeEnum paintTerrain = TerrainTypeEnum.Grassland;
		private TerrainImprovementFlagsEnum paintImprovement = TerrainImprovementFlagsEnum.None;
		private bool eraseImprovement = false;

		private GPoint? selectedCell = null;
		private GPoint strokeStart;
		private GPoint strokeLast;

		private Tool fogTool = Tool.Move;
		private int fogPlayerID = 1;
		private bool fogReveal = true;

		private Tool CurrentTool => (this.tab == Tab.Map) ? this.tool : (this.tab == Tab.Fog) ? this.fogTool : Tool.Move;

		private void UpdateCanvasMode() => this.canvas.PaintWithOneFinger = this.CurrentTool is Tool.Brush or Tool.Line or Tool.Rectangle;

		#region Panels
		private Control CreateMapPanel()
		{
			StackPanel panel = EditorUi.Stack(
				EditorUi.Heading("Tool"),
				EditorUi.Choice(new[] { (Tool.Move, "Move"), (Tool.Brush, "Brush"), (Tool.Line, "Line"), (Tool.Rectangle, "Box"), (Tool.Fill, "Fill"), (Tool.Pick, "Pick") },
					this.tool, value => { this.tool = value; ShowPanel(); }));

			if (this.tool is Tool.Brush or Tool.Line)
			{
				panel.Children.Add(CreateBrushSizeChoice());
			}

			panel.Children.Add(EditorUi.Text(this.tool switch
			{
				Tool.Move => "Drag to move the map, tap a cell to see its details.",
				Tool.Brush => "Drag to paint. Two fingers move the map.",
				Tool.Line => "Drag from the start to the end of the line.",
				Tool.Rectangle => "Drag from one corner to the other one.",
				Tool.Fill => "Tap an area to change all connected cells with the same terrain.",
				_ => "Tap a cell to choose its terrain."
			}));

			WrapPanel terrain = new();

			foreach ((TerrainTypeEnum type, string name, Color color) in terrainNames)
			{
				bool selected = this.paintImprovement == TerrainImprovementFlagsEnum.None && this.paintTerrain == type;
				Button button = EditorUi.Button(name, () => SelectPaint(type, TerrainImprovementFlagsEnum.None, false), new SolidColorBrush(color));
				button.Width = 108;
				button.BorderThickness = new Thickness(3);
				button.BorderBrush = selected ? Brushes.White : Brushes.Transparent;
				button.Padding = new Thickness(4, 0);
				terrain.Children.Add(button);
			}

			panel.Children.Add(EditorUi.Heading("Terrain"));
			panel.Children.Add(terrain);

			void AddImprovements(string title, bool erase)
			{
				panel.Children.Add(EditorUi.Heading(title));

				IEnumerable<(TerrainImprovementFlagsEnum, string)> items = erase ? improvementNames.Select(item => (item.Flag, "No " + item.Name.ToLowerInvariant())).Append((AllImprovements, "Remove everything")) : improvementNames;

				panel.Children.Add(EditorUi.Choice(items, (this.eraseImprovement == erase) ? this.paintImprovement : TerrainImprovementFlagsEnum.None,
					value => SelectPaint(this.paintTerrain, value, erase)));
			}

			AddImprovements("Add improvement", false);
			AddImprovements("Remove improvement", true);

			if (!this.Document.IsMap)
			{
				panel.Children.Add(EditorUi.Heading("Huts"));

				if (this.selectedCell is GPoint cell && this.Document.HasHut(cell))
				{
					panel.Children.Add(EditorUi.Button("Remove the selected hut", () => Apply("Remove hut", () => this.Document.SetHutExplored(cell, true))));
				}

				panel.Children.Add(EditorUi.Row(
					EditorUi.Button("Restore all", () => Apply("Restore huts", () => { foreach (GPoint hut in EditorDocument.AllCells()) this.Document.SetHutExplored(hut, false); })),
					EditorUi.Button("Remove all", () => Apply("Remove huts", () => { foreach (GPoint hut in EditorDocument.AllCells()) this.Document.SetHutExplored(hut, true); }))));
				panel.Children.Add(EditorUi.Text("The places of the huts and special resources depend on the seed in the Game tab."));
			}

			return panel;
		}

		private Control CreateBrushSizeChoice() =>
			EditorUi.Choice(new[] { (1, "1 cell"), (3, "3 × 3"), (5, "5 × 5"), (9, "9 × 9") }, this.brushSize, value => { this.brushSize = value; ShowPanel(); });

		private void SelectPaint(TerrainTypeEnum terrainType, TerrainImprovementFlagsEnum improvement, bool erase)
		{
			this.paintTerrain = terrainType;
			this.paintImprovement = improvement;
			this.eraseImprovement = erase;

			// Choosing a color means that the user wants to paint
			if (this.tool is Tool.Move or Tool.Pick || (this.tool == Tool.Fill && improvement != TerrainImprovementFlagsEnum.None))
			{
				this.tool = Tool.Brush;
			}

			ShowPanel();
		}

		private int startPlayerID = 1;

		private Control CreateStartsPanel()
		{
			StackPanel panel = EditorUi.Stack(EditorUi.Heading("Start positions"),
				EditorUi.Text("Choose a civilization and tap its start on the map. The game chooses a good place for the others."));

			for (int i = 1; i < 8; i++)
			{
				int player = i;
				GPoint position = this.Document.StartPositions[i];
				Button remove = EditorUi.Button("✕", () => Apply("Start position", () => this.Document.SetStartPosition(player, null)));
				remove.IsEnabled = position.X != -1;
				Avalonia.Automation.AutomationProperties.SetName(remove, $"Remove start {i}");

				Control item = EditorUi.ListItem($"{i}  {this.Document.GetPlayerName(i)}", (position.X == -1) ? "Automatic" : $"{position.X}, {position.Y}", () =>
				{
					this.startPlayerID = player;
					ShowOverlays();
					ShowPanel();

					if (this.Document.StartPositions[player].X != -1)
					{
						this.canvas.CenterOn(this.Document.StartPositions[player], false);
					}
				}, remove);

				panel.Children.Add(new Border { Child = item, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(10), BorderBrush = (i == this.startPlayerID) ? Brushes.White : Brushes.Transparent });
			}

			panel.Children.Add(EditorUi.Row(
				EditorUi.Button("Fill the others", () => Apply("Start positions", this.Document.FillStartPositions)),
				EditorUi.Button("Remove all", () => Apply("Start positions", this.Document.ClearStartPositions))));

			return panel;
		}

		private readonly int[] worldOptions = { 1, 1, 1, 1 };

		private Control CreateWorldPanel()
		{
			EditorDocument document = this.Document;

			StackPanel panel = EditorUi.Stack(
				EditorUi.Heading("Map"),
				EditorUi.TextInput("Name", document.Name, 40, value => Apply("Name", () => document.Name = value.Trim())),
				EditorUi.TextInput("Description", document.Description, 200, value => Apply("Description", () => document.Description = value.Trim())),
				EditorUi.Text(DescribeWorld()),
				EditorUi.Button("Edit the tiles", () => { this.tool = Tool.Brush; SelectTab(Tab.Map); }, EditorUi.AccentBrush),
				EditorUi.Heading("Special resources and huts"),
				EditorUi.Number("Seed", document.Seed, 0, 0x7fff, 1, value => Apply("Seed", () => document.SetSeed(value))),
				EditorUi.Button("Other places", () => Apply("Seed", () => document.SetSeed(Random.Shared.Next(0x8000)))),
				EditorUi.Heading("New random map"));

			(string, string[])[] options =
			{
				("Land mass", new[] { "Small", "Normal", "Large" }), ("Temperature", new[] { "Cool", "Temperate", "Warm" }),
				("Climate", new[] { "Arid", "Normal", "Wet" }), ("Age", new[] { "3 billion", "4 billion", "5 billion" })
			};

			for (int i = 0; i < options.Length; i++)
			{
				int option = i;
				panel.Children.Add(EditorUi.Text(options[i].Item1));
				panel.Children.Add(EditorUi.Choice(options[i].Item2.Select((text, value) => (value, text)), this.worldOptions[i], value => { this.worldOptions[option] = value; ShowPanel(); }));
			}

			void Generate(int seed) => Apply("Random map", () => document.GenerateRandomMap(this.worldOptions[0], this.worldOptions[1], this.worldOptions[2], this.worldOptions[3], seed));

			panel.Children.AddRange(new Control[]
			{
				EditorUi.Row(EditorUi.Button("Generate", () => Generate(Random.Shared.Next(0x8000)), EditorUi.AccentBrush), EditorUi.Button("Generate with this seed", () => Generate(document.Seed))),
				EditorUi.Heading("Replace the map"),
				EditorUi.Row(
					EditorUi.Button("Earth", () => Apply("Earth", document.LoadEarthMap)),
					EditorUi.Button("Only ocean", () => Apply("Only ocean", () => document.Clear(TerrainTypeEnum.Water))),
					EditorUi.Button("Only land", () => Apply("Only land", () => document.Clear(TerrainTypeEnum.Grassland)))),
				EditorUi.Heading("Change the whole map"),
				EditorUi.Row(
					EditorUi.Button("Add polar caps", () => Apply("Polar caps", document.AddPolarCaps)),
					EditorUi.Button("Mirror ↔", () => Apply("Mirror", document.FlipHorizontally)),
					EditorUi.Button("Mirror ↕", () => Apply("Mirror", document.FlipVertically))),
				EditorUi.Row(
					EditorUi.Button("← 10", () => Apply("Shift", () => document.Shift(-10))), EditorUi.Button("← 1", () => Apply("Shift", () => document.Shift(-1))),
					EditorUi.Button("1 →", () => Apply("Shift", () => document.Shift(1))), EditorUi.Button("10 →", () => Apply("Shift", () => document.Shift(10)))),
				EditorUi.Button("Remove all improvements", () => Apply("Remove improvements", () => document.RemoveImprovements(EditorDocument.AllCells(), AllImprovements)))
			});

			return panel;
		}

		private string DescribeWorld()
		{
			int land = EditorDocument.AllCells().Count(cell => this.Document.GetTerrain(cell) != TerrainTypeEnum.Water);
			int sites = EditorDocument.AllCells().Count(cell => this.Document.GetSiteValue(cell) > 0);
			int continents = EditorDocument.AllCells().Where(cell => this.Document.GetTerrain(cell) != TerrainTypeEnum.Water && !MapAnalysis.IsPolarCap(this.Document.GetTerrain(cell), cell.Y))
				.Select(this.Document.GetGroup).Distinct().Count();

			return $"{land * 100 / (EditorDocument.Width * EditorDocument.Height)}% land, {((continents > 14) ? "more than 14" : continents)} continents, {sites} city sites";
		}

		private Control CreateFogPanel()
		{
			EditorDocument document = this.Document;

			return EditorUi.Stack(
				EditorUi.Heading("What a civilization has explored"),
				CreatePlayerSelect("Civilization", this.fogPlayerID, false, value => { this.fogPlayerID = value; ShowOverlays(); ShowPanel(); }),
				EditorUi.Heading("Tool"),
				EditorUi.Choice(new[] { (Tool.Move, "Move"), (Tool.Brush, "Brush"), (Tool.Rectangle, "Box") }, this.fogTool, value => { this.fogTool = value; ShowPanel(); }),
				CreateBrushSizeChoice(),
				EditorUi.Choice(new[] { (true, "Reveal"), (false, "Hide") }, this.fogReveal, value =>
				{
					this.fogReveal = value;

					if (this.fogTool == Tool.Move)
					{
						this.fogTool = Tool.Brush;
					}

					ShowPanel();
				}),
				EditorUi.Heading("Whole map"),
				EditorUi.Row(
					EditorUi.Button("Reveal all", () => Apply("Reveal the map", () => document.SetVisibility(EditorDocument.AllCells(), this.fogPlayerID, true))),
					EditorUi.Button("Hide all", () => Apply("Hide the map", () => document.SetVisibility(EditorDocument.AllCells(), this.fogPlayerID, false)))),
				EditorUi.Text("The dark cells are not explored yet."));
		}
		#endregion

		#region Touch
		private void SelectCell(GPoint cell)
		{
			this.selectedCell = cell;
			this.canvas.Selection = cell;

			if (!this.Document.IsMap)
			{
				int cityID = this.Document.GetCityID(cell);

				if (cityID != -1)
				{
					this.selectedCityID = cityID;
					this.playerID = this.Document.GetCity(cityID).PlayerID;
				}
				else if (this.Document.GetUnitsAt(cell) is { Count: > 0 } units)
				{
					this.playerID = units[0].PlayerID;
				}
			}

			ShowCellInfo();
			ShowPanel();
			this.canvas.InvalidateVisual();
		}

		private void Canvas_Tapped(GPoint cell)
		{
			if (this.tab == Tab.Map && this.tool == Tool.Fill)
			{
				Apply("Fill", () => Paint(this.Document.GetAreaCells(cell)));
			}
			else if (this.tab == Tab.Map && this.tool == Tool.Pick)
			{
				SelectPaint(this.Document.GetTerrain(cell), TerrainImprovementFlagsEnum.None, false);
			}
			else if (this.tab == Tab.Starts)
			{
				this.selectedCell = cell;

				if (Apply("Start position", () => this.Document.SetStartPosition(this.startPlayerID, cell)) &&
					Enumerable.Range(1, 7).FirstOrDefault(i => this.Document.StartPositions[i].X == -1) is int next && next != 0)
				{
					// Continue with the next one
					this.startPlayerID = next;
					ShowOverlays();
					ShowPanel();
				}
			}
			else if (!TapUnitsOrCities(cell))
			{
				SelectCell(cell);
			}
		}

		private void Paint(IEnumerable<GPoint> cells)
		{
			if (this.tab == Tab.Fog)
			{
				this.Document.SetVisibility(cells, this.fogPlayerID, this.fogReveal);
			}
			else if (this.paintImprovement == TerrainImprovementFlagsEnum.None)
			{
				this.Document.SetTerrain(cells, this.paintTerrain);
			}
			else if (this.eraseImprovement)
			{
				this.Document.RemoveImprovements(cells, this.paintImprovement);
			}
			else
			{
				this.Document.AddImprovement(cells, this.paintImprovement);
			}
		}

		private void Canvas_StrokeStarted(GPoint cell)
		{
			this.strokeStart = cell;
			this.strokeLast = cell;
			this.Document.ResetSkippedCellCount();
			this.Document.Begin((this.tab == Tab.Fog) ? "Fog of war" : "Paint");

			if (this.CurrentTool == Tool.Brush)
			{
				PaintStroke(cell);
			}
			else
			{
				ShowPreview(cell);
			}
		}

		private void Canvas_StrokeMoved(GPoint cell)
		{
			if (cell == this.strokeLast)
				return;

			if (this.CurrentTool == Tool.Brush)
			{
				PaintStroke(cell);
			}
			else
			{
				ShowPreview(cell);
			}
		}

		/// <summary>
		/// Paints from the last position, a fast finger skips cells
		/// </summary>
		private void PaintStroke(GPoint cell)
		{
			Paint(this.Document.GetLineCells(this.strokeLast, cell, this.brushSize));
			this.strokeLast = cell;

			if (this.tab == Tab.Fog)
			{
				ShowOverlays();
			}
			else
			{
				this.canvas.UpdatePicture(this.Document.Picture, this.Document.Draw());
			}
		}

		private IEnumerable<GPoint> GetShapeCells(GPoint end) => (this.CurrentTool == Tool.Line) ?
			this.Document.GetLineCells(this.strokeStart, end, this.brushSize) : this.Document.GetRectangleCells(this.strokeStart, end);

		private void ShowPreview(GPoint cell)
		{
			this.strokeLast = cell;
			this.canvas.Preview = GetShapeCells(cell).ToHashSet();
			this.canvas.InvalidateVisual();
		}

		private void Canvas_StrokeEnded()
		{
			this.canvas.Preview = Array.Empty<GPoint>();

			try
			{
				if (this.CurrentTool != Tool.Brush)
				{
					Paint(GetShapeCells(this.strokeLast));
				}

				this.Document.Commit();
				ShowSkippedCells();
			}
			catch (Exception e)
			{
				this.Document.Cancel();
				ShowMessage($"This change failed: {e.Message}");
				Console.WriteLine(e);
			}

			ShowDocument();
		}

		private void Canvas_StrokeCancelled()
		{
			this.canvas.Preview = Array.Empty<GPoint>();
			this.Document.Cancel();
			ShowDocument();
		}
		#endregion
	}
}
