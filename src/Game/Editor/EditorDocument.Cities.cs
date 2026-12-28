using OpenCiv1.Graphics;

namespace OpenCiv1.Editor
{
	public partial class EditorDocument
	{
		public const int MaximumCitySize = 99;
		public const int MaximumCityNameLength = 12;

		/// <summary>The game starts again with 0 if there are more</summary>
		public const int MaximumShields = 999;

		/// <summary>A destroyed wonder, it can't be built again</summary>
		public const int DestroyedWonder = 128;

		public City GetCity(int cityID) => this.Data.Cities[cityID];

		public IEnumerable<City> GetCities() => this.IsMap ? Enumerable.Empty<City>() : this.Data.Cities.Where(city => city.Status != CityStatusEnum.Invalid);

		public IEnumerable<City> GetCities(int playerID) => GetCities().Where(city => city.PlayerID == playerID);

		public int GetCityID(GPoint cell) => GetCities().FirstOrDefault(city => city.Position == cell)?.ID ?? -1;

		public string GetCityName(int cityID) => this.Data.CityNames[this.Data.Cities[cityID].NameID].TrimEnd(' ', '\0');

		public int AddCity(int playerID, GPoint cell, int size)
		{
			TerrainTypeEnum terrainType = GetTerrain(cell);

			if (playerID == 0)
				throw new EditorException("The barbarians can't have cities.");

			if (terrainType == TerrainTypeEnum.Water)
				throw new EditorException("A city has to be on land.");

			if (GetCities().Any(city => this.Map.GetDistance(city.Position, cell) < 2))
				throw new EditorException("Another city is too close.");

			if (GetUnitsAt(cell).Any(item => item.PlayerID != playerID))
				throw new EditorException("There are units of another civilization.");

			City? newCity = this.Data.Cities.FirstOrDefault(city => city.Status == CityStatusEnum.Invalid);

			if (newCity == null)
				throw new EditorException("There are already 128 cities, which is the maximum.");

			ActivatePlayer(playerID);

			int cityID = newCity.ID;
			bool firstCity = !GetCities(playerID).Any();

			newCity.NameID = (byte)FindCityName(playerID);
			this.Data.CityPositions[newCity.NameID] = cell;

			TerrainImprovementFlagsEnum improvements = GetImprovements(cell);
			improvements &= ~(TerrainImprovementFlagsEnum.Fortress | TerrainImprovementFlagsEnum.Mines | TerrainImprovementFlagsEnum.Pollution);
			improvements |= TerrainImprovementFlagsEnum.City | TerrainImprovementFlagsEnum.Road;

			if (CanIrrigate(terrainType))
			{
				improvements |= TerrainImprovementFlagsEnum.Irrigation;
			}

			newCity.Status = CityStatusEnum.None;
			newCity.Position = cell;
			newCity.PlayerID = (short)playerID;
			newCity.ActualSize = (sbyte)Math.Clamp(size, 1, MaximumCitySize);
			newCity.VisibleSize = 0;
			newCity.WorkerFlags = 0;
			newCity.SpecialWorkerFlags = 0;
			newCity.BaseTrade = 0;
			newCity.FoodCount = 0;
			newCity.ShieldsCount = 0;
			newCity.ClearImprovements();
			newCity.CurrentProductionID = (sbyte)(HasTechnology(playerID, TechnologyAdvanceEnum.Conscription) ? UnitTypeEnum.Riflemen :
				HasTechnology(playerID, TechnologyAdvanceEnum.Gunpowder) ? UnitTypeEnum.Musketeers : UnitTypeEnum.Militia);
			Array.Fill(newCity.FirstFortifiedCityUnits, -1);
			Array.Fill(newCity.TradeCityIDs, (sbyte)-1);

			if (firstCity)
			{
				newCity.AddImprovement(ImprovementEnum.Palace);
			}

			WriteImprovements(cell, improvements);
			SetVisibility(GetWorkedCells(cell), playerID, true);

			if (IsHumanVisible(cell.X, cell.Y))
			{
				newCity.VisibleSize = newCity.ActualSize;
			}

			UpdateLandOwners(cell);
			UpdateCitySurroundings();
			UpdateUnits();

			return cityID;
		}

		/// <summary>
		/// The cells which can be worked by a city
		/// </summary>
		private IEnumerable<GPoint> GetWorkedCells(GPoint city) =>
			Enumerable.Range(0, 21).Select(i => new GPoint(this.Map.AdjustXPosition(city.X + this.Game.CityOffsets[i].X), city.Y + this.Game.CityOffsets[i].Y)).Where(IsValid);

		/// <summary>
		/// Finds a name which is not used yet, first in the list of the nation
		/// </summary>
		private int FindCityName(int playerID)
		{
			HashSet<int> usedNames = GetCities().Select(city => (int)city.NameID).ToHashSet();
			int nationalityID = this.Data.Players[playerID].NationalityID;
			// The barbarians, 0 and 8, have no names
			int first = Math.Clamp((nationalityID > 7) ? nationalityID - 2 : nationalityID - 1, 0, 13) * 16;

			int[] names = Enumerable.Range(first, 16).Concat(Enumerable.Range(224, 32)).Concat(Enumerable.Range(0, 224)).Where(nameID => !usedNames.Contains(nameID)).ToArray();

			// The names of the destroyed cities are used again only if there are no others
			return names.Append(names[0]).First(nameID => this.Data.CityPositions[nameID].X == -1 || nameID == names[^1]);
		}

		/// <summary>
		/// The land around a city belongs to its owner, or to the nearest city after the city is removed
		/// </summary>
		private void UpdateLandOwners(GPoint cityPosition)
		{
			for (int i = 0; i < 49; i++)
			{
				GPoint cell = new(this.Map.AdjustXPosition(cityPosition.X + this.Game.MoveDirections[i].X), cityPosition.Y + this.Game.MoveDirections[i].Y);

				if (!IsValid(cell))
					continue;

				City? owner = GetCities().Where(city => GetWorkedCells(city.Position).Contains(cell)).MinBy(city => this.Map.GetDistance(city.Position, cell));

				if (owner != null)
				{
					this.Map.SetPlayerLandOwnership(cell.X, cell.Y, owner.PlayerID);
				}
				else if (i < 21 || GetLandOwner(cell) == -1)
				{
					this.Map.SetPlayerLandOwnership(cell.X, cell.Y, this.Map.GetBuildLocationScore(cell.X, cell.Y));
				}
			}

			foreach (City city in GetCities().Where(city => this.Map.GetDistance(city.Position, cityPosition) < 8))
			{
				MapAnalysis.MarkCitySurroundings(this.Game, city);
			}
		}

		/// <summary>
		/// A city knows if it can build ships and hydro plants
		/// </summary>
		private void UpdateCitySurroundings()
		{
			foreach (City city in GetCities())
			{
				CityStatusEnum status = city.Status & ~(CityStatusEnum.WaterAccess | CityStatusEnum.NearRiverOrMountains);

				foreach (GPoint cell in GetBrushCells(city.Position, 3).Where(cell => cell != city.Position))
				{
					TerrainTypeEnum terrainType = GetTerrain(cell);

					if (terrainType == TerrainTypeEnum.Water && (city.PlayerID == this.Data.HumanPlayerID || this.Map.GetMapGroupSize(cell.X, cell.Y) > 256))
					{
						status |= CityStatusEnum.WaterAccess;
					}

					if (terrainType == TerrainTypeEnum.River || terrainType == TerrainTypeEnum.Mountains)
					{
						status |= CityStatusEnum.NearRiverOrMountains;
					}
				}

				city.Status = status;
			}
		}

		public void DeleteCity(int cityID)
		{
			City city = GetCity(cityID);

			if (city.Status == CityStatusEnum.Invalid)
				return;

			int playerID = city.PlayerID;
			GPoint cell = city.Position;

			MovePalace(city);
			city.Status = CityStatusEnum.Invalid;
			this.Data.CityPositions[city.NameID] = OpenCiv1Game.InvalidPosition;
			WriteImprovements(cell, GetImprovements(cell) & ~TerrainImprovementFlagsEnum.City);

			foreach (City other in this.Data.Cities)
			{
				for (int i = 0; i < other.TradeCityIDs.Length; i++)
				{
					if (other.TradeCityIDs[i] == cityID)
					{
						other.TradeCityIDs[i] = -1;
					}
				}
			}

			// They can be built again
			for (int i = 1; i < this.Data.WonderCityID.Length; i++)
			{
				if (this.Data.WonderCityID[i] == cityID)
				{
					this.Data.WonderCityID[i] = -1;
				}
			}

			MoveHomeUnits(playerID, cityID);
			city.PlayerID = 0;

			// The ships in the harbor
			foreach ((int owner, Unit unit) in GetUnitsAt(cell).Where(item => GetUnitDefinition(item.Unit.UnitType).MovementType == UnitMovementTypeEnum.Water))
			{
				RemoveUnit(owner, unit);
			}

			UpdateLandOwners(cell);
			UpdateUnits();
		}

		private void MoveHomeUnits(int playerID, int cityID)
		{
			foreach (Unit unit in GetUnits(playerID).Where(unit => unit.HomeCityID == cityID))
			{
				unit.HomeCityID = (short)FindHomeCity(playerID, unit.Position);
			}
		}

		/// <summary>
		/// Each civilization needs a palace, move it to the largest of the other cities
		/// </summary>
		private void MovePalace(City city)
		{
			if (city.HasImprovement(ImprovementEnum.Palace))
			{
				// The game also cancels the spaceship when the capital is lost
				CancelSpaceship(city.PlayerID);
				city.RemoveImprovement(ImprovementEnum.Palace);
				GetCities(city.PlayerID).Where(other => other != city).MaxBy(other => other.ActualSize)?.AddImprovement(ImprovementEnum.Palace);
			}
		}

		/// <summary>
		/// Gives the city, the units in it and its wonders to another civilization
		/// </summary>
		public void SetCityOwner(int cityID, int playerID)
		{
			City city = GetCity(cityID);
			int oldPlayerID = city.PlayerID;

			if (playerID == oldPlayerID)
				return;

			if (playerID == 0)
				throw new EditorException("The barbarians can't have cities.");

			ActivatePlayer(playerID);
			MovePalace(city);

			List<(int PlayerID, Unit Unit)> units = GetUnitsAt(city.Position);
			(UnitTypeEnum, UnitStatusEnum)[] unitTypes = units.Select(item => (item.Unit.UnitType, item.Unit.Status)).ToArray();
			city.PlayerID = (short)playerID;
			MoveHomeUnits(oldPlayerID, cityID);

			if (!GetCities(playerID).Any(other => other.HasImprovement(ImprovementEnum.Palace)))
			{
				city.AddImprovement(ImprovementEnum.Palace);
			}

			foreach ((int owner, Unit unit) in units)
			{
				RemoveUnit(owner, unit);
			}

			foreach ((UnitTypeEnum unitType, UnitStatusEnum status) in unitTypes)
			{
				GetUnit(playerID, AddUnit(playerID, unitType, city.Position, false)).Status = status;
			}

			LeaveHumanControl(city);
			SetVisibility(GetWorkedCells(city.Position), playerID, true);
			city.VisibleSize = IsHumanVisible(city.Position.X, city.Position.Y) ? city.ActualSize : (sbyte)0;
			ResetWorkers(cityID);
			UpdateLandOwners(city.Position);
			UpdateCitySurroundings();
			UpdateUnits();
		}

		private void CancelSpaceship(int playerID)
		{
			this.Data.SpaceshipFlags &= (short)~(0x101 << playerID);
			this.Game.StartGameMenu.InitSpaceshipData(playerID);
		}

		/// <summary>
		/// The computer players don't use the units inside of a city, and can't choose to build a palace
		/// </summary>
		private void LeaveHumanControl(City city)
		{
			if (city.PlayerID == this.Data.HumanPlayerID)
				return;

			for (int i = 0; i < 2; i++)
			{
				int garrison = city.FirstFortifiedCityUnits[i];
				city.FirstFortifiedCityUnits[i] = -1;

				if (garrison != -1 && GetUnits(city.PlayerID).Count() < MaximumUnitCount)
				{
					int unitID = AddUnit(city.PlayerID, (UnitTypeEnum)(garrison & 0x3f), city.Position, (garrison & 0x40) != 0);
					GetUnit(city.PlayerID, unitID).Status |= UnitStatusEnum.Fortified;
				}
			}

			if (city.CurrentProductionID == -1)
			{
				city.CurrentProductionID = (sbyte)UnitTypeEnum.Militia;
			}

			UpdateCounts(city.PlayerID);
		}

		public void RenameCity(int cityID, string name)
		{
			name = GetGameText(name, MaximumCityNameLength);

			if (name.Length == 0)
				throw new EditorException("The city needs a name.");

			this.Data.CityNames[GetCity(cityID).NameID] = name;
		}

		/// <summary>
		/// The game supports only simple characters
		/// </summary>
		private static string GetGameText(string text, int maximumLength)
		{
			string result = new(text.Trim().Where(ch => ch >= 32 && ch < 127).ToArray());

			return ((result.Length > maximumLength) ? result.Substring(0, maximumLength) : result).Trim();
		}

		public void SetCitySize(int cityID, int size)
		{
			City city = GetCity(cityID);
			city.ActualSize = (sbyte)Math.Clamp(size, 1, MaximumCitySize);

			if (city.VisibleSize != 0)
			{
				city.VisibleSize = city.ActualSize;
			}

			city.FoodCount = (short)Math.Min((int)city.FoodCount, GetFoodStorage(cityID));
			ResetWorkers(cityID);
			UpdateUnits();
		}

		/// <summary>The game assigns the workers again when the city is processed</summary>
		public void ResetWorkers(int cityID)
		{
			GetCity(cityID).WorkerFlags = 0;
			GetCity(cityID).SpecialWorkerFlags = 0;
		}

		/// <summary>The food required for the city to grow</summary>
		public int GetFoodStorage(int cityID) => (GetCity(cityID).ActualSize + 1) * 10;

		public void SetFood(int cityID, int food) => GetCity(cityID).FoodCount = (short)Math.Clamp(food, 0, GetFoodStorage(cityID));

		public void SetShields(int cityID, int shields) => GetCity(cityID).ShieldsCount = (short)Math.Clamp(shields, 0, MaximumShields);

		public void SetCityStatus(int cityID, CityStatusEnum flag, bool value)
		{
			City city = GetCity(cityID);
			city.ClearStatusFlags(flag);

			if (value)
			{
				city.Status |= flag;
			}
		}

		public void SetCityImprovement(int cityID, ImprovementEnum improvement, bool present)
		{
			City city = GetCity(cityID);

			if (improvement == ImprovementEnum.Palace)
			{
				if (!present)
					throw new EditorException("Each civilization needs a palace. Add it to another city to move it.");

				foreach (City other in GetCities(city.PlayerID))
				{
					other.RemoveImprovement(ImprovementEnum.Palace);
				}
			}

			if (present)
			{
				city.AddImprovement(improvement);
			}
			else
			{
				city.RemoveImprovement(improvement);
			}
		}

		/// <param name="cityID">-1 if the wonder is not built, or DestroyedWonder</param>
		public void SetWonderCity(int wonder, int cityID) => this.Data.WonderCityID[wonder] = (short)cityID;

		public int GetWonderCity(int wonder) => this.Data.WonderCityID[wonder];

		/// <summary>The possible values of City.CurrentProductionID: units from 0, improvements from -1 and wonders from -25</summary>
		public IEnumerable<(int ID, string Name)> GetProductions() =>
			this.Data.Units.Select((unit, i) => (i, unit.Name)).Concat(
				this.Data.Improvements.Skip(1).Select((improvement, i) => (-1 - i, improvement.Name))).Concat(
				this.Data.Wonders.Skip(1).Select((wonder, i) => (-Limits.Improvements - 1 - i, wonder.Name)));

		public int GetProductionCost(int productionID) =>
			((productionID >= 0) ? this.Data.Units[productionID].Cost : this.Data.GetImprovementType(-productionID).Cost) * 10;

		public void SetProduction(int cityID, int productionID)
		{
			if (productionID == -1 && GetCity(cityID).PlayerID != this.Data.HumanPlayerID)
				throw new EditorException("Only your own cities can build a palace.");

			GetCity(cityID).CurrentProductionID = (sbyte)productionID;
			UpdateCounts(GetCity(cityID).PlayerID);
		}

		/// <summary>Up to two fortified units are kept inside of the city instead of on the map</summary>
		/// <param name="unitType">None removes the unit</param>
		public void SetGarrison(int cityID, int index, UnitTypeEnum unitType, bool veteran)
		{
			if (GetCity(cityID).PlayerID != this.Data.HumanPlayerID)
				throw new EditorException("The game uses these only in your own cities. Add a unit to the city instead.");

			int[] garrison = GetCity(cityID).FirstFortifiedCityUnits;
			garrison[index] = (unitType == UnitTypeEnum.None) ? -1 : ((int)unitType | (veteran ? 0x40 : 0));

			// The game looks only at the first one to see if there is any
			if (garrison[0] == -1 && garrison[1] != -1)
			{
				(garrison[0], garrison[1]) = (garrison[1], garrison[0]);
			}

			UpdateCounts(GetCity(cityID).PlayerID);
		}

		public void SetTradeRoute(int cityID, int index, int otherCityID)
		{
			if (otherCityID == cityID)
				throw new EditorException("A city can't trade with itself.");

			GetCity(cityID).TradeCityIDs[index] = (sbyte)otherCityID;
		}
	}
}
