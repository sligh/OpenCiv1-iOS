using System.Reflection;
using OpenCiv1.Editor;
using OpenCiv1.Graphics;

namespace OpenCiv1.Tests
{
	/// <summary>
	/// Errors that were seen while playing on the iPad
	/// </summary>
	public static partial class Program
	{
		/// <summary>
		/// Runs a part of the game that asks the player something, and presses these keys again and again until it's finished
		/// </summary>
		private static T RunWithKeys<T>(OpenCiv1Game game, Func<T> action, params int[] keys)
		{
			T result = default!;
			Exception? error = null;
			Thread thread = new(() =>
			{
				try { result = action(); }
				catch (Exception e) { error = (e as TargetInvocationException)?.InnerException ?? e; }
			}, 16 * 1024 * 1024) { IsBackground = true };
			DateTime end = DateTime.Now.AddSeconds(20);

			game.GlobalPreferences.Debug.FastMode = true;
			thread.Start();

			for (int i = 0; !thread.Join(2) && DateTime.Now < end;)
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					if (game.Keys.Count == 0)
					{
						game.Keys.Enqueue(keys[i++ % keys.Length]);
					}
				}
			}

			if (thread.IsAlive)
			{
				game.OnApplicationExit();
				thread.Join(2000);
				throw new TestException("It waits forever");
			}

			Expect(error == null, $"The game crashed: {error}");

			return result;
		}

		private static void MoveUnit(EditorDocument document, Unit unit, int direction)
		{
			MethodInfo move = typeof(PlayerTurn).GetMethod("MoveUnit", BindingFlags.NonPublic | BindingFlags.Instance)!;

			document.Game.GameData.GameSettingFlags.Animations = false;
			RunWithKeys(document.Game, () => move.Invoke(document.Game.PlayerTurn, new object[] { document.HumanPlayerID, unit, direction, 0 }), 0xd, 0x20, 0x1b);
		}

		/// <summary>
		/// The map can have a wrong owner for a city. The own units must not conquer it: the city was destroyed with its units, and the game
		/// stopped with 'The bitmap 0 is not allocated' when it drew the unit that was gone
		/// </summary>
		private static void TestOwnCity()
		{
			foreach (int size in new[] { 1, 5 })
			{
				EditorDocument document = CreateRome();
				OpenCiv1Game game = document.Game;
				int playerID = document.HumanPlayerID, direction = 0;
				GPoint cell = OpenCiv1Game.InvalidPosition;
				City city = document.GetCities(playerID).First(item =>
				{
					direction = Enumerable.Range(1, 8).FirstOrDefault(i => IsFree(document, item.Position - game.MoveDirections[i]) && document.GetTerrain(item.Position - game.MoveDirections[i]) != TerrainTypeEnum.Water);
					cell = item.Position - game.MoveDirections[direction];
					return direction != 0;
				});

				foreach (Unit other in document.GetUnits(playerID).Where(unit => unit.Position.X == city.Position.X && unit.Position.Y == city.Position.Y).ToArray())
				{
					document.DeleteUnit(playerID, other.ID);
				}

				city.ActualSize = (sbyte)size;
				Unit unit = document.GetPlayer(playerID).Units[document.AddUnit(playerID, UnitTypeEnum.Legion, cell, false)];
				document.SetHomeCity(playerID, unit.ID, city.ID);
				unit.RemainingMoves = 3;
				game.MapManagement.SetCityOwner(city.Position.X, city.Position.Y, 0);

				MoveUnit(document, unit, direction);

				Expect(unit.UnitType == UnitTypeEnum.Legion && unit.Position.X == city.Position.X && unit.Position.Y == city.Position.Y, $"Size {size}: the unit isn't in the city");
				Expect(city.Status != CityStatusEnum.Invalid && city.ActualSize == size && city.PlayerID == playerID, $"Size {size}: the city was conquered by its owner");
				Expect(game.MapManagement.GetCityOwner(city.Position.X, city.Position.Y) == playerID, $"Size {size}: the owner on the map is still wrong");
			}
		}

		/// <summary>A unit that doesn't exist any more isn't drawn</summary>
		private static void TestDrawLostUnit()
		{
			EditorDocument document = CreateRome();
			int playerID = document.HumanPlayerID;
			Unit unit = document.GetUnits(playerID).First();

			// In the middle of the visible map
			document.Game.Var_d4cc_MapViewX = document.Game.MapManagement.AdjustXPosition(unit.Position.X - 7);
			document.Game.Var_d75e_MapViewY = unit.Position.Y - 6;
			document.DeleteUnit(playerID, unit.ID);

			Expect(!document.Game.MapManagement.DrawUnit(playerID, unit.ID), "The unit was drawn");
			document.Game.MapManagement.DrawUnitWithStatus(playerID, unit.ID, 100, 100);
		}

#if EXPANDED
		private static int[] GetMenuKeys(int page, int down) => Enumerable.Range(0, page).SelectMany(_ => Enumerable.Repeat(0x5000, 60).Append(0xd)).Concat(Enumerable.Repeat(0x5000, down)).Append(0xd).Append(0xd).ToArray();

		/// <summary>With many advances the list has several pages. The entry 'more...' at its end was taken for a unit</summary>
		private static void TestLongProductionList()
		{
			(EditorDocument _, OpenCiv1Game game, int playerID, City city) = CreateExpanded();
			HashSet<int> products = new();

			city.ClearStatusFlags(CityStatusEnum.AutoProduction);

			// The last entry of a page leads to the next one. There so many times down, then Enter
			for (int page = 0; page < 3; page++)
			{
				game.GameData.GameSettingFlags.InstantAdvice = page == 1;

				foreach (int down in new[] { 0, 1, 6, 12 })
				{
					int product = RunWithKeys(game, () => game.CityWorker.F0_1ade_0421_SelectCityProduction(playerID, city.ID), GetMenuKeys(page, down));

					Expect(product < Limits.Units && product >= -(Limits.Improvements + Limits.Wonders), $"{product} can't be made");
					products.Add(product);
				}
			}

			Expect(products.Any(item => item >= 0) && products.Any(item => item < 0), $"Only one page of the list was reached: {string.Join(" ", products)}");
		}
#endif
	}
}
