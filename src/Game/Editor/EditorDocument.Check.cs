using OpenCiv1.Graphics;

namespace OpenCiv1.Editor
{
	public partial class EditorDocument
	{
		public record Problem(bool Serious, string Text, GPoint? Position = null);

		/// <summary>
		/// Looks for the problems which would make the map or the saved game unplayable, or are likely a mistake
		/// </summary>
		public List<Problem> Check()
		{
			List<Problem> problems = new();

			if (this.IsMap)
			{
				CheckMap(problems);
			}
			else
			{
				CheckCities(problems);
				CheckUnits(problems);
				CheckPlayers(problems);
			}

			return problems.OrderByDescending(problem => problem.Serious).ToList();
		}

		private void CheckMap(List<Problem> problems)
		{
			int land = AllCells().Count(cell => GetTerrain(cell) != TerrainTypeEnum.Water && !MapAnalysis.IsPolarCap(GetTerrain(cell), cell.Y));

			if (land == 0)
			{
				problems.Add(new(true, "The map has no land."));
				return;
			}

			if (land < 200)
			{
				problems.Add(new(false, $"There are only {land} land cells, the civilizations will have little space."));
			}

			int sites = AllCells().Count(cell => GetSiteValue(cell) > 0);

			if (sites < 40)
			{
				problems.Add(new(false, $"There are only {sites} good city sites. Cities need grassland, plains or rivers, not at the edge of the map."));
			}

			if (AllCells().Any(cell => (cell.Y == 0 || cell.Y == Height - 1) && GetTerrain(cell) == TerrainTypeEnum.Water))
			{
				problems.Add(new(false, "The top or bottom row is not completely covered with land. The original maps have polar caps there."));
			}

			if (!AllCells().Any(cell => GetTerrain(cell) == TerrainTypeEnum.Water && this.Map.GetMapGroupSize(cell.X, cell.Y) >= 16))
			{
				problems.Add(new(false, "There is no large ocean, the barbarians can't land and ships are not useful."));
			}

			for (int i = 1; i < 8; i++)
			{
				GPoint position = this.StartPositions[i];

				if (position.X == -1)
					continue;

				if (GetTerrain(position) == TerrainTypeEnum.Water)
				{
					problems.Add(new(true, $"The start position {i} is in the water.", position));
				}
				else
				{
					if (this.Data.Continents[GetGroup(position) & 0xf].Size < 10)
					{
						problems.Add(new(false, $"The start position {i} is on a very small island.", position));
					}

					for (int j = 1; j < i; j++)
					{
						if (this.StartPositions[j].X != -1 && this.Map.GetDistance(position, this.StartPositions[j]) < 4)
						{
							problems.Add(new(false, $"The start positions {j} and {i} are very close.", position));
						}
					}
				}
			}
		}

		private void CheckCities(List<Problem> problems)
		{
			foreach (City city in GetCities())
			{
				string name = GetCityName(city.ID);

				if (!IsValid(city.Position) || city.PlayerID < 0 || city.PlayerID > 7)
				{
					problems.Add(new(true, $"The city {name} has invalid data."));
					continue;
				}

				if (GetTerrain(city.Position) == TerrainTypeEnum.Water)
					problems.Add(new(true, $"The city {name} is in the water.", city.Position));

				if (!IsCityAt(city.Position))
					problems.Add(new(true, $"The city {name} is not marked on the map.", city.Position));

				if (!IsActive(city.PlayerID))
					problems.Add(new(true, $"The owner of {name} doesn't take part in the game.", city.Position));

				if (city.ActualSize < 1)
					problems.Add(new(true, $"The city {name} has no population.", city.Position));
			}

			foreach (GPoint cell in AllCells().Where(cell => IsCityAt(cell) && GetCityID(cell) == -1))
			{
				problems.Add(new(true, $"There is a city on the map at {cell.X}, {cell.Y} which doesn't exist.", cell));
			}
		}

		private void CheckUnits(List<Problem> problems)
		{
			for (int playerID = 0; playerID < 8; playerID++)
			{
				foreach (IGrouping<GPoint, Unit> stack in GetUnits(playerID).GroupBy(unit => unit.Position))
				{
					string name = $"{GetPlayerName(playerID)}: {GetUnitDefinition(stack.First().UnitType).Name}";

					if (!IsValid(stack.Key))
					{
						problems.Add(new(true, $"{name} is outside of the map."));
						continue;
					}

					if (!IsActive(playerID))
						problems.Add(new(true, $"{name} belongs to a civilization that doesn't take part in the game.", stack.Key));

					if (!IsLinked(playerID, stack.ToArray()))
						problems.Add(new(true, $"{name}: the list of units on the same cell is damaged.", stack.Key));

					if (this.Map.GetCellActiveUnitPlayerID(stack.Key.X, stack.Key.Y) != playerID)
						problems.Add(new(true, $"{name} is not marked on the map, or shares the cell with another civilization.", stack.Key));

					bool water = GetTerrain(stack.Key) == TerrainTypeEnum.Water;

					if (water && !stack.Any(CanCarryLandUnits) && stack.Any(unit => GetUnitDefinition(unit.UnitType).MovementType == UnitMovementTypeEnum.Land))
						problems.Add(new(true, $"{name} is in the water without a ship.", stack.Key));

					if (water && stack.Any(CanCarryLandUnits) && stack.Count(unit => IsLandUnit(unit.UnitType)) > stack.Where(CanCarryLandUnits).Sum(unit => GetUnitDefinition(unit.UnitType).TransportCapacity))
						problems.Add(new(false, $"{name}: the ships can't carry all units, some will stay behind.", stack.Key));

					if (!water && GetCityID(stack.Key) == -1 && stack.Any(unit => GetUnitDefinition(unit.UnitType).MovementType == UnitMovementTypeEnum.Water))
						problems.Add(new(true, $"{name}: a ship is on land.", stack.Key));

					foreach (Unit unit in stack.Where(unit => unit.HomeCityID != -1))
					{
						if (unit.HomeCityID < 0 || unit.HomeCityID >= this.Data.Cities.Length || GetCity(unit.HomeCityID).Status == CityStatusEnum.Invalid ||
							GetCity(unit.HomeCityID).PlayerID != playerID)
						{
							problems.Add(new(false, $"{name} has a home city that doesn't exist or belongs to another civilization.", stack.Key));
						}
					}
				}
			}
		}

		private void CheckPlayers(List<Problem> problems)
		{
			if (!IsActive(this.Data.HumanPlayerID))
				problems.Add(new(true, "Your civilization doesn't take part in the game."));

			for (int playerID = 1; playerID < 8; playerID++)
			{
				if (!IsActive(playerID))
					continue;

				bool settlers = GetUnits(playerID).Any(unit => unit.UnitType.CanFoundCities());
				int cityCount = GetCities(playerID).Count();

				if (cityCount == 0 && !settlers)
				{
					bool human = playerID == this.Data.HumanPlayerID;
					problems.Add(new(human, $"{GetPlayerName(playerID)} have no cities or settlers{(human ? ", you lose the game at once" : " and will be removed from the game")}."));
				}

				int palaceCount = GetCities(playerID).Count(city => city.HasImprovement(ImprovementEnum.Palace));

				if (cityCount > 0 && palaceCount != 1)
					problems.Add(new(false, $"{GetPlayerName(playerID)} have {(palaceCount == 0 ? "no palace" : "more than one palace")}."));
			}
		}

		/// <summary>
		/// Repairs everything that can be repaired without a decision of the user
		/// </summary>
		public void Repair()
		{
			if (this.IsMap)
			{
				for (int i = 1; i < 8; i++)
				{
					if (this.StartPositions[i].X != -1 && GetTerrain(this.StartPositions[i]) == TerrainTypeEnum.Water)
					{
						this.StartPositions[i] = OpenCiv1Game.InvalidPosition;
					}
				}

				return;
			}

			foreach (GPoint cell in AllCells())
			{
				bool city = GetCityID(cell) != -1 && GetTerrain(cell) != TerrainTypeEnum.Water;

				if (IsCityAt(cell) != city)
				{
					WriteImprovements(cell, city ? GetImprovements(cell) | TerrainImprovementFlagsEnum.City | TerrainImprovementFlagsEnum.Road :
						GetImprovements(cell) & ~TerrainImprovementFlagsEnum.City);
				}
			}

			foreach (City city in GetCities().ToArray())
			{
				if (!IsValid(city.Position) || GetTerrain(city.Position) == TerrainTypeEnum.Water)
				{
					city.Status = CityStatusEnum.Invalid;
				}
				else
				{
					ActivatePlayer(city.PlayerID);
					city.ActualSize = Math.Max(city.ActualSize, (sbyte)1);
				}
			}

			for (int playerID = 0; playerID < 8; playerID++)
			{
				foreach (IGrouping<GPoint, Unit> stack in GetUnits(playerID).ToArray().GroupBy(unit => unit.Position))
				{
					bool water = IsValid(stack.Key) && GetTerrain(stack.Key) == TerrainTypeEnum.Water;
					bool ship = stack.Any(CanCarryLandUnits);
					int cityID = GetCityID(stack.Key);

					foreach (Unit unit in stack)
					{
						UnitMovementTypeEnum movementType = GetUnitDefinition(unit.UnitType).MovementType;

						if (!IsValid(stack.Key) || (movementType == UnitMovementTypeEnum.Land && water && !ship) ||
							(movementType == UnitMovementTypeEnum.Water && !water && cityID == -1) ||
							Enumerable.Range(0, playerID).Any(other => GetUnits(other).Any(otherUnit => otherUnit.Position == stack.Key)))
						{
							RemoveUnit(playerID, unit);
							continue;
						}

						ActivatePlayer(playerID);

						if (unit.HomeCityID < -1 || unit.HomeCityID >= this.Data.Cities.Length || (unit.HomeCityID != -1 &&
							(GetCity(unit.HomeCityID).Status == CityStatusEnum.Invalid || GetCity(unit.HomeCityID).PlayerID != playerID)))
						{
							unit.HomeCityID = (short)FindHomeCity(playerID, unit.Position);
						}
					}
				}

				City[] palaces = GetCities(playerID).Where(city => city.HasImprovement(ImprovementEnum.Palace)).ToArray();

				foreach (City city in palaces.Skip(1))
				{
					city.RemoveImprovement(ImprovementEnum.Palace);
				}

				if (palaces.Length == 0)
				{
					GetCities(playerID).MaxBy(city => city.ActualSize)?.AddImprovement(ImprovementEnum.Palace);
				}
			}

			UpdateCitySurroundings();
			UpdateUnits();
		}
	}
}
