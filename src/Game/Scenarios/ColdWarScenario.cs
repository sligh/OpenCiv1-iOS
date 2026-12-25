using static OpenCiv1.ImprovementEnum;
using static OpenCiv1.TechnologyAdvanceEnum;
using static OpenCiv1.UnitTypeEnum;

namespace OpenCiv1.Scenarios
{
	public class ColdWarScenario : Scenario
	{
		private const int soviets = 1, india = 2, france = 3, egypt = 4, america = 5, britain = 6, china = 7;

		public override string Name => "The Cold War";
		public override string Summary => "The whole world, 1962. Two superpowers, one race to the stars.";
		public override string Description => "Americans and Soviets are at peace, but both prepare for the worst. Each one also leads some of its allies. Here nobody has nuclear weapons yet: " +
			"whoever completes the Manhattan Project gives them to everybody with the knowledge to build rockets. Or win without a war, and reach the stars first.";
		public override int Turn => 512;
		public override IReadOnlyList<ScenarioNation> Nations { get; } = new ScenarioNation[]
		{
			new(5, "J.F.Kennedy", "Americans", "American", "The strongest economy, and friends in Asia. In a democracy the Senate doesn't let you break a treaty."),
			new(9, "Khrushchev", "Soviets", "Soviet", "The largest army and a wide country, with allies in Eastern Europe and on Cuba."),
			new(15, "Mao Tse Tung", "Chinese", "Chinese", "Many people and soldiers, but old weapons. At war with India."),
			new(14, "H.Macmillan", "English", "English", "Small, modern, and with harbors on every ocean."),
			new(11, "De Gaulle", "Europeans", "European", "France and its neighbors: rich cities, close to the Soviet tanks."),
			new(2, "J.Nehru", "Indians", "Indian", "Much good land and large cities that only need factories. At war with China."),
			new(4, "Nasser", "Arabs", "Arab", "From Algiers to Baghdad, between all blocs. The most difficult choice.")
		};

		protected override string Map => ScenarioMaps.World;
		protected override int Seed => 1962;
		public override int DefaultDifficulty => 2;

		private static readonly ImprovementEnum[] town = { Temple, Granary, MarketPlace };
		private static readonly ImprovementEnum[] city = { Temple, Granary, MarketPlace, Library, Barracks, Aqueduct, Bank, Colosseum };
		private static readonly ImprovementEnum[] industry = { Temple, Granary, MarketPlace, Library, Barracks, Aqueduct, Bank, Colosseum, ImprovementEnum.University, Factory, PowerPlant };
		private static readonly ImprovementEnum[] capital = { Temple, Granary, MarketPlace, Library, Barracks, Aqueduct, Bank, Colosseum, ImprovementEnum.University, Factory, PowerPlant, Cathedral, CityWalls };

		protected override void Build(ScenarioBuilder builder)
		{
			foreach (ScenarioNation nation in builder.Nations)
			{
				builder.Technologies(nation.PlayerID, Railroad, Conscription, Steel, Navigation, Magnetism, Medicine, TheRepublic, Monarchy, Democracy, Religion, Explosives, Chivalry, Industrialization,
					Electricity, TheCorporation, TheoryOfGravity, Refining, Combustion, Flight, Automobile, Communism, Electronics);
			}

			foreach (int playerID in new[] { soviets, america, britain, france })
			{
				builder.Technologies(playerID, AdvancedFlight, MassProduction, LaborUnion, NuclearFission);
			}

			foreach (int playerID in new[] { soviets, america })
			{
				builder.Technologies(playerID, Rocketry, Computers);
			}

			builder.Technologies(america, Recycling);
			builder.Technologies(soviets, SpaceFlight);

			int City(int playerID, string name, int size, ImprovementEnum[] improvements, params UnitTypeEnum[] units) =>
				builder.City(playerID, name, ScenarioMaps.WorldPlaces1962[name], size, improvements, units);

			builder.Government(america, GovernmentTypeEnum.Democracy, 2500);
			int washington = City(america, "Washington", 12, capital, MechanicInfantry, MechanicInfantry, Armor, Fighter, Carrier, Settler);
			int newYork = City(america, "New York", 16, capital, MechanicInfantry, Fighter, Battleship, Transport);
			City(america, "Chicago", 14, industry, MechanicInfantry, Armor);
			City(america, "Houston", 11, industry, MechanicInfantry, Bomber, Cruiser);
			int denver = City(america, "Denver", 8, city, MechanicInfantry, Bomber, Settler);
			City(america, "Los Angeles", 14, industry, MechanicInfantry, Fighter, Submarine);
			City(america, "Seattle", 9, industry, MechanicInfantry, Bomber);
			City(america, "Tokyo", 14, industry, MechanicInfantry, MechanicInfantry, Fighter, Carrier);
			City(america, "Seoul", 7, city, MechanicInfantry, MechanicInfantry, Artillery);
			builder.Wonder(WonderEnum.UnitedNations, newYork);
			builder.Wonder(WonderEnum.HooverDam, denver);
			builder.Wonder(WonderEnum.WomensSuffrage, washington);

			builder.Government(soviets, GovernmentTypeEnum.Communist, 1500);
			int moscow = City(soviets, "Moscow", 14, capital, MechanicInfantry, MechanicInfantry, Armor, Armor, Artillery, Fighter, Settler);
			City(soviets, "Leningrad", 11, industry, MechanicInfantry, Submarine, Submarine);
			City(soviets, "Kiev", 11, industry, MechanicInfantry, Armor, Fighter);
			City(soviets, "Berlin", 9, industry, MechanicInfantry, MechanicInfantry, Armor, Armor, Artillery);
			City(soviets, "Warsaw", 9, city, MechanicInfantry, Armor);
			City(soviets, "Budapest", 8, city, MechanicInfantry, Armor);
			City(soviets, "Volgograd", 9, industry, MechanicInfantry, Bomber);
			City(soviets, "Sverdlovsk", 9, industry, MechanicInfantry);
			City(soviets, "Novosibirsk", 8, city, MechanicInfantry);
			City(soviets, "Tashkent", 7, city, Riflemen, Armor);
			City(soviets, "Irkutsk", 5, town, Riflemen);
			City(soviets, "Vladivostok", 7, city, MechanicInfantry, Fighter, Submarine);
			City(soviets, "Havana", 5, town, MechanicInfantry, MechanicInfantry, Bomber);
			builder.Wonder(WonderEnum.ShakespearesTheatre, moscow);

			builder.Government(china, GovernmentTypeEnum.Communist, 500);
			int peking = City(china, "Peking", 13, capital, Riflemen, Riflemen, Artillery, Armor, Fighter, Settler);
			City(china, "Shanghai", 14, city, Riflemen, Riflemen, Cruiser);
			City(china, "Chungking", 11, city, Riflemen, Riflemen, Artillery);
			City(china, "Canton", 11, city, Riflemen, Riflemen, Cruiser);
			City(china, "Mukden", 9, industry, Riflemen, Armor);
			City(china, "Hanoi", 6, town, Riflemen, Riflemen);
			builder.Wonder(WonderEnum.GreatWall, peking);

			builder.Government(britain, GovernmentTypeEnum.Democracy, 1500);
			int london = City(britain, "London", 14, capital, MechanicInfantry, MechanicInfantry, Armor, Bomber, Carrier, Fighter, Settler);
			City(britain, "Edinburgh", 9, industry, MechanicInfantry, Submarine);
			City(britain, "Ottawa", 9, industry, MechanicInfantry, Fighter);
			City(britain, "Vancouver", 6, city, Riflemen);
			City(britain, "Sydney", 9, industry, Riflemen, Cruiser);
			City(britain, "Perth", 5, town, Riflemen);
			City(britain, "Singapore", 7, city, MechanicInfantry, Cruiser);
			City(britain, "Nairobi", 5, town, Riflemen);
			builder.Wonder(WonderEnum.IsaacNewtonsCollege, london);

			builder.Government(france, GovernmentTypeEnum.Republic, 1500);
			int paris = City(france, "Paris", 14, capital, MechanicInfantry, MechanicInfantry, Armor, Fighter, Settler);
			City(france, "Bonn", 12, industry, MechanicInfantry, MechanicInfantry, Armor, Artillery);
			int rome = City(france, "Rome", 11, industry, MechanicInfantry, Cruiser);
			City(france, "Marseille", 9, city, MechanicInfantry, Carrier, Fighter);
			City(france, "Madrid", 8, city, Riflemen, Artillery);
			builder.Wonder(WonderEnum.MichelangelosChapel, rome);
			builder.Wonder(WonderEnum.DarwinsVoyage, paris);

			builder.Government(india, GovernmentTypeEnum.Democracy, 600);
			City(india, "Delhi", 13, capital, Riflemen, Riflemen, Artillery, Armor, Fighter, Settler);
			City(india, "Bombay", 13, city, Riflemen, Cruiser);
			City(india, "Calcutta", 13, city, Riflemen, Riflemen, Artillery);
			City(india, "Madras", 10, city, Riflemen, Settler);

			builder.Government(egypt, GovernmentTypeEnum.Monarchy, 800);
			int cairo = City(egypt, "Cairo", 13, capital, Riflemen, Riflemen, Armor, Artillery, Fighter, Settler);
			City(egypt, "Damascus", 8, city, Riflemen, Riflemen, Armor);
			City(egypt, "Baghdad", 9, city, Riflemen, Armor);
			City(egypt, "Algiers", 8, city, Riflemen, Artillery);
			City(egypt, "Benghazi", 5, town, Riflemen);
			City(egypt, "Khartoum", 5, town, Riflemen);
			City(egypt, "Mecca", 5, town, Riflemen);
			builder.Wonder(WonderEnum.Pyramids, cairo);

			foreach (ScenarioNation nation in builder.Nations)
			{
				builder.Connect(nation.PlayerID, TerrainImprovementFlagsEnum.RailRoad, 8);
				builder.Explore(nation.PlayerID, 100);

				// Nobody wants to begin, except in the Himalaya
				builder.Peace(nation.PlayerID, builder.Nations.Select(other => other.PlayerID).Where(other => other > nation.PlayerID && (nation.PlayerID, other) != (india, china)).ToArray());
			}

			builder.RemoveVillages();
			builder.War(india, china);
		}
	}
}
