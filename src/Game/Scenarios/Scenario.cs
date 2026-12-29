using IRB.RNG;
using OpenCiv1.Editor;
using OpenCiv1.Graphics;
using OpenCiv1.Multiplayer;

namespace OpenCiv1.Scenarios
{
	/// <summary>
	/// A civilization of a scenario. The three lowest bits of NationalityID are the ID of the player, like everywhere in the game
	/// </summary>
	/// <param name="Note">What is special about it, for the player who chooses</param>
	public record ScenarioNation(int NationalityID, string Leader, string Nation, string Nationality, string Note = "")
	{
		public int PlayerID => this.NationalityID & 7;
	}

	/// <summary>
	/// A prepared world that is compiled into the app. The game is made with the functions of the saved game editor each time it's started,
	/// so the player can choose the civilization and the difficulty, and several people can play it
	/// </summary>
	public abstract class Scenario
	{
		public static readonly IReadOnlyList<Scenario> All = new Scenario[]
		{
			new DawnScenario(), new IslandsScenario(), new AlexanderScenario(), new RomeScenario(), new MongolScenario(), new NewWorldScenario(), new GreatWarScenario(), new ColdWarScenario()
		};

		private const string MapNamePrefix = "Scenario: ";

		public abstract string Name { get; }
		/// <summary>One line for the list</summary>
		public abstract string Summary { get; }
		public abstract string Description { get; }
		public abstract int Turn { get; }
		public abstract IReadOnlyList<ScenarioNation> Nations { get; }
		public virtual int CivilizationCount => this.Nations.Select(nation => nation.PlayerID).Distinct().Count();
		public virtual int DefaultDifficulty => 1;
		/// <summary>The nations that are suggested for two people, opponents of about the same strength or importance</summary>
		public virtual (int First, int Second) Duel => (this.Nations[0].NationalityID, this.Nations[1].NationalityID);

		protected abstract string Map { get; }
		protected virtual int Seed => 1;
		protected abstract void Build(ScenarioBuilder builder);

		/// <summary>The name of the map of an online game, so all devices know that it's a scenario</summary>
		public string MapName => MapNamePrefix + this.Name;

		public static bool IsMapName(string mapName) => mapName.StartsWith(MapNamePrefix, StringComparison.Ordinal);

		public static Scenario? Find(string mapName) => All.FirstOrDefault(scenario => scenario.MapName == mapName);

		public ScenarioNation? GetNation(int nationalityID) => this.Nations.FirstOrDefault(nation => nation.NationalityID == nationalityID);

		/// <summary>How many people can play, and who is a good choice for two</summary>
		public string DescribePlayers()
		{
			(int first, int second) = this.Duel;

			// With more nations than places everybody can choose freely
			return $"For 1 to {this.CivilizationCount} people, the computer plays the {((this.CivilizationCount > 2) ? "others" : "other one")}." +
				((this.Nations.Count == this.CivilizationCount) ? $" Good for two: {GetNation(first)!.Nation} against {GetNation(second)!.Nation}." : "");
		}

		/// <summary>All nations of the original game</summary>
		protected static IReadOnlyList<ScenarioNation> OriginalNations => new GameData().Nations.Select((nation, id) => (nation, id)).Where(item => (item.id & 7) != 0)
			.Select(item => new ScenarioNation(item.id, item.nation.Leader, item.nation.Nation, item.nation.Nationality)).ToArray();

		/// <summary>
		/// Makes the game
		/// </summary>
		/// <param name="players">The people. The computer plays the other civilizations</param>
		/// <param name="seed">Makes the same game each time, on every device</param>
		public EditorDocument Create(IReadOnlyList<MultiplayerPlayerSetup> players, int difficulty, int? seed = null)
		{
			Random random = seed is int value ? new(value) : new();
			List<ScenarioNation> nations = new();

			foreach (MultiplayerPlayerSetup player in players)
			{
				ScenarioNation nation = GetNation(player.NationalityID) ?? throw new EditorException($"There is a nation in the game that doesn't take part in '{this.Name}'.");

				if (nations.Any(other => other.PlayerID == nation.PlayerID))
					throw new EditorException("These nations can't be played together.");

				nations.Add(nation);
			}

			if (nations.Count == 0 || nations.Count > this.CivilizationCount)
				throw new EditorException($"'{this.Name}' is for up to {this.CivilizationCount} players.");

			foreach (ScenarioNation nation in this.Nations.OrderBy(_ => random.Next()))
			{
				if (nations.Count < this.CivilizationCount && nations.All(other => other.PlayerID != nation.PlayerID))
				{
					nations.Add(nation);
				}
			}

			EditorDocument document = EditorDocument.NewGame(ReadMap(this.Map), this.Seed);

			if (seed != null)
			{
				document.Game.GameData.NextPlayerHistoryRankingTurn = (short)random.Next(50);
			}

			document.Name = this.Name;
			document.Description = this.Summary;
			document.Edit("Scenario", () =>
			{
				ScenarioBuilder builder = new(document, nations.OrderBy(nation => nation.PlayerID).ToArray()) { Random = random };

				document.SetTurn(this.Turn);
				document.SetDifficulty(difficulty);
				Build(builder);
				builder.Finish();

				foreach (MultiplayerPlayerSetup player in players)
				{
					ScenarioNation nation = GetNation(player.NationalityID)!;

					document.SetPlayerTexts(nation.PlayerID, MultiplayerGame.GetPlayerName(player.Name, nation.Leader), nation.Nation, nation.Nationality);
					document.SetTaxes(nation.PlayerID, 5, 5);

					if (difficulty == 0)
					{
						document.SetCoins(nation.PlayerID, document.GetPlayer(nation.PlayerID).Coins + 50);
					}
				}

				document.SetHumanPlayer(players[0].NationalityID & 7);
				SetPalace(document, players[0].NationalityID & 7);
			});

			return document;
		}

		/// <summary>
		/// Makes a multiplayer game which waits for the first turn, in the same form as a stored one
		/// </summary>
		public byte[] CreateMultiplayer(MultiplayerSetup setup)
		{
			EditorDocument document = Create(setup.Players, setup.DifficultyLevel);
			GameData data = document.Game.GameData;
			MultiplayerState state = new();

			state.Info.Name = setup.Name;

			foreach (MultiplayerPlayerSetup player in setup.Players)
			{
				int playerID = player.NationalityID & 7;

				// Each player knows another part of the world
				document.SetHumanPlayer(playerID);
				state.Info.Seats.Add(new() { PlayerID = playerID, Name = data.Players[playerID].Name, Nation = data.Players[playerID].Nation });

				for (int y = 0; y < MultiplayerState.MapHeight; y++)
				{
					for (int x = 0; x < MultiplayerState.MapWidth; x++)
					{
						state.KnownImprovements[playerID][(y * MultiplayerState.MapWidth) + x] =
							(byte)((data.Map.GetPixel(x + 80, y + 100) & 0xf) | ((data.Map.GetPixel(x + 80, y + 150) & 0xf) << 4));
					}
				}

				for (int i = 0; i < data.Cities.Length; i++)
				{
					state.KnownCitySizes[playerID][i] = data.Cities[i].VisibleSize;
				}
			}

			document.SetHumanPlayer(setup.Players[0].NationalityID & 7);

			foreach (MultiplayerSeat seat in state.Info.Seats)
			{
				SetPalace(document, seat.PlayerID);
			}

			document.UpdateForGame();

			return state.Save(document.Game);
		}

		/// <summary>
		/// The game offers an improvement of the palace for each step of the score. The first turns of a large country would only be about the palace
		/// </summary>
		private static void SetPalace(EditorDocument document, int playerID)
		{
			GameData data = document.Game.GameData;
			// A bit more than the score, so it takes a while until the next one
			int score = (document.GetCities(playerID).Sum(city => city.ActualSize) * 3 / 2) + (data.WonderCityID.Skip(1).Count(cityID => cityID != -1 && cityID < data.Cities.Length && data.Cities[cityID].PlayerID == playerID) * 20);
			int count = 0;

			while (score >= document.Game.GameEngine.F0_1238_16e7_GetPalaceBuildNewScoreThreshold(count + 1) && count < 37)
			{
				count++;
			}

			document.SetPalace(playerID, count);
		}

		private static CustomMap ReadMap(string text)
		{
			string[] rows = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			TerrainTypeEnum[,] terrain = new TerrainTypeEnum[MapAnalysis.Width, MapAnalysis.Height];

			for (int y = 0; y < MapAnalysis.Height; y++)
			{
				for (int x = 0; x < MapAnalysis.Width; x++)
				{
					terrain[x, y] = (TerrainTypeEnum)ScenarioMaps.Letters.IndexOf(rows[y][x]);
				}
			}

			return CustomMap.FromTerrain(terrain);
		}
	}
}
