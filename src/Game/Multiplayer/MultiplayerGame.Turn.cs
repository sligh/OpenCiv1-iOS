using OpenCiv1.Graphics;

namespace OpenCiv1.Multiplayer
{
	// Everything a player sees at the beginning of the turn, and the offers between the players
	public partial class MultiplayerGame
	{
		// A screen that is never shown
		private const int HiddenScreenID = 9;
		private const int MaximumReportLines = 9;
		private const int MenuPageLength = 14;

		// Where each player has looked at the map
		private readonly GPoint?[] mapPositions = new GPoint?[8];

		/// <summary>
		/// Everything that is drawn from now on stays invisible
		/// </summary>
		private void HideScreen()
		{
			if (!this.parent.Graphics.Screens.ContainsKey(HiddenScreenID))
			{
				this.parent.Graphics.Screens.Add(HiddenScreenID, new GBitmap());
			}

			this.parent.Var_aa_Screen0_Rectangle.ScreenID = HiddenScreenID;
			this.Background = true;
		}

		private void ShowScreen()
		{
			this.parent.Var_aa_Screen0_Rectangle.ScreenID = 0;
			this.Background = false;
		}

		/// <summary>
		/// Does something for another player while a player looks at the screen
		/// </summary>
		private void RunHiddenAs(int playerID, Action action)
		{
			bool wasBackground = this.Background;

			HideScreen();

			try
			{
				RunAs(playerID, action);
			}
			finally
			{
				if (!wasBackground)
				{
					ShowScreen();
				}
			}
		}

		private void ShowPassScreen(int playerID)
		{
			MultiplayerSeat seat = this.Info.GetSeat(playerID)!;

			this.parent.CommonTools.StopPaletteCycleSlots();
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);
			this.parent.Var_aa_Screen0_Rectangle.FontID = 1;
			this.parent.DrawTools.DrawCenteredStringToScreen0("The next player is", 160, 70, 7);
			this.parent.DrawTools.DrawCenteredStringToScreen0($"{seat.Name} ({seat.Nation})", 160, 86, 15);
			this.parent.DrawTools.DrawCenteredStringToScreen0($"{this.parent.GameEngine.YearToString(this.Data.Year)}, turn {this.Data.TurnCount + 1}", 160, 102, 7);
			this.parent.DrawTools.DrawCenteredStringToScreen0("Hand over the device and tap to begin", 160, 130, 7);
			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();
			this.parent.CommonTools.ClearKeyboardAndMouseEvents();
		}

		private City? FindMainCity(int playerID) =>
			this.Data.Cities.Where(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == playerID)
				.OrderByDescending(city => city.HasImprovement(ImprovementEnum.Palace)).ThenByDescending(city => city.ActualSize).FirstOrDefault();

		private GPoint GetHomePosition(int playerID) => FindMainCity(playerID)?.Position ??
			Array.Find(this.Players[playerID].Units, unit => unit.UnitType != UnitTypeEnum.None)?.Position ?? new GPoint(40, 25);

		private void CenterMap(int playerID)
		{
			GPoint home = GetHomePosition(playerID);
			GPoint position = this.mapPositions[playerID] ?? new GPoint(home.X - 7, home.Y - 6);

			this.parent.Var_d4cc_MapViewX = this.parent.MapManagement.AdjustXPosition(position.X);
			this.parent.Var_d75e_MapViewY = Math.Clamp(position.Y, 0, 38);
			this.parent.GameEngine.F0_1238_1b44_RedrawMapWithBlankingEffect();
		}

		private void ShowReports(int playerID)
		{
			List<MultiplayerReport> reports = this.state.Reports[playerID];

			for (int i = 0; i < reports.Count; )
			{
				MenuBoxReportTypeEnum style = reports[i].Style;
				string text = reports[i++].Text;
				int lineCount = text.Count(ch => ch == '\n') + 1;

				// Show several short reports at once
				while (i < reports.Count && reports[i].Style == style && lineCount + reports[i].Text.Count(ch => ch == '\n') + 1 <= MaximumReportLines)
				{
					lineCount += reports[i].Text.Count(ch => ch == '\n') + 1;
					text += "\n" + reports[i++].Text;
				}

				this.parent.Var_2f9e_MessageBoxStyle = style;
				this.parent.MenuBoxDialog.ShowDialog(text + "\n", 72, 48);
			}

			reports.Clear();
		}

		private void ShowTaxWarning(Player player, int oldCoins)
		{
			if (player.CityCount > 1 && player.Coins < 100 && ((player.Coins - oldCoins) * 10) + player.Coins < 0)
			{
				this.parent.Var_2f9e_MessageBoxStyle = MenuBoxReportTypeEnum.DomesticAdvisorReport;
				this.parent.MenuBoxDialog.ShowDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*TAXES"), 80, 80);
			}
		}

		private void ShowPalaceUpgrade(int playerID)
		{
			Player player = this.Players[playerID];

			if (this.Data.TurnCount > 0 && this.Data.GameSettingFlags.BuildPalace && (FindMainCity(playerID)?.HasImprovement(ImprovementEnum.Palace) ?? false) &&
				this.parent.GameEngine.F20_0000_0ca9_ShowCivilizationScorePopup(playerID, false) >=
				this.parent.GameEngine.F0_1238_16e7_GetPalaceBuildNewScoreThreshold(player.PalaceBuildCount + 1))
			{
				player.PalaceBuildCount++;

				if (player.PalaceBuildCount < 38)
				{
					this.parent.Palace.F17_0000_0000_UpgradePalace(playerID);
				}
			}
		}

		private void ShowMeetings(int playerID)
		{
			int[] leaders = this.state.Meetings[playerID].ToArray();
			GPoint home = GetHomePosition(playerID);

			this.state.Meetings[playerID].Clear();

			foreach (int leaderID in leaders)
			{
				if (IsActive(leaderID) && !IsHuman(leaderID))
				{
					this.parent.LeaderInteraction.MeetTheLeader(leaderID, playerID, home.X, home.Y, false);
				}
			}
		}

		private void VisitCities(int playerID)
		{
			int[] cityIDs = this.state.CitiesToVisit[playerID].ToArray();

			this.state.CitiesToVisit[playerID].Clear();

			foreach (int cityID in cityIDs)
			{
				if (this.Data.Cities[cityID].Status != CityStatusEnum.Invalid && this.Data.Cities[cityID].PlayerID == playerID)
				{
					this.parent.GameEngine.F0_1ade_03ea_ProcessCityState1AndRefreshMap(cityID);
				}
			}
		}

		#region Offers
		private string DescribePlayer(int playerID)
		{
			MultiplayerSeat? seat = this.Info.GetSeat(playerID);

			return (seat == null) ? this.Players[playerID].Nation : $"{seat.Name} ({seat.Nation})";
		}

		private string GetTechnologyName(int technology) => this.Data.TechnologyAdvances[technology].Name;

		private bool HasTechnology(int playerID, int technology) =>
			this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, (TechnologyAdvanceEnum)technology);

		/// <summary>
		/// The offer still makes sense, both players can have changed since it was made
		/// </summary>
		private bool IsPossible(MultiplayerProposal proposal)
		{
			int from = proposal.FromPlayerID;
			int to = proposal.ToPlayerID;

			if (from == to || !IsHuman(from) || !IsHuman(to) || !IsActive(from) || !IsActive(to))
				return false;

			return proposal.Type switch
			{
				ProposalType.Peace => !this.Players[from].Diplomacy[to].HasFlag(DiplomacyFlagsEnum.Peace),
				ProposalType.Embassies => !this.Players[from].Diplomacy[to].HasFlag(DiplomacyFlagsEnum.EmbassyEstablished) ||
					!this.Players[to].Diplomacy[from].HasFlag(DiplomacyFlagsEnum.EmbassyEstablished),
				_ => proposal.OfferedTechnology != -1 && HasTechnology(from, proposal.OfferedTechnology) && !HasTechnology(to, proposal.OfferedTechnology) &&
					(proposal.WantedTechnology == -1 || (HasTechnology(to, proposal.WantedTechnology) && !HasTechnology(from, proposal.WantedTechnology)))
			};
		}

		private string DescribeProposal(MultiplayerProposal proposal) => proposal.Type switch
		{
			ProposalType.Peace => "a peace treaty",
			ProposalType.Embassies => "an exchange of embassies",
			_ => GetTechnologyName(proposal.OfferedTechnology) + ((proposal.WantedTechnology != -1) ? $"\nin return for {GetTechnologyName(proposal.WantedTechnology)}" :
				(proposal.WantedCoins > 0) ? $"\nin return for {proposal.WantedCoins} coins" : "\nas a gift")
		};

		private void ShowProposals(int playerID)
		{
			MultiplayerProposal[] proposals = this.state.Proposals.Where(proposal => proposal.ToPlayerID == playerID).ToArray();

			this.state.Proposals.RemoveAll(proposal => proposal.ToPlayerID == playerID);

			foreach (MultiplayerProposal proposal in proposals)
			{
				if (!IsPossible(proposal))
					continue;

				bool affordable = this.Players[playerID].Coins >= proposal.WantedCoins;
				string sender = DescribePlayer(proposal.FromPlayerID);

				if (!affordable)
				{
					this.parent.Var_b276_MenuBoxDisabledOptions = 1;
				}

				this.parent.Var_2f9e_MessageBoxStyle = MenuBoxReportTypeEnum.ForeignMinisterReport;

				if (this.parent.MenuBoxDialog.ShowDialog($"{sender}\noffers {DescribeProposal(proposal)}.\n Accept\n Decline\n", 72, 64) == 0 && affordable)
				{
					Accept(proposal);
				}
				else
				{
					Tell(proposal.FromPlayerID, MenuBoxReportTypeEnum.ForeignMinisterReport, $"{DescribePlayer(playerID)}\ndeclines {DescribeProposal(proposal)}.");
				}
			}
		}

		private void Accept(MultiplayerProposal proposal)
		{
			int from = proposal.FromPlayerID;
			int to = proposal.ToPlayerID;

			Tell(from, MenuBoxReportTypeEnum.ForeignMinisterReport, $"{DescribePlayer(to)}\naccepts {DescribeProposal(proposal)}.");

			switch (proposal.Type)
			{
				case ProposalType.Peace:
					this.parent.Diplomacy.F0_2517_0a30_SetDiplomacyFlags(from, to, DiplomacyFlagsEnum.Peace);
					break;

				case ProposalType.Embassies:
					this.parent.Diplomacy.F0_2517_0a30_SetDiplomacyFlags(from, to, DiplomacyFlagsEnum.EmbassyEstablished);
					break;

				case ProposalType.Technology:
					this.Players[to].Coins -= (short)proposal.WantedCoins;
					this.Players[from].Coins = (short)Math.Min(this.Players[from].Coins + proposal.WantedCoins, 30000);

					if (proposal.WantedTechnology != -1)
					{
						RunHiddenAs(from, () => this.parent.GameEngine.F0_1ade_1d2e_ResearchFinished(from, to, (TechnologyAdvanceEnum)proposal.WantedTechnology));
					}

					this.parent.GameEngine.F0_1ade_1d2e_ResearchFinished(to, from, (TechnologyAdvanceEnum)proposal.OfferedTechnology);
					break;
			}

			this.parent.GameEngine.F0_1238_107e_ReportHumanTaxAndPopulation();
		}

		/// <summary>
		/// Shows the offers that the player can make to the other people
		/// </summary>
		public void ShowDiplomacyMenu()
		{
			int playerID = this.Data.HumanPlayerID;

			if (this.LookOnly)
				return;

			int[] others = this.Humans.Where(id => id != playerID && IsActive(id) && (this.Players[playerID].Diplomacy[id] &
				(DiplomacyFlagsEnum.Contact | DiplomacyFlagsEnum.Peace | DiplomacyFlagsEnum.EmbassyEstablished)) != DiplomacyFlagsEnum.None).ToArray();

			if (others.Length == 0)
			{
				this.parent.Var_2f9e_MessageBoxStyle = MenuBoxReportTypeEnum.ForeignMinisterReport;
				this.parent.MenuBoxDialog.ShowDialog("We haven't met any\nof the other players yet.\n", 80, 80);
				return;
			}

			int index = Select("Send an offer to...", others.Select(id =>
				$"{DescribePlayer(id)}, {(this.Players[playerID].Diplomacy[id].HasFlag(DiplomacyFlagsEnum.Peace) ? (IsAlly(playerID, id) ? "ally" : "peace") : "war")}").ToList());

			if (index != -1)
			{
				ShowOfferMenu(others[index]);
			}
		}

		public void ShowOfferMenu(int toPlayerID)
		{
			int playerID = this.Data.HumanPlayerID;

			if (this.LookOnly || this.Background)
				return;

			List<ProposalType> types = new() { ProposalType.Peace, ProposalType.Embassies, ProposalType.Technology };
			int[] offers = Enumerable.Range(0, Limits.AllTechnologies - 1).Where(i => HasTechnology(playerID, i) && !HasTechnology(toPlayerID, i)).ToArray();

			types.RemoveAll(type => (type == ProposalType.Technology) ? offers.Length == 0 :
				!IsPossible(new() { Type = type, FromPlayerID = playerID, ToPlayerID = toPlayerID }));

			if (types.Count == 0)
			{
				this.parent.MenuBoxDialog.ShowDialog($"There is nothing we can offer to\n{DescribePlayer(toPlayerID)} now.\n", 72, 80);
				return;
			}

			int index = Select($"Offer to {DescribePlayer(toPlayerID)}...", types.Select(type => type switch
			{
				ProposalType.Peace => "Peace treaty",
				ProposalType.Embassies => "Exchange of embassies",
				_ => "Technology"
			}).ToList());

			if (index == -1)
				return;

			MultiplayerProposal proposal = new() { Type = types[index], FromPlayerID = playerID, ToPlayerID = toPlayerID };

			if (proposal.Type == ProposalType.Technology)
			{
				index = Select("We offer...", offers.Select(GetTechnologyName).ToList());

				if (index == -1)
					return;

				proposal.OfferedTechnology = offers[index];

				int[] wishes = Enumerable.Range(0, Limits.AllTechnologies - 1).Where(i => HasTechnology(toPlayerID, i) && !HasTechnology(playerID, i)).ToArray();
				int[] prices = [50, 100, 200, 300, 500, 1000];
				List<string> options = new() { "Nothing" };

				options.AddRange(prices.Select(price => $"{price} coins"));
				options.AddRange(wishes.Select(GetTechnologyName));
				index = Select("And want in return...", options);

				if (index == -1)
					return;

				if (index > prices.Length)
				{
					proposal.WantedTechnology = wishes[index - prices.Length - 1];
				}
				else if (index > 0)
				{
					proposal.WantedCoins = prices[index - 1];
				}
			}

			// A new offer replaces an earlier one of the same kind
			this.state.Proposals.RemoveAll(item => item.Type == proposal.Type && item.FromPlayerID == playerID && item.ToPlayerID == toPlayerID);
			this.state.Proposals.Add(proposal);

			this.parent.Var_2f9e_MessageBoxStyle = MenuBoxReportTypeEnum.ForeignMinisterReport;
			this.parent.MenuBoxDialog.ShowDialog($"{DescribePlayer(toPlayerID)}\nwill get our offer\nat the beginning of the next turn.\n", 72, 80);
		}

		/// <summary>
		/// A menu with as many pages as necessary
		/// </summary>
		private int Select(string title, List<string> options)
		{
			int start = 0;

			while (true)
			{
				List<string> page = options.Skip(start).Take(MenuPageLength).ToList();
				bool hasMore = options.Count > MenuPageLength;
				int index = this.parent.MenuBoxDialog.ShowDialog($"{title}\n {string.Join("\n ", page)}\n{(hasMore ? " More...\n" : "")}", 72, 24);

				if (index < page.Count)
					return (index == -1) ? -1 : start + index;

				start += MenuPageLength;

				if (start >= options.Count)
				{
					start = 0;
				}
			}
		}
		#endregion
	}
}
