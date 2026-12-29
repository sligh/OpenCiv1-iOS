using OpenCiv1.Graphics;

namespace OpenCiv1.Multiplayer
{
	// Actions between two players. The engine calls these methods instead of its own ones, they choose who looks at
	// the action, and tell the other people about it
	public partial class MultiplayerGame
	{
		/// <summary>
		/// The person who should see an action in the background. The first one is preferred
		/// </summary>
		private int GetViewer(int playerID1, int playerID2) => !this.Background ? this.Data.HumanPlayerID :
			IsHuman(playerID1) ? playerID1 : IsHuman(playerID2) ? playerID2 : this.Data.HumanPlayerID;

		private string GetCityName(int cityID) => this.parent.Actions.F0_2459_08c6_GetCityName(cityID).TrimEnd('\0', ' ');

		public int AttackUnit(int playerID1, int unitID1, int playerID2, int unitID2)
		{
			Unit attacker = this.Players[playerID1].Units[unitID1];
			Unit defender = this.Players[playerID2].Units[unitID2];
			int visibility = attacker.VisibleByPlayer | defender.VisibleByPlayer;
			MultiplayerMove move = new()
			{
				Type = MultiplayerMoveType.Attack, PlayerID = playerID1, UnitID = unitID1, UnitType = attacker.UnitType, From = attacker.Position,
				OtherPlayerID = playerID2, OtherUnitID = unitID2, OtherUnitType = defender.UnitType, To = defender.Position
			};
			UnitTypeEnum attackerType = this.Players[playerID1].Units[unitID1].UnitType;
			UnitTypeEnum defenderType = defender.UnitType;
			GPoint position = defender.Position;
			int cityID = this.parent.MapManagement.GetVisibleTerrainImprovements(position.X, position.Y).HasFlag(TerrainImprovementFlagsEnum.City) ?
				this.parent.MapManagement.GetCityByLocation(position.X, position.Y) : -1;
			int oldDestroyedCount = this.Players[playerID1].UnitsDestroyed[playerID2];
			int result = -1;

			RunAs(GetViewer(playerID2, playerID1), () => result = this.parent.AttackActions.ResolveAttack(playerID1, unitID1, playerID2, unitID2, true));

			if (result != -1)
			{
				move.Won = result == 1;
				RecordAttack(move, visibility);
			}

			// Nuclear attacks have their own report
			if (result != -1 && attackerType != UnitTypeEnum.Nuclear)
			{
				ReportAttack(playerID1, attackerType, playerID2, defenderType, cityID, position, result == 1,
					this.Players[playerID1].UnitsDestroyed[playerID2] - oldDestroyedCount);
			}

			return result;
		}

		public void NuclearAttack(int playerID, int x, int y)
		{
			HashSet<int> victims = new();
			int nearestCityID = this.parent.MapManagement.FindNearestCity(x, y);

			for (int i = 0; i < 9; i++)
			{
				int newX = this.parent.MapManagement.AdjustXPosition(x + this.parent.MoveDirections[i].X);
				int newY = y + this.parent.MoveDirections[i].Y;
				this.parent.MapManagement.WrapPoles(ref newX, ref newY);

				if (this.parent.MapManagement.ValidateMapCoordinates(newX, newY))
				{
					victims.Add(this.parent.MapManagement.GetCellActiveUnitPlayerID(newX, newY));

					if (this.parent.MapManagement.GetVisibleTerrainImprovements(newX, newY).HasFlag(TerrainImprovementFlagsEnum.City))
					{
						victims.Add(this.Data.Cities[this.parent.MapManagement.GetCityByLocation(newX, newY)].PlayerID);
					}
				}
			}

			int viewer = GetViewer(victims.FirstOrDefault(IsHuman, -1), playerID);

			RunAs(viewer, () => this.parent.AttackActions.ResolveNuclearAttack(playerID, x, y));

			foreach (int humanID in this.Humans)
			{
				if (humanID != viewer)
				{
					this.state.AddReport(humanID, MenuBoxReportTypeEnum.DefenseMinisterReport, $"{this.Players[playerID].Nation} use\nnuclear weapons" +
						((nearestCityID >= 0 && nearestCityID < this.Data.Cities.Length) ? $"\nnear {GetCityName(nearestCityID)}!" : "!"));
				}
			}
		}

		public void TakeCity(int playerID, int cityID, bool flag)
		{
			City city = this.Data.Cities[cityID];
			int ownerID = city.PlayerID;
			int oldCoins = this.Players[ownerID].Coins;
			string cityName = GetCityName(cityID);
			GPoint position = city.Position;
			int viewer = GetViewer(ownerID, playerID);

			RunAs(viewer, () => this.parent.Actions.ResolveCityTakeover(playerID, cityID, flag));

			bool destroyed = city.Status == CityStatusEnum.Invalid || city.ActualSize == 0;

			RecordCity(playerID, ownerID, position, !destroyed, $"{(destroyed ? "destroy" : "capture")}\n{cityName}");

			foreach (int humanID in this.Humans)
			{
				if (humanID == viewer)
					continue;

				if (humanID == ownerID || humanID == playerID)
				{
					UpdateKnownCell(humanID, position.X, position.Y, cityID);
				}

				if (humanID == ownerID)
				{
					this.state.AddReport(humanID, MenuBoxReportTypeEnum.DefenseMinisterReport, destroyed ? $"{this.Players[playerID].Nation} destroy\n{cityName}!" :
						$"{this.Players[playerID].Nation} capture\n{cityName}. {Math.Max(0, oldCoins - this.Players[ownerID].Coins)} gold\npieces plundered.");
				}
				else if (humanID == playerID)
				{
					this.state.AddReport(humanID, MenuBoxReportTypeEnum.DefenseMinisterReport, $"{cityName}\nnow belongs to us.");
				}
				else if (HasEmbassy(humanID, playerID, ownerID))
				{
					this.state.AddReport(humanID, MenuBoxReportTypeEnum.SpiesReport,
						$"{this.Players[playerID].Nation} {(destroyed ? "destroy" : "capture")}\nthe {this.Players[ownerID].Nationality} city\nof {cityName}.");
				}
			}

			if (!destroyed && playerID != viewer)
			{
				AddCityToVisit(cityID);
			}
		}

		public void InciteCityRevolt(int cityID, int actionPlayerID)
		{
			int ownerID = this.Data.Cities[cityID].PlayerID;
			int viewer = GetViewer(ownerID, actionPlayerID);

			if (ownerID != viewer && IsHuman(ownerID))
			{
				this.state.AddReport(ownerID, MenuBoxReportTypeEnum.DomesticAdvisorReport, $"Civil war in {GetCityName(cityID)}!" +
					((actionPlayerID > 0) ? $"\n{this.Players[actionPlayerID].Nationality} influence\nsuspected." : ""));
			}

			RunAs(viewer, () => this.parent.DiplomatActions.ResolveCityRevolt(cityID, actionPlayerID));
		}

		public void DiplomatActionOnCity(int playerID, int unitID, int cityID)
		{
			City city = this.Data.Cities[cityID];
			int ownerID = city.PlayerID;
			int viewer = GetViewer(ownerID, playerID);
			ushort[] oldTechnologies = this.Players[playerID].DiscoveredTechnologyFlags.ToArray();
			ImprovementBits oldImprovements = city.ImprovementFlags;
			int oldShields = city.ShieldsCount;
			bool hadEmbassy = this.Players[playerID].Diplomacy[ownerID].HasFlag(DiplomacyFlagsEnum.EmbassyEstablished);

			RunAs(viewer, () => this.parent.DiplomatActions.ResolveDiplomatActionOnCity(playerID, unitID, cityID));

			// The rest is reported by the methods for captured cities
			if (ownerID == viewer || !IsHuman(ownerID) || city.PlayerID != ownerID)
				return;

			for (int i = 0; i < Limits.AllTechnologies; i++)
			{
				if (((oldTechnologies[i / 16] ^ this.Players[playerID].DiscoveredTechnologyFlags[i / 16]) & (0x1 << (i % 16))) != 0)
				{
					this.state.AddReport(ownerID, MenuBoxReportTypeEnum.SpiesReport,
						$"{this.Players[playerID].Nation} steal\n{GetTechnologyName(i)}\nin {GetCityName(cityID)}.");
					return;
				}
			}

			if (city.ImprovementFlags != oldImprovements || city.ShieldsCount != oldShields)
			{
				this.state.AddReport(ownerID, MenuBoxReportTypeEnum.SpiesReport, (city.ImprovementFlags != oldImprovements) ?
					$"{this.Players[playerID].Nationality} saboteurs\ndestroy a building in {GetCityName(cityID)}." :
					$"{this.Players[playerID].Nationality} saboteurs\nstop the production in {GetCityName(cityID)}.");
			}
			else if (!hadEmbassy && this.Players[playerID].Diplomacy[ownerID].HasFlag(DiplomacyFlagsEnum.EmbassyEstablished))
			{
				this.state.AddReport(ownerID, MenuBoxReportTypeEnum.ForeignMinisterReport, $"{this.Players[playerID].Nation} establish an embassy\nin {GetCityName(cityID)}.");
			}
		}

		public void DiplomatActionOnUnit(int playerID, int unitID, int ownerID, int targetUnitID)
		{
			int viewer = GetViewer(ownerID, playerID);
			UnitTypeEnum unitType = this.Players[ownerID].Units[targetUnitID].UnitType;

			RunAs(viewer, () => this.parent.DiplomatActions.ResolveDiplomatInteractionWithUnit(playerID, unitID, ownerID, targetUnitID));

			if (ownerID != viewer && IsHuman(ownerID) && unitType != UnitTypeEnum.None && this.Players[ownerID].Units[targetUnitID].UnitType == UnitTypeEnum.None)
			{
				this.state.AddReport(ownerID, MenuBoxReportTypeEnum.SpiesReport,
					$"Our {this.Data.Units[(int)unitType].Name} unit\nwas bribed by\n{this.Players[playerID].Nation}!");
			}
		}

		/// <summary>
		/// Units of two players have met
		/// </summary>
		/// <returns>True if nothing else has to be done</returns>
		public bool MeetPlayer(int playerID1, int playerID2)
		{
			bool isHuman1 = IsHuman(playerID1);
			bool isHuman2 = IsHuman(playerID2);

			if (playerID1 == 0 || playerID2 == 0 || (!isHuman1 && !isHuman2) || (!this.Background && !(isHuman1 && isHuman2)))
				return false;

			Player player1 = this.Players[playerID1];
			Player player2 = this.Players[playerID2];
			bool firstContact = !player1.Diplomacy[playerID2].HasFlag(DiplomacyFlagsEnum.Contact);

			player1.Diplomacy[playerID2] |= DiplomacyFlagsEnum.Contact | DiplomacyFlagsEnum.FormalContact;
			player2.Diplomacy[playerID1] |= DiplomacyFlagsEnum.Contact | DiplomacyFlagsEnum.FormalContact;

			if (isHuman1 && isHuman2)
			{
				if (firstContact && !player1.Diplomacy[playerID2].HasFlag(DiplomacyFlagsEnum.Peace))
				{
					TellAbout(playerID1, MenuBoxReportTypeEnum.ForeignMinisterReport, $"We have met\n{DescribePlayer(playerID2)}.\nWe can send offers now.");
					TellAbout(playerID2, MenuBoxReportTypeEnum.ForeignMinisterReport, $"We have met\n{DescribePlayer(playerID1)}.\nWe can send offers now.");
				}
			}
			else
			{
				int leaderID = isHuman1 ? playerID2 : playerID1;

				if (firstContact || this.Data.TurnCount - this.Players[leaderID].ContactPlayerCount >= 16)
				{
					AddMeeting(leaderID, isHuman1 ? playerID1 : playerID2);
				}
			}

			return true;
		}

		/// <summary>
		/// Shows a text at once if the player looks at the screen, and later otherwise
		/// </summary>
		private void TellAbout(int playerID, MenuBoxReportTypeEnum style, string text)
		{
			if (!this.Background && playerID == this.Data.HumanPlayerID)
			{
				this.parent.Var_2f9e_MessageBoxStyle = style;
				this.parent.MenuBoxDialog.ShowDialog(text + "\n", 80, 80);
			}
			else if (IsHuman(playerID))
			{
				this.state.AddReport(playerID, style, text);
			}
		}

		public void PeaceChanged(int playerID1, int playerID2, bool peace)
		{
			if (playerID1 == 0 || playerID2 == 0)
				return;

			foreach (int humanID in this.Humans)
			{
				if (humanID == this.Data.HumanPlayerID)
					continue;

				if (humanID == playerID1 || humanID == playerID2)
				{
					// Accepted offers have their own report
					if (!peace)
					{
						this.state.AddReport(humanID, MenuBoxReportTypeEnum.ForeignMinisterReport,
							$"The peace treaty with\nthe {this.Players[(humanID == playerID1) ? playerID2 : playerID1].Nation}\nis cancelled!");
					}
				}
				else if (HasEmbassy(humanID, playerID1, playerID2))
				{
					this.state.AddReport(humanID, MenuBoxReportTypeEnum.DiplomatsReport, $"{this.Players[playerID1].Nation} and\n{this.Players[playerID2].Nation} " +
						(peace ? "sign\na peace treaty." : "cancel\ntheir peace treaty."));
				}
			}
		}

		public void TechnologyAcquired(int playerID, int fromPlayerID, TechnologyAdvanceEnum technology)
		{
			string name = GetTechnologyName((int)technology);

			foreach (int humanID in this.Humans)
			{
				if (humanID == playerID)
				{
					if (humanID != this.Data.HumanPlayerID && fromPlayerID == -2)
					{
						this.state.AddReport(humanID, MenuBoxReportTypeEnum.ScienceAdvisorReport, $"We acquire {name}\nfrom the Great Library!");
					}
				}
				else if ((this.Background || humanID != this.Data.HumanPlayerID) &&
					this.Players[humanID].Diplomacy[playerID].HasFlag(DiplomacyFlagsEnum.EmbassyEstablished))
				{
					this.state.AddReport(humanID, MenuBoxReportTypeEnum.SpiesReport,
						$"{this.Players[playerID].Nation} {((fromPlayerID == playerID || fromPlayerID == 0) ? "develop" : "acquire")}\n{name}.");
				}
			}
		}

		public void WonderBuilt(int cityID, int wonderID)
		{
			int builderID = this.Data.Cities[cityID].PlayerID;

			foreach (int humanID in this.Humans)
			{
				if (humanID == builderID)
					continue;

				if (humanID != this.Data.HumanPlayerID)
				{
					this.state.AddReport(humanID, MenuBoxReportTypeEnum.TravelersReport,
						$"{GetCityName(cityID)} ({this.Players[builderID].Nationality})\nbuilds {this.Data.Wonders[wonderID].Name}.");
				}

				if (this.Background || humanID != this.Data.HumanPlayerID)
				{
					for (int i = 0; i < this.Data.Cities.Length; i++)
					{
						if (this.Data.Cities[i].Status != CityStatusEnum.Invalid && this.Data.Cities[i].PlayerID == humanID &&
							this.Data.Cities[i].CurrentProductionID == -(wonderID + Limits.Improvements))
						{
							AddCityToVisit(i);
						}
					}
				}
			}
		}

		public void SpaceshipLaunched(int playerID)
		{
			foreach (int humanID in this.Humans)
			{
				if (this.Background || humanID != this.Data.HumanPlayerID)
				{
					this.state.AddReport(humanID, MenuBoxReportTypeEnum.TravelersReport,
						$"{this.Players[playerID].Nation} launched a spaceship!\nEstimated arrival in {this.Players[playerID].SpaceshipETAYear}.");
				}
			}
		}

		public void PlayerDestroyed(int playerID, int byPlayerID) => TellOthers(_ => true, MenuBoxReportTypeEnum.TravelersReport,
			$"{this.Players[playerID].Nationality} civilization\n" + ((byPlayerID >= 0) ? $"destroyed by {this.Players[byPlayerID].Nation}!" : "has died out!"));
	}
}
