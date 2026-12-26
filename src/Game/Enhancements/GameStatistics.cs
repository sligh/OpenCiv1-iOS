using OpenCiv1.Editor;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenCiv1.Enhancements
{
	/// <summary>How a game ended. The names are stored, so they must not change</summary>
	public enum GameResult
	{
		Conquest,
		Spaceship,
		OtherSpaceship,
		TimeOver,
		Retired,
		Destroyed
	}

	public class FinishedGame
	{
		public DateTime Time { get; set; }
		public string Player { get; set; } = "";
		public string Nation { get; set; } = "";
		public int Difficulty { get; set; }
		public string Result { get; set; } = "";
		public int Year { get; set; }
		public int Turns { get; set; }
		public int Score { get; set; }
		public int Cities { get; set; }
		public int Wonders { get; set; }
		public int Advances { get; set; }
		public bool HouseRules { get; set; }
		/// <summary>The file with the history on the map, see <see cref="MapFilm"/></summary>
		public string? Film { get; set; }

		/// <summary>The same percentage as in the hall of fame</summary>
		[JsonIgnore]
		public int Rating => Math.Max(0, (this.Score * (this.Difficulty + 1)) / 50);

		[JsonIgnore]
		public bool IsVictory => this.Result is nameof(GameResult.Conquest) or nameof(GameResult.Spaceship);

		[JsonIgnore]
		public string YearText => (this.Year < 0) ? $"{-this.Year} BC" : $"{this.Year} AD";
	}

	/// <summary>
	/// All finished games of this device. The hall of fame of the original only has room for the best six
	/// </summary>
	public static class GameStatistics
	{
		private const int MaximumCount = 1000;
		private static readonly object fileLock = new();

		private static string FilePath => Path.Combine(OpenCiv1Game.MainPath, "Statistics.json");

		/// <summary>
		/// Called by the game at its end, doesn't change anything in the game
		/// </summary>
		public static void Add(OpenCiv1Game game, GameResult result)
		{
			if (!EnhancementSettings.IsOn(Enhancement.Statistics))
				return;

			GameData data = game.GameData;
			int playerID = data.HumanPlayerID;
			Player player = data.Players[playerID];

			FinishedGame finished = new()
			{
				Time = DateTime.Now,
				Player = player.Name.TrimEnd('\0', ' '),
				Nation = player.Nation.TrimEnd('\0', ' '),
				Difficulty = data.DifficultyLevel,
				Result = result.ToString(),
				Year = data.Year,
				Turns = data.TurnCount,
				Score = (result == GameResult.Destroyed) ? 0 : player.TotalPlayerScore,
				Cities = data.Cities.Count(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == playerID),
				Wonders = data.WonderCityID.Count(cityID => cityID >= 0 && cityID < data.Cities.Length && data.Cities[cityID].Status != CityStatusEnum.Invalid && data.Cities[cityID].PlayerID == playerID),
				Advances = player.DiscoveredTechnologyCount,
				HouseRules = !game.Rules.IsOriginal()
			};

			try
			{
				if (EnhancementSettings.IsOn(Enhancement.Films) && MapFilm.Create(game, true) is MapFilm film && film.HasHistory())
				{
					finished.Film = film.Store(finished.Time);
				}

				lock (fileLock)
				{
					List<FinishedGame> games = Load();

					games.Add(finished);
					EditorFiles.Replace(FilePath, path => File.WriteAllText(path, JsonSerializer.Serialize(games.TakeLast(MaximumCount))));
				}
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
				// The end of the game is more important
				Console.WriteLine($"{FilePath}: {e.Message}");
			}
		}

		/// <summary>The oldest first</summary>
		public static List<FinishedGame> Load()
		{
			try
			{
				lock (fileLock)
				{
					if (File.Exists(FilePath))
						return JsonSerializer.Deserialize<List<FinishedGame>>(File.ReadAllText(FilePath))?.Where(game => game != null).ToList() ?? new();
				}
			}
			catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
			{
				Console.WriteLine($"{FilePath}: {e.Message}");
			}

			return new();
		}
	}
}
