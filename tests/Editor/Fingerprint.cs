using IRB.RNG;
using OpenCiv1.Graphics;
using OpenCiv1.Scenarios;
using System.Security.Cryptography;

namespace OpenCiv1.Tests
{
	public static partial class Program
	{
		/// <summary>
		/// Plays the same turns with the same random numbers and prints a hash of the saved game. Two versions of the source
		/// play the same game if they print the same. It uses only what older versions have too
		/// </summary>
		private static void TestFingerprint()
		{
			foreach (string name in new[] { "Rome and Carthage", "The Cold War" })
			{
				Scenario scenario = Scenario.All.FirstOrDefault(item => item.Name == name) ?? Scenario.All[^1];
				(byte[] save, GBitmap map) = scenario.Create(GetPlayers(scenario.Nations[0].NationalityID), 3).CreateStartupGame();
				Console.WriteLine($"         fingerprint {scenario.Name}: {PlayFingerprint(save, map, 8)}");
			}
		}

		private static string PlayFingerprint(byte[] save, GBitmap map, int turns)
		{
			OpenCiv1.UI.EditBox.AcceptDefault = true;
			OpenCiv1Game game = new(null!) { StartupGame = (save, map) };
			game.GlobalPreferences.Debug.FastMode = true;
			Exception? error = null;
			Thread thread = new(() =>
			{
				try { game.Start(); }
				catch (Exception e) { error = e; }
			}, 16 * 1024 * 1024) { IsBackground = true };
			thread.Start();

			string? result = null;
			int startTurn = -1;
			DateTime end = DateTime.Now.AddSeconds(90), lastProgress = DateTime.Now;

			while (result == null && error == null && DateTime.Now < end)
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					int orders = game.OrdersUnitID;

					if (orders >= 0 && startTurn == -1)
					{
						startTurn = game.GameData.TurnCount;
						game.GameRNG = new MT19937(12345);
						game.GameData.RandomSeed = 77;
					}

					if (startTurn != -1 && orders >= 0 && game.GameData.TurnCount >= startTurn + turns)
					{
						using MemoryStream stream = new();
						game.LoadAndSave.WriteGameData(stream);
						byte[] pixels = game.GameData.Map.Pixels.ToArray();
						result = $"turn {game.GameData.TurnCount}, {stream.Length} bytes, {Convert.ToHexString(SHA256.HashData(stream.ToArray().Concat(pixels).ToArray()))[..24]}, next random number {game.GameRNG.Next(1000000)}";
					}
					else if (game.Keys.Count == 0)
					{
						if (startTurn == -1 || orders < 0)
						{
							bool stuck = DateTime.Now - lastProgress > TimeSpan.FromSeconds(1.5);
							game.Keys.Enqueue((startTurn == -1 && stuck) ? 0x20 : stuck ? 0x1b : 0xd);
							if (stuck) lastProgress = DateTime.Now;
						}
						else
						{
							game.Keys.Enqueue(0x20);
							lastProgress = DateTime.Now;
						}
					}
				}

				Thread.Sleep(1);
			}

			game.OnApplicationExit();
			thread.Join(5000);
			Expect(result != null, $"The game stopped: {error}");

			return result!;
		}
	}
}
