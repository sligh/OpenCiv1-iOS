using static OpenCiv1.ImprovementEnum;
using static OpenCiv1.TechnologyAdvanceEnum;
using static OpenCiv1.UnitTypeEnum;

namespace OpenCiv1.Scenarios
{
	public class AlexanderScenario : Scenario
	{
		private const int scythia = 1, persia = 2, egypt = 4, greece = 6, india = 7;

		public override string Name => "Alexander and Persia";
		public override string Summary => "From Greece to India, 334 BC. A small army against the largest empire.";
		public override string Description => "Alexander crosses to Asia with the best soldiers of his time, and Darius has more land, gold and people than anybody before him. " +
			"Egypt has risen against the Persians, the Scythians rule the steppe in the north, and the kings of India wait behind the mountains. " +
			"The calendar of the game counts in steps of 20 years, so it shows 340 BC.";
		public override int Turn => 183;
		public override IReadOnlyList<ScenarioNation> Nations { get; } = new ScenarioNation[]
		{
			new(6, "Alexander", "Greeks", "Greek", "Few cities, but a veteran army that is ready to attack. At war with Persia."),
			new(2, "Darius III", "Persians", "Persian", "The largest country and full treasuries, but long ways and few good soldiers in the west. At war with the Greeks and Egypt."),
			new(4, "Khababash", "Egyptians", "Egyptian", "Rich fields along the Nile and hardly any army. The Persians want the country back."),
			new(9, "Ateas", "Scythians", "Scythian", "Riders with much free land, but without neighbors they can trust."),
			new(7, "Porus", "Indians", "Indian", "Safe behind the mountains, with good land and time to grow.")
		};

		protected override string Map => ScenarioMaps.Persia;
		protected override int Seed => 334;

		private static readonly ImprovementEnum[] none = Array.Empty<ImprovementEnum>();
		private static readonly ImprovementEnum[] town = { Temple };
		private static readonly ImprovementEnum[] city = { Temple, Barracks, Granary, MarketPlace };
		private static readonly ImprovementEnum[] capital = { Temple, Barracks, Granary, MarketPlace, Library, CityWalls };

		protected override void Build(ScenarioBuilder builder)
		{
			foreach (ScenarioNation nation in builder.Nations)
			{
				builder.Technologies(nation.PlayerID, CodeOfLaws, BronzeWorking, CeremonialBurial, Masonry, Pottery, HorsebackRiding, TheWheel, IronWorking);

				if (nation.PlayerID != scythia)
				{
					builder.Technologies(nation.PlayerID, Currency, TechnologyAdvanceEnum.Writing, Mapmaking, Mathematics, Monarchy);
				}
			}

			int City(int playerID, string name, int size, ImprovementEnum[] improvements, params UnitTypeEnum[] units) =>
				builder.City(playerID, name, ScenarioMaps.PersiaPlaces[name], size, improvements, units);

			builder.Technologies(greece, Literacy, Philosophy, Construction, Astronomy);
			builder.Government(greece, GovernmentTypeEnum.Monarchy, 200);
			City(greece, "Pella", 8, capital, Phalanx, Phalanx, Legion, Settler);
			int athens = City(greece, "Athens", 7, new[] { Temple, Library, MarketPlace, CityWalls }, Phalanx, Phalanx, Trireme);
			City(greece, "Sparta", 4, new[] { Barracks }, Phalanx, Legion);
			City(greece, "Larissa", 4, town, Phalanx, Chariot);
			City(greece, "Philippi", 4, town, Phalanx);
			City(greece, "Epidamnus", 3, none, Militia);
			City(greece, "Byzantium", 4, new[] { MarketPlace, CityWalls }, Phalanx, Trireme);
			builder.Wonder(WonderEnum.Oracle, athens);

			// The army has already crossed the sea
			City(greece, "Ephesus", 4, new[] { Temple, CityWalls, Barracks }, Phalanx, Phalanx);
			builder.Units(greece, ScenarioMaps.PersiaPlaces["Ephesus"], true, Legion, Legion, Legion, Cavalry, Chariot, Chariot, Catapult, Catapult);

			builder.Technologies(persia, Trade, Astronomy, Construction);
			builder.Government(persia, GovernmentTypeEnum.Monarchy, 1000);
			City(persia, "Persepolis", 8, capital, Phalanx, Phalanx, Legion, Chariot, Settler);
			int babylon = City(persia, "Babylon", 10, capital, Phalanx, Phalanx, Chariot, Chariot, Catapult);
			City(persia, "Susa", 8, city, Phalanx, Chariot, Legion);
			City(persia, "Ecbatana", 6, city, Phalanx, Cavalry);
			City(persia, "Sardis", 5, new[] { Temple, CityWalls }, Phalanx, Phalanx, Cavalry);
			City(persia, "Gordium", 3, none, Phalanx);
			City(persia, "Tarsus", 3, town, Phalanx, Chariot);
			City(persia, "Tyre", 5, new[] { MarketPlace, CityWalls }, Phalanx, Phalanx, Trireme, Trireme);
			City(persia, "Damascus", 5, town, Phalanx, Cavalry);
			City(persia, "Trapezus", 2, none, Militia);
			City(persia, "Arbela", 4, town, Phalanx, Chariot);
			City(persia, "Rhagae", 4, none, Militia);
			City(persia, "Hecatompylos", 3, none, Militia);
			City(persia, "Artacoana", 3, none, Militia, Cavalry);
			City(persia, "Bactra", 5, town, Phalanx, Cavalry, Cavalry);
			City(persia, "Maracanda", 4, new[] { CityWalls }, Phalanx, Cavalry);
			City(persia, "Pura", 2, none, Militia);
			City(persia, "Kapisa", 3, new[] { CityWalls }, Phalanx);
			builder.Wonder(WonderEnum.HangingGardens, babylon);

			builder.Technologies(egypt, Astronomy, Mysticism, Construction);
			builder.Government(egypt, GovernmentTypeEnum.Monarchy, 500);
			int memphis = City(egypt, "Memphis", 9, capital, Phalanx, Phalanx, Chariot, Catapult, Settler);
			City(egypt, "Thebes", 7, city, Phalanx, Chariot);
			City(egypt, "Sais", 6, town, Phalanx, Trireme);
			City(egypt, "Pelusium", 4, new[] { CityWalls, Barracks }, Phalanx, Phalanx, Catapult);
			City(egypt, "Elephantine", 3, none, Phalanx);
			City(egypt, "Siwa", 1, town, Militia);
			builder.Wonder(WonderEnum.Pyramids, memphis);

			builder.Government(scythia, GovernmentTypeEnum.Despotism, 100);
			City(scythia, "Kamenka", 5, new[] { Barracks, Granary }, Phalanx, Cavalry, Cavalry, Settler);
			City(scythia, "Neapolis", 4, new[] { CityWalls }, Phalanx, Cavalry, Settler);
			City(scythia, "Tanais", 4, none, Militia, Cavalry);
			City(scythia, "Tyras", 3, none, Militia, Cavalry);
			City(scythia, "Phanagoria", 3, none, Militia, Cavalry);

			builder.Technologies(india, Mysticism, Literacy, Philosophy);
			builder.Government(india, GovernmentTypeEnum.Monarchy, 300);
			City(india, "Taxila", 6, city, Phalanx, Phalanx, Chariot);
			City(india, "Sagala", 6, capital, Phalanx, Chariot, Chariot, Catapult, Settler);
			City(india, "Hastinapura", 6, town, Phalanx, Settler);
			City(india, "Mathura", 5, town, Phalanx);
			City(india, "Multan", 4, none, Phalanx, Cavalry);
			City(india, "Pattala", 3, none, Militia);

			foreach (ScenarioNation nation in builder.Nations)
			{
				builder.Connect(nation.PlayerID, TerrainImprovementFlagsEnum.Road, 11);
				builder.Explore(nation.PlayerID, 5);
			}

			builder.War(persia, greece, egypt);
			builder.Peace(greece, egypt);
			builder.Peace(persia, india);
		}
	}
}
