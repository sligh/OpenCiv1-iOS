using OpenCiv1.Editor;
using OpenCiv1.Multiplayer;
using OpenCiv1.Scenarios;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenCiv1.Enhancements
{
	/// <summary>What a goal counts. The names are stored, so they must not change</summary>
	public enum MissionMeasure
	{
		Cities,
		Advances,
		Points
	}

	/// <summary>
	/// A goal for one game with a time limit and three medals. It's stored with the game and changes nothing in it
	/// </summary>
	public class Mission
	{
		public static readonly string[] MedalNames = { "No medal", "Bronze", "Silver", "Gold" };

		/// <summary>The name of the scenario, or the week of a challenge</summary>
		public string ID { get; set; } = "";
		[JsonConverter(typeof(JsonStringEnumConverter))]
		public MissionMeasure Measure { get; set; }
		/// <summary>What is needed for bronze, silver and gold</summary>
		public int[] Levels { get; set; } = { 1, 2, 3 };
		public int EndTurn { get; set; }
		/// <summary>The best medal so far, 0 to 3</summary>
		public int Medal { get; set; }
		public bool Ended { get; set; }

		[JsonIgnore]
		public bool IsWeekly => this.ID.StartsWith(WeeklyChallenge.Prefix, StringComparison.Ordinal);

		/// <summary>
		/// The goal can come from another device
		/// </summary>
		public void Validate()
		{
			if (this.ID == null || this.ID.Length is 0 or > 60 || !Enum.IsDefined(this.Measure) || this.Levels == null || this.Levels.Length != 3 || this.Levels.Any(level => level is < 0 or > 100000) ||
				this.EndTurn is < 0 or > short.MaxValue || this.Medal is < 0 or > 3)
				throw new InvalidDataException("The goal of the game is damaged.");
		}

		public static int GetValue(GameData data, int playerID, MissionMeasure measure)
		{
			City[] cities = data.Cities.Where(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == playerID).ToArray();
			int advances = data.Players[playerID].DiscoveredTechnologyCount;

			return measure switch
			{
				MissionMeasure.Cities => cities.Length,
				MissionMeasure.Advances => advances,
				// Nothing here has to be calculated by the game, that could change something
				_ => (cities.Sum(city => (int)city.ActualSize) * 2) + (cities.Length * 5) + (advances * 3) +
					(data.WonderCityID.Count(id => id >= 0 && id < data.Cities.Length && cities.Contains(data.Cities[id])) * 20)
			};
		}

		public string DescribeGoal()
		{
			string name = this.Measure switch { MissionMeasure.Cities => "cities", MissionMeasure.Advances => "advances", _ => "points" };

			return $"{this.Levels[0]} {name} for bronze, {this.Levels[1]} for silver, {this.Levels[2]} for gold";
		}

		public string DescribeProgress(GameData data)
		{
			int left = Math.Max(0, this.EndTurn - data.TurnCount);

			return $"{DescribeGoal()}. You have {GetValue(data, data.HumanPlayerID, this.Measure)}, " + ((this.Ended || left == 0) ? "and the time is over." : $"and {left} turn{(left == 1 ? "" : "s")} left.") +
				((this.Medal > 0) ? $" Your medal: {MedalNames[this.Medal].ToLowerInvariant()}." : "");
		}

		/// <summary>
		/// Called by the game after each turn
		/// </summary>
		/// <returns>The news for the player, or null</returns>
		public string? Check(GameData data)
		{
			if (this.Ended)
				return null;

			int value = GetValue(data, data.HumanPlayerID, this.Measure);
			int medal = this.Levels.Count(level => value >= level);
			string? news = null;

			if (medal > this.Medal)
			{
				this.Medal = medal;
				news = $"{MedalNames[medal].ToUpperInvariant()} MEDAL!\n{this.Levels[medal - 1]} {this.Measure.ToString().ToLowerInvariant()}\nwere your goal.\n";
			}

			if (data.TurnCount >= this.EndTurn || (this.Medal == 3 && !this.IsWeekly))
			{
				this.Ended = true;
				news ??= $"The time for your\ngoal is over.\n{((this.Medal > 0) ? $"You keep {MedalNames[this.Medal].ToLowerInvariant()}" : "No medal this time")}.\n";
			}

			if (news != null)
			{
				MissionResults.Add(this, value);
			}

			return news;
		}
	}

	public class MissionResult
	{
		public int Medal { get; set; }
		public int Value { get; set; }
	}

	/// <summary>
	/// The medals of this device
	/// </summary>
	public static class MissionResults
	{
		private static readonly object fileLock = new();

		private static string FilePath => Path.Combine(OpenCiv1Game.MainPath, "Medals.json");

		public static Dictionary<string, MissionResult> Load()
		{
			try
			{
				lock (fileLock)
				{
					if (File.Exists(FilePath))
						return (JsonSerializer.Deserialize<Dictionary<string, MissionResult>>(File.ReadAllText(FilePath)) ?? new()).Where(item => item.Value != null).ToDictionary(item => item.Key, item => item.Value);
				}
			}
			catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
			{
				Console.WriteLine($"{FilePath}: {e.Message}");
			}

			return new();
		}

		public static int GetMedal(string id) => Load().TryGetValue(id, out MissionResult? result) ? Math.Clamp(result.Medal, 0, 3) : 0;

		public static void Add(Mission mission, int value)
		{
			try
			{
				lock (fileLock)
				{
					Dictionary<string, MissionResult> results = Load();
					results.TryGetValue(mission.ID, out MissionResult? old);

					results[mission.ID] = new() { Medal = Math.Max(mission.Medal, old?.Medal ?? 0), Value = Math.Max(value, old?.Value ?? 0) };
					EditorFiles.Replace(FilePath, path => File.WriteAllText(path, JsonSerializer.Serialize(results)));
				}
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
				Console.WriteLine($"{FilePath}: {e.Message}");
			}
		}
	}

	/// <summary>
	/// The scenarios in order, each with a goal. The next one opens with a medal
	/// </summary>
	public static class Campaign
	{
		/// <param name="Levels">What's needed in addition to the start of the game</param>
		private record Goal(MissionMeasure Measure, int Turns, int[] Levels);

		private static readonly Dictionary<string, Goal> goals = new()
		{
			["Dawn of Civilization"] = new(MissionMeasure.Cities, 100, new[] { 3, 5, 8 }),
			["Two Islands"] = new(MissionMeasure.Points, 100, new[] { 60, 100, 150 }),
			["Alexander and Persia"] = new(MissionMeasure.Cities, 50, new[] { 2, 4, 7 }),
			["Rome and Carthage"] = new(MissionMeasure.Cities, 60, new[] { 2, 4, 7 }),
			["The Mongol Storm"] = new(MissionMeasure.Cities, 50, new[] { 3, 5, 8 }),
			["The New World"] = new(MissionMeasure.Cities, 70, new[] { 3, 5, 8 }),
			["The Great War"] = new(MissionMeasure.Cities, 40, new[] { 2, 4, 7 }),
			["The Cold War"] = new(MissionMeasure.Advances, 40, new[] { 3, 5, 8 })
		};

		public static bool IsOpen(int index, IReadOnlyDictionary<string, MissionResult> results) =>
			index == 0 || (results.TryGetValue(Scenario.All[index - 1].Name, out MissionResult? result) && result.Medal > 0) || (results.TryGetValue(Scenario.All[index].Name, out result) && result.Medal > 0);

		/// <summary>The same for every nation</summary>
		public static string DescribeGoal(Scenario scenario)
		{
			Goal goal = goals[scenario.Name];
			string name = goal.Measure switch { MissionMeasure.Cities => "cities", MissionMeasure.Advances => "advances", _ => "points" };

			return $"get {goal.Levels[0]} more {name} in {goal.Turns} turns for bronze, {goal.Levels[1]} for silver, {goal.Levels[2]} for gold." +
				((goal.Measure == MissionMeasure.Points) ? " People count 2 points, cities 5, advances 3 and wonders 20." : "");
		}

		/// <param name="data">The new game, the goal depends on what the nation has at the start</param>
		public static Mission Create(Scenario scenario, GameData data)
		{
			Goal goal = goals[scenario.Name];
			int start = Mission.GetValue(data, data.HumanPlayerID, goal.Measure);

			return new() { ID = scenario.Name, Measure = goal.Measure, EndTurn = data.TurnCount + goal.Turns, Levels = goal.Levels.Select(level => start + level).ToArray() };
		}
	}

	/// <summary>
	/// A game that's the same for everybody in a week, without a server: everything follows from the date
	/// </summary>
	public record WeeklyChallenge(string ID, int Number, Scenario Scenario, ScenarioNation Nation, int Difficulty)
	{
		public const string Prefix = "Week ";
		private const int Turns = 50;

		public static WeeklyChallenge Get(DateTime date)
		{
			int year = ISOWeek.GetYear(date), week = ISOWeek.GetWeekOfYear(date);
			// The weeks since a fixed Monday, so no scenario comes twice in a row
			int number = (int)((ISOWeek.ToDateTime(year, week, DayOfWeek.Monday) - new DateTime(2024, 1, 1)).TotalDays / 7);
			Scenario scenario = Scenario.All[((number % Scenario.All.Count) + Scenario.All.Count) % Scenario.All.Count];
			int round = Math.Abs(number / Scenario.All.Count);

			return new($"{Prefix}{year}-{week:00}", number, scenario, scenario.Nations[(round * 3) % scenario.Nations.Count], 1 + (round % 3));
		}

		public EditorDocument Create()
		{
			EditorDocument document = this.Scenario.Create(new[] { new MultiplayerPlayerSetup { NationalityID = this.Nation.NationalityID, Name = "" } }, this.Difficulty, this.Number);

			document.Game.Mission = CreateMission(document.Game.GameData);

			return document;
		}

		private Mission CreateMission(GameData data)
		{
			int start = Mission.GetValue(data, data.HumanPlayerID, MissionMeasure.Points);

			return new() { ID = this.ID, Measure = MissionMeasure.Points, EndTurn = data.TurnCount + Turns, Levels = new[] { start + 20, start + 45, start + 80 } };
		}
	}
}
