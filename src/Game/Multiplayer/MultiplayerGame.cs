using OpenCiv1.Graphics;

namespace OpenCiv1.Multiplayer
{
	/// <summary>
	/// Plays a game with several human players, who take their turns one after the other.
	/// GameData.HumanPlayerID is always the player who looks at the screen. The computer players move in the background,
	/// everything they would show is kept as a report for the player it concerns
	/// </summary>
	public partial class MultiplayerGame
	{
		/// <summary>The key that opens the offers to the other people</summary>
		public const int DiplomacyKey = 'k';

		private readonly OpenCiv1Game parent;
		private readonly MultiplayerSession session;
		private MultiplayerState state = new();
		private int lastScreenPlayerID = -1;

		public MultiplayerGame(OpenCiv1Game parent, MultiplayerSession session)
		{
			this.parent = parent;
			this.session = session;
		}

		/// <summary>
		/// Nobody looks at the screen, don't show anything or wait for an input
		/// </summary>
		public bool Background { get; private set; } = false;

		public MultiplayerInfo Info => this.state.Info;

		public MultiplayerState State => this.state;

		public bool LookOnly => this.session.LookOnly || this.looking;

		private GameData Data => this.parent.GameData;

		private Player[] Players => this.parent.GameData.Players;

		public bool IsHuman(int playerID) => this.state.Info.GetSeat(playerID)?.IsHuman ?? false;

		private bool IsActive(int playerID) => (this.Data.ActiveCivilizations & (0x1 << playerID)) != 0;

		private IEnumerable<int> Humans => this.state.Info.Seats.Where(seat => seat.IsHuman).Select(seat => seat.PlayerID).Order().ToArray();

		public short HumanFlags
		{
			get
			{
				int flags = 0;

				foreach (int playerID in this.Humans)
				{
					flags |= 0x1 << playerID;
				}

				return (short)flags;
			}
		}

		#region Start
		/// <summary>
		/// Creates the map of a new game, or loads the game
		/// </summary>
		/// <returns>True for a new game</returns>
		public bool Open()
		{
			if (this.session.Setup is { Scenario: not null } scenarioSetup)
			{
				LoadGame(scenarioSetup.Scenario.CreateMultiplayer(scenarioSetup), Array.Empty<int>());
				this.parent.Rules = scenarioSetup.Rules.StartAt(this.Data.TurnCount);
				this.Data.PlayerFlags = this.HumanFlags;
				ConnectAllies();

				return false;
			}

			if (this.session.Setup is MultiplayerSetup setup)
			{
				this.parent.StartupMap = setup.Map;
				this.parent.Var_d76a_EarthMap = setup.EarthMap;
				this.parent.Var_7ef6_PlanetLandMass = 1;
				this.parent.Var_7ef8_PlanetTemperature = 1;
				this.parent.Var_7efa_PlanetClimate = 1;
				this.parent.Var_7efc_PlanetAge = 1;
				this.parent.MapInitAndIntro.ShowStory = false;
				this.parent.MapInitAndIntro.GenerateNewMap();

				return true;
			}

			LoadGame(this.session.File ?? throw new InvalidOperationException("There is no game to load."), this.session.ReplacedPlayers);

			return false;
		}

		private void LoadGame(byte[] file, IEnumerable<int> replacedPlayers)
		{
			this.state = MultiplayerState.Load(this.parent, file);
			this.parent.Sound.ApplySetting();
			this.Data.SpaceshipFlags &= 0x7ffe;

			foreach (int playerID in replacedPlayers)
			{
				ReplaceWithComputer(playerID);
			}

			// Whose eyes the loaded game is seen with
			this.Data.HumanPlayerID = (short)GetScreenPlayer();
			this.Data.PlayerFlags = this.HumanFlags;
			ApplyView(this.Data.HumanPlayerID);
		}

		private int GetScreenPlayer()
		{
			MultiplayerSeat? seat = this.Info.CurrentSeat;

			if (seat != null && this.session.IsLocal(seat.PlayerID))
				return seat.PlayerID;

			return this.Info.Seats.Find(item => item.IsHuman && this.session.IsLocal(item.PlayerID))?.PlayerID ??
				this.Info.Seats.Find(item => this.session.IsLocal(item.PlayerID))?.PlayerID ?? this.Info.Seats[0].PlayerID;
		}

		/// <summary>
		/// Places all players on the map of a new game
		/// </summary>
		public void InitNewGame()
		{
			MultiplayerSetup setup = this.session.Setup!;
			GameData data = this.Data;

			this.Info.Name = setup.Name;
			this.Info.Seats.Clear();

			data.DifficultyLevel = (short)Math.Clamp(setup.DifficultyLevel, 0, 4);

			int activePlayers = 0;

			foreach (MultiplayerPlayerSetup player in setup.Players)
			{
				int playerID = player.NationalityID & 7;

				if (playerID == 0 || (activePlayers & (0x1 << playerID)) != 0)
					throw new InvalidOperationException("These nations can't be played together.");

				activePlayers |= 0x1 << playerID;
			}

			int civilizationCount = Math.Clamp(setup.CivilizationCount, Math.Max(2, setup.Players.Count), 7);

			for (int i = 1, count = setup.Players.Count; i < 8 && count < civilizationCount; i++)
			{
				if ((activePlayers & (0x1 << i)) == 0)
				{
					activePlayers |= 0x1 << i;
					count++;
				}
			}

			this.parent.StartGameMenu.InitCommonGameData();
			this.parent.Rules = setup.Rules.StartAt(data.TurnCount);

			data.ActiveCivilizations = (short)(activePlayers | 1);
			data.AIOpponentCount = (short)(civilizationCount - 1);
			data.GameSettingFlags.InstantAdvice = false;
			data.NextPlayerHistoryRankingTurn += (short)this.parent.GameRNG.Next(50);

			foreach (MultiplayerPlayerSetup player in setup.Players)
			{
				int playerID = player.NationalityID & 7;
				string nation = data.Nations[player.NationalityID].Nation;

				if (string.IsNullOrEmpty(nation))
				{
					nation = data.Nations[player.NationalityID].Nationality + "s";
				}

				this.Players[playerID].NationalityID = (short)player.NationalityID;
				this.Players[playerID].Nationality = data.Nations[player.NationalityID].Nationality;
				this.Players[playerID].Nation = nation;
				this.Info.Seats.Add(new() { PlayerID = playerID, Name = GetPlayerName(player.Name, data.Nations[player.NationalityID].Leader), Nation = nation });
			}

			// Nothing is known to anyone yet
			data.HumanPlayerID = (short)this.Info.Seats[0].PlayerID;
			CaptureView(data.HumanPlayerID);

			HideScreen();

			for (int i = 0; i < 8; i++)
			{
				if (IsHuman(i))
				{
					SwitchView(i);
				}

				this.parent.StartGameMenu.InitPlayerData(i);

				if (IsHuman(i))
				{
					Player player = this.Players[i];

					player.Name = this.Info.GetSeat(i)!.Name;
					player.TaxRate = 5;
					player.ScienceTaxRate = 5;
					player.ResearchTechnologyID = -1;

					if (data.DifficultyLevel == 0)
					{
						player.Coins = 50;
					}

					for (int j = 0; j < player.PalaceLevels.Length; j++)
					{
						player.PalaceLevels[j] = (short)(((j > 2 && j < 6) || j > 8) ? 0 : -1);
						player.PalaceTypes[j] = 0;
					}
				}
			}

			ShowScreen();

			data.PlayerFlags = this.HumanFlags;
			data.PlayerIdentityFlags = 0;

			for (int i = 0; i < 8; i++)
			{
				if (this.Players[i].NationalityID >= 8)
				{
					data.PlayerIdentityFlags |= (short)(0x1 << i);
				}

				this.state.Reports[i].Clear();
			}

			this.Info.CurrentPlayerID = 0;
			this.Info.TurnStarted = false;
			ConnectAllies();
		}

		public const int MaximumNameLength = 13;

		/// <summary>
		/// The original format has room for 13 characters, and the fonts of the game contain only these
		/// </summary>
		public static string GetPlayerName(string name, string defaultName)
		{
			name = new string(name.Trim().Where(ch => ch >= ' ' && ch <= 'z' && ch != '^' && ch != '_').Take(MaximumNameLength).ToArray()).Trim();

			return (name.Length > 0) ? name : defaultName;
		}
		#endregion

		#region Views
		/// <summary>
		/// Lets another player look at the game
		/// </summary>
		private void SwitchView(int playerID)
		{
			if (playerID != this.Data.HumanPlayerID)
			{
				CaptureView(this.Data.HumanPlayerID);
				this.Data.HumanPlayerID = (short)playerID;
				ApplyView(playerID);
			}
		}

		private void CaptureView(int playerID)
		{
			byte[] improvements = this.state.KnownImprovements[playerID];
			GBitmap map = this.Data.Map;

			for (int y = 0; y < MultiplayerState.MapHeight; y++)
			{
				for (int x = 0; x < MultiplayerState.MapWidth; x++)
				{
					improvements[(y * MultiplayerState.MapWidth) + x] =
						(byte)((map.GetPixel(x + 80, y + 100) & 0xf) | ((map.GetPixel(x + 80, y + 150) & 0xf) << 4));
				}
			}

			for (int i = 0; i < this.Data.Cities.Length; i++)
			{
				this.state.KnownCitySizes[playerID][i] = this.Data.Cities[i].VisibleSize;
			}
		}

		private void ApplyView(int playerID)
		{
			byte[] improvements = this.state.KnownImprovements[playerID];
			GBitmap map = this.Data.Map;

			for (int y = 0; y < MultiplayerState.MapHeight; y++)
			{
				for (int x = 0; x < MultiplayerState.MapWidth; x++)
				{
					byte value = improvements[(y * MultiplayerState.MapWidth) + x];

					map.SetPixel(x + 80, y + 100, (byte)(value & 0xf));
					map.SetPixel(x + 80, y + 150, (byte)(value >> 4));

					this.parent.MapManagement.SetMiniMapCell(x, y, (this.Data.MapVisibility[x, y] & (0x1 << playerID)) == 0 ? 0 :
						(this.parent.MapManagement.GetTerrainType(x, y) == TerrainTypeEnum.Water) ? 1 : 2);
				}
			}

			for (int i = 0; i < this.Data.Cities.Length; i++)
			{
				this.Data.Cities[i].VisibleSize = this.state.KnownCitySizes[playerID][i];
			}
		}

		/// <summary>
		/// Does something in the background with the eyes of another player, so the reports go to that player
		/// </summary>
		public T RunAs<T>(int playerID, Func<T> action)
		{
			int oldPlayerID = this.Data.HumanPlayerID;

			SwitchView(playerID);

			try
			{
				return action();
			}
			finally
			{
				SwitchView(oldPlayerID);
			}
		}

		public void RunAs(int playerID, Action action) => RunAs(playerID, () => { action(); return 0; });

		/// <summary>
		/// A city or a cell of an absent player has changed, and the player can see it
		/// </summary>
		public void UpdateKnownCell(int playerID, int x, int y, int cityID)
		{
			if (playerID != this.Data.HumanPlayerID && IsHuman(playerID))
			{
				GBitmap map = this.Data.Map;

				x = this.parent.MapManagement.AdjustXPosition(x);
				this.state.KnownImprovements[playerID][(y * MultiplayerState.MapWidth) + x] =
					(byte)((map.GetPixel(x, y + 100) & 0xf) | ((map.GetPixel(x, y + 150) & 0xf) << 4));

				if (cityID >= 0 && cityID < this.Data.Cities.Length)
				{
					this.state.KnownCitySizes[playerID][cityID] = this.Data.Cities[cityID].ActualSize;
				}
			}
		}

		/// <summary>
		/// The game itself does this only for the player who looks at the screen
		/// </summary>
		public void ShowUnitNearCities(Unit unit, int unitPlayerID)
		{
			int cityID = this.parent.MapManagement.FindNearestCity(unit.Position);

			if (cityID >= 0 && cityID < this.Data.Cities.Length)
			{
				int ownerID = this.Data.Cities[cityID].PlayerID;

				if (ownerID != this.Data.HumanPlayerID && ownerID != unitPlayerID && IsHuman(ownerID) &&
					(this.Data.MapVisibility[unit.Position.X, unit.Position.Y] & (0x1 << ownerID)) != 0 &&
					this.parent.MapManagement.GetDistance(unit.Position, this.Data.Cities[cityID].Position) <= 2)
				{
					unit.VisibleByPlayer |= (ushort)(0x1 << ownerID);
				}
			}
		}
		#endregion

		#region Reports
		/// <summary>
		/// Keeps a text that can't be shown, questions are not kept
		/// </summary>
		/// <returns>The same as if the first option was selected</returns>
		public int ReportDialog(string text)
		{
			string[] lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
			bool hasOptions = lines.Any(line => line.StartsWith(' ') && line.Trim().Length > 0);

			if (!hasOptions && IsHuman(this.Data.HumanPlayerID) && !text.StartsWith("Press any key"))
			{
				// Some texts repeat the title of the message box
				if (this.parent.Var_2f9e_MessageBoxStyle != MenuBoxReportTypeEnum.None && lines[0].EndsWith("report:"))
				{
					text = text[(text.IndexOf('\n') + 1)..];
				}

				this.state.AddReport(this.Data.HumanPlayerID, this.parent.Var_2f9e_MessageBoxStyle, text);
			}

			this.parent.Var_2f9e_MessageBoxStyle = MenuBoxReportTypeEnum.None;

			return hasOptions ? 0 : -1;
		}

		/// <summary>
		/// Tells something to a player who doesn't look at the screen
		/// </summary>
		public void Tell(int playerID, MenuBoxReportTypeEnum style, string text)
		{
			if (playerID != this.Data.HumanPlayerID && IsHuman(playerID))
			{
				this.state.AddReport(playerID, style, text);
			}
		}

		/// <summary>
		/// Tells something to all players who don't look at the screen
		/// </summary>
		public void TellOthers(Func<int, bool> condition, MenuBoxReportTypeEnum style, string text)
		{
			foreach (int playerID in this.Humans)
			{
				if (condition(playerID))
				{
					Tell(playerID, style, text);
				}
			}
		}

		/// <summary>
		/// The player has an embassy at one of the two others and is neither of them
		/// </summary>
		public bool HasEmbassy(int playerID, int playerID1, int playerID2) => playerID != playerID1 && playerID != playerID2 &&
			(this.Players[playerID].Diplomacy[playerID1].HasFlag(DiplomacyFlagsEnum.EmbassyEstablished) ||
			this.Players[playerID].Diplomacy[playerID2].HasFlag(DiplomacyFlagsEnum.EmbassyEstablished));

		public void AddMeeting(int leaderPlayerID, int playerID)
		{
			if (IsHuman(playerID) && !this.state.Meetings[playerID].Contains(leaderPlayerID))
			{
				this.state.Meetings[playerID].Add(leaderPlayerID);
			}
		}

		public void AddCityToVisit(int cityID)
		{
			int playerID = this.Data.Cities[cityID].PlayerID;

			if (IsHuman(playerID) && !this.state.CitiesToVisit[playerID].Contains(cityID))
			{
				this.state.CitiesToVisit[playerID].Add(cityID);
			}
		}

		/// <summary>
		/// The defender didn't see the attack
		/// </summary>
		public void ReportAttack(int attackerID, UnitTypeEnum attackerType, int defenderID, UnitTypeEnum defenderType, int cityID, GPoint position, bool attackerWon, int destroyedCount)
		{
			if (!IsHuman(defenderID) || (!this.Background && defenderID == this.Data.HumanPlayerID))
				return;

			int nearestCityID = (cityID != -1) ? cityID : this.parent.MapManagement.FindNearestCity(position);
			string place = (nearestCityID < 0 || nearestCityID >= this.Data.Cities.Length) ? "" :
				$"{((cityID != -1) ? "in" : "near")} {GetCityName(nearestCityID)}";
			string attacker = $"{this.Players[attackerID].Nationality} {this.Data.Units[(int)attackerType].Name}";
			string defender = this.Data.Units[(int)defenderType].Name;

			this.state.AddReport(defenderID, MenuBoxReportTypeEnum.DefenseMinisterReport, !attackerWon ?
				$"Our {defender} {place}\ndefeats {attacker}." : (destroyedCount > 1) ?
				$"{attacker} destroys\n{destroyedCount} units {place}." : $"{attacker} destroys\nour {defender} {place}.");
		}
		#endregion

		#region Rounds
		/// <summary>
		/// Plays until the game ends, is closed, or continues on another device
		/// </summary>
		public void Play()
		{
			if (this.session.LookOnly && !LookAround())
				return;

			while (true)
			{
				if (this.Info.Finished)
				{
					ShowResult();
					return;
				}

				if (!PlayRounds() || !this.session.StayOpen || this.lookFile == null || !this.session.LocalPlayers!.Any(IsHuman))
					return;

				// Another device continues. The player stays and sees the world as it was at the end of the turn
				this.looking = true;
				LoadGame(this.lookFile, Array.Empty<int>());

				if (!LookAround())
					return;
			}
		}

		/// <returns>True if the game continues on another device</returns>
		private bool PlayRounds()
		{
			while (true)
			{
				for (int i = this.Info.CurrentPlayerID; i < 8; i++)
				{
					this.Info.CurrentPlayerID = i;

					if (!IsActive(i))
						continue;

					if (IsHuman(i) && this.session.SkippedPlayer == i)
					{
						SkipTurn(i);
					}
					else if (!IsHuman(i))
					{
						ComputerTurn(i);
					}
					else if (!HumanTurn(i))
					{
						return !this.session.IsLocal(i);
					}

					this.Info.TurnStarted = false;

					if (FinishIfDecided())
						return false;
				}

				EndRound();

				if (FinishIfDecided())
					return false;

				this.Info.CurrentPlayerID = 0;
			}
		}

		private void EnterBackground()
		{
			if (!this.Background)
			{
				this.parent.CommonTools.StopPaletteCycleSlots();
				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);
				this.parent.Var_aa_Screen0_Rectangle.FontID = 1;
				this.parent.DrawTools.DrawCenteredStringToScreen0("The other civilizations are moving...", 160, 96, 15);
				this.parent.CommonTools.PlayTune(1, 0);
				HideScreen();
			}
		}

		private void LeaveBackground(int playerID)
		{
			ShowScreen();
			SwitchView(playerID);
			this.Data.PlayerFlags = this.HumanFlags;
			this.parent.Var_70d8 = false;
			this.parent.Var_2f9e_MessageBoxStyle = MenuBoxReportTypeEnum.None;
		}

		/// <summary>
		/// The computer players treat one of the people as "the human player" of the original game. Take turns, so nobody is preferred
		/// </summary>
		private int GetFocusPlayer(int playerID)
		{
			int[] humans = this.Humans.ToArray();

			return (humans.Length > 0) ? humans[(this.Data.TurnCount + playerID) % humans.Length] : this.Data.HumanPlayerID;
		}

		private void UpdateMaximumTechnologyCount()
		{
			this.Data.MaximumTechnologyCount = 0;

			for (int i = 0; i < 8; i++)
			{
				if (IsActive(i))
				{
					this.Data.MaximumTechnologyCount = Math.Max(this.Data.MaximumTechnologyCount, this.Players[i].DiscoveredTechnologyCount);
				}
			}
		}

		private void ProcessPlayer(int playerID)
		{
			Player player = this.Players[playerID];

			this.parent.Var_6b90_CurrentPlayer = playerID;
			player.Score = 0;

			this.parent.GameEngine.F0_1ade_0006_ProcessCitiesAndAdjustTaxRates(playerID);

			if (player.Coins > 30000)
			{
				player.Coins = 30000;
			}

			this.parent.Diplomacy.F0_2517_0004_UpdatePlayerGovernmentAndDiplomacy(playerID);
			this.parent.AIEngine.RecalculateStatsAndPolicies(playerID);
			this.parent.AIEngine.ClearUnitPoliciesAndReassignThem(playerID);
		}

		private void ComputerTurn(int playerID)
		{
			EnterBackground();
			ConnectAllies();
			SwitchView(GetFocusPlayer(playerID));
			this.Data.PlayerFlags = this.HumanFlags;

			// Shows that something happens
			this.parent.Var_aa_Screen0_Rectangle.ScreenID = 0;
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 140 + (playerID * 5), 110, 4, 4, 7);
			this.parent.Var_aa_Screen0_Rectangle.ScreenID = HiddenScreenID;

			this.parent.Var_d760_HumanPlayerMessageFlag = false;
			this.parent.Var_6b92 = 0;
			this.parent.Var_df60 = 0;

			UpdateMaximumTechnologyCount();
			ProcessPlayer(playerID);

			if (IsActive(playerID))
			{
				this.parent.PlayerTurn.F0_1403_000e_PlayerTurn(playerID);
			}
		}

		private int skippingPlayerID = 0;

		public bool IsSkipping(int playerID) => playerID > 0 && playerID == this.skippingPlayerID;

		/// <summary>
		/// The computer plays one turn for somebody who took too long. It doesn't change how the country is led
		/// </summary>
		private void SkipTurn(int playerID)
		{
			MultiplayerSeat seat = this.Info.GetSeat(playerID)!;
			Player player = this.Players[playerID];
			(int taxRate, int scienceTaxRate, GovernmentTypeEnum government) = (player.TaxRate, player.ScienceTaxRate, player.GovernmentType);
			City[] automatic = this.Data.Cities.Where(city => city.PlayerID == playerID && city.Status != CityStatusEnum.Invalid && city.Status.HasFlag(CityStatusEnum.AutoProduction)).ToArray();

			this.session.SkippedPlayer = 0;
			this.skippingPlayerID = playerID;
			seat.IsHuman = false;

			foreach (City city in automatic)
			{
				city.ClearStatusFlags(CityStatusEnum.AutoProduction);
			}

			try
			{
				ComputerTurn(playerID);
			}
			finally
			{
				seat.IsHuman = true;
				this.skippingPlayerID = 0;
				this.Data.PlayerFlags = this.HumanFlags;
			}

			player.TaxRate = (short)taxRate;
			player.ScienceTaxRate = (short)scienceTaxRate;
			player.GovernmentType = government;

			foreach (City city in automatic.Where(city => city.PlayerID == playerID && city.Status != CityStatusEnum.Invalid))
			{
				city.Status |= CityStatusEnum.AutoProduction;
			}

			this.state.AddReport(playerID, MenuBoxReportTypeEnum.DomesticAdvisorReport, "Your time was over.\nThe computer has played\na turn for you.");
		}

		/// <returns>False if the game doesn't continue on this device</returns>
		private bool HumanTurn(int playerID)
		{
			Player player = this.Players[playerID];

			if (!this.session.IsLocal(playerID))
			{
				Save(MultiplayerSaveType.HandOver);
				return false;
			}

			LeaveBackground(playerID);
			// The playback shows them
			this.session.IncomingMoves.Clear();
			this.overlay = null;

			this.parent.Var_6b90_CurrentPlayer = playerID;
			this.parent.Var_d760_HumanPlayerMessageFlag = false;
			this.parent.Var_6b92 = 0;

			if (this.lastScreenPlayerID != playerID)
			{
				// Nobody could see yet what was touched while the game was loading or the others were moving
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					this.parent.Keys.Clear();
					this.parent.MouseEvents.Clear();
				}

				bool passDevice = this.Info.Seats.Count(seat => seat.IsHuman && this.session.IsLocal(seat.PlayerID)) > 1;

				if (passDevice)
				{
					// Keep the game while the device is passed on, it can be locked for a long time
					Save(MultiplayerSaveType.Progress);
					ShowPassScreen(playerID);
				}

				this.lastScreenPlayerID = playerID;
			}

			this.parent.GameEngine.ResetPopulationReport();
			this.parent.StartGameMenu.LoadGovernmentImage();
			this.parent.CommonTools.StartPaletteCycleSlots();
			CenterMap(playerID);

			if (!this.Info.TurnStarted)
			{
				int oldCoins = player.Coins;

				ShareVision(playerID);
				ShowAllies(playerID);
				OfferPlayback(playerID);
				ShowReports(playerID);
				// The score still contains the wonders and the pollution of the last round
				ShowPalaceUpgrade(playerID);
				UpdateMaximumTechnologyCount();

				this.parent.Var_df60 = 0;
				ProcessPlayer(playerID);
				this.parent.GameEngine.F0_1238_107e_ReportHumanTaxAndPopulation();

				if (player.CityCount == 0 && player.SettlerCount == 0)
				{
					Eliminate(playerID);
					return true;
				}

				ShowTaxWarning(player, oldCoins);

				if (this.Data.Year >= 2080 - (20 * this.Data.DifficultyLevel))
				{
					this.parent.News.F21_0000_0000_ShowNews(-1, $"The game ends in {2100 - (20 * this.Data.DifficultyLevel)}.\n");
				}

				if (this.parent.Rules.TurnLimit > 0 && this.parent.Rules.GetEndTurn() - this.Data.TurnCount is > 0 and <= 10)
				{
					int turnsLeft = this.parent.Rules.GetEndTurn() - this.Data.TurnCount;
					this.parent.News.F21_0000_0000_ShowNews(-1, (turnsLeft == 1) ? "This is the last turn.\n" : $"The game ends in\n{turnsLeft} turns.\n");
				}

				ShowMeetings(playerID);
				ShowProposals(playerID);
				VisitCities(playerID);

				// A continued turn doesn't give the units their moves again
				this.parent.PlayerTurn.ResetMoves(playerID);
				this.Info.TurnStarted = true;
				Save(MultiplayerSaveType.Progress);
			}
			else
			{
				// The units keep their moves
				this.parent.Var_df60 = 1;
			}

			this.parent.PlayerTurn.F0_1403_000e_PlayerTurn(playerID);
			this.parent.Var_df60 = 0;
			this.mapPositions[playerID] = new GPoint(this.parent.Var_d4cc_MapViewX, this.parent.Var_d75e_MapViewY);

			if (this.parent.Var_dc48_GameEndType == 1 && this.parent.Var_b884 == 0)
			{
				// The player closes the game and can continue the turn later
				Save(MultiplayerSaveType.Progress);
				return false;
			}

			if (this.parent.Var_dc48_GameEndType == 2 && this.parent.Var_b884 == 0)
			{
				this.parent.Var_dc48_GameEndType = 0;
				ReplaceWithComputer(playerID);
			}
			else
			{
				this.state.Moves[playerID].Clear();
				this.seenMoves.Clear();
				Save(MultiplayerSaveType.LookBack);
			}

			return true;
		}

		/// <summary>
		/// Saves the turn of the player at the screen
		/// </summary>
		public void SaveProgress()
		{
			if (!this.LookOnly && !this.Background)
			{
				Save(MultiplayerSaveType.Progress);
			}
		}

		private void Save(MultiplayerSaveType type)
		{
			CaptureView(this.Data.HumanPlayerID);

			byte[] file = this.state.Save(this.parent);

			if (type == MultiplayerSaveType.LookBack)
			{
				this.lookFile = file;
			}

			this.session.Save(file, this.Info, type);
		}

		private void EndRound()
		{
			GameData data = this.Data;

			EnterBackground();

			SwitchView(GetFocusPlayer(0));
			this.parent.Var_6b90_CurrentPlayer = 0;
			this.parent.GameEngine.F0_1238_0980_GenerateBarbarianUprising();

			// The balancing rules of the original game compare the human player with the others
			SwitchView(this.Humans.OrderByDescending(id => this.Players[id].Ranking).FirstOrDefault(data.HumanPlayerID));
			this.parent.GameEngine.F0_1238_1767_CheckGlobalWarming();
			this.parent.GameEngine.GiveWonderToAI();

			if (data.TurnCount > 50)
			{
				for (int i = 0; i < 2; i++)
				{
					int cityID = this.parent.GameRNG.Next(this.Data.Cities.Length);
					City city = data.Cities[cityID];

					if (city.Status != CityStatusEnum.Invalid && this.Players[city.PlayerID].CityCount > 1 && city.ActualSize >= 5)
					{
						RunAs(IsHuman(city.PlayerID) ? city.PlayerID : data.HumanPlayerID,
							() => this.parent.GameEngine.F20_0000_0540_GenerateCityDisaster(cityID));
					}
				}
			}

			this.parent.GameEngine.F0_1238_0da1_RankPlayers();

			if (data.Year > 0)
			{
				data.PeaceTurnCount++;
			}

			this.parent.GameEngine.AdvanceYear();

			if ((data.TurnCount % 50) == 0)
			{
				UpdateMaximumTechnologyCount();
				this.parent.Var_d2de = (data.Year < 0) ? 0 :
					this.parent.CommonTools.CheckValueRange(this.parent.Rules.GetResearchLead(data.MaximumTechnologyCount, data.TurnCount), 0, 6);
				this.parent.GameEngine.AddReplayStatistics(this.Players[data.HumanPlayerID]);
			}

			for (int i = 1; i <= Limits.Wonders; i++)
			{
				int cityID = data.WonderCityID[i];

				if (cityID != -1 && cityID < this.Data.Cities.Length)
				{
					this.Players[data.Cities[cityID].PlayerID].Score += 25;
				}
			}

			foreach (int playerID in this.Humans)
			{
				this.Players[playerID].Score -= (short)(10 * data.PollutedSquareCount);
			}
		}
		#endregion

		#region Leaving and finishing the game
		private void ReplaceWithComputer(int playerID)
		{
			MultiplayerSeat? seat = this.Info.GetSeat(playerID);

			if (seat != null && seat.IsHuman)
			{
				seat.IsHuman = false;
				this.Data.PlayerFlags = this.HumanFlags;

				// Offers can't be answered any more
				this.state.Proposals.RemoveAll(proposal => proposal.FromPlayerID == playerID || proposal.ToPlayerID == playerID);
				TellOthers(_ => true, MenuBoxReportTypeEnum.ForeignMinisterReport,
					$"{seat.Name} leaves the game.\nThe {seat.Nation} are now led\nby the computer.");

				// The computer chooses its production without asking
				foreach (City city in this.Data.Cities)
				{
					if (city.PlayerID == playerID)
					{
						city.ClearStatusFlags(CityStatusEnum.AutoProduction);
					}
				}

				if (this.Info.CurrentPlayerID == playerID)
				{
					this.Info.TurnStarted = false;
				}
			}
		}

		/// <summary>
		/// The player at the screen has lost all cities and settlers
		/// </summary>
		private void Eliminate(int playerID)
		{
			MultiplayerSeat seat = this.Info.GetSeat(playerID)!;
			int humanCount = this.Humans.Count();

			seat.IsHuman = false;
			this.state.Proposals.RemoveAll(proposal => proposal.FromPlayerID == playerID || proposal.ToPlayerID == playerID);

			this.parent.Actions.F0_2459_05ee_SpaceshipArrivalFailed(playerID);
			this.parent.Replay.AddReplayData(13, (byte)playerID, 0xff);

			for (int i = 0; i < 128; i++)
			{
				if (this.Players[playerID].Units[i].UnitType != UnitTypeEnum.None)
				{
					this.parent.UnitManagement.F0_1866_0f10_DeleteUnit(playerID, i);
				}
			}

			this.Data.ActiveCivilizations &= (short)~(0x1 << playerID);
			this.Data.PlayerFlags = this.HumanFlags;

			TellOthers(_ => true, MenuBoxReportTypeEnum.ForeignMinisterReport, $"The civilization of\n{seat.Name} ({seat.Nation})\nis destroyed!");

			this.parent.MenuBoxDialog.ShowDialog($"The {seat.Nation} have lost\ntheir last city.\nYour civilization is destroyed.\n" +
				((humanCount > 1) ? "The other players continue\nwithout you.\n" : ""), 80, 80);
		}

		/// <summary>
		/// Checks all ways a game can end
		/// </summary>
		private bool FinishIfDecided()
		{
			GameData data = this.Data;
			int[] active = Enumerable.Range(1, 7).Where(IsActive).ToArray();
			int winnerID = -1;
			string result = "";

			if (active.Length > 1 && active.All(id => id == active[0] || IsAlly(id, active[0])))
			{
				winnerID = active[0];
				result = $"{GetTeamNames(winnerID)}\nhave conquered\nthe entire planet!";
			}
			else if (active.Length <= 1)
			{
				winnerID = (active.Length == 1) ? active[0] : -1;
				result = (winnerID == -1) ? "Nobody has survived." : $"{GetLeaderName(winnerID)}\nhas conquered\nthe entire planet!";
			}
			else
			{
				for (int i = 1; i < 8 && winnerID == -1; i++)
				{
					if (IsActive(i) && (data.SpaceshipFlags & (0x1 << i)) != 0 && data.Year >= this.Players[i].SpaceshipETAYear)
					{
						winnerID = i;
						result = $"The spaceship of {GetLeaderName(i)}\narrives at Alpha Centauri.";
					}
				}

				if (winnerID == -1 && data.Year >= 2100 - (20 * data.DifficultyLevel))
				{
					winnerID = active.MaxBy(id => this.Players[id].Ranking);
					result = $"The game ends after 6000 years.\n{GetLeaderName(winnerID)}\nleads the strongest civilization.";
				}

				if (winnerID == -1 && this.parent.Rules.TurnLimit > 0 && data.TurnCount >= this.parent.Rules.GetEndTurn())
				{
					winnerID = active.MaxBy(id => this.Players[id].Ranking);
					result = $"The {this.parent.Rules.TurnLimit} turns of this game are over.\n{GetLeaderName(winnerID)}\nleads the strongest civilization.";
				}

				if (winnerID == -1 && !this.Humans.Any())
				{
					result = "All players have left the game.";
				}
			}

			if (winnerID != -1 && active.Length > 1 && GetAllies(winnerID).Length > 0 && !result.Contains("have conquered"))
			{
				result += $"\n{GetTeamNames(winnerID)}\nwin together.";
			}

			if (result.Length == 0)
			{
				// The engine sets this when the last computer player is destroyed, but there are other people
				this.parent.Var_dc48_GameEndType = 0;
				this.parent.Var_b884 = 0;
				return false;
			}

			this.Info.Finished = true;
			this.Info.Result = result.Replace('\n', ' ');

			Save(MultiplayerSaveType.HandOver);
			ShowResult();

			return true;
		}

		private string GetLeaderName(int playerID)
		{
			MultiplayerSeat? seat = this.Info.GetSeat(playerID);

			return $"{((seat != null && seat.IsHuman) ? seat.Name : this.Players[playerID].Name)} ({this.Players[playerID].Nation})";
		}

		private void ShowResult()
		{
			LeaveBackground(GetScreenPlayer());
			this.parent.StartGameMenu.LoadGovernmentImage();
			this.parent.CommonTools.StartPaletteCycleSlots();
			CenterMap(this.Data.HumanPlayerID);

			ShowReports(this.Data.HumanPlayerID);

			this.parent.News.F21_0000_0000_ShowNews(-1, $"*** GAME OVER ***\n{this.Info.Result}\n");
			this.parent.Var_dc48_GameEndType = 1;
			this.parent.GameEngine.F0_1238_08a0_EndGame();
		}
		#endregion
	}
}
