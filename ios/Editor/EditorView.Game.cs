using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv1.Editor;
using OpenCiv1.Graphics;

namespace OpenCiv1.UI
{
	public partial class EditorView
	{
		// The civilization shown in the units, cities and civilizations tabs
		private int playerID = 1;

		private UnitTypeEnum newUnitType = UnitTypeEnum.Settler;
		private bool newUnitVeteran = false;
		private bool addUnits = false;
		private bool addCities = false;
		private int newCitySize = 1;
		private int selectedCityID = -1;

		// The units which move to the next tapped cell
		private (int PlayerID, int[] UnitIDs)? moveSource = null;

		private string GetUnitName(UnitTypeEnum unitType) => this.Document.GetUnitDefinition(unitType).Name.TrimEnd(' ', '\0');

		private Control CreatePlayerSelect(string label, int selected, bool barbarians, Action<int> select) =>
			EditorUi.Select(label, Enumerable.Range(barbarians ? 0 : 1, barbarians ? 8 : 7).Select(i => (i, DescribePlayer(i))).ToArray(), selected, select);

		private string DescribePlayer(int playerID) => this.Document.GetPlayerName(playerID) +
			((playerID == this.Document.HumanPlayerID) ? " (you)" : this.Document.IsActive(playerID) || playerID == 0 ? "" : " (not in the game)");

		private (int, string)[] GetCityItems(int? owner, string emptyText) =>
			this.Document.GetCities().Where(city => owner == null || city.PlayerID == owner).Select(city => ((int)city.ID, this.Document.GetCityName(city.ID)))
				.OrderBy(item => item.Item2).Prepend((-1, emptyText)).ToArray();

		private (UnitTypeEnum, string)[] GetUnitItems() =>
			Enumerable.Range(0, (int)UnitTypeEnum.Max).Select(i => ((UnitTypeEnum)i, GetUnitName((UnitTypeEnum)i))).ToArray();

		private static T[] Concat<T>(T first, IEnumerable<T> others) => others.Prepend(first).ToArray();

		/// <returns>False if the cell should only be selected</returns>
		private bool TapUnitsOrCities(GPoint cell)
		{
			if (this.moveSource is (int owner, int[] unitIDs))
			{
				this.moveSource = null;
				this.selectedCell = cell;
				Apply("Move units", () => this.Document.MoveUnits(owner, unitIDs, cell));
				return true;
			}

			if (this.tab == Tab.Units && this.addUnits)
			{
				this.selectedCell = cell;
				Apply("Add unit", () => this.Document.AddUnit(this.playerID, this.newUnitType, cell, this.newUnitVeteran));
				return true;
			}

			if (this.tab == Tab.Cities && this.addCities && this.Document.GetCityID(cell) == -1)
			{
				this.selectedCell = cell;

				if (Apply("Add city", () => this.selectedCityID = this.Document.AddCity(this.playerID, cell, this.newCitySize)))
				{
					this.addCities = false;
					ShowPanel();
				}

				return true;
			}

			if (this.tab == Tab.Cities && this.Document.GetCityID(cell) == -1)
			{
				this.selectedCityID = -1;
			}

			return false;
		}

		#region Units
		private Control CreateUnitsPanel()
		{
			EditorDocument document = this.Document;

			StackPanel panel = EditorUi.Stack(
				EditorUi.Heading("Units"),
				EditorUi.Choice(new[] { (false, "Select"), (true, "Add") }, this.addUnits, value => { this.addUnits = value; this.moveSource = null; ShowPanel(); }));

			if (this.addUnits)
			{
				panel.Children.AddRange(new Control[]
				{
					CreatePlayerSelect("Civilization", this.playerID, true, value => { this.playerID = value; ShowPanel(); }),
					EditorUi.Select("Unit", GetUnitItems(), this.newUnitType, value => { this.newUnitType = value; ShowPanel(); }),
					EditorUi.Toggle("Veteran", this.newUnitVeteran, value => { this.newUnitVeteran = value; ShowPanel(); }),
					EditorUi.Text($"Tap the map to add the unit, each tap adds one. {document.GetPlayerName(this.playerID)} have {document.GetUnits(this.playerID).Count()} of at most 127 units.")
				});

				return panel;
			}

			if (this.moveSource != null)
			{
				panel.Children.Add(EditorUi.Heading("Tap the destination on the map"));
				panel.Children.Add(EditorUi.Button("Cancel", () => { this.moveSource = null; ShowPanel(); }));
				return panel;
			}

			List<(int PlayerID, Unit Unit)> units = (this.selectedCell is GPoint cell) ? document.GetUnitsAt(cell) : new();

			if (units.Count == 0)
			{
				panel.Children.Add(EditorUi.Text("Tap a cell with units on the map. The units fortified inside of a city are in the Cities tab."));
				panel.Children.Add(EditorUi.Heading("All units of a civilization"));
				panel.Children.Add(CreatePlayerSelect("Civilization", this.playerID, true, value => { this.playerID = value; ShowPanel(); }));

				foreach (IGrouping<GPoint, Unit> group in document.GetUnits(this.playerID).GroupBy(unit => unit.Position).Take(60))
				{
					panel.Children.Add(EditorUi.ListItem(string.Join(", ", group.GroupBy(unit => unit.UnitType).Select(type => $"{type.Count()} {GetUnitName(type.Key)}")),
						$"{group.Key.X}, {group.Key.Y}", () => { SelectCell(group.Key); this.canvas.CenterOn(group.Key); }));
				}

				return panel;
			}

			int owner = units[0].PlayerID;
			int[] unitIDs = units.Select(item => item.Unit.ID).ToArray();

			panel.Children.Add(EditorUi.Heading($"{document.GetPlayerName(owner)}: {units.Count} {(units.Count == 1 ? "unit" : "units")}"));

			if (units.Count > 1)
			{
				panel.Children.Add(EditorUi.Row(
					EditorUi.Button("Move all…", () => { this.moveSource = (owner, unitIDs); ShowPanel(); }),
					EditorUi.Button("Delete all", () => Apply("Delete units", () => { foreach (int unitID in unitIDs) document.DeleteUnit(owner, unitID); }), EditorUi.DangerBrush)));
			}

			foreach ((_, Unit unit) in units.Take(20))
			{
				panel.Children.Add(CreateUnitCard(owner, unit));
			}

			if (units.Count > 20)
			{
				panel.Children.Add(EditorUi.Text($"Only 20 of {units.Count} units are shown."));
			}

			return panel;
		}

		private Control CreateUnitCard(int owner, Unit unit)
		{
			EditorDocument document = this.Document;
			int unitID = unit.ID;
			UnitStatusEnum order = unit.Status & (UnitStatusEnum.Sentry | UnitStatusEnum.Fortified);

			StackPanel card = EditorUi.Stack(
				EditorUi.Select("Unit", GetUnitItems(), unit.UnitType, value => Apply("Change unit", () => document.ChangeUnitType(owner, unitID, value))),
				EditorUi.Row(
					EditorUi.Toggle("Veteran", unit.Status.HasFlag(UnitStatusEnum.Veteran), value => Apply("Veteran", () => document.SetVeteran(owner, unitID, value))),
					EditorUi.Choice(new[] { (UnitStatusEnum.None, "No orders"), (UnitStatusEnum.Sentry, "Sentry"), (UnitStatusEnum.Fortified, "Fortified") }, order,
						value => Apply("Orders", () => document.SetOrder(owner, unitID, value)))),
				EditorUi.Number("Moves left (thirds)", unit.RemainingMoves, 0, 127, 3, value => Apply("Moves", () => document.SetRemainingMoves(owner, unitID, value))));

			if (owner != 0)
			{
				card.Children.Add(EditorUi.Select("Home city", GetCityItems(owner, "None"), (int)unit.HomeCityID, value => Apply("Home city", () => document.SetHomeCity(owner, unitID, value))));
			}

			card.Children.Add(EditorUi.Row(
				EditorUi.Button("Move…", () => { this.moveSource = (owner, new int[] { unitID }); ShowPanel(); }),
				EditorUi.Button("Delete", () => Apply("Delete unit", () => document.DeleteUnit(owner, unitID)), EditorUi.DangerBrush)));

			return new Border { Child = card, Background = EditorUi.PanelBrush, CornerRadius = new CornerRadius(10), Padding = new Thickness(6), Margin = new Thickness(0, 4) };
		}
		#endregion

		#region Cities
		private Control CreateCitiesPanel()
		{
			EditorDocument document = this.Document;

			StackPanel panel = EditorUi.Stack(
				EditorUi.Heading("Cities"),
				EditorUi.Choice(new[] { (false, "Select"), (true, "Add") }, this.addCities, value => { this.addCities = value; ShowPanel(); }));

			if (this.addCities)
			{
				panel.Children.AddRange(new Control[]
				{
					CreatePlayerSelect("Civilization", this.playerID, false, value => { this.playerID = value; ShowPanel(); }),
					EditorUi.Number("Size", this.newCitySize, 1, 40, 1, value => { this.newCitySize = value; ShowPanel(); }),
					EditorUi.Text($"Tap the place of the city on the map. There are {document.GetCities().Count()} of at most 128 cities.")
				});

				return panel;
			}

			if (this.selectedCityID == -1 || document.GetCity(this.selectedCityID).Status == CityStatusEnum.Invalid)
			{
				panel.Children.Add(EditorUi.Text("Tap a city on the map or in the list."));

				foreach (IGrouping<short, City> group in document.GetCities().GroupBy(city => city.PlayerID).OrderByDescending(group => group.Key == document.HumanPlayerID).ThenBy(group => group.Key))
				{
					panel.Children.Add(EditorUi.Heading(document.GetPlayerName(group.Key)));

					foreach (City item in group.OrderBy(item => document.GetCityName(item.ID)))
					{
						panel.Children.Add(EditorUi.ListItem(document.GetCityName(item.ID), $"Size {item.ActualSize}", () => { SelectCell(item.Position); this.canvas.CenterOn(item.Position); }));
					}
				}

				return panel;
			}

			AddCityDetails(panel, document.GetCity(this.selectedCityID));

			return panel;
		}

		private void AddCityDetails(StackPanel panel, City city)
		{
			EditorDocument document = this.Document;
			int cityID = city.ID;
			int cost = document.GetProductionCost(city.CurrentProductionID);

			panel.Children.AddRange(new Control[]
			{
				EditorUi.Button("‹ All cities", () => { this.selectedCityID = -1; ShowPanel(); }),
				EditorUi.TextInput("Name", document.GetCityName(cityID), EditorDocument.MaximumCityNameLength, value => Apply("Rename city", () => document.RenameCity(cityID, value))),
				CreatePlayerSelect("Owner", city.PlayerID, false, value => Apply("City owner", () => document.SetCityOwner(cityID, value))),
				EditorUi.Number("Size", city.ActualSize, 1, EditorDocument.MaximumCitySize, 1, value => Apply("City size", () => document.SetCitySize(cityID, value))),
				EditorUi.Number($"Food (of {document.GetFoodStorage(cityID)})", city.FoodCount, 0, document.GetFoodStorage(cityID), 10, value => Apply("Food", () => document.SetFood(cityID, value))),
				EditorUi.Select("Production", document.GetProductions().Where(item => item.ID != -1 || city.PlayerID == document.HumanPlayerID).Select(item => (item.ID, item.Name.TrimEnd(' ', '\0'))).ToArray(), (int)city.CurrentProductionID,
					value => Apply("Production", () => document.SetProduction(cityID, value))),
				EditorUi.Number($"Shields (cost {cost})", city.ShieldsCount, 0, EditorDocument.MaximumShields, 10, value => Apply("Shields", () => document.SetShields(cityID, value))),
				EditorUi.Row(EditorUi.Button("Finish production", () => Apply("Finish production", () => document.SetShields(cityID, Math.Max(city.ShieldsCount, cost * 16 / 10)))))
			});

			(CityStatusEnum, string)[] states = { (CityStatusEnum.CivilDisorder, "Disorder"), (CityStatusEnum.Celebrating, "Celebrating"), (CityStatusEnum.AutoProduction, "Auto production"), (CityStatusEnum.ImprovementSoldThisTurn, "Sold something this turn") };
			panel.Children.Add(EditorUi.Heading("State"));
			panel.Children.Add(EditorUi.Row(states.Select(state => EditorUi.Toggle(state.Item2, city.Status.HasFlag(state.Item1),
				value => Apply(state.Item2, () => document.SetCityStatus(cityID, state.Item1, value)))).Append(
				EditorUi.Button("Reset workers", () => Apply("Reset workers", () => document.ResetWorkers(cityID)))).ToArray()));

			// The game uses these only in the cities of the user
			bool ownCity = city.PlayerID == document.HumanPlayerID;

			if (ownCity)
			{
				panel.Children.Add(EditorUi.Heading("Units fortified inside"));
			}

			for (int i = 0; i < 2 && ownCity; i++)
			{
				int index = i;
				int garrison = city.FirstFortifiedCityUnits[i];
				bool veteran = garrison != -1 && (garrison & 0x40) != 0;
				UnitTypeEnum unitType = (garrison == -1) ? UnitTypeEnum.None : (UnitTypeEnum)(garrison & 0x3f);

				panel.Children.Add(EditorUi.Select($"Unit {i + 1}", Concat((UnitTypeEnum.None, "None"), GetUnitItems().Where(item => document.GetUnitDefinition(item.Item1).MovementType == UnitMovementTypeEnum.Land)), unitType,
					value => Apply("Garrison", () => document.SetGarrison(cityID, index, value, veteran))));

				if (garrison != -1)
				{
					panel.Children.Add(EditorUi.Row(EditorUi.Toggle($"Unit {i + 1} veteran", veteran, value => Apply("Garrison", () => document.SetGarrison(cityID, index, unitType, value)))));
				}
			}

			panel.Children.Add(EditorUi.Heading("Improvements"));
			panel.Children.Add(EditorUi.Row(Enumerable.Range(1, (int)ImprovementEnum.NuclearPlant).Select(i => EditorUi.Toggle(document.Game.GameData.Improvements[i].Name.TrimEnd(' ', '\0'),
				city.HasImprovement((ImprovementEnum)i), value => Apply("Improvement", () => document.SetCityImprovement(cityID, (ImprovementEnum)i, value)))).ToArray()));

			panel.Children.Add(EditorUi.Heading("Wonders"));
			panel.Children.Add(EditorUi.Row(Enumerable.Range(1, 21).Select(i =>
			{
				int owner = document.GetWonderCity(i);
				string name = document.Game.GameData.Wonders[i].Name.TrimEnd(' ', '\0');
				string place = (owner == -1 || owner == cityID) ? "" : (owner >= EditorDocument.DestroyedWonder) ? " (destroyed)" : $" ({document.GetCityName(owner)})";

				return EditorUi.Toggle(name + place, owner == cityID, value => Apply("Wonder", () => document.SetWonderCity(i, value ? cityID : -1)));
			}).ToArray()));

			panel.Children.Add(EditorUi.Heading("Trade routes"));

			for (int i = 0; i < city.TradeCityIDs.Length; i++)
			{
				int index = i;
				panel.Children.Add(EditorUi.Select($"Route {i + 1}", GetCityItems(null, "None").Where(item => item.Item1 != cityID).ToArray(), (int)city.TradeCityIDs[i],
					value => Apply("Trade route", () => document.SetTradeRoute(cityID, index, value))));
			}

			panel.Children.Add(EditorUi.Heading(""));
			panel.Children.Add(EditorUi.Button("Delete city", () => Apply("Delete city", () => document.DeleteCity(cityID)), EditorUi.DangerBrush));
			panel.Children.Add(EditorUi.Text("Its wonders can be built again, its units get another home."));
		}
		#endregion

		#region Civilizations
		private Control CreateCivilizationsPanel()
		{
			EditorDocument document = this.Document;
			int player = this.playerID;
			StackPanel panel = EditorUi.Stack(
				EditorUi.Heading("Civilization"),
				CreatePlayerSelect("Show", player, true, value => { this.playerID = value; ShowPanel(); }));

			if (player == 0)
			{
				panel.Children.Add(EditorUi.Text($"The barbarians have {document.GetUnits(0).Count()} units, but no cities, money or technologies."));
				panel.Children.Add(EditorUi.Button("Remove all barbarians", () => Apply("Remove barbarians", () => document.RemovePlayer(0)), EditorUi.DangerBrush));
				return panel;
			}

			if (!document.IsActive(player))
			{
				panel.Children.Add(EditorUi.Text("This civilization doesn't take part in the game. It also joins when you add a unit or a city for it, it needs at least a settler or a city."));
				panel.Children.Add(EditorUi.Button("Add to the game", () => Apply("Add civilization", () => document.ActivatePlayer(player)), EditorUi.AccentBrush));
				return panel;
			}

			Player data = document.GetPlayer(player);
			string Trim(string text) => text.TrimEnd(' ', '\0');

			panel.Children.Add(EditorUi.Text($"{document.GetCities(player).Count()} cities, {document.GetUnits(player).Count()} units, {data.DiscoveredTechnologyCount} technologies"));

			if (player == document.HumanPlayerID)
			{
				panel.Children.Add(EditorUi.Text("This is your civilization."));
			}
			else
			{
				panel.Children.Add(EditorUi.Row(
					EditorUi.Button("Play as this one", () => Apply("Choose civilization", () => document.SetHumanPlayer(player))),
					EditorUi.Button("Remove from the game", () => Apply("Remove civilization", () => document.RemovePlayer(player)), EditorUi.DangerBrush)));
			}

			(int first, int second) = document.GetNations(player);

			panel.Children.AddRange(new Control[]
			{
				EditorUi.Select("Nation", new[] { (first, document.GetNationName(first)), (second, document.GetNationName(second)) }.Where(item => item.Item2.Length > 0).ToArray(), (int)data.NationalityID,
					value => Apply("Nation", () => document.SetNation(player, value))),
				EditorUi.TextInput("Leader", Trim(data.Name), 13, value => Apply("Leader", () => document.SetPlayerTexts(player, value, data.Nation, data.Nationality))),
				EditorUi.TextInput("Plural name", Trim(data.Nation), 11, value => Apply("Name", () => document.SetPlayerTexts(player, data.Name, value, data.Nationality))),
				EditorUi.TextInput("Adjective", Trim(data.Nationality), 10, value => Apply("Name", () => document.SetPlayerTexts(player, data.Name, data.Nation, value))),
				EditorUi.Heading("Economy"),
				EditorUi.Number("Money", data.Coins, 0, EditorDocument.MaximumCoins, 100, value => Apply("Money", () => document.SetCoins(player, value))),
				EditorUi.Select("Government", Enum.GetValues<GovernmentTypeEnum>().Select(value => (value, (value == GovernmentTypeEnum.Communist) ? "Communism" : value.ToString())).ToArray(), data.GovernmentType,
					value => Apply("Government", () => document.SetGovernment(player, value))),
				EditorUi.Number("Taxes, %", data.TaxRate * 10, 0, 100, 10, value => Apply("Taxes", () => document.SetTaxes(player, value / 10, data.ScienceTaxRate))),
				EditorUi.Number("Science, %", data.ScienceTaxRate * 10, 0, 100 - (data.TaxRate * 10), 10, value => Apply("Science", () => document.SetTaxes(player, data.TaxRate, value / 10))),
				EditorUi.Text($"Luxuries: {100 - ((data.TaxRate + data.ScienceTaxRate) * 10)}%"),
				EditorUi.Heading("All cities and units"),
				EditorUi.Row(
					EditorUi.Button("Finish production", () => Apply("Finish production", () => document.FinishProduction(player))),
					EditorUi.Button("Fill food", () => Apply("Fill food", () => document.FillFood(player))),
					EditorUi.Button("End disorder", () => Apply("End disorder", () => document.EndDisorder(player))),
					EditorUi.Button("Add all improvements", () => Apply("Add improvements", () => document.AddAllImprovements(player))),
					EditorUi.Button("Make units veterans", () => Apply("Veterans", () => document.MakeAllVeterans(player))),
					EditorUi.Button("Restore moves", () => Apply("Restore moves", () => document.RestoreMoves(player))))
			});

			AddDiplomacy(panel, player);
			AddTechnologies(panel, player, data);

			return panel;
		}

		private int otherPlayerID = 0;

		private void AddDiplomacy(StackPanel panel, int player)
		{
			EditorDocument document = this.Document;
			int[] others = Enumerable.Range(1, 7).Where(i => i != player && document.IsActive(i)).ToArray();

			panel.Children.Add(EditorUi.Heading("Diplomacy"));

			if (others.Length == 0)
			{
				panel.Children.Add(EditorUi.Text("There are no other civilizations."));
				return;
			}

			if (!others.Contains(this.otherPlayerID))
			{
				this.otherPlayerID = others[0];
			}

			int other = this.otherPlayerID;
			DiplomacyFlagsEnum flags = document.GetDiplomacy(player, other);
			int relation = !flags.HasFlag(DiplomacyFlagsEnum.Contact) ? 0 : flags.HasFlag(DiplomacyFlagsEnum.Peace) ? 2 : 1;
			string name = document.GetPlayerName(player);
			string otherName = document.GetPlayerName(other);

			panel.Children.AddRange(new Control[]
			{
				EditorUi.Select("With", others.Select(i => (i, DescribePlayer(i))).ToArray(), other, value => { this.otherPlayerID = value; ShowPanel(); }),
				EditorUi.Choice(new[] { (0, "Never met"), (1, "War"), (2, "Peace") }, relation, value => Apply("Relation", () => document.SetRelation(player, other, value > 0, value == 2))),
				EditorUi.Row(
					EditorUi.Toggle($"{name} have an embassy", flags.HasFlag(DiplomacyFlagsEnum.EmbassyEstablished), value => Apply("Embassy", () => document.SetDiplomacyFlag(player, other, DiplomacyFlagsEnum.EmbassyEstablished, value))),
					EditorUi.Toggle($"{otherName} have an embassy", document.GetDiplomacy(other, player).HasFlag(DiplomacyFlagsEnum.EmbassyEstablished), value => Apply("Embassy", () => document.SetDiplomacyFlag(other, player, DiplomacyFlagsEnum.EmbassyEstablished, value))),
					EditorUi.Toggle($"{name} want revenge", flags.HasFlag(DiplomacyFlagsEnum.Vendetta), value => Apply("Revenge", () => document.SetDiplomacyFlag(player, other, DiplomacyFlagsEnum.Vendetta, value))),
					EditorUi.Toggle($"{otherName} want revenge", document.GetDiplomacy(other, player).HasFlag(DiplomacyFlagsEnum.Vendetta), value => Apply("Revenge", () => document.SetDiplomacyFlag(other, player, DiplomacyFlagsEnum.Vendetta, value))))
			});
		}

		private void AddTechnologies(StackPanel panel, int player, Player data)
		{
			EditorDocument document = this.Document;

			panel.Children.Add(EditorUi.Heading("Technologies"));

			if (player == document.HumanPlayerID)
			{
				(TechnologyAdvanceEnum, string)[] choices = Concat((TechnologyAdvanceEnum.None, "Ask in the game"),
					document.GetResearchChoices(player).Select(item => (item, document.GetTechnologyName(item))).OrderBy(item => item.Item2));
				panel.Children.Add(EditorUi.Select("Research", choices, (TechnologyAdvanceEnum)data.ResearchTechnologyID, value => Apply("Research", () => document.SetResearch(value))));
				panel.Children.Add(EditorUi.Number("Future technologies", data.FutureTechnologyCount, 0, 255, 1, value => Apply("Future technologies", () => document.SetFutureTechnologies(player, value))));
			}

			panel.Children.AddRange(new Control[]
			{
				EditorUi.Number("Light bulbs", data.ResearchProgress, 0, short.MaxValue, 10, value => Apply("Research", () => document.SetResearchProgress(player, value))),
				EditorUi.Row(
					EditorUi.Button("Add all", () => Apply("Add technologies", () => document.SetAllTechnologies(player, true))),
					EditorUi.Button("Remove all", () => Apply("Remove technologies", () => document.SetAllTechnologies(player, false)))),
				EditorUi.Text("Adding a technology also adds everything it requires, removing it also removes everything that depends on it."),
				EditorUi.Row(Enumerable.Range(0, EditorDocument.TechnologyCount).Select(i => (TechnologyAdvanceEnum)i).OrderBy(document.GetTechnologyName).Select(technology =>
					EditorUi.Toggle(document.GetTechnologyName(technology), document.HasTechnology(player, technology), value => Apply("Technology", () => document.SetTechnology(player, technology, value)))).ToArray())
			});
		}
		#endregion

		#region Game
		private UnitTypeEnum ruleUnitType = UnitTypeEnum.Settler;

		private Control CreateGamePanel()
		{
			EditorDocument document = this.Document;
			GameData data = document.Game.GameData;
			GameSettings settings = data.GameSettingFlags;

			Control Setting(string name, bool value, Action<bool> set) => EditorUi.Toggle(name, value, newValue => Apply(name, () => set(newValue)));

			StackPanel panel = EditorUi.Stack(
				EditorUi.Heading("Game"));

			if (document.File?.Kind == EditorFileKind.Scenario || document.Name.Length > 0)
			{
				panel.Children.Add(EditorUi.TextInput("Scenario", document.Name, 40, value => Apply("Name", () => document.Name = value.Trim())));
				panel.Children.Add(EditorUi.TextInput("Description", document.Description, 200, value => Apply("Description", () => document.Description = value.Trim())));
			}

			panel.Children.AddRange(new Control[]
			{
				EditorUi.Number("Turn", data.TurnCount, 0, EditorDocument.MaximumTurn, 1, value => Apply("Turn", () => document.SetTurn(value))),
				EditorUi.Text($"Year: {EditorFiles.FormatYear(data.Year)}"),
				EditorUi.Select("Difficulty", EditorFiles.DifficultyNames.Select((name, i) => (i, name)).ToArray(), (int)data.DifficultyLevel, value => Apply("Difficulty", () => document.SetDifficulty(value))),
				EditorUi.Select("You play", Enumerable.Range(1, 7).Where(document.IsActive).Select(i => (i, document.GetPlayerName(i))).ToArray(), document.HumanPlayerID,
					value => Apply("Choose civilization", () => document.SetHumanPlayer(value))),
				EditorUi.Heading("Options"),
				EditorUi.Row(
					Setting("Instant advice", settings.InstantAdvice, value => settings.InstantAdvice = value),
					Setting("Autosave", settings.AutoSave, value => settings.AutoSave = value),
					Setting("End of turn", settings.EndOfTurn, value => settings.EndOfTurn = value),
					Setting("Animations", settings.Animations, value => settings.Animations = value),
					Setting("Enemy moves", settings.EnemyMoves, value => settings.EnemyMoves = value),
					Setting("Civilopedia text", settings.EncyclopediaText, value => settings.EncyclopediaText = value),
					Setting("Palace", settings.BuildPalace, value => settings.BuildPalace = value)),
				EditorUi.Heading("World"),
				EditorUi.Number("Seed", document.Seed, 0, 0x7fff, 1, value => Apply("Seed", () => document.SetSeed(value))),
				EditorUi.Text("The seed determines the places of the special resources and huts."),
				EditorUi.Button($"Remove all pollution ({data.PollutedSquareCount} cells)", () => Apply("Remove pollution", () => document.RemoveImprovements(EditorDocument.AllCells(), TerrainImprovementFlagsEnum.Pollution))),
				EditorUi.Number("Warming level", data.PollutionEffectLevel, 0, 99, 1, value => Apply("Warming", () => data.PollutionEffectLevel = (short)value)),
				EditorUi.Number("Global warmings", data.GlobalWarmingCount, 0, 99, 1, value => Apply("Warming", () => data.GlobalWarmingCount = (short)value)),
				EditorUi.Number("Turns of peace", data.PeaceTurnCount, 0, EditorDocument.MaximumTurn, 1, value => Apply("Peace", () => data.PeaceTurnCount = (short)value)),
				EditorUi.Heading("Wonders")
			});

			(int, string)[] places = GetCityItems(null, "Not built").Append((EditorDocument.DestroyedWonder, "Destroyed")).ToArray();

			for (int i = 1; i < 22; i++)
			{
				int wonder = i;
				panel.Children.Add(EditorUi.Select(data.Wonders[i].Name.TrimEnd(' ', '\0'), places, document.GetWonderCity(i), value => Apply("Wonder", () => document.SetWonderCity(wonder, value))));
			}

			AddUnitRules(panel);

			return panel;
		}

		private void AddUnitRules(StackPanel panel)
		{
			EditorDocument document = this.Document;
			UnitTypeEnum unitType = this.ruleUnitType;
			UnitDefinition unit = document.GetUnitDefinition(unitType);
			(TechnologyAdvanceEnum, string)[] technologies = Concat((TechnologyAdvanceEnum.None, "None"),
				Enumerable.Range(0, EditorDocument.TechnologyCount).Select(i => ((TechnologyAdvanceEnum)i, document.GetTechnologyName((TechnologyAdvanceEnum)i))).OrderBy(item => item.Item2));

			// The definition is replaced when a change is undone, so always look for the current one
			Control Value(string name, int value, int maximum, Action<UnitDefinition, short> set) =>
				EditorUi.Number(name, value, 0, maximum, 1, newValue => Apply(name, () => set(document.GetUnitDefinition(unitType), (short)newValue)));

			panel.Children.AddRange(new Control[]
			{
				EditorUi.Heading("Unit rules"),
				EditorUi.Text("Each saved game has its own rules for the units."),
				EditorUi.Select("Unit", GetUnitItems(), unitType, value => { this.ruleUnitType = value; ShowPanel(); }),
				EditorUi.TextInput("Name", GetUnitName(unitType), 11, value => Apply("Unit name", () => document.SetUnitName(unitType, value))),
				Value("Attack", unit.AttackStrength, 99, (definition, value) => definition.AttackStrength = value),
				Value("Defense", unit.DefenseStrength, 99, (definition, value) => definition.DefenseStrength = value),
				Value("Moves", unit.MoveCount, 40, (definition, value) => definition.MoveCount = value),
				Value("Cost (tens)", unit.Cost, 60, (definition, value) => definition.Cost = value),
				Value("Turns in the air", unit.TurnsOutside, 20, (definition, value) => definition.TurnsOutside = value),
				Value("Units carried", unit.TransportCapacity, 20, (definition, value) => definition.TransportCapacity = value),
				EditorUi.Select("Requires", technologies, unit.RequiredTechnology, value => Apply("Required technology", () => document.GetUnitDefinition(unitType).RequiredTechnology = value)),
				EditorUi.Select("Obsolete with", technologies, unit.CancelTechnology, value => Apply("Obsolete", () => document.GetUnitDefinition(unitType).CancelTechnology = value)),
				EditorUi.Button("Restore the original rules", () => Apply("Restore rules", document.ResetUnitDefinitions))
			});
		}
		#endregion
	}
}
