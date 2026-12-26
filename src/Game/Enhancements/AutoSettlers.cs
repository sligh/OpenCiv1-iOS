using OpenCiv1.Graphics;

namespace OpenCiv1.Enhancements
{
	/// <summary>
	/// Settlers who improve the land around the cities of the player without asking. They only give the orders a player could give,
	/// so everything takes as long and costs as much as always
	/// </summary>
	public class AutoSettlers
	{
		/// <summary>The order for the active unit. The original doesn't use this key</summary>
		public const char Key = 'A';

		private const int MaximumAttempts = 4;
		private const int FailedTurns = 10;

		private class Worker
		{
			public GPoint? Target = null;
			public GPoint LastPosition;
			public int Turn = -1;
			public int Attempts = 0;
			/// <summary>Cells without a way, and the turn of the last attempt</summary>
			public readonly Dictionary<GPoint, int> Failed = new();
		}

		private readonly OpenCiv1Game parent;
		private readonly Dictionary<(int PlayerID, int UnitID), Worker> workers = new();

		public AutoSettlers(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		public bool IsAutomatic(int playerID, int unitID) => this.workers.ContainsKey((playerID, unitID)) && EnhancementSettings.IsOn(Enhancement.AutoSettlers) && IsSettler(playerID, unitID);

		private bool IsSettler(int playerID, int unitID) => playerID is > 0 and < 8 && unitID is >= 0 and < 128 && this.parent.GameData.Players[playerID].Units[unitID].UnitType == UnitTypeEnum.Settler;

		public void Start(int playerID, int unitID)
		{
			if (EnhancementSettings.IsOn(Enhancement.AutoSettlers) && IsSettler(playerID, unitID))
			{
				this.workers[(playerID, unitID)] = new Worker();
			}
		}

		/// <summary>
		/// The player takes over, or the unit doesn't exist any more
		/// </summary>
		public void Stop(int playerID, int unitID) => this.workers.Remove((playerID, unitID));

		#region Saved games
		public List<int> GetAll() => this.workers.Keys.Where(key => IsSettler(key.PlayerID, key.UnitID)).Select(key => (key.PlayerID * 128) + key.UnitID).Order().ToList();

		/// <param name="list">From a file, so nothing in it is trusted</param>
		public void SetAll(List<int>? list)
		{
			this.workers.Clear();

			foreach (int item in list ?? new())
			{
				if (item >= 0 && IsSettler(item / 128, item % 128))
				{
					this.workers[(item / 128, item % 128)] = new Worker();
				}
			}
		}
		#endregion

		/// <summary>
		/// Settlers can't defend themselves, so the player has to decide when an enemy comes
		/// </summary>
		public bool IsInDanger(int playerID, int unitID)
		{
			GPoint position = this.parent.GameData.Players[playerID].Units[unitID].Position;

			return !this.parent.MapManagement.GetVisibleTerrainImprovements(position.X, position.Y).HasFlag(TerrainImprovementFlagsEnum.City) &&
				Assistant.FindEnemies(this.parent, playerID).Any(enemy => this.parent.MapManagement.GetDistance(position, enemy) <= 2);
		}

		/// <summary>
		/// The next order for a unit that has nothing to do
		/// </summary>
		/// <returns>The key of the order, 0 if the unit goes to another cell, or -1 if there is nothing left to do</returns>
		public int GetOrder(int playerID, int unitID)
		{
			Worker worker = this.workers[(playerID, unitID)];
			Unit unit = this.parent.GameData.Players[playerID].Units[unitID];
			int turn = this.parent.GameData.TurnCount;

			if (worker.Turn != turn)
			{
				worker.Turn = turn;
				worker.Attempts = 0;
			}

			// It was on the way, and there is no way
			if (worker.Target is GPoint target && target != unit.Position && unit.Position == worker.LastPosition)
			{
				worker.Failed[target] = turn;
			}

			// Stays with a field until everything there is done
			bool arrived = worker.Target == unit.Position;

			worker.Target = null;
			worker.LastPosition = unit.Position;

			if (++worker.Attempts > MaximumAttempts)
				return ' ';

			if (FindJob(playerID, unitID, worker, arrived) is not (GPoint cell, char order))
				return -1;

			worker.Target = cell;

			if (cell == unit.Position)
				return order;

			unit.GoToPath.Clear();
			unit.GoToNextDirection = -1;
			unit.GoToDestination = cell;

			return 0;
		}

		private (GPoint Cell, char Order)? FindJob(int playerID, int unitID, Worker worker, bool stay)
		{
			GameData data = this.parent.GameData;
			MapManagement map = this.parent.MapManagement;
			Unit unit = data.Players[playerID].Units[unitID];
			int turn = data.TurnCount;

			if (map.GetTerrainType(unit.Position.X, unit.Position.Y) == TerrainTypeEnum.Water)
				return null;

			int groupID = map.GetGroupID(unit.Position);
			HashSet<GPoint> taken = GetTakenCells(playerID, unitID);
			GPoint[] enemies = Assistant.FindEnemies(this.parent, playerID).ToArray();
			Dictionary<GPoint, (double Score, char Order)> jobs = new();

			foreach (City city in data.Cities)
			{
				if (city.Status == CityStatusEnum.Invalid || city.PlayerID != playerID || map.GetDistance(city.Position, unit.Position) > 20)
					continue;

				for (int i = 0; i < 20; i++)
				{
					GPoint cell = new(map.AdjustXPosition(city.Position.X + this.parent.CityOffsets[i].X), city.Position.Y + this.parent.CityOffsets[i].Y);

					if (cell.Y < 2 || cell.Y >= 48 || taken.Contains(cell) || (worker.Failed.TryGetValue(cell, out int failed) && turn - failed < FailedTurns) ||
						(data.MapVisibility[cell.X, cell.Y] & (1 << playerID)) == 0 || map.GetTerrainType(cell.X, cell.Y) == TerrainTypeEnum.Water || map.GetGroupID(cell) != groupID ||
						map.GetPlayerLandOwnership(cell.X, cell.Y) is int owner && owner != playerID && owner is > 0 and < 8)
						continue;

					int activeUnitID = map.GetCellActiveUnitID(cell.X, cell.Y);

					if (activeUnitID != -1 && map.GetCellActiveUnitPlayerID(cell.X, cell.Y) != playerID)
						continue;

					if (enemies.Any(enemy => map.GetDistance(cell, enemy) <= 3))
						continue;

					bool worked = (city.WorkerFlags & (1u << i)) != 0;

					foreach ((char order, int turns, double gain) in GetWork(playerID, city.ID, cell))
					{
						// The city could use the other fields later
						double score = gain * (worked ? 1 : 0.35) / (turns + 1 + (map.GetDistance(unit.Position, cell) * 1.5));

						if (score > 0 && (!jobs.TryGetValue(cell, out (double Score, char) best) || score > best.Score))
						{
							jobs[cell] = (score, order);
						}
					}
				}
			}

			if (jobs.Count == 0)
				return null;

			if (stay && jobs.TryGetValue(unit.Position, out (double Score, char Order) here))
				return (unit.Position, here.Order);

			// The same choice on every device
			KeyValuePair<GPoint, (double Score, char Order)> job = jobs.OrderByDescending(item => item.Value.Score).ThenBy(item => item.Key.Y).ThenBy(item => item.Key.X).First();

			return (job.Key, job.Value.Order);
		}

		/// <summary>
		/// Where other settlers of the player already work or go
		/// </summary>
		private HashSet<GPoint> GetTakenCells(int playerID, int unitID)
		{
			HashSet<GPoint> cells = new();
			Unit[] units = this.parent.GameData.Players[playerID].Units;

			for (int i = 0; i < units.Length; i++)
			{
				if (i == unitID || units[i].UnitType != UnitTypeEnum.Settler)
					continue;

				if ((units[i].Status & (UnitStatusEnum.SettlerBuildRoadOrRail | UnitStatusEnum.SettlerBuildIrrigation | UnitStatusEnum.SettlerBuildMineOrForest)) != UnitStatusEnum.None)
				{
					cells.Add(units[i].Position);
				}

				if (this.workers.TryGetValue((playerID, i), out Worker? other) && other.Target is GPoint target)
				{
					cells.Add(target);
				}

				if (units[i].GoToDestination.X != -1)
				{
					cells.Add(units[i].GoToDestination);
				}
			}

			return cells;
		}

		/// <summary>
		/// What can be done in a cell, how long it takes and what the city gets for it. It never changes the kind of the terrain
		/// </summary>
		private IEnumerable<(char Order, int Turns, double Gain)> GetWork(int playerID, int cityID, GPoint cell)
		{
			GameData data = this.parent.GameData;
			MapManagement map = this.parent.MapManagement;
			GameEngine engine = this.parent.GameEngine;
			TerrainTypeEnum terrainType = map.GetTerrainType(cell.X, cell.Y);
			TerrainModification modification = data.TerrainModifications[(int)terrainType];
			TerrainImprovementFlagsEnum now = map.GetVisibleTerrainImprovements(cell.X, cell.Y);

			if (now.HasFlag(TerrainImprovementFlagsEnum.City))
				yield break;

			double value = GetValue(playerID, cityID, cell, now);

			if (now.HasFlag(TerrainImprovementFlagsEnum.Pollution))
			{
				// It also changes the climate, so it's always worth it
				yield return ('p', 4, 10 + GetValue(playerID, cityID, cell, now & ~TerrainImprovementFlagsEnum.Pollution) - value);
				yield break;
			}

			if (!now.HasFlag(TerrainImprovementFlagsEnum.Irrigation) && modification.IrrigationEffect < -1 && map.CanIrrigateCell(cell.X, cell.Y))
			{
				yield return ('i', modification.IrrigationCost, GetValue(playerID, cityID, cell, (now & ~TerrainImprovementFlagsEnum.Mines) | TerrainImprovementFlagsEnum.Irrigation) - value);
			}

			if (!now.HasFlag(TerrainImprovementFlagsEnum.Mines) && modification.MiningEffect < -1)
			{
				yield return ('m', modification.MiningCost, GetValue(playerID, cityID, cell, (now & ~TerrainImprovementFlagsEnum.Irrigation) | TerrainImprovementFlagsEnum.Mines) - value);
			}

			int roadTurns = 2 * data.Terrains[(int)terrainType].MovementCost;

			if (terrainType != TerrainTypeEnum.River || engine.F0_1ade_22b5_PlayerHasTechnology(playerID, TechnologyAdvanceEnum.BridgeBuilding))
			{
				// The units are faster, too
				if (!now.HasFlag(TerrainImprovementFlagsEnum.Road) && !now.HasFlag(TerrainImprovementFlagsEnum.RailRoad))
				{
					yield return ('r', roadTurns, 0.2 + GetValue(playerID, cityID, cell, now | TerrainImprovementFlagsEnum.Road) - value);
				}
				else if (!now.HasFlag(TerrainImprovementFlagsEnum.RailRoad) && engine.F0_1ade_22b5_PlayerHasTechnology(playerID, TechnologyAdvanceEnum.Railroad))
				{
					yield return ('r', 2 * roadTurns, 0.2 + GetValue(playerID, cityID, cell, now | TerrainImprovementFlagsEnum.RailRoad) - value);
				}
			}
		}

		/// <summary>
		/// Food and shields are more important than trade
		/// </summary>
		private double GetValue(int playerID, int cityID, GPoint cell, TerrainImprovementFlagsEnum improvements)
		{
			double Get(CityResourceTypeEnum type) => this.parent.CityWorker.F0_1d12_6abc_GetCityResourceCount(playerID, cityID, cell.X, cell.Y, type, improvements);

			return (Get(CityResourceTypeEnum.Food) * 3) + (Get(CityResourceTypeEnum.Production) * 3) + (Get(CityResourceTypeEnum.Trade) * 2);
		}
	}
}
