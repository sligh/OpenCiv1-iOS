using OpenCiv1.Editor;
using System.Text.Json;

namespace OpenCiv1.Enhancements
{
	/// <summary>
	/// Everything that isn't a part of the original game and can be switched on. The names are stored, so they must not change
	/// </summary>
	public enum Enhancement
	{
		CityList,
		TurnCheck,
		AttackOdds,
		Vibration,
		BuildQueue,
		WorldMap,
		Statistics,
		Guide,
		AutoSettlers,
		Campaign,
		Films,
		Reminders,
		LargerText,
		ReadableMessages
	}

	public record EnhancementInfo(Enhancement Enhancement, string Name, string Description);

	/// <summary>
	/// The enhancements this device uses. All of them are off until the player wants them, then the game is the original one
	/// </summary>
	public static class EnhancementSettings
	{
		/// <summary>These only show more, the rules stay the same. They can be changed at any time, also during a game</summary>
		public static readonly IReadOnlyList<EnhancementInfo> All = new EnhancementInfo[]
		{
			new(Enhancement.Guide, "Guide for beginners", "Tips for the first 80 turns of a new game, one at a time and only when they fit."),
			new(Enhancement.WorldMap, "Map to zoom", "Move the map with one finger and zoom it with two. A touch works as on the original map, holding a cell beside the unit moves it there."),
			new(Enhancement.CityList, "City list", "The button 'City list' shows all your cities with their food, shields and what they build. Tap one to open it."),
			new(Enhancement.TurnCheck, "Check before the turn ends", "The game stops at the end of the turn if a city has a new problem: disorder, hunger, no defender or an enemy nearby."),
			new(Enhancement.BuildQueue, "Build queue", "Tell a city what it builds next, one after the other. You find it in the city list."),
			new(Enhancement.AutoSettlers, "Automatic settlers", "With 'Auto' settlers irrigate, mine and build roads around your cities by themselves, like you could do it. They ask again when an enemy is near or nothing is left to do. Tap one to take over."),
			new(Enhancement.AttackOdds, "Chance to win", "Shows your chance before you attack, and you can still cancel. Not in games with several people."),
			new(Enhancement.Vibration, "Vibration", "The iPhone vibrates after your battles and when a city is captured. The iPad can't vibrate."),
			new(Enhancement.Campaign, "Campaign and weekly challenge", "The scenarios one after the other, with a goal and medals, and a new challenge every week that's the same for everybody. You find them in 'Scenarios & Saves'."),
			new(Enhancement.Films, "Film of a game", "Shows how the world has changed from the first city until today, and sends it as an animated picture. For your saved games in 'Scenarios & Saves' it shows what you know, for finished games in the statistics the whole world."),
			new(Enhancement.Reminders, "Reminder of your turn", "When the others have waited a day for your turn in an online game, your device tells you. In games with a time limit the reminder comes before the time is over."),
			new(Enhancement.LargerText, "Text size of the device", "The menus and pages around the game use the text size from the settings of your device."),
			new(Enhancement.ReadableMessages, "Readable messages", "Messages, questions and the newspaper of the game also appear in large letters, with buttons for the choices. VoiceOver reads them aloud."),
			new(Enhancement.Statistics, "Statistics of all games", "Remembers every game you finish alone, not only the best six like the hall of fame. You find the list on this page.")
		};

		private static readonly object fileLock = new();
		private static HashSet<Enhancement>? enabled = null;

		private static string FilePath => Path.Combine(OpenCiv1Game.MainPath, "Enhancements.json");

		public static bool IsOn(Enhancement enhancement)
		{
			// The game thread asks too
			lock (fileLock)
			{
				return (enabled ??= Load()).Contains(enhancement);
			}
		}

		public static void Set(Enhancement enhancement, bool on)
		{
			Change(set =>
			{
				if (on) set.Add(enhancement); else set.Remove(enhancement);
			});

			// Somebody who switches it on wants to see the tips
			if (on && enhancement == Enhancement.Guide)
			{
				Guide.Restart();
			}
		}

		public static void SetAll(bool on) => Change(set =>
		{
			set.Clear();

			if (on) set.UnionWith(All.Select(info => info.Enhancement));
		});

		/// <summary>
		/// Reads the file again when it's needed
		/// </summary>
		public static void Reload()
		{
			lock (fileLock)
			{
				enabled = null;
			}
		}

		private static void Change(Action<HashSet<Enhancement>> change)
		{
			lock (fileLock)
			{
				HashSet<Enhancement> set = new(enabled ??= Load());

				change(set);
				enabled = set;
				EditorFiles.Replace(FilePath, path => File.WriteAllText(path, JsonSerializer.Serialize(set.Select(item => item.ToString()).Order())));
			}
		}

		private static HashSet<Enhancement> Load()
		{
			HashSet<Enhancement> set = new();

			try
			{
				if (File.Exists(FilePath))
				{
					foreach (string name in JsonSerializer.Deserialize<string[]>(File.ReadAllText(FilePath)) ?? Array.Empty<string>())
					{
						// Names from a newer version are ignored
						if (Enum.TryParse(name, out Enhancement enhancement) && Enum.IsDefined(enhancement))
						{
							set.Add(enhancement);
						}
					}
				}
			}
			catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
			{
				Console.WriteLine($"{FilePath}: {e.Message}");
			}

			return set;
		}
	}
}
