using IRB.RNG;
using OpenCiv1.Editor;
using OpenCiv1.Enhancements;
using OpenCiv1.Graphics;
using OpenCiv1.Scenarios;

namespace OpenCiv1.Tests
{
	public static partial class Program
	{
		/// <summary>
		/// A whole game between seven computer players, to compare the original with Civilization Expanded and to find items that are too strong.
		/// Prints lines that begin with SIM, for a table
		/// </summary>
		/// <param name="without">Expanded: which civilizations don't use the additions, a bit for each</param>
		private static void Simulate(uint seed, int turns, GameLength length, int without, int maximumSeconds)
		{
			Scenario scenario = Scenario.All.OfType<DawnScenario>().Single();
			EditorDocument document = scenario.Create(GetPlayers(scenario.Nations[0].NationalityID), 3, (int)seed);

			// The person does nothing, but must not lose: the units wait on the smallest island
			GPoint island = EditorDocument.AllCells().Where(cell => cell.Y is > 1 and < 48 && document.GetTerrain(cell) != TerrainTypeEnum.Water && IsFree(document, cell))
				.GroupBy(cell => document.Game.MapManagement.GetGroupID(cell)).OrderBy(group => group.Count()).First().First();

			foreach (Unit unit in document.GetUnits(document.HumanPlayerID).ToArray())
			{
				document.DeleteUnit(document.HumanPlayerID, unit.ID);
			}

			document.AddUnit(document.HumanPlayerID, UnitTypeEnum.Settler, island, false);

			for (int i = 0; i < 6; i++)
			{
				document.AddUnit(document.HumanPlayerID, UnitTypeEnum.MechanicInfantry, island, true);
			}

			(byte[] save, GBitmap map) = document.CreateStartupGame();
			OpenCiv1.UI.EditBox.AcceptDefault = true;
			OpenCiv1Game game = new(null!) { StartupGame = (save, map) };
			game.GlobalPreferences.Debug.FastMode = true;
			Exception? error = null;
			Thread thread = new(() =>
			{
				try { game.Start(); }
				catch (ApplicationExitException) { }
				catch (Exception e) { error = e; }
			}, 16 * 1024 * 1024) { IsBackground = true };
			thread.Start();

			GameData data = game.GameData;
			int human = scenario.Nations[0].PlayerID, startTurn = -1, lastTurn = -1, keyIndex = 0;
			DateTime end = DateTime.Now.AddSeconds(maximumSeconds), next = DateTime.Now;
			int[] discovered = Enumerable.Repeat(-1, Limits.AllTechnologies).ToArray();
			int[] spaceships = Enumerable.Repeat(-1, 8).ToArray();
			int[] most = new int[Limits.Units];
			int[] units = new int[Limits.Units];
			List<string> curve = new();

			while (error == null && DateTime.Now < end && (startTurn == -1 || data.TurnCount < turns) && game.Var_dc48_GameEndType == 0)
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					int orders = game.OrdersUnitID;

					if (orders >= 0 && startTurn == -1)
					{
						startTurn = data.TurnCount;
						game.GameRNG = new MT19937((int)seed);
						game.Rules = new() { SmartOpponents = true, StartTurn = startTurn, Length = length };
						game.SmartOpponents.PlayerFlags = 0xfe;
						game.WithoutPlayer = true;
#if EXPANDED
						game.Expanded.WithoutAdditions = without;

						if (int.TryParse(Environment.GetEnvironmentVariable("SIMPERCENT"), out int percent))
						{
							ExpandedRules.ResearchPercent[(int)length] = percent;
						}
#endif
					}

					if (startTurn != -1 && data.TurnCount != lastTurn)
					{
						lastTurn = data.TurnCount;

						for (int i = 0; i < Limits.Units; i++)
						{
							int count = Enumerable.Range(1, 7).Sum(player => (int)data.Players[player].ActiveUnits[i]);
							most[i] = Math.Max(most[i], count);
							units[i] += count;
						}

						for (int player = 1; player < 8; player++)
						{
							if (player == human)
								continue;

							for (int i = 0; i < Limits.Technologies; i++)
							{
								if (discovered[i] == -1 && game.GameEngine.F0_1ade_22b5_PlayerHasTechnology(player, (TechnologyAdvanceEnum)i))
								{
									discovered[i] = lastTurn;
								}
							}

							if (spaceships[player] == -1 && (data.SpaceshipFlags & (1 << player)) != 0)
							{
								spaceships[player] = lastTurn;
							}
						}

						if (Environment.GetEnvironmentVariable("SIMTRACE") != null && lastTurn < 260 && lastTurn % 10 == 0)
						{
							Console.WriteLine($"TRACE {lastTurn} extra {game.Var_d2de} {string.Join(" | ", Enumerable.Range(1, 7).Where(i => data.Players[i].CityCount > 0).Select(i => $"{i} {data.Players[i].DiscoveredTechnologyCount} c{data.Players[i].CityCount} e{data.Players[i].ActiveUnits[Math.Min(30, Limits.Units - 1)]}+{data.Players[i].UnitsInProduction[Math.Min(30, Limits.Units - 1)]}={data.Players[i].Units.Count(unit => (int)unit.UnitType == 30)}"))}");
						}

						if (lastTurn % 25 == 0)
						{
							curve.Add($"{lastTurn}:{Enumerable.Range(1, 7).Where(player => player != human).Max(player => (int)data.Players[player].DiscoveredTechnologyCount)}");
						}
					}

					if (game.Keys.Count == 0 && DateTime.Now >= next)
					{
						int[] keys = { 0xd, 0xd, 0x20, 0xd, 0x1b, '4', 0xd, '1' };
						game.Keys.Enqueue((orders >= 0) ? 0x20 : keys[keyIndex++ % keys.Length]);
						next = DateTime.Now.AddMilliseconds((orders >= 0) ? 0 : 15);
					}
				}

				Thread.Sleep((game.OrdersUnitID >= 0) ? 0 : 1);
			}

			string id = $"SIM {(Limits.Expanded ? "expanded" : "original")} {length} {seed}";
			Console.WriteLine($"{id} end turn {data.TurnCount} year {data.Year} type {game.Var_dc48_GameEndType} {(error != null ? "ERROR " + error : "")}");
			Console.WriteLine($"{id} advances {string.Join(" ", curve)}");
			Console.WriteLine($"{id} spaceships {string.Join(" ", Enumerable.Range(1, 7).Where(player => spaceships[player] != -1).Select(player => $"{player}:{spaceships[player]}"))}");
			Console.WriteLine($"{id} missing {string.Join(", ", Enumerable.Range(0, Limits.Technologies).Where(i => discovered[i] == -1).Select(i => data.TechnologyAdvances[i].Name))}");
			Console.WriteLine($"{id} new advances {string.Join(", ", Enumerable.Range(Limits.OriginalTechnologies, Limits.Technologies - Limits.OriginalTechnologies).Select(i => $"{data.TechnologyAdvances[i].Name} {discovered[i]}"))}");
			Console.WriteLine($"{id} units {string.Join(", ", Enumerable.Range(0, Limits.Units).Select(i => $"{data.Units[i].Name} {most[i]}/{units[i]}"))}");
			City[] cities = data.Cities.Where(city => city.Status != CityStatusEnum.Invalid).ToArray();
			Console.WriteLine($"{id} buildings of {cities.Length} cities {string.Join(", ", Enumerable.Range(0, Limits.Buildings).Select(i => $"{data.GetImprovementType(i + 1).Name} {cities.Count(city => city.HasImprovement(City.BitToImprovementEnum(i)))}"))}");
			Console.WriteLine($"{id} wonders {string.Join(", ", Enumerable.Range(1, Limits.Wonders).Where(i => data.WonderCityID[i] != -1).Select(i => $"{data.GetImprovementType(Limits.Improvements + i).Name} {(data.WonderCityID[i] is >= 0 and < 128 ? data.Cities[data.WonderCityID[i]].PlayerID : -2)}"))}");
			Console.WriteLine($"{id} players {string.Join(", ", Enumerable.Range(1, 7).Select(i => $"{i}{(i == human ? "h" : ((without >> i) & 1) != 0 ? "o" : "x")} cities {data.Players[i].CityCount} size {data.Players[i].TotalCitySize} advances {data.Players[i].DiscoveredTechnologyCount} points {Mission.GetValue(data, i, MissionMeasure.Points)}"))}");

			game.OnApplicationExit();
			thread.Join(5000);
			Expect(error == null, "The game stopped");
		}
	}
}
