using IRB.RNG;
using OpenCiv1.Graphics;
using OpenCiv1.Scenarios;

namespace OpenCiv1.Tests
{
	public static partial class Program
	{
		/// <summary>
		/// The stronger computer players against the original ones, in one scenario. The nation of the person only waits
		/// </summary>
		/// <param name="strong">Which of the other civilizations are stronger, a bit for each</param>
		private static (int Captured, int Landings) PlayTournament(Scenario scenario, int strong, int turns, uint seed, Action<OpenCiv1Game>? check = null)
		{
			(byte[] save, GBitmap map) = scenario.Create(GetPlayers(scenario.Nations[0].NationalityID), 3, (int)seed).CreateStartupGame();
			OpenCiv1.UI.EditBox.AcceptDefault = true;
			OpenCiv1Game game = new(null!) { StartupGame = (save, map) };
			game.GlobalPreferences.Debug.FastMode = true;
			Exception? error = null;
			Thread thread = new(() =>
			{
				try { game.Start(); }
				catch (Exception e) when (e is not ApplicationExitException) { error = e; }
				catch (ApplicationExitException) { }
			}, 16 * 1024 * 1024) { IsBackground = true };
			thread.Start();

			GameData data = game.GameData;
			int human = scenario.Nations[0].PlayerID, startTurn = -1, landings = 0;
			int[] owners = Array.Empty<int>(), startCities = new int[8], startPoints = new int[8], captured = new int[8], overSea = new int[8];
			int keyIndex = 0;
			DateTime end = DateTime.Now.AddSeconds(150), next = DateTime.Now;

			while (error == null && DateTime.Now < end && (startTurn == -1 || data.TurnCount < startTurn + turns) && game.Var_dc48_GameEndType == 0)
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					int orders = game.OrdersUnitID;

					if (orders >= 0 && startTurn == -1)
					{
						startTurn = data.TurnCount;
						game.GameRNG = new MT19937((int)seed);
						game.Rules = new() { SmartOpponents = true, StartTurn = startTurn };
						game.SmartOpponents.PlayerFlags = strong;
						game.WithoutPlayer = true;
						owners = data.Cities.Select(city => (city.Status == CityStatusEnum.Invalid) ? -1 : city.PlayerID).ToArray();

						for (int i = 1; i < 8; i++)
						{
							startCities[i] = owners.Count(owner => owner == i);
							startPoints[i] = Enhancements.Mission.GetValue(data, i, Enhancements.MissionMeasure.Points);
						}
					}

					if (startTurn != -1)
					{
						for (int i = 0; i < owners.Length; i++)
						{
							int owner = (data.Cities[i].Status == CityStatusEnum.Invalid) ? -1 : data.Cities[i].PlayerID;

							if (owner > 0 && owners[i] >= 0 && owner != owners[i])
							{
								captured[owner]++;

								// Without another own city on the same land it came over the sea
								if (!data.Cities.Any(city => city.ID != i && city.Status != CityStatusEnum.Invalid && city.PlayerID == owner && game.MapManagement.GetGroupID(city.Position) == game.MapManagement.GetGroupID(data.Cities[i].Position)))
								{
									overSea[owner]++;
								}
							}

							owners[i] = owner;
						}

						landings = game.SmartOpponents.Landings;
					}

					if (game.Keys.Count == 0 && DateTime.Now >= next)
					{
						int[] keys = { 0xd, 0xd, 0x20, 0xd, 0x1b, '4', 0xd, '1' };
						game.Keys.Enqueue((orders >= 0) ? 0x20 : keys[keyIndex++ % keys.Length]);
						next = DateTime.Now.AddMilliseconds((orders >= 0) ? 0 : 15);
					}
				}

				Thread.Sleep(1);
			}

			for (int group = 0; group < 2; group++)
			{
				int[] players = Enumerable.Range(1, 7).Where(i => i != human && ((strong >> i) & 1) == group && ((data.ActiveCivilizations >> i) & 1) != 0 | startCities[i] > 0).ToArray();
				Console.WriteLine($"RESULT {scenario.Name}|{(group == 1 ? "strong" : "original")}|{players.Length}|cities {players.Sum(i => startCities[i])} > {owners.Count(owner => players.Contains(owner))}|" +
					$"points {players.Sum(i => startPoints[i])} > {players.Sum(i => (int)Enhancements.Mission.GetValue(data, i, Enhancements.MissionMeasure.Points))}|captured {players.Sum(i => captured[i])}|over sea {players.Sum(i => overSea[i])}|" +
					$"landings {(group == 1 ? landings : 0)}|turn {startTurn} to {data.TurnCount}|end {game.Var_dc48_GameEndType}");
			}

			bool finished = data.TurnCount >= startTurn + turns || game.Var_dc48_GameEndType != 0;
			game.OnApplicationExit();
			thread.Join(5000);
			check?.Invoke(game);
			Expect(error == null && finished, $"The game stopped in turn {data.TurnCount}: {error}");

			return (captured.Where((_, i) => i != human && ((strong >> i) & 1) == 1).Sum(), landings);
		}

		/// <summary>
		/// Whether they are really stronger needs many games, see the README. This only shows that they work and that nothing hangs
		/// </summary>
		private static void TestSmartOpponents()
		{
			int landings = 0, captured = 0;

			foreach (int number in new[] { 3, 5 })
			{
				(int cities, int count) = PlayTournament(Scenario.All[number], 0xfe, 50, 5);

				captured += cities;
				landings += count;
			}

			Expect(landings > 5 && captured > 2, "They don't attack over the sea");
			// The original players must not use any of it
			Expect(PlayTournament(Scenario.All[5], 0, 20, 5).Landings == 0, "They work without the rule");
		}
	}
}
