using OpenCiv1.Graphics;

namespace OpenCiv1.Editor
{
	public partial class EditorDocument
	{
		public const int MaximumCoins = 30000;
		public const int MaximumTurn = Limits.Expanded ? 899 : 599;

		// The last ones are only placeholders for the future technologies
		public const int TechnologyCount = Limits.Technologies;

		public Player GetPlayer(int playerID) => this.Data.Players[playerID];

		public int HumanPlayerID => this.Data.HumanPlayerID;

		public bool IsActive(int playerID) => (this.Data.ActiveCivilizations & (1 << playerID)) != 0;

		public string GetPlayerName(int playerID)
		{
			if (this.IsMap)
				return (playerID == 0) ? "Barbarians" : $"{this.Data.Nations[playerID].Nation} / {this.Data.Nations[playerID + 8].Nation}";

			string nation = this.Data.Players[playerID].Nation.TrimEnd(' ', '\0');

			return (playerID == 0) ? "Barbarians" : (nation.Length > 0) ? nation : this.Data.Nations[playerID].Nation;
		}

		#region Civilizations
		/// <summary>
		/// Adds the civilization to the game if it doesn't take part yet
		/// </summary>
		public void ActivatePlayer(int playerID)
		{
			if (this.IsMap)
				throw new EditorException("A map has no civilizations. Open a saved game instead.");

			if (IsActive(playerID))
				return;

			Player player = this.Data.Players[playerID];

			if (playerID != 0)
			{
				if (player.NationalityID < 0 || (player.NationalityID & 7) != playerID)
				{
					player.NationalityID = (short)playerID;
				}

				SetNation(playerID, player.NationalityID);

				if (player.GovernmentType == GovernmentTypeEnum.Anarchy)
				{
					player.GovernmentType = GovernmentTypeEnum.Despotism;
				}

				if (player.TaxRate + player.ScienceTaxRate == 0)
				{
					player.TaxRate = 4;
					player.ScienceTaxRate = 4;
				}

				player.ContactPlayerCount = -1;

				for (int i = 0; i < 8; i++)
				{
					player.Diplomacy[i] = DiplomacyFlagsEnum.None;
					this.Data.Players[i].Diplomacy[playerID] = DiplomacyFlagsEnum.None;
				}

				player.DiscoveredTechnologyCount = Math.Max(player.DiscoveredTechnologyCount, (short)1);
				CancelSpaceship(playerID);

				// Only in the memory of the game, it's not reset for a player who joins later
				foreach (UnitPolicy policy in player.UnitPolicies)
				{
					policy.Position = OpenCiv1Game.InvalidPosition;
				}
			}

			this.Data.ActiveCivilizations |= (short)(1 << playerID);
			this.Data.AIOpponentCount = Math.Max(this.Data.AIOpponentCount, (short)(playerID - 1));
		}

		/// <summary>
		/// Removes the civilization with all its units and cities
		/// </summary>
		public void RemovePlayer(int playerID)
		{
			if (playerID == this.Data.HumanPlayerID)
				throw new EditorException("This is your civilization. Choose another one first.");

			foreach (City city in GetCities(playerID).ToArray())
			{
				DeleteCity(city.ID);
			}

			foreach (Unit unit in GetUnits(playerID).ToArray())
			{
				RemoveUnit(playerID, unit);
			}

			// The barbarians always take part in the game
			if (playerID != 0)
			{
				this.Data.ActiveCivilizations &= (short)~(1 << playerID);
				CancelSpaceship(playerID);
				SetVisibility(AllCells(), playerID, false);

				for (int i = 0; i < 8; i++)
				{
					this.Data.Players[playerID].Diplomacy[i] = DiplomacyFlagsEnum.None;
					this.Data.Players[i].Diplomacy[playerID] = DiplomacyFlagsEnum.None;
				}
			}

			UpdateUnits();
		}

		/// <summary>Each player can use only two nations</summary>
		public (int, int) GetNations(int playerID) => (playerID, playerID + 8);

		public string GetNationName(int nationalityID) => this.Data.Nations[nationalityID].Nation;

		/// <summary>
		/// Changes the nation, including the name of the leader
		/// </summary>
		public void SetNation(int playerID, int nationalityID)
		{
			if ((nationalityID & 7) != playerID || playerID == 0)
				throw new EditorException("This civilization can't use that nation.");

			NationDefinition nation = this.Data.Nations[nationalityID];
			Player player = this.Data.Players[playerID];

			player.NationalityID = (short)nationalityID;
			player.Name = nation.Leader;
			player.Nation = nation.Nation;
			player.Nationality = nation.Nationality;

			this.Data.PlayerIdentityFlags = (short)((this.Data.PlayerIdentityFlags & ~(1 << playerID)) | ((nationalityID > 7) ? (1 << playerID) : 0));
		}

		public void SetPlayerTexts(int playerID, string leader, string nation, string nationality)
		{
			leader = GetGameText(leader, 13);
			nation = GetGameText(nation, 11);
			nationality = GetGameText(nationality, 10);

			if (leader.Length == 0 || nation.Length == 0 || nationality.Length == 0)
				throw new EditorException("The names can't be empty.");

			Player player = this.Data.Players[playerID];
			player.Name = leader;
			player.Nation = nation;
			player.Nationality = nationality;
		}

		/// <summary>
		/// Chooses the civilization which is played by the user
		/// </summary>
		public void SetHumanPlayer(int playerID)
		{
			if (playerID == this.Data.HumanPlayerID)
				return;

			if (playerID == 0 || !IsActive(playerID))
				throw new EditorException("This civilization doesn't take part in the game.");

			Player oldPlayer = this.Data.Players[this.Data.HumanPlayerID];
			Player newPlayer = this.Data.Players[playerID];

			// The saved game contains these only for one player
			newPlayer.ResearchTechnologyID = -1;
			newPlayer.PalaceBuildCount = 0;

			for (int i = 0; i < 12; i++)
			{
				newPlayer.PalaceLevels[i] = (short)(((i > 2 && i < 6) || i > 8) ? 0 : -1);
				newPlayer.PalaceTypes[i] = 0;
			}

			oldPlayer.ResearchTechnologyID = -1;
			this.Data.HumanPlayerID = (short)playerID;
			this.Data.PlayerFlags = (short)(1 << playerID);

			foreach (GPoint cell in AllCells())
			{
				UpdateHumanKnowledge(cell);
			}

			foreach (City city in GetCities())
			{
				city.VisibleSize = IsHumanVisible(city.Position.X, city.Position.Y) ? city.ActualSize : (sbyte)0;
			}

			// The game restores only the garrisons in the cities of the player
			foreach (City city in GetCities())
			{
				city.ClearStatusFlags(CityStatusEnum.FortifiedUnitsRestored);
				LeaveHumanControl(city);
			}

			UpdateCitySurroundings();
		}

		/// <summary>
		/// Builds the palace of a player who has already improved it this many times
		/// </summary>
		public void SetPalace(int playerID, int improvementCount)
		{
			Player player = this.Data.Players[playerID];
			// The sections from the center to the towers, then the gardens
			int[] order = { 4, 3, 5, 10, 4, 3, 5, 2, 6, 9, 11, 4, 3, 5, 2, 6, 10, 1, 7, 4, 3, 5, 2, 6, 9, 11, 1, 7, 2, 6, 10, 1, 7, 9, 11, 1, 7 };

			player.PalaceBuildCount = (short)Math.Clamp(improvementCount, 0, order.Length);

			for (int i = 0; i < 12; i++)
			{
				int level = order.Take(player.PalaceBuildCount).Count(section => section == i);

				player.PalaceLevels[i] = (short)((level > 0 || (i > 2 && i < 6) || i > 8) ? level : -1);
				player.PalaceTypes[i] = 0;
			}
		}

		public void SetCoins(int playerID, int coins) => this.Data.Players[playerID].Coins = (short)Math.Clamp(coins, 0, MaximumCoins);

		public void SetGovernment(int playerID, GovernmentTypeEnum government) => this.Data.Players[playerID].GovernmentType = government;

		/// <summary>
		/// Sets the taxes and science in steps of 10%, the rest are luxuries
		/// </summary>
		public void SetTaxes(int playerID, int taxes, int science)
		{
			taxes = Math.Clamp(taxes, 0, 10);

			this.Data.Players[playerID].TaxRate = (short)taxes;
			this.Data.Players[playerID].ScienceTaxRate = (short)Math.Clamp(science, 0, 10 - taxes);
		}
		#endregion

		#region Technology
		public string GetTechnologyName(TechnologyAdvanceEnum technology) =>
			(technology < 0 || (int)technology >= this.Data.TechnologyAdvances.Length) ? "None" : this.Data.TechnologyAdvances[(int)technology].Name;

		public bool HasTechnology(int playerID, TechnologyAdvanceEnum technology) => this.Game.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, technology);

		public IEnumerable<TechnologyAdvanceEnum> GetRequiredTechnologies(TechnologyAdvanceEnum technology)
		{
			TechnologyAdvanceDefinition definition = this.Data.TechnologyAdvances[(int)technology];

			return new TechnologyAdvanceEnum[] { definition.RequiresTechnologyAdvance1, definition.RequiresTechnologyAdvance2 }
				.Where(required => required >= 0 && (int)required < TechnologyCount).Distinct();
		}

		/// <summary>
		/// Adds a technology with everything it requires, or removes it with everything that requires it
		/// </summary>
		public void SetTechnology(int playerID, TechnologyAdvanceEnum technology, bool known)
		{
			if (playerID == 0)
				throw new EditorException("The barbarians have no technologies.");

			if (HasTechnology(playerID, technology) == known)
				return;

			Player player = this.Data.Players[playerID];
			ushort bit = (ushort)(1 << ((int)technology % 16));

			// Mark it first, so this ends even if the requirements would form a circle
			player.DiscoveredTechnologyFlags[(int)technology / 16] ^= bit;
			player.DiscoveredTechnologyCount = (short)Math.Max(0, player.DiscoveredTechnologyCount + (known ? 1 : -1));

			// The upper bits have another meaning
			short discoverer = this.Data.TechnologyFirstDiscoveredBy[(int)technology];

			if (known)
			{
				player.TechnologyAcquiredFrom[(int)technology] = (short)playerID;

				if ((discoverer & 7) == 0)
				{
					this.Data.TechnologyFirstDiscoveredBy[(int)technology] = (short)((discoverer & ~7) | playerID);
				}

				if (player.ResearchTechnologyID == (int)technology)
				{
					player.ResearchTechnologyID = -1;
				}

				foreach (TechnologyAdvanceEnum required in GetRequiredTechnologies(technology))
				{
					SetTechnology(playerID, required, true);
				}
			}
			else
			{
				player.TechnologyAcquiredFrom[(int)technology] = -1;

				if ((discoverer & 7) == playerID)
				{
					int other = Enumerable.Range(1, 7).FirstOrDefault(i => HasTechnology(i, technology));
					this.Data.TechnologyFirstDiscoveredBy[(int)technology] = (short)((discoverer & ~7) | other);
				}

				for (int i = 0; i < TechnologyCount; i++)
				{
					if (GetRequiredTechnologies((TechnologyAdvanceEnum)i).Contains(technology))
					{
						SetTechnology(playerID, (TechnologyAdvanceEnum)i, false);
					}
				}
			}

			this.Data.MaximumTechnologyCount = this.Data.Players.Where((_, i) => IsActive(i)).Max(item => item.DiscoveredTechnologyCount);
		}

		public void SetAllTechnologies(int playerID, bool known)
		{
			for (int i = 0; i < TechnologyCount; i++)
			{
				SetTechnology(playerID, (TechnologyAdvanceEnum)i, known);
			}
		}

		/// <summary>
		/// The saved game contains the current research only for the human player
		/// </summary>
		/// <param name="technology">None if the player should choose</param>
		public void SetResearch(TechnologyAdvanceEnum technology) => this.Data.Players[this.Data.HumanPlayerID].ResearchTechnologyID = (short)technology;

		/// <summary>The technologies which can be researched next</summary>
		public IEnumerable<TechnologyAdvanceEnum> GetResearchChoices(int playerID) => Enumerable.Range(0, TechnologyCount).Select(i => (TechnologyAdvanceEnum)i)
			.Where(technology => !HasTechnology(playerID, technology) && GetRequiredTechnologies(technology).All(required => HasTechnology(playerID, required)));

		public void SetResearchProgress(int playerID, int progress) => this.Data.Players[playerID].ResearchProgress = (short)Math.Clamp(progress, 0, short.MaxValue);

		/// <summary>
		/// The science of all cities without disorder, like in the trade report. The game calculates the cities again
		/// </summary>
		public int CalculateScience(int playerID)
		{
			int science = 0;

			foreach (City city in GetCities().Where(city => city.PlayerID == playerID).ToArray())
			{
				this.Game.CityWorker.F0_1d12_0045_ProcessCityState(city.ID, -1);

				if ((city.Status & CityStatusEnum.CivilDisorder) == CityStatusEnum.None)
				{
					science += this.Game.Var_70e6 + (this.Game.CityWorker.F0_1d12_6c97_PlayerHasWonder(playerID, WonderEnum.SETIProgram) ? this.Game.Var_70e6 / 2 : 0);
				}
			}

			return Math.Max(0, science);
		}

		public void SetFutureTechnologies(int playerID, int count) => this.Data.Players[playerID].FutureTechnologyCount = (short)Math.Clamp(count, 0, 255);
		#endregion

		#region Diplomacy
		public DiplomacyFlagsEnum GetDiplomacy(int playerID, int otherPlayerID) => this.Data.Players[playerID].Diplomacy[otherPlayerID];

		/// <summary>
		/// Changes one flag, only from the point of view of the first player
		/// </summary>
		public void SetDiplomacyFlag(int playerID, int otherPlayerID, DiplomacyFlagsEnum flag, bool value)
		{
			ref DiplomacyFlagsEnum flags = ref this.Data.Players[playerID].Diplomacy[otherPlayerID];
			flags = value ? (flags | flag) : (flags & ~flag);
		}

		/// <summary>
		/// Changes the relation in both directions
		/// </summary>
		/// <param name="contact">False if they have never met, there can't be a peace in this case</param>
		public void SetRelation(int playerID, int otherPlayerID, bool contact, bool peace)
		{
			const DiplomacyFlagsEnum temporaryFlags = DiplomacyFlagsEnum.PeaceTreaty | DiplomacyFlagsEnum.WarDeclared | DiplomacyFlagsEnum.TributeDemanded;

			foreach ((int from, int to) in new (int, int)[] { (playerID, otherPlayerID), (otherPlayerID, playerID) })
			{
				DiplomacyFlagsEnum flags = this.Data.Players[from].Diplomacy[to] & ~(temporaryFlags | DiplomacyFlagsEnum.Peace);

				if (!contact)
				{
					flags = DiplomacyFlagsEnum.None;
				}
				else
				{
					flags |= DiplomacyFlagsEnum.Contact;

					if (peace)
					{
						flags = (flags | DiplomacyFlagsEnum.Peace) & ~DiplomacyFlagsEnum.Vendetta;
					}
				}

				this.Data.Players[from].Diplomacy[to] = flags;
			}
		}
		#endregion

		#region Game
		public void SetTurn(int turn)
		{
			this.Data.TurnCount = (short)Math.Clamp(turn, 0, MaximumTurn);
			this.Data.Year = (short)this.Game.GameEngine.TurnCountToYear(this.Data.TurnCount);
		}

		public void SetDifficulty(int difficulty) => this.Data.DifficultyLevel = (short)Math.Clamp(difficulty, 0, 4);

		/// <summary>
		/// Restores the original rules of the units
		/// </summary>
		public void ResetUnitDefinitions()
		{
			UnitDefinition[] original = new GameData().Units;

			for (int i = 0; i < original.Length; i++)
			{
				MemoryStream stream = new();
				original[i].ToStream(stream);
				stream.Position = 0;

				UnitDefinition definition = UnitDefinition.FromStream(stream);
				definition.UnitType = original[i].UnitType;
				this.Data.Units[i] = definition;
			}
		}

		public void SetUnitName(UnitTypeEnum unitType, string name)
		{
			name = GetGameText(name, 11);

			if (name.Length == 0)
				throw new EditorException("The unit needs a name.");

			GetUnitDefinition(unitType).Name = name;
		}
		#endregion

		#region Actions for all cities and units of one player
		public void FinishProduction(int playerID)
		{
			foreach (City city in GetCities(playerID))
			{
				// The computer players pay another price, depending on the difficulty
				int cost = GetProductionCost(city.CurrentProductionID) * 16 / 10;
				city.ShieldsCount = (short)Math.Min(MaximumShields, Math.Max((int)city.ShieldsCount, (playerID == this.Data.HumanPlayerID) ? GetProductionCost(city.CurrentProductionID) : cost));
			}
		}

		public void FillFood(int playerID)
		{
			foreach (City city in GetCities(playerID))
			{
				SetFood(city.ID, GetFoodStorage(city.ID));
			}
		}

		public void EndDisorder(int playerID)
		{
			foreach (City city in GetCities(playerID))
			{
				city.ClearStatusFlags(CityStatusEnum.CivilDisorder);
			}
		}

		/// <summary>
		/// Adds everything that doesn't get obsolete and is not a part of the spaceship
		/// </summary>
		public void AddAllImprovements(int playerID)
		{
			foreach (City city in GetCities(playerID))
			{
				for (int i = (int)ImprovementEnum.Barracks; i <= (int)ImprovementEnum.NuclearPlant; i++)
				{
					city.AddImprovement((ImprovementEnum)i);
				}
			}
		}

		public void MakeAllVeterans(int playerID)
		{
			foreach (Unit unit in GetUnits(playerID))
			{
				unit.Status |= UnitStatusEnum.Veteran;
			}
		}

		public void RestoreMoves(int playerID)
		{
			foreach (Unit unit in GetUnits(playerID))
			{
				unit.RemainingMoves = (short)(GetUnitDefinition(unit.UnitType).MoveCount * 3);
			}
		}
		#endregion
	}
}
