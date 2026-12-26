using OpenCiv1.Editor;
using System.Text.Json;

namespace OpenCiv1.Enhancements
{
	public record GuideTip(string ID, string Text);

	/// <summary>
	/// Tips for the first turns of a new game. The tip follows from the situation, so it goes away when the player has done it
	/// </summary>
	public static class Guide
	{
		/// <summary>In games that start later, like the scenarios, the player knows the game</summary>
		public const int LastTurn = 80;

		private static readonly object fileLock = new();
		private static HashSet<string>? hidden = null;

		private static string FilePath => Path.Combine(OpenCiv1Game.MainPath, "Guide.json");

		/// <summary>
		/// Called by the game before it waits for orders, and only reads its data
		/// </summary>
		/// <returns>Null if there is nothing to say</returns>
		public static GuideTip? GetTip(OpenCiv1Game game, int playerID, int unitID)
		{
			GameData data = game.GameData;

			if (!EnhancementSettings.IsOn(Enhancement.Guide) || data.TurnCount >= LastTurn || playerID != data.HumanPlayerID)
				return null;

			lock (fileLock)
			{
				hidden ??= Load();

				return GetTips(game, playerID, unitID).FirstOrDefault(tip => !hidden.Contains(tip.ID));
			}
		}

		private static IEnumerable<GuideTip> GetTips(OpenCiv1Game game, int playerID, int unitID)
		{
			GameData data = game.GameData;
			Player player = data.Players[playerID];
			City[] cities = data.Cities.Where(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == playerID).ToArray();
			Unit? unit = (unitID is >= 0 and < 128) ? player.Units[unitID] : null;
			bool settler = unit?.UnitType == UnitTypeEnum.Settler;
			bool soldier = unit != null && unit.UnitType is not (UnitTypeEnum.Settler or UnitTypeEnum.Diplomat or UnitTypeEnum.Caravan) && data.Units[(int)unit.UnitType].MovementType == UnitMovementTypeEnum.Land;
			string Name(City city) => game.Actions.F0_2459_08c6_GetCityName(city.ID).TrimEnd('\0', ' ');

			if (cities.Length == 0)
			{
				if (settler)
				{
					yield return new("FirstCity", "These are your settlers. Found your first city soon: tap 'City'. A good place is beside a river or the sea, with grassland around it.");
				}

				yield break;
			}

			if (cities.FirstOrDefault(city => (city.Status & CityStatusEnum.CivilDisorder) != CityStatusEnum.None) is City disorder)
			{
				yield return new("Disorder", $"The people in {Name(disorder)} are unhappy, and the city makes nothing. Open it and tap a field where people work: they become entertainers. A temple helps for longer.");
			}

			if (cities.FirstOrDefault(city => !Assistant.HasDefender(game, city)) is City open)
			{
				yield return new("Defend", $"{Name(open)} has no defender. Tap the city, then 'Change', and build Militia. Barbarians and neighbors take empty cities.");
			}

			if (soldier)
			{
				bool inCity = cities.Any(city => city.Position == unit!.Position);
				bool guarded = inCity && player.Units.Any(other => other != unit && other.UnitType != UnitTypeEnum.None && other.Position == unit!.Position && (other.Status & UnitStatusEnum.Fortified) != UnitStatusEnum.None) ||
					cities.Any(city => city.Position == unit!.Position && city.FirstFortifiedCityUnits[0] != -1);

				if (inCity && !guarded)
				{
					yield return new("Fortify", "This unit can protect the city. Tap 'Fortify': then it defends better, and doesn't ask for orders any more.");
				}
				else
				{
					yield return new("Explore", "The city is protected, so this unit can explore. Move it into the black area. Small villages can give you money, an advance or units, but sometimes barbarians.");
				}
			}

			if (settler && cities.Length < 4)
			{
				yield return new("NextCity", "Found more cities early, three to five cells away from the last one. More cities are more important than large ones now.");
			}
			else if (settler)
			{
				yield return new("Work", "Settlers can also improve the land around a city: 'Irrigate' gives food, 'Mine' gives shields on hills, and 'Road' gives trade and faster moves.");
			}

			if (cities.Length < 4 && data.TurnCount >= 5 && !cities.Any(city => city.CurrentProductionID == (int)UnitTypeEnum.Settler) && !player.Units.Any(other => other.UnitType == UnitTypeEnum.Settler))
			{
				yield return new("BuildSettlers", "Let a protected city with at least two people build Settlers, so you can found the next city.");
			}

			if (player.GovernmentType == GovernmentTypeEnum.Despotism && game.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, TechnologyAdvanceEnum.Monarchy))
			{
				yield return new("Government", "You know Monarchy. Choose 'Revolution' in the menu 'Game': after a few turns without a government your fields give more.");
			}

			if (data.TurnCount >= 3)
			{
				yield return new("Research", "Your people research advances. Bronze Working gives good defenders, and Alphabet, Ceremonial Burial and Code of Laws lead to Monarchy. 'Plan' shows the way to any advance.");
			}

			if (data.TurnCount >= 12)
			{
				yield return new("Neighbors", "Say yes to peace when you meet another nation, until your cities are protected.");
			}

			if (data.TurnCount >= 18)
			{
				yield return new("Taxes", "In the menu 'Game' you can change the tax rate. More taxes give money to buy things in a city, less give faster research.");
			}

			if (data.TurnCount >= 25)
			{
				yield return new("Save", "The app continues your game where you left it. With 'Save Game' in the menu 'Game' you can also keep a turn to come back to.");
			}
		}

		public static void Hide(string id)
		{
			lock (fileLock)
			{
				hidden ??= Load();
				hidden.Add(id);
				Save(hidden);
			}
		}

		/// <summary>
		/// All tips come again
		/// </summary>
		public static void Restart()
		{
			lock (fileLock)
			{
				hidden = new();
				Save(hidden);
			}
		}

		private static HashSet<string> Load()
		{
			try
			{
				if (File.Exists(FilePath))
					return JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(FilePath)) ?? new();
			}
			catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
			{
				Console.WriteLine($"{FilePath}: {e.Message}");
			}

			return new();
		}

		private static void Save(HashSet<string> tips)
		{
			try
			{
				EditorFiles.Replace(FilePath, path => File.WriteAllText(path, JsonSerializer.Serialize(tips.Order())));
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
				Console.WriteLine($"{FilePath}: {e.Message}");
			}
		}
	}
}
