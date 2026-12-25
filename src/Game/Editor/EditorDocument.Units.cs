using OpenCiv1.Graphics;

namespace OpenCiv1.Editor
{
	public partial class EditorDocument
	{
		// The last place is not used by the game
		private const int MaximumUnitCount = 127;

		public Unit GetUnit(int playerID, int unitID) => this.Data.Players[playerID].Units[unitID];

		public UnitDefinition GetUnitDefinition(UnitTypeEnum unitType) => this.Data.Units[(int)unitType];

		public IEnumerable<Unit> GetUnits(int playerID) => this.Data.Players[playerID].Units.Take(128).Where(unit => unit.UnitType != UnitTypeEnum.None);

		/// <summary>
		/// All units on the cell. The units in the game don't always know their owner, so it's returned too
		/// </summary>
		public List<(int PlayerID, Unit Unit)> GetUnitsAt(GPoint cell) =>
			Enumerable.Range(0, 8).SelectMany(playerID => GetUnits(playerID).Where(unit => unit.Position == cell).Select(unit => (playerID, unit))).ToList();

		private bool IsCityAt(GPoint cell) => GetImprovements(cell).HasFlag(TerrainImprovementFlagsEnum.City);

		private bool IsLandUnit(UnitTypeEnum unitType) => GetUnitDefinition(unitType).MovementType == UnitMovementTypeEnum.Land;

		private bool IsShip(UnitTypeEnum unitType) => GetUnitDefinition(unitType).MovementType == UnitMovementTypeEnum.Water && GetUnitDefinition(unitType).TransportCapacity > 0;

		private bool CanCarryLandUnits(Unit unit) => GetUnitDefinition(unit.UnitType).MovementType == UnitMovementTypeEnum.Water &&
			GetUnitDefinition(unit.UnitType).TransportCapacity > 0;

		/// <summary>
		/// Throws an exception if the units can't be at this place together with the ones which are already there
		/// </summary>
		private void CheckPlace(int playerID, GPoint cell, IEnumerable<UnitTypeEnum> unitTypes)
		{
			List<(int PlayerID, Unit Unit)> present = GetUnitsAt(cell);
			int cityID = GetCityID(cell);
			bool water = GetTerrain(cell) == TerrainTypeEnum.Water;

			if (present.Any(item => item.PlayerID != playerID))
				throw new EditorException("There are units of another civilization.");

			if (cityID != -1 && this.Data.Cities[cityID].PlayerID != playerID)
				throw new EditorException("The city belongs to another civilization.");

			UnitTypeEnum[] all = unitTypes.Concat(present.Select(item => item.Unit.UnitType)).ToArray();

			if (water && unitTypes.Any(IsLandUnit) && all.Any(IsShip) && all.Count(IsLandUnit) > all.Where(IsShip).Sum(type => GetUnitDefinition(type).TransportCapacity))
				throw new EditorException("The ships can't carry so many units.");

			foreach (UnitTypeEnum unitType in unitTypes)
			{
				UnitMovementTypeEnum movementType = GetUnitDefinition(unitType).MovementType;

				if (movementType == UnitMovementTypeEnum.Land && water &&
					!all.Any(type => GetUnitDefinition(type).MovementType == UnitMovementTypeEnum.Water && GetUnitDefinition(type).TransportCapacity > 0))
				{
					throw new EditorException("A land unit needs a ship here.");
				}

				if (movementType == UnitMovementTypeEnum.Water && !water && cityID == -1)
					throw new EditorException("A ship can be only on water or in a city.");
			}
		}

		public int AddUnit(int playerID, UnitTypeEnum unitType, GPoint cell, bool veteran)
		{
			CheckPlace(playerID, cell, new UnitTypeEnum[] { unitType });
			ActivatePlayer(playerID);

			Player player = this.Data.Players[playerID];
			int unitID = Array.FindIndex(player.Units, 0, MaximumUnitCount, unit => unit.UnitType == UnitTypeEnum.None);

			if (unitID == -1)
				throw new EditorException($"{player.Nation} already have {MaximumUnitCount} units, which is the maximum.");

			UnitDefinition definition = GetUnitDefinition(unitType);
			Unit newUnit = player.Units[unitID];

			newUnit.UnitType = unitType;
			newUnit.Position = cell;
			newUnit.Status = veteran ? UnitStatusEnum.Veteran : UnitStatusEnum.None;
			newUnit.RemainingMoves = (short)(definition.MoveCount * 3);
			newUnit.SpecialMoves = (short)Math.Max(0, definition.TurnsOutside - 1);
			newUnit.GoToDestination = OpenCiv1Game.InvalidPosition;
			newUnit.GoToNextDirection = -1;
			newUnit.VisibleByPlayer = (ushort)(1 << playerID);
			newUnit.HomeCityID = (short)FindHomeCity(playerID, cell);
			newUnit.NextUnitID = -1;
			player.ActiveUnits[(int)unitType]++;

			ShowUnit(playerID, newUnit);
			UpdateUnits();

			return unitID;
		}

		/// <summary>
		/// The player sees the cells around the unit, the human player also sees the unit
		/// </summary>
		private void ShowUnit(int playerID, Unit unit)
		{
			if (playerID != 0)
			{
				SetVisibility(GetBrushCells(unit.Position, 3), playerID, true);
			}

			if (IsHumanVisible(unit.Position.X, unit.Position.Y))
			{
				unit.VisibleByPlayer |= (ushort)(1 << this.Data.HumanPlayerID);
			}
		}

		private int FindHomeCity(int playerID, GPoint cell)
		{
			City? city = GetCities(playerID).MinBy(city => this.Map.GetDistance(cell, city.Position));

			return city?.ID ?? -1;
		}

		public void DeleteUnit(int playerID, int unitID)
		{
			Unit unit = GetUnit(playerID, unitID);

			if (unit.UnitType == UnitTypeEnum.None)
				return;

			GPoint cell = unit.Position;
			RemoveUnit(playerID, unit);

			// The passengers sink together with the last ship
			if (IsValid(cell) && GetTerrain(cell) == TerrainTypeEnum.Water)
			{
				List<(int PlayerID, Unit Unit)> remaining = GetUnitsAt(cell);

				if (!remaining.Any(item => CanCarryLandUnits(item.Unit)))
				{
					foreach ((int owner, Unit passenger) in remaining.Where(item => GetUnitDefinition(item.Unit.UnitType).MovementType == UnitMovementTypeEnum.Land))
					{
						RemoveUnit(owner, passenger);
					}
				}
			}

			UpdateUnits();
		}

		private void RemoveUnit(int playerID, Unit unit)
		{
			short[] activeUnits = this.Data.Players[playerID].ActiveUnits;
			activeUnits[(int)unit.UnitType] = (short)Math.Max(0, activeUnits[(int)unit.UnitType] - 1);

			unit.UnitType = UnitTypeEnum.None;
			unit.Status = UnitStatusEnum.None;
			unit.RemainingMoves = 0;
			unit.NextUnitID = -1;
		}

		/// <summary>
		/// Moves the units together, for example a ship with its passengers
		/// </summary>
		public void MoveUnits(int playerID, IReadOnlyCollection<int> unitIDs, GPoint destination)
		{
			Unit[] units = unitIDs.Select(unitID => GetUnit(playerID, unitID)).Where(unit => unit.UnitType != UnitTypeEnum.None && unit.Position != destination).ToArray();

			if (units.Length == 0)
				return;

			CheckPlace(playerID, destination, units.Select(unit => unit.UnitType).ToArray());

			GPoint[] origins = units.Select(unit => unit.Position).Distinct().ToArray();

			foreach (Unit unit in units)
			{
				unit.Position = destination;
				unit.GoToDestination = OpenCiv1Game.InvalidPosition;
				unit.GoToNextDirection = -1;
				unit.ClearStatusFlags(UnitStatusEnum.Fortified | UnitStatusEnum.Fortifying);
				ShowUnit(playerID, unit);
			}

			foreach (GPoint origin in origins.Where(origin => GetTerrain(origin) == TerrainTypeEnum.Water))
			{
				List<(int PlayerID, Unit Unit)> remaining = GetUnitsAt(origin);

				if (remaining.Any(item => GetUnitDefinition(item.Unit.UnitType).MovementType == UnitMovementTypeEnum.Land) &&
					!remaining.Any(item => CanCarryLandUnits(item.Unit)))
				{
					throw new EditorException("The land units can't stay at sea without a ship. Move them together.");
				}
			}

			UpdateUnits();
		}

		public void ChangeUnitType(int playerID, int unitID, UnitTypeEnum unitType)
		{
			Unit unit = GetUnit(playerID, unitID);
			UnitTypeEnum oldType = unit.UnitType;
			short[] activeUnits = this.Data.Players[playerID].ActiveUnits;

			unit.UnitType = unitType;
			CheckPlace(playerID, unit.Position, GetUnitsAt(unit.Position).Select(item => item.Unit.UnitType).ToArray());

			activeUnits[(int)oldType] = (short)Math.Max(0, activeUnits[(int)oldType] - 1);
			activeUnits[(int)unitType]++;
			unit.RemainingMoves = (short)(GetUnitDefinition(unitType).MoveCount * 3);
			unit.SpecialMoves = (short)Math.Max(0, GetUnitDefinition(unitType).TurnsOutside - 1);
			// The orders of a settler mean something else for the other units
			unit.Status &= UnitStatusEnum.Veteran | UnitStatusEnum.Sentry;
			UpdateUnits();
		}

		public void SetVeteran(int playerID, int unitID, bool veteran)
		{
			Unit unit = GetUnit(playerID, unitID);
			unit.ClearStatusFlags(UnitStatusEnum.Veteran);

			if (veteran)
			{
				unit.Status |= UnitStatusEnum.Veteran;
			}
		}

		/// <param name="order">None, Sentry or Fortified</param>
		public void SetOrder(int playerID, int unitID, UnitStatusEnum order)
		{
			Unit unit = GetUnit(playerID, unitID);

			if (order == UnitStatusEnum.Fortified && GetUnitDefinition(unit.UnitType).MovementType != UnitMovementTypeEnum.Land)
				throw new EditorException("Only a land unit can fortify.");

			unit.Status = (unit.Status & UnitStatusEnum.Veteran) | order;
			unit.GoToDestination = OpenCiv1Game.InvalidPosition;
			unit.GoToNextDirection = -1;
		}

		/// <param name="cityID">-1 if the unit doesn't belong to a city</param>
		public void SetHomeCity(int playerID, int unitID, int cityID)
		{
			if (cityID != -1 && this.Data.Cities[cityID].PlayerID != playerID)
				throw new EditorException("The city belongs to another civilization.");

			GetUnit(playerID, unitID).HomeCityID = (short)cityID;
		}

		/// <param name="moves">In thirds of a move, one move along a road costs one third</param>
		public void SetRemainingMoves(int playerID, int unitID, int moves) => GetUnit(playerID, unitID).RemainingMoves = (short)Math.Clamp(moves, 0, 127);

		#region Consistency
		/// <summary>
		/// Updates everything in the saved game that is derived from the units and cities
		/// </summary>
		private void UpdateUnits()
		{
			int[] cellOwners = Enumerable.Repeat(-1, Width * Height).ToArray();

			for (int playerID = 0; playerID < 8; playerID++)
			{
				foreach (IGrouping<GPoint, Unit> stack in GetUnits(playerID).Where(unit => IsValid(unit.Position)).GroupBy(unit => unit.Position))
				{
					cellOwners[(stack.Key.Y * Width) + stack.Key.X] = playerID;

					Unit[] units = stack.ToArray();

					if (!IsLinked(playerID, units))
					{
						for (int i = 0; i < units.Length; i++)
						{
							units[i].NextUnitID = (short)((units.Length == 1) ? -1 : Array.IndexOf(this.Data.Players[playerID].Units, units[(i + 1) % units.Length]));
						}
					}
				}
			}

			foreach (GPoint cell in AllCells())
			{
				int owner = cellOwners[(cell.Y * Width) + cell.X];
				byte value = this.Data.Map.GetPixel(cell.X + 160, cell.Y);

				if (owner != -1)
				{
					value = (byte)(owner | 8);
				}
				else if (IsCityAt(cell) && GetCityID(cell) is int cityID && cityID != -1)
				{
					value = (byte)this.Data.Cities[cityID].PlayerID;
				}
				else
				{
					value &= 7;
				}

				this.Data.Map.SetPixel(cell.X + 160, cell.Y, value);
			}

			for (int playerID = 0; playerID < 8; playerID++)
			{
				UpdateCounts(playerID);
			}
		}

		/// <summary>
		/// The units on one cell are linked in a circle
		/// </summary>
		private bool IsLinked(int playerID, Unit[] units)
		{
			if (units.Length == 1)
				return units[0].NextUnitID == -1;

			Player player = this.Data.Players[playerID];
			HashSet<Unit> remaining = new(units);
			Unit unit = units[0];

			while (remaining.Remove(unit))
			{
				if (unit.NextUnitID < 0 || unit.NextUnitID > 127)
					return false;

				unit = player.Units[unit.NextUnitID];
			}

			return remaining.Count == 0 && unit == units[0];
		}

		/// <summary>
		/// The game counts these again before the player's turn, but the other players use them earlier
		/// </summary>
		private void UpdateCounts(int playerID)
		{
			Player player = this.Data.Players[playerID];
			int power = 0;

			player.SettlerCount = 0;
			player.UnitCount = 0;
			player.CityCount = 0;
			player.TotalCitySize = 0;
			Array.Clear(player.UnitsInProduction);

			foreach (PlayerContinent continent in player.Continents)
			{
				continent.CityCount = 0;
				continent.Attack = 0;
				continent.Defense = 0;
			}

			void Count(UnitTypeEnum unitType, GPoint position)
			{
				UnitDefinition definition = GetUnitDefinition(unitType);
				power += definition.AttackStrength + definition.DefenseStrength;

				if (IsValid(position) && GetTerrain(position) != TerrainTypeEnum.Water)
				{
					// The game has these two exchanged
					PlayerContinent continent = player.Continents[GetGroup(position) & 0xf];
					continent.Attack += definition.DefenseStrength;
					continent.Defense += definition.AttackStrength;
				}
			}

			foreach (Unit unit in GetUnits(playerID).Where(unit => unit.UnitType != UnitTypeEnum.Nuclear))
			{
				if (unit.UnitType == UnitTypeEnum.Settler)
				{
					player.SettlerCount++;
				}
				else
				{
					player.UnitCount++;
				}

				Count(unit.UnitType, unit.Position);
			}

			foreach (City city in GetCities(playerID))
			{
				player.CityCount++;
				player.TotalCitySize += city.ActualSize;
				player.Continents[GetGroup(city.Position) & 0xf].CityCount++;

				if (city.CurrentProductionID >= 0 && city.CurrentProductionID < player.UnitsInProduction.Length)
				{
					player.UnitsInProduction[city.CurrentProductionID]++;
				}

				foreach (int garrison in city.FirstFortifiedCityUnits.Where(garrison => garrison != -1))
				{
					Count((UnitTypeEnum)(garrison & 0x3f), city.Position);
				}
			}

			player.MilitaryPower = (short)Math.Min(power, short.MaxValue);
		}
		#endregion
	}
}
