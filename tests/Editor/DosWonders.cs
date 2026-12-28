using OpenCiv1.Editor;

namespace OpenCiv1.Tests
{
	/// <summary>
	/// Two wonders that worked the wrong way round. The expected behavior was read from the DOS program and is the same as in its help
	/// </summary>
	public static partial class Program
	{
		private static void TestWomensSuffrage()
		{
			foreach ((GovernmentTypeEnum government, int perUnit) in new[] { (GovernmentTypeEnum.Republic, 1), (GovernmentTypeEnum.Democracy, 2) })
			{
				int[] unhappy = new int[2];

				for (int i = 0; i < 2; i++)
				{
					foreach (bool outside in new[] { false, true })
					{
						EditorDocument document = CreateRome();
						int playerID = document.HumanPlayerID;
						City city = document.GetCities(playerID).OrderByDescending(item => item.ActualSize).First(), other = document.GetCities(playerID).First(item => item != city);

						document.SetGovernment(playerID, government);
						document.SetWonderCity((int)WonderEnum.WomensSuffrage, (i == 1) ? other.ID : -1);

						// Only the armies of this test belong to the city, two of them stand in another one
						foreach (Unit unit in document.Game.GameData.Players[playerID].Units)
						{
							if (unit.HomeCityID == city.ID) unit.HomeCityID = (short)other.ID;
						}

						for (int j = 0; j < 2; j++)
						{
							document.SetHomeCity(playerID, document.AddUnit(playerID, UnitTypeEnum.Legion, outside ? other.Position : city.Position, false), city.ID);
						}

						document.Game.CityWorker.F0_1d12_0045_ProcessCityState(city.ID, -1);
						unhappy[i] = document.Game.Var_70e4_CityUnhappyCitizenCount - (outside ? unhappy[i] : 0);
					}
				}

				Expect(unhappy[0] == perUnit * 2 && unhappy[1] == (perUnit - 1) * 2, $"{government}: two units make {unhappy[0]} citizens unhappy, and {unhappy[1]} with the wonder");
			}
		}

		private static void TestGreatLibrary()
		{
			foreach ((int others, bool obsolete, bool expected) in new[] { (1, false, false), (2, false, true), (2, true, false) })
			{
				EditorDocument document = CreateRome();
				GameData data = document.Game.GameData;
				int[] players = Enumerable.Range(1, 7).Where(document.IsActive).ToArray();
				int owner = players.First(id => document.GetCities(id).Any());
				TechnologyAdvanceEnum technology = TechnologyAdvanceEnum.Chivalry;

				data.HumanPlayerID = 0;
				document.SetWonderCity((int)WonderEnum.GreatLibrary, document.GetCities(owner).First().ID);

				foreach (int id in players)
				{
					document.SetTechnology(id, technology, false);
					document.SetTechnology(id, TechnologyAdvanceEnum.University, false);
				}

				int[] knowing = players.Where(id => id != owner).Take(others).ToArray();
				Expect(knowing.Length == others, "There are too few civilizations");

				if (obsolete) document.SetTechnology(knowing[0], TechnologyAdvanceEnum.University, true);

				foreach (int id in knowing)
				{
					document.Game.GameEngine.F0_1ade_1d2e_ResearchFinished(id, 0, technology);
				}

				Expect(document.HasTechnology(owner, technology) == expected, $"{others} others know it, obsolete {obsolete}: the owner has it is {!expected}");
			}
		}
	}
}
