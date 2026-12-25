using static OpenCiv1.ImprovementEnum;
using static OpenCiv1.UnitTypeEnum;

namespace OpenCiv1.Scenarios
{
	public class GreatWarScenario : Scenario
	{
		private const int russia = 1, turkey = 2, germany = 3, france = 4, america = 5, britain = 6, japan = 7;

		public override string Name => "The Great War";
		public override string Summary => "The whole world, 1914. Two alliances with railroads, artillery and battleships.";
		public override string Description => "Germany and the Ottoman Empire stand against France, Britain, Russia and Japan. The Americans are at peace with everybody, and have the largest industry. " +
			"The alliances are only the beginning: every treaty can be broken. The space race is still far away, so this is decided on land and at sea.";
		public override int Turn => 464;
		public override IReadOnlyList<ScenarioNation> Nations { get; } = new ScenarioNation[]
		{
			new(9, "Nicholas II", "Russians", "Russian", "The largest country and many soldiers, but far behind in industry."),
			new(2, "Mehmed V", "Ottomans", "Ottoman", "Few cities between three enemies. The most difficult choice."),
			new(3, "Wilhelm II", "Germans", "German", "The best army, surrounded by France and Russia."),
			new(4, "R.Poincare", "French", "French", "Strong at home, with colonies in Africa and Asia."),
			new(5, "W.Wilson", "Americans", "American", "Safe, rich and at peace. Can decide the war."),
			new(14, "George V", "English", "English", "Rules the seas, with cities on every continent."),
			new(15, "Taisho", "Japanese", "Japanese", "A strong fleet, and most of Asia within reach.")
		};

		protected override string Map => ScenarioMaps.World;
		protected override int Seed => 1914;
		public override int DefaultDifficulty => 2;
		public override (int First, int Second) Duel => (3, 14);

		private static readonly ImprovementEnum[] colony = { Temple };
		private static readonly ImprovementEnum[] town = { Temple, Granary, MarketPlace };
		private static readonly ImprovementEnum[] city = { Temple, Granary, MarketPlace, Library, Barracks, Aqueduct, Bank };
		private static readonly ImprovementEnum[] industry = { Temple, Granary, MarketPlace, Library, Barracks, Aqueduct, Bank, Colosseum, Factory };
		private static readonly ImprovementEnum[] capital = { Temple, Granary, MarketPlace, Library, Barracks, Aqueduct, Bank, Colosseum, Factory, ImprovementEnum.University, Cathedral, CityWalls };

		protected override void Build(ScenarioBuilder builder)
		{
			TechnologyAdvanceEnum[] known = { TechnologyAdvanceEnum.Railroad, TechnologyAdvanceEnum.Conscription, TechnologyAdvanceEnum.Steel, TechnologyAdvanceEnum.Navigation, TechnologyAdvanceEnum.Magnetism,
				TechnologyAdvanceEnum.Medicine, TechnologyAdvanceEnum.TheRepublic, TechnologyAdvanceEnum.Monarchy, TechnologyAdvanceEnum.Democracy, TechnologyAdvanceEnum.Religion, TechnologyAdvanceEnum.Explosives,
				TechnologyAdvanceEnum.Chivalry, TechnologyAdvanceEnum.Industrialization };

			foreach (ScenarioNation nation in builder.Nations)
			{
				builder.Technologies(nation.PlayerID, known);
			}

			foreach (int playerID in new[] { germany, france, america, britain, japan })
			{
				builder.Technologies(playerID, TechnologyAdvanceEnum.Electricity, TechnologyAdvanceEnum.TheCorporation, TechnologyAdvanceEnum.TheoryOfGravity);
			}

			foreach (int playerID in new[] { germany, france, america, britain })
			{
				builder.Technologies(playerID, TechnologyAdvanceEnum.Refining, TechnologyAdvanceEnum.Combustion);
			}

			builder.Technologies(america, TechnologyAdvanceEnum.Flight, TechnologyAdvanceEnum.Electronics);
			builder.Technologies(france, TechnologyAdvanceEnum.Flight);

			int City(int playerID, string name, int size, ImprovementEnum[] improvements, params UnitTypeEnum[] units) =>
				builder.City(playerID, name, ScenarioMaps.WorldPlaces[name], size, improvements, units);

			builder.Government(russia, GovernmentTypeEnum.Monarchy, 300);
			City(russia, "Moscow", 11, capital, Riflemen, Riflemen, Riflemen, Cannon, Cannon, Cavalry, Settler);
			City(russia, "Petrograd", 10, industry, Riflemen, Riflemen, Cannon, Ironclad);
			City(russia, "Kiev", 8, city, Riflemen, Riflemen, Riflemen, Cannon, Cavalry);
			City(russia, "Tsaritsyn", 6, town, Riflemen, Cavalry);
			City(russia, "Omsk", 5, town, Riflemen);
			City(russia, "Tashkent", 4, colony, Riflemen, Cavalry);
			City(russia, "Irkutsk", 3, colony, Riflemen);
			City(russia, "Vladivostok", 4, town, Riflemen, Riflemen, Ironclad);

			builder.Government(turkey, GovernmentTypeEnum.Monarchy, 200);
			City(turkey, "Istanbul", 9, capital, Riflemen, Riflemen, Riflemen, Cannon, Ironclad, Settler);
			City(turkey, "Angora", 6, city, Riflemen, Riflemen, Cannon);
			City(turkey, "Damascus", 5, town, Riflemen, Riflemen, Cavalry);
			City(turkey, "Baghdad", 5, town, Riflemen, Cavalry);
			City(turkey, "Mecca", 3, colony, Riflemen);

			builder.Government(germany, GovernmentTypeEnum.Monarchy, 600);
			int berlin = City(germany, "Berlin", 12, capital, Riflemen, Riflemen, Riflemen, Cannon, Cannon, Cannon, Cruiser, Settler);
			City(germany, "Munich", 9, industry, Riflemen, Riflemen, Riflemen, Cannon, Cannon);
			City(germany, "Vienna", 10, industry, Riflemen, Riflemen, Riflemen, Cannon, Cavalry);
			City(germany, "Windhoek", 2, colony, Riflemen);
			City(germany, "Zanzibar", 3, colony, Riflemen, Riflemen);
			City(germany, "Tsingtao", 3, colony, Riflemen, Cruiser);
			builder.Wonder(WonderEnum.JSBachsCathedral, berlin);

			builder.Government(france, GovernmentTypeEnum.Republic, 500);
			int paris = City(france, "Paris", 12, capital, Riflemen, Riflemen, Riflemen, Cannon, Cannon, Fighter, Settler);
			City(france, "Marseille", 8, industry, Riflemen, Riflemen, Cruiser, Transport);
			City(france, "Algiers", 5, town, Riflemen, Cavalry);
			City(france, "Dakar", 3, colony, Riflemen);
			City(france, "Hanoi", 4, colony, Riflemen);
			City(france, "Saigon", 4, colony, Riflemen);
			builder.Wonder(WonderEnum.MichelangelosChapel, paris);

			builder.Government(america, GovernmentTypeEnum.Democracy, 1500);
			int washington = City(america, "Washington", 9, capital, Riflemen, Riflemen, Cannon, Cruiser, Settler);
			int newYork = City(america, "New York", 14, capital, Riflemen, Riflemen, Battleship);
			City(america, "Chicago", 12, industry, Riflemen);
			City(america, "New Orleans", 8, city, Riflemen, Transport);
			City(america, "Denver", 5, town, Riflemen, Settler);
			City(america, "Los Angeles", 8, city, Riflemen, Cruiser);
			City(america, "Seattle", 6, town, Riflemen);
			builder.Wonder(WonderEnum.DarwinsVoyage, washington);
			builder.Wonder(WonderEnum.MagellansExpedition, newYork);

			builder.Government(britain, GovernmentTypeEnum.Democracy, 1000);
			int london = City(britain, "London", 13, capital, Riflemen, Riflemen, Cannon, Battleship, Battleship, Transport, Settler);
			int edinburgh = City(britain, "Edinburgh", 7, industry, Riflemen, Battleship, Cruiser);
			City(britain, "Cairo", 7, town, Riflemen, Riflemen, Cannon, Cruiser);
			City(britain, "Cape Town", 5, town, Riflemen);
			City(britain, "Lagos", 3, colony, Riflemen);
			City(britain, "Nairobi", 3, colony, Riflemen);
			City(britain, "Bombay", 8, town, Riflemen, Cruiser);
			City(britain, "Delhi", 8, town, Riflemen, Cannon);
			City(britain, "Calcutta", 8, town, Riflemen);
			City(britain, "Singapore", 4, town, Riflemen, Cruiser);
			City(britain, "Sydney", 6, town, Riflemen, Ironclad);
			City(britain, "Perth", 3, colony, Riflemen);
			City(britain, "Ottawa", 7, city, Riflemen);
			City(britain, "Vancouver", 4, colony, Riflemen);
			builder.Wonder(WonderEnum.IsaacNewtonsCollege, london);
			builder.Wonder(WonderEnum.ShakespearesTheatre, edinburgh);

			builder.Government(japan, GovernmentTypeEnum.Monarchy, 400);
			City(japan, "Tokyo", 11, capital, Riflemen, Riflemen, Cannon, Battleship, Transport, Settler);
			City(japan, "Osaka", 8, industry, Riflemen, Cannon, Cruiser);
			City(japan, "Sapporo", 4, town, Riflemen);
			City(japan, "Seoul", 6, town, Riflemen, Riflemen, Cannon);

			foreach (ScenarioNation nation in builder.Nations)
			{
				builder.Connect(nation.PlayerID, TerrainImprovementFlagsEnum.RailRoad, 8);
				builder.Explore(nation.PlayerID, 100);
			}

			builder.RemoveVillages();

			foreach (int playerID in new[] { russia, france, britain, japan })
			{
				builder.War(playerID, germany, turkey);
				builder.Peace(playerID, new[] { russia, france, britain, japan, america }.Where(other => other != playerID).ToArray());
			}

			builder.Peace(germany, turkey, america);
			builder.Peace(turkey, america);
		}
	}
}
