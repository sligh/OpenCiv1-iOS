using OpenCiv1.Editor;
using OpenCiv1.Enhancements;
using OpenCiv1.Graphics;
using OpenCiv1.Scenarios;
using SkiaSharp;

namespace OpenCiv1.Tests
{
	public static partial class Program
	{
		private static void TestFilm()
		{
			int films = 0;

			foreach (EditorFile file in EditorFiles.ListSaves())
			{
				OpenCiv1Game game = EditorDocument.Open(file).Game;
				byte[] before = WriteGame(game);
				MapFilm film = MapFilm.Create(game, false), whole = MapFilm.Create(game, true);

				Expect(WriteGame(game).AsSpan().SequenceEqual(before), "The film changes the game");

				// Only what the player knows
				for (int i = 0; i < film.Cells.Length; i++)
				{
					bool known = (game.GameData.MapVisibility[i % 80, i / 80] & (1 << game.GameData.HumanPlayerID)) != 0;
					Expect(film.Cells[i] == (known ? whole.Cells[i] : 0) && whole.Cells[i] != 0, "The film shows an unknown cell");
				}

				Expect(film.Events.Count <= whole.Events.Count && film.Events.All(item => item.Kind == MapFilm.EventKind.News || film.Cells[(item.Y * 80) + item.X] != 0), "The film tells too much");
				CheckLastPicture(game, whole);

				if (!film.HasHistory())
					continue;

				films++;
				System.Diagnostics.Stopwatch time = System.Diagnostics.Stopwatch.StartNew();
				byte[] gif = film.CreateGif(game.Graphics.GetFont(1));
				long needed = time.ElapsedMilliseconds;
				(int pictures, int duration) = CheckGif(film, game.Graphics.GetFont(1), gif);
				Console.WriteLine($"         {file.Title}: turn {film.StartTurn} to {film.EndTurn}, {film.Events.Count} of {whole.Events.Count} events, {pictures} pictures, {duration / 100.0:0.0} s, {gif.Length / 1024} KB in {needed} ms, {film.Write().Length} bytes stored");
				Expect(duration < 4000 && gif.Length < 3000000, "The film is too long");

				if (pictureFolder != null)
				{
					File.WriteAllBytes(Path.Combine(pictureFolder, $"film {file.Title.Replace('/', '-')}.gif"), gif);
				}
			}

			Expect(films > 0, "No saved game has a film");

			// Complete games, from the start and with cities that were there before
			foreach ((int number, int turns) in new[] { (0, 260), (3, 60) })
			{
				PlayTournament(Scenario.All[number], 0xfe, turns, 3, game =>
				{
					MapFilm film = MapFilm.Create(game, true);
					CheckLastPicture(game, film);
					byte[] gif = film.CreateGif(game.Graphics.GetFont(1));
					(int pictures, int duration) = CheckGif(film, game.Graphics.GetFont(1), gif);
					Console.WriteLine($"         {Scenario.All[number].Name}: turn {film.StartTurn} to {film.EndTurn}, {film.Events.Count} events, {pictures} pictures, {duration / 100.0:0.0} s, {gif.Length / 1024} KB, {film.Write().Length} bytes stored, {game.GameData.ReplayDataLength} bytes of records");
					Expect(film.HasHistory(), "The film is empty");

					if (pictureFolder != null)
					{
						File.WriteAllBytes(Path.Combine(pictureFolder, $"film of {Scenario.All[number].Name}.gif"), gif);
					}
				});
			}

			// A finished game
			EnhancementSettings.Set(Enhancement.Statistics, true);
			EnhancementSettings.Set(Enhancement.Films, true);

			try
			{
				GameStatistics.Add(CreateRome().Game, GameResult.Retired);
				Expect(GameStatistics.Load()[^1].Film == null, "A game without history has a film");
				PlayTournament(Scenario.All[3], 0xfe, 20, 3, game => GameStatistics.Add(game, GameResult.Retired));
				string name = GameStatistics.Load()[^1].Film!;
				Expect(MapFilm.Exists(name) && MapFilm.Load(name).Title.EndsWith("Romans") && !MapFilm.Exists("../Statistics.json") && !MapFilm.Exists(null), "The film isn't stored");
			}
			finally
			{
				EnhancementSettings.Set(Enhancement.Statistics, false);
				EnhancementSettings.Set(Enhancement.Films, false);
				File.Delete(Path.Combine(WorkFolder, "Statistics.json"));
				Directory.Delete(Path.Combine(WorkFolder, "Films"), true);
			}

			// Damaged records and files
			OpenCiv1Game damaged = EditorDocument.Open(EditorFiles.ListSaves().Last()).Game;
			byte[] good = MapFilm.Create(damaged, true).Write();
			Random random = new(4);
			int opened = 0;

			for (int i = 0; i < 300; i++)
			{
				random.NextBytes(damaged.GameData.ReplayData.AsSpan(random.Next(3000), 100));
				MapFilm film = MapFilm.Create(damaged, i % 2 == 0);

				if (i % 30 == 0)
				{
					film.Draw(damaged.Graphics.GetFont(1), (_, _) => { });
				}

				byte[] copy = (byte[])good.Clone();
				copy[random.Next(copy.Length)] ^= (byte)(1 << random.Next(8));

				try
				{
					MapFilm.Read((i % 3 == 0) ? copy[..random.Next(copy.Length)] : copy).Draw(damaged.Graphics.GetFont(1), (_, _) => { });
					opened++;
				}
				catch (Exception e) when (e is InvalidDataException or IOException) { }
			}

			Console.WriteLine($"         {opened} of 300 damaged films can still be opened");
			Expect(MapFilm.Read(good).Events.SequenceEqual(MapFilm.Read(MapFilm.Read(good).Write()).Events), "The stored film is different");
		}

		/// <summary>
		/// At the end the film must show the cities which are really there
		/// </summary>
		private static void CheckLastPicture(OpenCiv1Game game, MapFilm film)
		{
			Dictionary<(int, int), int> cities = film.Cities.ToDictionary(city => (city.X, city.Y), city => city.PlayerID);

			foreach (MapFilm.FilmEvent item in film.Events.Where(item => item.Kind != MapFilm.EventKind.News))
			{
				if (item.Kind == MapFilm.EventKind.Destroyed)
				{
					cities.Remove((item.X, item.Y));
				}
				else
				{
					cities[(item.X, item.Y)] = item.PlayerID;
				}
			}

			City[] real = game.GameData.Cities.Where(city => city.Status != CityStatusEnum.Invalid).ToArray();
			int same = real.Count(city => cities.TryGetValue((city.Position.X, city.Position.Y), out int owner) && owner == city.PlayerID);
			Console.WriteLine($"         {same} of {real.Length} cities right, {cities.Count} in the film");
			// The original has only room for 4096 bytes, and forgets everything later
			Expect(game.GameData.ReplayDataLength > 4080 || (same == real.Length && cities.Count == real.Length), "The film ends with other cities");
		}

		/// <summary>
		/// Opens it with the decoder of the system, and compares each picture
		/// </summary>
		private static (int Pictures, int Duration) CheckGif(MapFilm film, GFont font, byte[] gif)
		{
			using SKCodec codec = SKCodec.Create(new MemoryStream(gif));
			Expect(codec != null && codec.Info.Width == MapFilm.Width * 2 && codec.Info.Height == MapFilm.Height * 2, "The GIF can't be opened");

			SKCodecFrameInfo[] frames = codec!.FrameInfo;
			using SKBitmap bitmap = new(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
			int index = 0, duration = 0;

			film.Draw(font, (pixels, time) =>
			{
				Expect(index < frames.Length && frames[index].Duration == time * 10, "The time is wrong");
				SKCodecResult result = codec.GetPixels(bitmap.Info, bitmap.GetPixels(), new SKCodecOptions(index, index - 1));
				Expect(result == SKCodecResult.Success, $"Picture {index}: {result}");
				ReadOnlySpan<int> colors = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, int>(bitmap.GetPixelSpan());

				for (int i = 0; i < pixels.Length; i++)
				{
					int x = i % MapFilm.Width * 2, y = i / MapFilm.Width * 2;

					if ((colors[(y * bitmap.Width) + x] & 0xffffff) != MapFilm.Colors[pixels[i]] || (colors[((y + 1) * bitmap.Width) + x + 1] & 0xffffff) != MapFilm.Colors[pixels[i]])
						throw new Exception($"Picture {index} is wrong at {x}, {y}");
				}

				index++;
				duration += time;

				if (pictureFolder != null && (index == frames.Length / 2 || index == frames.Length))
				{
					using SKData png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
					File.WriteAllBytes(Path.Combine(pictureFolder, $"film {film.Title} {index}.png"), png.ToArray());
				}
			});

			Expect(index == frames.Length, "Pictures are missing");

			return (index, duration);
		}
	}
}
