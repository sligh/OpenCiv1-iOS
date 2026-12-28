#if EXPANDED
using OpenCiv1.Graphics;

namespace OpenCiv1
{
	/// <summary>
	/// The rules of Civilization Expanded that the original doesn't have. The code of the original asks here
	/// </summary>
	public class ExpandedRules
	{
		public const int JumpDistance = 10;
		/// <summary>
		/// Of the points an advance costs in the original game, for a standard, a short and a long game. Found with games between computer players:
		/// cities don't grow faster in a short game, so its advances must cost much less than half
		/// </summary>
		public static readonly int[] ResearchPercent = [80, 10, 200];
		private const int MaximumPartisans = 4;

		/// <summary>Computer players that build only what the original has, a bit for each. Only to compare them in a test</summary>
		public int WithoutAdditions = 0;

		private readonly OpenCiv1Game parent;
		/// <summary>The turn in which an airport was used</summary>
		private readonly int[] airlifts = new int[128];
		private readonly HashSet<(int PlayerID, UnitTypeEnum UnitType)> reportedUpgrades = new();

		public ExpandedRules(OpenCiv1Game parent)
		{
			this.parent = parent;
			Reset();
		}

		public void Reset()
		{
			Array.Fill(this.airlifts, -1);
			this.reportedUpgrades.Clear();
		}

		private GameData Data => this.parent.GameData;
		private MapManagement Map => this.parent.MapManagement;

		private bool Knows(int playerID, TechnologyAdvanceEnum technology) => this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, technology);

		public bool HasWonder(int playerID, WonderEnum wonder) => this.parent.CityWorker.F0_1d12_6c97_PlayerHasWonder(playerID, wonder);

		private bool IsWonderCity(int cityID, WonderEnum wonder) => cityID != -1 && this.Data.WonderCityID[(int)wonder] == cityID && HasWonder(this.Data.Cities[cityID].PlayerID, wonder);

		private IEnumerable<City> GetCities(int playerID) => this.Data.Cities.Where(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == playerID);

		private City? GetCity(GPoint position) => this.Data.Cities.FirstOrDefault(city => city.Status != CityStatusEnum.Invalid && city.Position == position);

		private bool IsHostile(int playerID, int otherID) => otherID >= 0 && playerID != otherID && !this.parent.IsAttackForbidden(playerID, otherID) &&
			(playerID == 0 || otherID == 0 || !this.Data.Players[playerID].Diplomacy[otherID].HasFlag(DiplomacyFlagsEnum.Peace));

		#region Cities
		/// <summary>What the buildings and wonders of the city add to one of its fields</summary>
		public int AdjustField(int cityID, TerrainTypeEnum terrain, TerrainImprovementFlagsEnum improvements, CityResourceTypeEnum resource, int count)
		{
			if (cityID == -1)
				return count;

			City city = this.Data.Cities[cityID];

			switch (resource)
			{
				case CityResourceTypeEnum.Food:
					if (terrain == TerrainTypeEnum.Water)
						return city.HasImprovement(ImprovementEnum.Harbour) ? count + 1 : count;

					return (improvements.HasFlag(TerrainImprovementFlagsEnum.Irrigation) && city.HasImprovement(ImprovementEnum.Supermarket)) ? count + 1 : count;

				case CityResourceTypeEnum.Production:
					if (terrain == TerrainTypeEnum.Water && city.HasImprovement(ImprovementEnum.OffshorePlatform))
					{
						count++;
					}

					return (count > 0 && IsWonderCity(cityID, WonderEnum.KingRichardsCrusade)) ? count + 1 : count;

				default:
					return ((improvements & (TerrainImprovementFlagsEnum.Road | TerrainImprovementFlagsEnum.RailRoad)) != TerrainImprovementFlagsEnum.None &&
						city.HasImprovement(ImprovementEnum.Superhighways)) ? count + ((count + 1) / 2) : count;
			}
		}

		/// <returns>True if a new unit of the city is a veteran</returns>
		public bool IsVeteran(int cityID, UnitTypeEnum unitType)
		{
			City city = this.Data.Cities[cityID];

			return this.Data.Units[(int)unitType].MovementType switch
			{
				UnitMovementTypeEnum.Air => city.HasImprovement(ImprovementEnum.Airport),
				UnitMovementTypeEnum.Land => HasWonder(city.PlayerID, WonderEnum.SunTzusWarAcademy),
				_ => false
			};
		}

		public int GetMaintenance(int playerID, int improvementID)
		{
			int cost = this.Data.GetImprovementType(improvementID).MaintenanceCost;

			return (cost == 1 && HasWonder(playerID, WonderEnum.ASmithsTradingCo)) ? 0 : cost;
		}

		/// <summary>The units outside make fewer citizens unhappy in a republic or a democracy</summary>
		public int GetUnrestPerUnit(int playerID, City city) => Math.Max(0, ((this.Data.Players[playerID].GovernmentType == GovernmentTypeEnum.Democracy) ? 2 : 1) -
			(HasWonder(playerID, WonderEnum.WomensSuffrage) ? 1 : 0) - (city.HasImprovement(ImprovementEnum.PoliceStation) ? 1 : 0));

		/// <summary>What a city needs before it can build something, for the buildings the original doesn't have</summary>
		public bool CanBuild(int cityID, ImprovementEnum improvement)
		{
			City city = this.Data.Cities[cityID];

			if (((this.WithoutAdditions >> city.PlayerID) & 1) != 0 && improvement >= ImprovementEnum.Harbour && improvement <= ImprovementEnum.SolarPlant)
				return false;

			bool coast = city.Status.HasFlag(CityStatusEnum.WaterAccess);

			return improvement switch
			{
				ImprovementEnum.Harbour or ImprovementEnum.CoastalDefense or ImprovementEnum.OffshorePlatform => coast,
				ImprovementEnum.SewerSystem => city.HasImprovement(ImprovementEnum.Aqueduct),
				ImprovementEnum.StockExchange => city.HasImprovement(ImprovementEnum.Bank),
				ImprovementEnum.ResearchLab => city.HasImprovement(ImprovementEnum.University),
				ImprovementEnum.SolarPlant => city.HasImprovement(ImprovementEnum.Factory) || city.HasImprovement(ImprovementEnum.ManufacturingPlant),
				_ => true
			};
		}

		/// <summary>The new wonders come after those of the original</summary>
		public bool CanBuildWonder(int playerID, WonderEnum wonder) => ((this.WithoutAdditions >> playerID) & 1) == 0 || wonder < WonderEnum.MarcoPolosEmbassy;

		private int CountFields(City city, Func<GPoint, bool> filter)
		{
			int count = 0;

			for (int i = 0; i < 21; i++)
			{
				GPoint cell = new(this.Map.AdjustXPosition(city.Position.X + this.parent.CityOffsets[i].X), city.Position.Y + this.parent.CityOffsets[i].Y);

				if (this.Map.ValidateMapCoordinates(cell) && filter(cell))
				{
					count++;
				}
			}

			return count;
		}

		/// <summary>
		/// How much a computer player wants a building, in the scale of the original: 999 is never, and a smaller number is better
		/// </summary>
		public (int Score, bool Military) GetBuildScore(int cityID, ImprovementEnum improvement, int food, int shields, int trade, int unitsOutside)
		{
			City city = this.Data.Cities[cityID];
			int playerID = city.PlayerID;
			Player player = this.Data.Players[playerID];
			bool unrest = city.Status.HasFlag(CityStatusEnum.CivilDisorder);

			switch (improvement)
			{
				case ImprovementEnum.Harbour:
				case ImprovementEnum.OffshorePlatform:
					int water = CountFields(city, cell => this.Map.GetTerrainType(cell.X, cell.Y) == TerrainTypeEnum.Water);

					if (improvement == ImprovementEnum.OffshorePlatform)
						return ((water >= 8) ? 13 - (Math.Min(water, city.ActualSize) / 2) : 999, false);

					return ((water >= 4) ? 9 - (Math.Min(water, city.ActualSize) / 3) - ((food < 2) ? 3 : 0) : 999, false);

				case ImprovementEnum.CoastalDefense:
					bool ships = Enumerable.Range(1, 7).Any(other => IsHostile(playerID, other) &&
						Enumerable.Range(0, Limits.Units).Any(unit => this.Data.Units[unit].UnitRoleType == UnitStrategyTypeEnum.SeaAttack && this.Data.Players[other].ActiveUnits[unit] > 0));

					return (ships ? 12 - (city.ActualSize / 2) : 999, true);

				case ImprovementEnum.SAMBattery:
					bool aircraft = Enumerable.Range(1, 7).Any(other => IsHostile(playerID, other) &&
						Enumerable.Range(0, Limits.Units).Any(unit => ((UnitTypeEnum)unit).IsBomber() && this.Data.Players[other].ActiveUnits[unit] > 0));

					return (aircraft ? 11 - (city.ActualSize / 2) : 999, true);

				case ImprovementEnum.SewerSystem:
					return ((city.ActualSize >= 14 && food > 0) ? 4 : 999, false);

				case ImprovementEnum.StockExchange:
				case ImprovementEnum.ResearchLab:
					return (10 - (trade / 4), false);

				case ImprovementEnum.Superhighways:
					return (11 - (trade / 4), false);

				case ImprovementEnum.Supermarket:
					int irrigated = CountFields(city, cell => this.Map.GetVisibleTerrainImprovements(cell.X, cell.Y).HasFlag(TerrainImprovementFlagsEnum.Irrigation));

					return ((irrigated >= 4 && city.ActualSize >= 6) ? 13 - (irrigated / 2) - ((food < 2) ? 3 : 0) : 999, false);

				case ImprovementEnum.PoliceStation:
					if (player.GovernmentType is not (GovernmentTypeEnum.Republic or GovernmentTypeEnum.Democracy) || unitsOutside == 0)
						return (999, false);

					return (unrest ? -2 : 11 - (unitsOutside * 2), false);

				case ImprovementEnum.Airport:
					int airports = GetCities(playerID).Count(other => other.HasImprovement(ImprovementEnum.Airport));

					return ((airports < 1 + (player.CityCount / 4)) ? 14 - (shields / 6) : 999, true);

				case ImprovementEnum.SolarPlant:
					return ((city.HasImprovement(ImprovementEnum.PowerPlant) || city.HasImprovement(ImprovementEnum.HydroPlant) || city.HasImprovement(ImprovementEnum.NuclearPlant)) ?
						999 : 13 - (shields / 8), false);

				default:
					return (999, false);
			}
		}

		/// <summary>Units of which a computer player needs only a few. The original asks the same about its nuclear weapons</summary>
		public bool HasEnough(int playerID, UnitTypeEnum unitType)
		{
			if (((this.WithoutAdditions >> playerID) & 1) != 0 && (int)unitType >= Limits.OriginalUnits)
				return true;

			Player player = this.Data.Players[playerID];
			int count = player.ActiveUnits[(int)unitType] + player.UnitsInProduction[(int)unitType];

			return unitType switch
			{
				UnitTypeEnum.Explorer => count > 0 || player.CityCount < 2 || this.parent.Rules.GetOriginalTurn(this.Data.TurnCount) > 250,
				UnitTypeEnum.Engineers => count >= 1 + (player.CityCount / 3),
				UnitTypeEnum.CruiseMissile => count >= 1 + (player.CityCount / 4) || !HasTarget(playerID),
				UnitTypeEnum.Helicopter or UnitTypeEnum.Paratroopers => count >= 1 + (player.CityCount / 3) || !HasTarget(playerID),
				UnitTypeEnum.StealthFighter => count >= 1 + (player.CityCount / 5),
				_ => false
			};
		}

		private bool HasTarget(int playerID) => Enumerable.Range(1, 7).Any(other => IsHostile(playerID, other) && this.Data.Players[other].CityCount > 0);
		#endregion

		#region Turns
		public bool NeedsScience(int playerID) => Enumerable.Range(0, Limits.Technologies).Any(i => !Knows(playerID, (TechnologyAdvanceEnum)i));

		/// <summary>Once in each turn of a player, before the units move</summary>
		public void BeginTurn(int playerID)
		{
			if (playerID is < 1 or > 7 || this.Data.Players[playerID].CityCount == 0)
				return;

			if (HasWonder(playerID, WonderEnum.MarcoPolosEmbassy))
			{
				for (int i = 1; i < 8; i++)
				{
					if (i != playerID && this.Data.Players[i].CityCount > 0)
					{
						this.Data.Players[playerID].Diplomacy[i] |= DiplomacyFlagsEnum.EmbassyEstablished;
					}
				}
			}

			if (HasWonder(playerID, WonderEnum.LeonardosWorkshop))
			{
				ModernizeUnit(playerID);
			}

			if (!this.parent.IsHumanPlayer(playerID))
			{
				UseAirports(playerID);
			}
		}

		/// <summary>What a unit becomes, or None if the player knows nothing better</summary>
		public UnitTypeEnum GetSuccessor(int playerID, UnitTypeEnum unitType)
		{
			for (int i = 0; i < 5; i++)
			{
				unitType = unitType switch
				{
					UnitTypeEnum.Militia or UnitTypeEnum.Phalanx or UnitTypeEnum.Archers or UnitTypeEnum.Pikemen => UnitTypeEnum.Musketeers,
					UnitTypeEnum.Legion or UnitTypeEnum.Musketeers => UnitTypeEnum.Riflemen,
					UnitTypeEnum.Chariot => UnitTypeEnum.Knights,
					UnitTypeEnum.Cavalry => UnitTypeEnum.Dragoons,
					UnitTypeEnum.Knights or UnitTypeEnum.Dragoons => UnitTypeEnum.Armor,
					UnitTypeEnum.Catapult => UnitTypeEnum.Cannon,
					UnitTypeEnum.Cannon or UnitTypeEnum.FieldGun => UnitTypeEnum.Artillery,
					UnitTypeEnum.Trireme => UnitTypeEnum.Sail,
					UnitTypeEnum.Sail => UnitTypeEnum.Frigate,
					UnitTypeEnum.Frigate => UnitTypeEnum.Transport,
					UnitTypeEnum.Ironclad => UnitTypeEnum.Cruiser,
					UnitTypeEnum.Fighter => UnitTypeEnum.StealthFighter,
					UnitTypeEnum.Bomber => UnitTypeEnum.StealthBomber,
					_ => UnitTypeEnum.None
				};

				if (unitType == UnitTypeEnum.None || !Knows(playerID, this.Data.Units[(int)unitType].RequiredTechnology))
					return UnitTypeEnum.None;

				if (!Knows(playerID, this.Data.Units[(int)unitType].CancelTechnology))
					return unitType;
			}

			return UnitTypeEnum.None;
		}

		private void ModernizeUnit(int playerID)
		{
			Player player = this.Data.Players[playerID];

			foreach (Unit unit in player.Units)
			{
				if (unit.UnitType != UnitTypeEnum.None && Knows(playerID, this.Data.Units[(int)unit.UnitType].CancelTechnology) &&
					GetSuccessor(playerID, unit.UnitType) is UnitTypeEnum successor && successor != UnitTypeEnum.None)
				{
					UnitTypeEnum old = unit.UnitType;

					player.ActiveUnits[(int)old]--;
					player.ActiveUnits[(int)successor]++;
					unit.UnitType = successor;
					ReportUpgrade(playerID, old, successor);
					return;
				}
			}

			// The units that are stored in their cities
			foreach (City city in GetCities(playerID))
			{
				for (int i = 0; i < city.FirstFortifiedCityUnits.Length; i++)
				{
					int stored = city.FirstFortifiedCityUnits[i];

					if (stored == -1)
						continue;

					UnitTypeEnum old = (UnitTypeEnum)(stored & 0x3f);

					if (Knows(playerID, this.Data.Units[(int)old].CancelTechnology) && GetSuccessor(playerID, old) is UnitTypeEnum successor && successor != UnitTypeEnum.None)
					{
						city.FirstFortifiedCityUnits[i] = (stored & ~0x3f) | (int)successor;
						ReportUpgrade(playerID, old, successor);
						return;
					}
				}
			}
		}

		private void ReportUpgrade(int playerID, UnitTypeEnum old, UnitTypeEnum successor)
		{
			// Once for each kind of unit, not in every turn
			if (playerID == this.Data.HumanPlayerID && this.reportedUpgrades.Add((playerID, old)))
			{
				this.parent.News.F21_0000_0000_ShowNews(-1, $"Leonardo's Workshop\nturns {this.Data.Units[(int)old].Name} into\n{this.Data.Units[(int)successor].Name}.\n");
			}
		}
		#endregion

		#region Battles
		public int AdjustDefense(int attackerPlayerID, UnitTypeEnum attacker, UnitTypeEnum defender, City? city, int strength)
		{
			if (defender == UnitTypeEnum.Pikemen && attacker.IsMounted())
			{
				strength *= 2;
			}

			if (city != null)
			{
				UnitMovementTypeEnum movement = this.Data.Units[(int)attacker].MovementType;

				if ((movement == UnitMovementTypeEnum.Water && city.HasImprovement(ImprovementEnum.CoastalDefense)) ||
					(movement == UnitMovementTypeEnum.Air && attacker != UnitTypeEnum.Nuclear && city.HasImprovement(ImprovementEnum.SAMBattery)))
				{
					strength *= 2;
				}
			}

			return strength;
		}

		/// <summary>The people around a lost city take up arms</summary>
		public void CityLost(int playerID, int cityID, int size)
		{
			if (playerID == 0 || size < 3 || !Knows(playerID, TechnologyAdvanceEnum.GuerillaWarfare) || this.Data.Players[playerID].CityCount < 2)
				return;

			GPoint position = this.Data.Cities[cityID].Position;
			int count = Math.Min(MaximumPartisans, 1 + (size / 4));

			for (int i = 1; i < 9 && count > 0; i++)
			{
				GPoint cell = GetNeighbour(position, i);

				if (IsFreeLand(cell) && this.parent.UnitManagement.F0_1866_0cf5_CreateUnit(playerID, UnitTypeEnum.Partisans, cell.X, cell.Y) != -1)
				{
					count--;
				}
			}
		}

		/// <summary>A diplomat is gone after a mission, a spy comes home from every second one</summary>
		public void EndMission(int playerID, int unitID)
		{
			Unit unit = this.Data.Players[playerID].Units[unitID];
			City? home = (unit.UnitType == UnitTypeEnum.Spy && this.parent.GameRNG.Next(2) == 0) ?
				GetCities(playerID).MinBy(city => this.Map.GetDistance(unit.Position, city.Position)) : null;

			if (home == null)
			{
				this.parent.UnitManagement.F0_1866_0f10_DeleteUnit(playerID, unitID);
			}
			else
			{
				Transfer(playerID, unitID, home.Position);

				if (playerID == this.Data.HumanPlayerID)
				{
					this.parent.MenuBoxDialog.ShowDialog($"Our spy escapes to\n{this.parent.Actions.F0_2459_08c6_GetCityName(home.ID)}.\n", 80, 80);
				}
			}
		}
		#endregion

		#region Flights
		private GPoint GetNeighbour(GPoint position, int direction) =>
			new(this.Map.AdjustXPosition(position.X + this.parent.MoveDirections[direction].X), position.Y + this.parent.MoveDirections[direction].Y);

		private bool IsFreeLand(GPoint cell) => this.Map.ValidateMapCoordinates(cell) && this.Map.GetTerrainType(cell.X, cell.Y) != TerrainTypeEnum.Water &&
			this.Map.GetCellActiveUnitID(cell.X, cell.Y) == -1 && !this.Map.GetVisibleTerrainImprovements(cell.X, cell.Y).HasFlag(TerrainImprovementFlagsEnum.City);

		/// <summary>Moves a unit without touching the fields between. The turn of the unit is over</summary>
		private void Transfer(int playerID, int unitID, GPoint target)
		{
			Unit unit = this.Data.Players[playerID].Units[unitID];
			GPoint old = unit.Position;
			int oldVisibility = unit.VisibleByPlayer;

			this.Map.SetCellActivePlayerID(old.X, old.Y, playerID, unitID);
			this.Map.SetCellPlayerID(target.X, target.Y, playerID, unitID);
			unit.Position = target;
			unit.VisibleByPlayer = (ushort)(1 << playerID);
			unit.GoToDestination = OpenCiv1Game.InvalidPosition;
			unit.GoToNextDirection = -1;
			unit.RemainingMoves = 0;
			unit.ClearStatusFlags(UnitStatusEnum.Sentry | UnitStatusEnum.Fortifying | UnitStatusEnum.Fortified);
			this.Map.SetCityOwner(target.X, target.Y, playerID);
			this.parent.UnitManagement.F0_1866_01dc_UpdateUnitVisibility(target.X, target.Y, playerID, unitID, true);
			this.parent.Multiplayer?.RecordMove(playerID, unitID, unit.UnitType, old, target, oldVisibility | unit.VisibleByPlayer);

			foreach (GPoint cell in new[] { old, target })
			{
				if ((this.Data.MapVisibility[cell.X, cell.Y] & (0x1 << this.Data.HumanPlayerID)) != 0)
				{
					this.Map.DrawCellWithUnit(cell.X, cell.Y);
				}
			}
		}

		public bool CanJump(int playerID, int unitID, GPoint target)
		{
			Unit unit = this.Data.Players[playerID].Units[unitID];

			return unit.UnitType == UnitTypeEnum.Paratroopers && unit.RemainingMoves >= 3 && GetCity(unit.Position)?.PlayerID == playerID && IsFreeLand(target) &&
				this.Map.GetDistance(unit.Position, target) <= JumpDistance && (this.Data.MapVisibility[target.X, target.Y] & (0x1 << playerID)) != 0;
		}

		public bool CanAirlift(int playerID, int unitID, GPoint target)
		{
			Unit unit = this.Data.Players[playerID].Units[unitID];

			return this.Data.Units[(int)unit.UnitType].MovementType == UnitMovementTypeEnum.Land && unit.RemainingMoves >= 3 && target != unit.Position &&
				GetCity(unit.Position) is City from && GetCity(target) is City to && from.PlayerID == playerID && to.PlayerID == playerID &&
				from.HasImprovement(ImprovementEnum.Airport) && to.HasImprovement(ImprovementEnum.Airport) &&
				this.airlifts[from.ID] != this.Data.TurnCount && this.airlifts[to.ID] != this.Data.TurnCount;
		}

		private void Airlift(int playerID, int unitID, GPoint target)
		{
			this.airlifts[GetCity(this.Data.Players[playerID].Units[unitID].Position)!.ID] = this.Data.TurnCount;
			this.airlifts[GetCity(target)!.ID] = this.Data.TurnCount;
			Transfer(playerID, unitID, target);
		}

		/// <summary>The player chose a target with "Go to". Some units can also fly there</summary>
		/// <returns>True if the unit is there</returns>
		public bool TryFlight(int playerID, int unitID, int x, int y)
		{
			GPoint target = new(x, y);

			if (CanJump(playerID, unitID, target))
			{
				if (this.parent.MenuBoxDialog.ShowDialog("Paratroopers:\n Jump\n Walk\n", 100, 80) == 0)
				{
					Transfer(playerID, unitID, target);
					return true;
				}
			}
			else if (CanAirlift(playerID, unitID, target))
			{
				if (this.parent.MenuBoxDialog.ShowDialog($"How shall the {this.Data.Units[(int)this.Data.Players[playerID].Units[unitID].UnitType].Name} travel?\n By air\n On foot\n", 100, 80) == 0)
				{
					Airlift(playerID, unitID, target);
					return true;
				}
			}

			return false;
		}
		#endregion

		#region Computer players
		/// <returns>The command for a unit the original doesn't know, or null if it moves like the others</returns>
		public int? GetMove(int playerID, int unitID)
		{
			if (playerID == 0)
				return null;

			Unit unit = this.Data.Players[playerID].Units[unitID];

			return unit.UnitType switch
			{
				UnitTypeEnum.Explorer => Explore(playerID, unitID),
				UnitTypeEnum.Paratroopers => JumpToEnemy(playerID, unitID),
				UnitTypeEnum.CruiseMissile => LaunchMissile(playerID, unitID),
				_ => null
			};
		}

		private int? Explore(int playerID, int unitID)
		{
			Unit unit = this.Data.Players[playerID].Units[unitID];

			// Later the world is known, and a unit costs shields
			if (this.Data.Players[playerID].ActiveUnits[(int)UnitTypeEnum.Explorer] > 2 || this.parent.Rules.GetOriginalTurn(this.Data.TurnCount) > 300)
			{
				this.parent.UnitManagement.F0_1866_0f10_DeleteUnit(playerID, unitID);
				return ' ';
			}

			if (unit.GoToDestination.X != -1)
				return 0;

			GPoint? best = null;
			int bestDistance = int.MaxValue;
			int group = this.Map.GetGroupID(unit.Position.X, unit.Position.Y);

			for (int y = 1; y < 49; y++)
			{
				for (int x = 0; x < 80; x++)
				{
					TerrainTypeEnum terrain = this.Map.GetTerrainType(x, y);
					GPoint cell = new(x, y);

					if (terrain == TerrainTypeEnum.Water || this.Map.GetGroupID(x, y) != group || cell == unit.Position)
						continue;

					bool hut = this.Map.CellHasMinorTribeHut(x, y, terrain);

					if (!hut && (this.Data.MapVisibility[x, y] & (0x1 << playerID)) != 0)
						continue;

					// A village is worth a longer way
					int distance = this.Map.GetDistance(unit.Position, cell) - (hut ? 6 : 0);

					if (distance < bestDistance)
					{
						bestDistance = distance;
						best = cell;
					}
				}
			}

			if (best is GPoint goal)
			{
				unit.GoToDestination = goal;
				unit.GoToNextDirection = -1;
				return 0;
			}

			// Nothing is left to explore here
			this.parent.UnitManagement.F0_1866_0f10_DeleteUnit(playerID, unitID);
			return ' ';
		}

		private int? JumpToEnemy(int playerID, int unitID)
		{
			Unit unit = this.Data.Players[playerID].Units[unitID];

			if (GetCity(unit.Position)?.PlayerID != playerID || unit.RemainingMoves < 3)
				return null;

			(GPoint Cell, int Score)? best = null;

			foreach (City city in this.Data.Cities)
			{
				if (city.Status == CityStatusEnum.Invalid || !IsHostile(playerID, city.PlayerID) || this.Map.GetDistance(unit.Position, city.Position) > JumpDistance + 1)
					continue;

				int defenders = this.Data.Players[city.PlayerID].Units.Count(other => other.UnitType != UnitTypeEnum.None && other.Position == city.Position) +
					city.FirstFortifiedCityUnits.Count(stored => stored != -1);

				for (int i = 1; i < 9; i++)
				{
					GPoint cell = GetNeighbour(city.Position, i);

					if (!CanJump(playerID, unitID, cell))
						continue;

					// Few defenders in the city, and a good place to stand
					int score = city.ActualSize - (defenders * 4) + (this.Data.Terrains[(int)this.Map.GetTerrainType(cell.X, cell.Y)].DefenseBonus * 2);

					if (best == null || score > best.Value.Score)
					{
						best = (cell, score);
					}
				}
			}

			if (best is not (GPoint, int) target || target.Score < 0)
				return null;

			Transfer(playerID, unitID, target.Cell);

			return ' ';
		}

		private int? LaunchMissile(int playerID, int unitID)
		{
			Unit unit = this.Data.Players[playerID].Units[unitID];
			int range = Math.Min(this.Data.Units[(int)unit.UnitType].MoveCount - 1, unit.RemainingMoves / 3);
			(GPoint Cell, int Direction, int Score)? best = null;

			for (int other = 0; other < 8 && unit.RemainingMoves >= 3; other++)
			{
				if (!IsHostile(playerID, other))
					continue;

				foreach (Unit enemy in this.Data.Players[other].Units)
				{
					if (enemy.UnitType == UnitTypeEnum.None || (enemy.VisibleByPlayer & (0x1 << playerID)) == 0 || this.Map.GetDistance(unit.Position, enemy.Position) > range)
						continue;

					UnitDefinition definition = this.Data.Units[(int)enemy.UnitType];

					if (definition.MovementType == UnitMovementTypeEnum.Air)
						continue;

					// A cheap unit isn't worth it, except in front of a city that shall fall
					int score = definition.Cost + ((GetCity(enemy.Position) != null) ? 4 : 0) - definition.DefenseStrength / 3;

					if (score < 6 || (best != null && score <= best.Value.Score))
						continue;

					for (int i = 1; i < 9; i++)
					{
						GPoint cell = GetNeighbour(enemy.Position, i);

						if (this.Map.ValidateMapCoordinates(cell) && (cell == unit.Position || (this.Map.GetCellActiveUnitID(cell.X, cell.Y) == -1 &&
							!this.Map.GetVisibleTerrainImprovements(cell.X, cell.Y).HasFlag(TerrainImprovementFlagsEnum.City))))
						{
							// From there back to the enemy: the directions 1 to 8 run around a cell
							best = (cell, ((i + 3) % 8) + 1, score);
							break;
						}
					}
				}
			}

			if (best is not (GPoint, int, int) target)
				return (GetCity(unit.Position)?.PlayerID == playerID) ? ' ' : 'h';

			if (target.Cell != unit.Position)
			{
				short moves = unit.RemainingMoves;

				Transfer(playerID, unitID, target.Cell);
				unit.RemainingMoves = Math.Max((short)3, (short)(moves - (range * 3)));
			}

			return target.Direction;
		}

		/// <summary>Attackers fly to the continent where they are needed</summary>
		private void UseAirports(int playerID)
		{
			Player player = this.Data.Players[playerID];
			City[] airports = GetCities(playerID).Where(city => city.HasImprovement(ImprovementEnum.Airport)).ToArray();

			if (airports.Length < 2)
				return;

			UnitStrategyTypeEnum GetStrategy(City city) => player.Continents[this.Map.GetGroupID(city.Position.X, city.Position.Y)].Strategy;

			foreach (City to in airports.Where(city => GetStrategy(city) == UnitStrategyTypeEnum.LandAttack))
			{
				foreach (City from in airports.Where(city => GetStrategy(city) != UnitStrategyTypeEnum.LandAttack))
				{
					Unit? unit = player.Units.FirstOrDefault(other => other.UnitType != UnitTypeEnum.None && other.Position == from.Position &&
						this.Data.Units[(int)other.UnitType].UnitRoleType == UnitStrategyTypeEnum.LandAttack);

					if (unit == null)
						continue;

					// The moves of the new turn aren't there yet
					unit.RemainingMoves = 3;

					if (CanAirlift(playerID, unit.ID, to.Position))
					{
						Airlift(playerID, unit.ID, to.Position);
						break;
					}
				}
			}
		}
		#endregion
	}
}
#endif
