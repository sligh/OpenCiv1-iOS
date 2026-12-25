using static OpenCiv1.ImprovementEnum;
using static OpenCiv1.TechnologyAdvanceEnum;
using static OpenCiv1.UnitTypeEnum;

namespace OpenCiv1.Scenarios
{
	public class NewWorldScenario : Scenario
	{
		private const int spain = 1, inca = 2, france = 3, aztecs = 4, portugal = 5, england = 6;

		public override string Name => "The New World";
		public override string Summary => "The Atlantic, 1500. Europe looks for new land, the Aztecs and Incas defend theirs.";
		public override string Description => "Four kingdoms on the crowded coast of Europe have ships that can cross the ocean. On the other side is a continent with room for a hundred cities, " +
			"and two empires that have never heard of them. Who settles there first, and are the Aztecs and Incas ready when the first sail appears?";
		public override int Turn => 300;
		public override IReadOnlyList<ScenarioNation> Nations { get; } = new ScenarioNation[]
		{
			new(1, "Isabella I", "Spanish", "Spanish", "Has already founded a colony in the Caribbean."),
			new(14, "Henry VII", "English", "English", "Safe on its island. Whoever wants to come needs ships."),
			new(5, "Manuel I", "Portuguese", "Portuguese", "Small, with the best ships and a harbor in Africa."),
			new(11, "Louis XII", "French", "French", "The strongest army of Europe, and the most people."),
			new(12, "Ahuitzotl", "Aztecs", "Aztec", "Large cities and brave warriors, but no horses, no iron and no ships. Learn quickly!"),
			new(10, "Huayna Capac", "Incas", "Incan", "A long empire in the mountains with good roads. The Europeans need some time to find it.")
		};
		public override (int First, int Second) Duel => (1, 14);

		protected override string Map => ScenarioMaps.Atlantic;
		protected override int Seed => 1492;

		private static readonly ImprovementEnum[] none = Array.Empty<ImprovementEnum>();
		private static readonly ImprovementEnum[] town = { Temple, Granary };
		private static readonly ImprovementEnum[] city = { Temple, Granary, MarketPlace, Library, CityWalls };
		private static readonly ImprovementEnum[] capital = { Temple, Granary, MarketPlace, Library, CityWalls, Barracks, Aqueduct, Cathedral };

		protected override void Build(ScenarioBuilder builder)
		{
			foreach (int playerID in new[] { spain, france, portugal, england })
			{
				builder.Technologies(playerID, Navigation, Gunpowder, Chivalry, Monarchy, Philosophy, TechnologyAdvanceEnum.University, Banking, BridgeBuilding);
			}

			foreach (int playerID in new[] { aztecs, inca })
			{
				builder.Technologies(playerID, CodeOfLaws, BronzeWorking, CeremonialBurial, Masonry, Pottery, Monarchy, Mathematics, Astronomy, Currency, Construction);
			}

			int City(int playerID, string name, int size, ImprovementEnum[] improvements, params UnitTypeEnum[] units) =>
				builder.City(playerID, name, ScenarioMaps.AtlanticPlaces[name], size, improvements, units);

			builder.Government(spain, GovernmentTypeEnum.Monarchy, 400);
			City(spain, "Toledo", 8, capital, Musketeers, Musketeers, Knights, Catapult, Settler);
			City(spain, "Seville", 7, city, Musketeers, Knights, Sail, Sail, Settler);
			City(spain, "Barcelona", 6, city, Musketeers, Sail);
			City(spain, "Burgos", 5, town, Musketeers);
			City(spain, "Valencia", 4, town, Phalanx);
			City(spain, "Santo Domingo", 2, none, Musketeers, Knights, Sail);

			builder.Technologies(portugal, Physics, Magnetism);
			builder.Government(portugal, GovernmentTypeEnum.Monarchy, 600);
			City(portugal, "Lisbon", 8, capital, Musketeers, Musketeers, Knights, Frigate, Settler);
			City(portugal, "Porto", 6, city, Musketeers, Sail, Settler);
			City(portugal, "Ceuta", 3, new[] { CityWalls, Barracks }, Musketeers, Musketeers);
			City(portugal, "Elmina", 3, new[] { MarketPlace }, Musketeers, Sail, Settler);

			builder.Technologies(england, Religion);
			builder.Government(england, GovernmentTypeEnum.Monarchy, 400);
			int london = City(england, "London", 9, capital, Musketeers, Musketeers, Knights, Sail, Sail, Settler);
			City(england, "York", 5, city, Musketeers, Catapult);
			City(england, "Bristol", 5, town, Musketeers, Sail, Settler);
			City(england, "Dublin", 4, town, Musketeers);
			builder.Wonder(WonderEnum.ShakespearesTheatre, london);

			builder.Technologies(france, Medicine);
			builder.Government(france, GovernmentTypeEnum.Monarchy, 500);
			int paris = City(france, "Paris", 10, capital, Musketeers, Musketeers, Knights, Knights, Catapult, Settler);
			City(france, "Lyon", 6, city, Musketeers, Knights);
			City(france, "Bordeaux", 6, city, Musketeers, Sail, Settler);
			City(france, "Brest", 4, town, Musketeers, Sail);
			City(france, "Marseille", 5, city, Musketeers, Sail);
			City(france, "Reims", 5, town, Musketeers, Catapult);
			builder.Wonder(WonderEnum.CopernicusObservatory, paris);

			builder.Government(aztecs, GovernmentTypeEnum.Monarchy, 700);
			int tenochtitlan = City(aztecs, "Tenochtitlan", 12, new[] { Temple, Granary, MarketPlace, Barracks, CityWalls, Aqueduct }, Phalanx, Phalanx, Phalanx, Catapult, Settler, Settler);
			City(aztecs, "Huaxyacac", 7, city, Phalanx, Phalanx, Settler);
			City(aztecs, "Tochpan", 6, town, Phalanx, Phalanx);
			City(aztecs, "Zacatula", 6, town, Phalanx, Settler);
			City(aztecs, "Xoconochco", 5, town, Phalanx);
			City(aztecs, "Chichen Itza", 5, new[] { Temple, Library }, Phalanx, Settler);
			builder.Wonder(WonderEnum.Pyramids, tenochtitlan);

			builder.Government(inca, GovernmentTypeEnum.Monarchy, 900);
			int cusco = City(inca, "Cusco", 9, new[] { Temple, Granary, MarketPlace, Barracks, CityWalls, Aqueduct }, Phalanx, Phalanx, Phalanx, Catapult, Settler);
			City(inca, "Quito", 7, city, Phalanx, Phalanx, Settler);
			City(inca, "Chan Chan", 7, city, Phalanx);
			City(inca, "Pachacamac", 6, town, Phalanx);
			City(inca, "Tumebamba", 5, town, Phalanx);
			City(inca, "Chucuito", 5, town, Phalanx, Settler);
			City(inca, "Samaipata", 3, new[] { CityWalls }, Phalanx, Phalanx);
			City(inca, "Copiapo", 3, none, Phalanx, Settler);
			builder.Wonder(WonderEnum.Colossus, cusco);

			foreach (ScenarioNation nation in builder.Nations)
			{
				builder.Connect(nation.PlayerID, TerrainImprovementFlagsEnum.Road, 7);
				builder.Explore(nation.PlayerID, 4);
			}

			builder.Peace(spain, portugal, england);
			builder.Peace(england, portugal);
			builder.War(france, england, spain);
			builder.Peace(france, portugal);
		}
	}
}
