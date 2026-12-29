#if EXPANDED
using OpenCiv1.Editor;
using OpenCiv1.Enhancements;
using OpenCiv1.Graphics;
using SkiaSharp;

namespace OpenCiv1.Tests
{
	/// <summary>
	/// Worlds with 160 x 100 cells and open poles
	/// </summary>
	public static partial class Program
	{
		private static readonly Dictionary<string, (byte[] Save, GBitmap Map)> worlds = new();

		private static void RunLargeWorlds()
		{
			Run("large: Earth", () => TestWorld("Earth", 2, new() { LargeWorld = true, Length = GameLength.Long }));
			Run("large: random world", () => TestWorld("Random", 0, new() { LargeWorld = true }));
			Run("large: customized world", () => TestWorld("Customized", 3, new() { LargeWorld = true, OpenPoles = false }));
			Run("large: normal size with open poles", () => TestWorld("Poles", 0, new() { OpenPoles = true }));
			Run("large: normal world", () => TestWorld("Normal", 0, new()));
			Run("large: questions of Customize World", TestWorldQuestions);
			Run("large: saved games", TestLargeSaves);
			Run("large: the way over the poles", TestPoles);
			Run("large: moves over the poles", TestPoleMoves);
			Run("large: view of the poles", TestPoleView);
			Run("large: zoom map, film and sharing", TestLargePages);
			Run("large: more than 128 cities", TestManyCities);
			Run("large: turns", TestLargeTurns);

			if (Environment.GetEnvironmentVariable("LARGEGAME")?.Split(',').Select(int.Parse).ToArray() is [int menu, int turns, int seconds])
			{
				Run("simulation of a large world", () => SimulateLarge(menu, turns, seconds));
			}
		}

		private static (byte[] Save, GBitmap Map) Store(OpenCiv1Game game)
		{
			using MemoryStream stream = new();
			game.LoadAndSave.WriteGameData(stream);
			GBitmap map = new(game.GameData.Map.Width, game.GameData.Map.Height);
			game.GameData.Map.Pixels.CopyTo(map.Pixels, 0);

			return (stream.ToArray(), map);
		}

		/// <summary>A game that isn't running, to look at it and to change it</summary>
		private static OpenCiv1Game Load((byte[] Save, GBitmap Map) file)
		{
			OpenCiv1Game game = EditorDocument.NewMap("").Game;
			GBitmap map = new(file.Map.Width, file.Map.Height);
			file.Map.Pixels.CopyTo(map.Pixels, 0);
			game.LoadAndSave.LoadGame(file.Save, map);

			return game;
		}

		private static (byte[] Save, GBitmap Map) GetWorld(string name, int menu, GameRules rules)
		{
			if (!worlds.TryGetValue(name, out var file))
			{
				OpenCiv1Game game = new(null!) { NewGameRules = rules };
				game.MapInitAndIntro.ShowStory = false;
				using RunningGame running = new(game, menu);
				running.SavePicture($"world-{name}");
				worlds[name] = file = Store(game);
			}

			return file;
		}

		private static (byte[] Save, GBitmap Map) GetEarth() => GetWorld("Earth", 2, new() { LargeWorld = true, Length = GameLength.Long });

		private static void SaveMap(OpenCiv1Game game, string name)
		{
			SKColor[] colors = { new(231, 214, 123), new(199, 173, 90), new(90, 173, 57), new(24, 99, 33), new(148, 123, 74), new(107, 99, 99), new(173, 181, 165), new(247, 247, 255), new(74, 107, 90), new(16, 132, 74), new(24, 57, 148), new(74, 140, 231) };
			const int size = 6;
			using SKBitmap bitmap = new(game.GameData.MapWidth * size, game.GameData.MapHeight * size);

			for (int y = 0; y < bitmap.Height; y++)
			{
				for (int x = 0; x < bitmap.Width; x++)
				{
					bitmap.SetPixel(x, y, colors[(int)game.MapManagement.GetTerrainType(x / size, y / size)]);
				}
			}

			foreach (Player player in game.GameData.Players.Skip(1))
			{
				foreach (Unit unit in player.Units.Where(unit => unit.UnitType != UnitTypeEnum.None))
				{
					for (int i = 0; i < size * size; i++)
					{
						bitmap.SetPixel((unit.Position.X * size) + (i % size), (unit.Position.Y * size) + (i / size), SKColors.Red);
					}
				}
			}

			using FileStream stream = File.Create(Path.Combine(Path.GetTempPath(), $"OpenCiv1 {name}.png"));
			bitmap.Encode(stream, SKEncodedImageFormat.Png, 100);
		}

		private static void TestWorld(string name, int menu, GameRules rules)
		{
			WorldInfo world = rules.World;
			OpenCiv1Game game = Load(GetWorld(name, menu, rules));
			GameData data = game.GameData;
			MapManagement map = game.MapManagement;

			SaveMap(game, $"map-{name}");
			Expect(data.MapWidth == world.Width && data.MapHeight == world.Height && data.OpenPoles == world.OpenPoles && data.Map.Width == world.Width * 4 && data.Cities.Length == world.CityCount, "The world has the wrong size");
			Expect(!game.Rules.LargeWorld, "The choice for new games is stored in the game");

			if (menu == 3)
			{
				Expect(game.Rules.Length == GameLength.Long, "A customized large world should suggest the long game");
			}

			int land = 0, ice = 0, rivers = 0, buildSites = 0;

			for (int y = 0; y < world.Height; y++)
			{
				for (int x = 0; x < world.Width; x++)
				{
					TerrainTypeEnum terrain = map.GetTerrainType(x, y);
					if (terrain != TerrainTypeEnum.Water) land++;
					if (terrain == TerrainTypeEnum.Arctic) ice++;
					if (terrain == TerrainTypeEnum.River) rivers++;
					if (map.GetBuildLocationScore(x, y) >= 8) buildSites++;
					if (y is 0 || y == world.Height - 1) Expect(terrain is TerrainTypeEnum.Arctic or TerrainTypeEnum.Tundra, $"There is {terrain} at the pole");
				}
			}

			Player[] players = data.Players.Skip(1).Where(player => player.Units.Any(unit => unit.UnitType == UnitTypeEnum.Settler)).ToArray();
			GPoint[] starts = players.Select(player => player.Units.First(unit => unit.UnitType == UnitTypeEnum.Settler).Position).ToArray();
			int nearest = starts.SelectMany((a, i) => starts.Skip(i + 1).Select(b => map.GetDistance(a, b))).DefaultIfEmpty(99).Min();
			Console.WriteLine($"         {name}: land {100 * land / (world.Width * world.Height)} %, ice {ice}, rivers {rivers}, good sites {buildSites}, continents {string.Join(" ", data.Continents.Select(item => (int)item.Size).Where(size => size > 0).OrderDescending().Take(8))}, {players.Length} civilizations, nearest {nearest}, starts {string.Join(" ", starts)}");
			Expect(land > world.Width * world.Height / 8 && land < world.Width * world.Height * 6 / 10, "There is too much or too little land");
			// The generator of the original leaves nearly no rivers
			Expect((rivers > world.Width / 4 || !world.IsLarge) && buildSites > world.Width / 2, "There are too few rivers or places for cities");
			Expect(players.Length == 7 && nearest >= (menu == 2 ? 2 : 3), "The civilizations start in the wrong places");
			Expect(starts.All(cell => cell.Y > 1 && cell.Y < world.Height - 2 && map.GetTerrainType(cell) != TerrainTypeEnum.Water), "Somebody starts in the sea");
		}

		private static void TestWorldQuestions()
		{
			EnhancementSettings.Set(Enhancement.ReadableMessages, true);

			try
			{
				GameRules rules = new();
				OpenCiv1Game game = new(null!) { NewGameRules = rules };
				game.GlobalPreferences.Debug.FastMode = true;
				game.MapInitAndIntro.ShowStory = false;
				Exception? error = null;
				Thread thread = new(() =>
				{
					try { game.Start(); }
					catch (Exception e) { error = e; }
				}, 16 * 1024 * 1024) { IsBackground = true };
				thread.Start();

				List<string> questions = new();
				DateTime end = DateTime.Now.AddSeconds(30);

				while (questions.Count < 12 && error == null && DateTime.Now < end && !questions.Any(text => text.StartsWith("Difficulty")))
				{
					ReadableMessage? message = game.MenuBoxDialog.Message;

					if (message == null || message.Answer != ReadableMessage.NoAnswer)
					{
						lock (OpenCiv1Game.KeyboardAndMouseLock)
						{
							if (questions.Count == 0 && game.Keys.Count == 0) game.Keys.Enqueue(0x20);
						}

						Thread.Sleep(20);
						continue;
					}

					Thread.Sleep(100);
					lock (OpenCiv1Game.KeyboardAndMouseLock) SaveScreen(game, $"question {questions.Count}");
					questions.Add($"{message.Text}: {string.Join(", ", message.Options.Select(option => option.Text))}");
					// 1: Customize World, 6: large, 7: closed, 8: long
					message.Choose((questions.Count == 1) ? 3 : (questions.Count == 6) ? 1 : (questions.Count == 7) ? 0 : (questions.Count == 8) ? 2 : 1);
				}

				Console.WriteLine("         " + string.Join("\n         ", questions));
				bool right = questions.Count > 8 && questions[5].Contains("WORLD SIZE") && questions[6].Contains("POLES") && questions[7].Contains("GAME LENGTH");
				WorldInfo world = rules.World;
				int width = game.GameData.MapWidth;
				game.OnApplicationExit();
				thread.Join(5000);
				Expect(right && error is null or ApplicationExitException, $"Other questions, {error}");
				Expect(world == new WorldInfo(160, 100, false) && rules.Length == GameLength.Long && width == 160, "The answers are ignored");
			}
			finally
			{
				EnhancementSettings.SetAll(false);
			}
		}

		private static void TestLargeSaves()
		{
			var file = GetEarth();
			Expect(file.Save.AsSpan(0, 8).SequenceEqual("OCIVEXP2"u8), "The header is wrong");
			Expect(EditorFiles.IsValidSave(file.Save), "The game isn't accepted");

			OpenCiv1Game game = Load(file);
			// The far corner of everything
			game.GameData.Cities[249].Status = CityStatusEnum.None;
			game.GameData.Cities[249].Position = new GPoint(159, 97);
			game.GameData.Cities[249].PlayerID = 3;
			game.GameData.Cities[249].ActualSize = 5;
			game.GameData.MapVisibility[159, 99] = 0x2b;
			game.GameData.WonderCityID[2] = 249;
			game.GameData.WonderCityID[3] = game.GameData.DestroyedWonderCityID;
			game.GameData.Players[3].Units[127].UnitType = UnitTypeEnum.Bomber;
			game.GameData.Players[3].Units[127].Position = new GPoint(158, 99);
			game.GameData.Players[3].Units[127].HomeCityID = 249;
			var changed = Store(game);
			OpenCiv1Game again = Load(changed);
			Expect(Store(again).Save.SequenceEqual(changed.Save), "The file has changed");
			Unit unit = again.GameData.Players[3].Units[127];
			Expect(again.GameData.Cities[249].Position == new GPoint(159, 97) && again.GameData.Cities[249].ActualSize == 5 && again.GameData.MapVisibility[159, 99] == 0x2b && again.GameData.WonderCityID[2] == 249 &&
				again.GameData.WonderCityID[3] == 250 && unit.Position == new GPoint(158, 99) && unit.HomeCityID == 249, "Something is lost");

			// The files on the device: a picture and the data
			string save = Path.Combine(OpenCiv1Game.ResourcePath, "LARGE.SVE");
			Expect(game.LoadAndSave.SaveGameData(save), "It can't be stored");
			OpenCiv1Game file2 = EditorDocument.NewMap("").Game;
			Expect(file2.LoadAndSave.LoadGameData(save) && Store(file2).Save.SequenceEqual(changed.Save), "It can't be read from the file");
			File.Delete(save);

			// Broken or newer files give an error and no crash
			byte[] newer = changed.Save.ToArray();
			newer[7] = (byte)'3';
			Expect(!EditorFiles.IsValidSave(newer) && !EditorFiles.IsValidSave(changed.Save[..^9]), "A wrong file is accepted");
		}

		private static void TestPoles()
		{
			OpenCiv1Game game = Load(GetEarth());
			MapManagement map = game.MapManagement;
			int x = 10, y = -1;

			map.WrapPoles(ref x, ref y);
			Expect(x == 90 && y == 0, $"North of the pole is {x}, {y}");
			(x, y) = (150, 100);
			map.WrapPoles(ref x, ref y);
			Expect(x == 70 && y == 99, $"South of the pole is {x}, {y}");
			Expect(map.GetDistance(10, 1, 90, 1) == 3 && map.GetDistance(10, 98, 90, 98) == 3 && map.GetDistance(10, 50, 20, 50) == 10, "The distance is wrong");

			// All the ways lead to the target
			Random random = new(5);

			for (int i = 0; i < 20000; i++)
			{
				GPoint start = new(random.Next(160), random.Next(100)), end = new(random.Next(160), random.Next(100));
				GPoint offset = map.GetDistanceOffset(start, end), back = map.GetDistanceOffset(end, start);
				GPoint there = map.Step(start, offset);
				Expect(there == end, $"{start} + {offset} is {there}, not {end}");
				Expect(map.GetDistance(offset.X, offset.Y) == map.GetDistance(back.X, back.Y), $"{start} to {end} is longer than back");
			}

			// Closed poles
			game.GameData.SetWorld(160, 100, false);
			Expect(map.GetDistance(10, 1, 90, 1) == 80 && !map.ValidateMapCoordinates(5, -1), "The poles aren't closed");
		}

		/// <summary>A game where the person has only this unit</summary>
		private static (byte[] Save, GBitmap Map) CreateUnitGame(UnitTypeEnum type, GPoint position, bool openPoles = true)
		{
			OpenCiv1Game game = Load(GetEarth());
			int id = game.GameData.HumanPlayerID;

			game.GameData.SetWorld(160, 100, openPoles);

			// Whoever has neither cities nor settlers has lost, so they stay and sleep
			foreach (Unit unit in game.GameData.Players[id].Units.Where(unit => unit.UnitType != UnitTypeEnum.None))
			{
				unit.Status |= UnitStatusEnum.Fortified;
			}

			Unit created = game.GameData.Players[id].Units[game.UnitManagement.F0_1866_0cf5_CreateUnit(id, type, position.X, position.Y)];
			created.RemainingMoves = (short)(game.GameData.Units[(int)type].MoveCount * 3);

			return Store(game);
		}

		private static GPoint Move(UnitTypeEnum type, GPoint start, int key, int count, bool openPoles = true, string? picture = null)
		{
			using RunningGame running = new(new OpenCiv1Game(null!) { StartupGame = CreateUnitGame(type, start, openPoles) });
			GameData data = running.Game.GameData;
			Unit unit = data.Players[data.HumanPlayerID].Units.First(item => item.UnitType == type);
			Expect(unit.Position == start, "The unit isn't there");

			for (int i = 0; i < count; i++)
			{
				running.Wait(() => running.Game.OrdersUnitID == unit.ID, "The unit doesn't wait for orders");
				running.Press(key);
				Thread.Sleep(400);
			}

			running.WaitForOrders(0x1b);

			if (picture != null)
			{
				running.SavePicture(picture);
			}

			return unit.Position;
		}

		private static void TestPoleMoves()
		{
			const int north = 0x4800, south = 0x5000;
			(string Name, UnitTypeEnum Type, GPoint Start, int Key, int Count, bool Open, GPoint End)[] moves =
			{
				("bomber north", UnitTypeEnum.Bomber, new(20, 0), north, 1, true, new(100, 0)),
				("bomber south", UnitTypeEnum.Bomber, new(150, 99), south, 1, true, new(70, 99)),
				("legion north", UnitTypeEnum.Legion, new(20, 0), north, 1, true, new(100, 0)),
				("legion south", UnitTypeEnum.Legion, new(20, 99), south, 1, true, new(100, 99)),
				("closed pole", UnitTypeEnum.Bomber, new(20, 0), north, 1, false, new(20, 0))
			};
			string?[] errors = new string?[moves.Length];

			Parallel.For(0, moves.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i =>
			{
				var move = moves[i];
				GPoint end = Move(move.Type, move.Start, move.Key, move.Count, move.Open, $"pole-{move.Name}");
				errors[i] = (end == move.End) ? null : $"{move.Name}: at {end} and not at {move.End}";
			});

			Expect(errors.All(error => error == null), string.Join("; ", errors.Where(error => error != null)));

			// Ships: from the open sea under the northern ice, and never into the southern one
			OpenCiv1Game game = Load(GetEarth());
			MapManagement map = game.MapManagement;
			GPoint sea = EditorPoints(160, 100).First(cell => cell.Y == 4 && map.GetTerrainType(cell) == TerrainTypeEnum.Water && map.IsNorthernIce(cell.X, 3) && map.GetTerrainType(cell.X, 3) != TerrainTypeEnum.Water);
			GPoint southSea = EditorPoints(160, 100).First(cell => cell.Y > 80 && map.GetTerrainType(cell) == TerrainTypeEnum.Water && map.GetTerrainType(cell.X, cell.Y + 1) == TerrainTypeEnum.Arctic);
			(string Name, UnitTypeEnum Type, GPoint Start, int Key, GPoint End)[] ships =
			{
				("submarine", UnitTypeEnum.Submarine, sea, north, new(sea.X, 3)),
				("cruiser", UnitTypeEnum.Cruiser, sea, north, sea),
				("submarine in the south", UnitTypeEnum.Submarine, southSea, south, southSea)
			};
			errors = new string?[ships.Length];

			Parallel.For(0, ships.Length, i =>
			{
				var move = ships[i];
				GPoint end = Move(move.Type, move.Start, move.Key, 1, true, $"pole-{move.Name}");
				errors[i] = (end == move.End) ? null : $"{move.Name}: at {end} and not at {move.End}";
			});

			Expect(errors.All(error => error == null), string.Join("; ", errors.Where(error => error != null)));

			// Go To takes the short way
			foreach ((UnitTypeEnum type, GPoint start, GPoint end, UnitMovementTypeEnum movement) in new[]
			{
				(UnitTypeEnum.Bomber, new GPoint(20, 3), new GPoint(100, 3), UnitMovementTypeEnum.Air),
				(UnitTypeEnum.Submarine, sea, EditorPoints(160, 100).Where(cell => cell.Y == 4 && map.GetTerrainType(cell) == TerrainTypeEnum.Water).MinBy(cell => Math.Abs(cell.X - ((sea.X + 80) % 160))), UnitMovementTypeEnum.Water)
			})
			{
				int playerID = game.GameData.HumanPlayerID;
				Unit unit = game.GameData.Players[playerID].Units[game.UnitManagement.F0_1866_0cf5_CreateUnit(playerID, type, start.X, start.Y)];
				unit.PlayerID = (short)playerID;
				unit.GoToDestination = end;
				unit.GoToNextDirection = -1;
				List<GPoint> way = new() { start };

				while (unit.Position != end && way.Count < 60)
				{
					int direction = game.UnitGoTo.GetNextGoToMove(unit, false);
					Expect(direction > 0, $"{type}: no way after {string.Join(" ", way)}");
					unit.Position = map.Step(unit.Position, game.MoveDirections[direction]);
					way.Add(unit.Position);
				}

				Console.WriteLine($"         {type}: {string.Join(" ", way)}");
				Expect(way.Count < 25, $"{type} takes a long way");
			}
		}

		private static IEnumerable<GPoint> EditorPoints(int width, int height) => Enumerable.Range(0, width * height).Select(i => new GPoint(i % width, i / width));

		private static void TestPoleView()
		{
			OpenCiv1Game game = Load(GetEarth());
			MapManagement map = game.MapManagement;
			GameData data = game.GameData;
			data.HumanPlayerID = (short)Math.Max(1, (int)data.HumanPlayerID);

			foreach (GPoint cell in EditorPoints(160, 100))
			{
				data.MapVisibility[cell.X, cell.Y] = 0xffff;
			}

			foreach ((int x, int y, string name) in new[] { (30, -5, "north"), (60, 93, "south"), (70, 20, "europe") })
			{
				map.DrawVisibleMap(data.HumanPlayerID, x, y);
				SaveScreen(game, $"view-{name}");
				HashSet<GPoint> cells = new();

				// A touch finds the cell that is drawn there
				for (int row = 0; row < 12; row++)
				{
					for (int column = 0; column < 15; column++)
					{
						GPoint position = new(80 + (column * 16), 8 + (row * 16));
						GPoint cell = map.GetCellAt(new GPoint(position.X + 7, position.Y + 7));
						Expect(cell.X is >= 0 and < 160 && cell.Y is >= 0 and < 100 && cells.Add(cell), $"{name}: the cell {cell} at {position} is wrong");
						GPoint back = map.GetScreenPosition(cell.X, cell.Y);
						Expect(back == position, $"{name}: the cell {cell} is at {back} and not at {position}");
					}
				}
			}
		}

		private static void TestLargePages()
		{
			OpenCiv1Game prepared = Load(GetEarth());
			int human = prepared.GameData.HumanPlayerID;

			foreach (GPoint cell in EditorPoints(160, 100))
			{
				prepared.GameData.MapVisibility[cell.X, cell.Y] |= (ushort)(1 << human);
			}

			var file = Store(prepared);

			// The file on the device: the editor refuses it, everything that only reads it works
			string path = Path.Combine(OpenCiv1Game.ResourcePath, "LARGE.MAP");
			Expect(prepared.LoadAndSave.SaveGameData(Path.ChangeExtension(path, ".SVE")), "It can't be stored");
			EditorFile item = new() { Kind = EditorFileKind.Save, Path = path, Title = "Large" };
			ExpectMessage(() => EditorDocument.Open(item), "large world");
			EditorDocument document = EditorDocument.OpenToRead(item);
			Expect(document.Game.GameData.IsLargeWorld, "The world isn't large");
			MapFilm film = MapFilm.Create(document.Game, true);
			int pictures = 0;
			film.Draw(document.Game.Graphics.GetFont(1), (_, _) => pictures++);
			MapFilm again = MapFilm.Read(film.Write());
			Expect(pictures > 0 && again.MapWidth == 160 && again.Cells.Length == 16000, "The film is wrong");
			File.WriteAllBytes(Path.Combine(Path.GetTempPath(), "OpenCiv1 film.gif"), film.CreateGif(document.Game.Graphics.GetFont(1)));

			SharedFile shared = SharedFile.Create(item);
			Expect(SharedFile.Read(shared.Write()).OpenDocument().Game.GameData.IsLargeWorld, "A shared game is lost");
			File.Delete(path);
			File.Delete(Path.ChangeExtension(path, ".SVE"));

			// The zoom map
			using RunningGame running = new(new OpenCiv1Game(null!) { StartupGame = file });
			OpenCiv1Game game = running.Game;
			int[] pixels = Array.Empty<int>();
			int width = 0;
			WorldPage? page = null;
			game.WorldMap.Active = true;
			running.Wait(() => (page = game.WorldMap.Take((picture, cells, _) => { pixels = picture.ToArray(); width = cells; })) != null, "There is no picture");
			Expect(width == 160 && pixels.Length == 160 * 16 * 100 * 16, $"The picture has {width} columns and {pixels.Length} points");
			using SKBitmap bitmap = new(2560, 1600, SKColorType.Bgra8888, SKAlphaType.Opaque);
			System.Runtime.InteropServices.Marshal.Copy(pixels, 0, bitmap.GetPixels(), pixels.Length);
			using SKBitmap small = bitmap.Resize(new SKImageInfo(1280, 800), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
			using FileStream stream = File.Create(Path.Combine(Path.GetTempPath(), "OpenCiv1 zoom.png"));
			small.Encode(stream, SKEncodedImageFormat.Png, 100);

			// Go to a place on the other side of the pole
			Unit unit = game.GameData.Players[human].Units[game.OrdersUnitID];
			GPoint start = unit.Position;
			GPoint next = Enumerable.Range(1, 8).Select(i => game.MapManagement.Step(start, game.MoveDirections[i])).First(cell => game.MapManagement.GetTerrainType(cell) != TerrainTypeEnum.Water);
			game.WorldMap.Touch(next, true);
			running.Wait(() => unit.Position == next, "The unit doesn't move");
		}

		private static void TestManyCities()
		{
			OpenCiv1Game game = Load(GetEarth());
			GameData data = game.GameData;
			MapManagement map = game.MapManagement;
			int count = 0;
			// A person would be asked for the names
			int[] computers = Enumerable.Range(1, 7).Where(player => player != data.HumanPlayerID).ToArray();

			foreach (GPoint cell in EditorPoints(160, 100).Where(cell => cell.X % 3 == 0 && cell.Y % 3 == 0 && cell.Y is > 4 and < 90))
			{
				if (map.GetTerrainType(cell) is TerrainTypeEnum.Water or TerrainTypeEnum.Arctic || map.GetCellActiveUnitID(cell.X, cell.Y) != -1 || count >= 260)
					continue;

				game.GameEngine.F20_0000_0000_FindNewCity(computers[count % computers.Length], cell.X, cell.Y, 3);
				count++;
			}

			int cities = data.Cities.Count(city => city.Status != CityStatusEnum.Invalid);
			Console.WriteLine($"         {count} attempts, {cities} cities");
			Expect(cities is > 200 and <= 250, "The large world doesn't have enough cities");

			using RunningGame running = new(new OpenCiv1Game(null!) { StartupGame = Store(game) });
			int turn = running.Game.GameData.TurnCount;
			PlayTurns(running, turn + 5, 90);
			running.SavePicture("many-cities");
		}

		private static void PlayTurns(RunningGame running, int turn, int seconds)
		{
			OpenCiv1Game game = running.Game;
			DateTime end = DateTime.Now.AddSeconds(seconds);
			int[] keys = { 0xd, 0xd, 0x20, 0xd, 0x1b, '4', 0xd, '1' };
			int i = 0;
			DateTime next = DateTime.Now;

			while (game.GameData.TurnCount < turn && game.Var_dc48_GameEndType == 0)
			{
				if (DateTime.Now > end)
				{
					running.SavePicture("stopped");
				}

				Expect(DateTime.Now < end, $"Only turn {game.GameData.TurnCount}");
				running.Wait(() => !running.Stopped, "");

				if (game.Keys.Count == 0 && DateTime.Now >= next)
				{
					bool orders = game.OrdersUnitID >= 0;
					running.Press(orders ? 0x20 : keys[i++ % keys.Length]);
					next = DateTime.Now.AddMilliseconds(orders ? 0 : 20);
				}

				Thread.Sleep(1);
			}
		}

		/// <summary>
		/// A long game between the computer players in a large world, to find crashes and to measure the time: LARGEGAME="menu index,turns,seconds"
		/// </summary>
		private static void SimulateLarge(int menu, int turns, int seconds)
		{
			OpenCiv1Game prepared = Load(GetWorld($"Long{menu}", menu, new() { LargeWorld = true, Length = GameLength.Long, SmartOpponents = true }));
			int human = prepared.GameData.HumanPlayerID;

			// The person does nothing, but must not lose: many units far from each other in the ice
			for (int i = 0; i < 40; i++)
			{
				prepared.UnitManagement.F0_1866_0cf5_CreateUnit(human, (i % 2 == 0) ? UnitTypeEnum.MechanicInfantry : UnitTypeEnum.Settler, i / 2 * 8, 98);
			}

			foreach (Unit unit in prepared.GameData.Players[human].Units.Where(unit => unit.UnitType != UnitTypeEnum.None))
			{
				unit.Status |= UnitStatusEnum.Fortified;
			}

			using RunningGame running = new(new OpenCiv1Game(null!) { StartupGame = Store(prepared) });
			OpenCiv1Game game = running.Game;
			GameData data = game.GameData;
			game.WithoutPlayer = true;
			game.SmartOpponents.PlayerFlags = 0xfe;
			DateTime start = DateTime.Now, end = start.AddSeconds(seconds), step = start;

			for (int turn = 50; turn <= turns && DateTime.Now < end && game.Var_dc48_GameEndType == 0; turn += 50)
			{
				try
				{
					PlayTurns(running, turn, (int)(end - DateTime.Now).TotalSeconds);
				}
				catch (TestException e) when (e.Message.StartsWith("Only turn"))
				{
				}

				Console.WriteLine($"LARGE {menu} turn {data.TurnCount} after {(DateTime.Now - start).TotalSeconds:0} s, {1000 * (DateTime.Now - step).TotalSeconds / 50:0} ms for a turn, cities {string.Join(" ", data.Players.Select(player => (int)player.CityCount))}, units {string.Join(" ", data.Players.Select(player => player.Units.Count(unit => unit.UnitType != UnitTypeEnum.None)))}, advances {string.Join(" ", data.Players.Select(player => (int)player.DiscoveredTechnologyCount))}");
				step = DateTime.Now;
			}

			running.SavePicture($"long-{menu}");
			running.WaitForOrders(0xd, 0x1b);
			SaveMap(Load(Store(game)), $"long-map-{menu}");
		}

		private static void TestLargeTurns()
		{
			// The same in the normal world of the original, to compare
			(string Name, (byte[], GBitmap) File)[] games = { ("Earth", GetEarth()), ("Normal", GetWorld("Normal", 0, new())) };
			int[] cities = new int[games.Length];

			Parallel.For(0, games.Length, i =>
			{
				using RunningGame running = new(new OpenCiv1Game(null!) { StartupGame = games[i].File });
				GameData data = running.Game.GameData;
				int first = data.TurnCount;
				DateTime start = DateTime.Now;
				// Without a city the game of a person ends as soon as somebody finds the settlers
				running.Press('b');
				PlayTurns(running, first + 100, 50);
				double seconds = (DateTime.Now - start).TotalSeconds;
				running.WaitForOrders(0xd, 0x1b);
				cities[i] = data.Cities.Count(city => city.Status != CityStatusEnum.Invalid);
				Console.WriteLine($"         {games[i].Name}: {data.TurnCount - first} turns in {seconds:0.0} seconds, cities {string.Join(" ", data.Players.Select(player => (int)player.CityCount))}, units {string.Join(" ", data.Players.Select(player => player.Units.Count(unit => unit.UnitType != UnitTypeEnum.None)))}");
				running.SavePicture($"turns-{games[i].Name}");
				SaveMap(Load(Store(running.Game)), $"turns-map-{games[i].Name}");
			});

			Expect(cities[0] >= cities[1] * 0.8, "The computer players don't found cities in the large world");
		}
	}
}
#endif
