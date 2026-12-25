using static OpenCiv1.ImprovementEnum;
using static OpenCiv1.UnitTypeEnum;

namespace OpenCiv1.Scenarios
{
	public class RomeScenario : Scenario
	{
		private const int rome = 1, carthage = 2, gaul = 3, egypt = 4, greece = 6, syria = 7;

		public override string Name => "Rome and Carthage";
		public override string Summary => "The Mediterranean, 260 BC. Two powers fight for Sicily and for the sea.";
		public override string Description => "Rome has united Italy, Carthage rules the sea and the coast of Africa, and both want Sicily. In the east the heirs of Alexander the Great watch each other: " +
			"the Greeks, the Ptolemies in Egypt and the Seleucids in Asia. The Gauls live in the north. Rome and Carthage are at war from the beginning.";
		public override int Turn => 187;
		public override IReadOnlyList<ScenarioNation> Nations { get; } = new ScenarioNation[]
		{
			new(1, "Regulus", "Romans", "Roman", "The strongest army and a compact country, but hardly any ships. At war with Carthage."),
			new(2, "Hamilcar", "Carthage", "Punic", "Rich, with a large fleet and cities all around the western sea. At war with Rome."),
			new(11, "Brennus", "Gauls", "Gallic", "Much good land and many warriors, but little knowledge."),
			new(4, "Ptolemy II", "Egyptians", "Egyptian", "The richest country with the best scholars. The Seleucids want its cities in the Levant."),
			new(6, "Antigonus", "Greeks", "Greek", "Small, educated, and in the middle of everything."),
			new(15, "Antiochus II", "Seleucids", "Seleucid", "A wide empire in Asia with a mobile army. At war with Egypt.")
		};

		protected override string Map => ScenarioMaps.Mediterranean;
		protected override int Seed => 264;

		private static readonly ImprovementEnum[] none = Array.Empty<ImprovementEnum>();
		private static readonly ImprovementEnum[] town = { Temple };
		private static readonly ImprovementEnum[] city = { Temple, Barracks, Granary, MarketPlace };
		private static readonly ImprovementEnum[] capital = { Temple, Barracks, Granary, MarketPlace, Library, CityWalls };

		protected override void Build(ScenarioBuilder builder)
		{
			TechnologyAdvanceEnum[] known = { TechnologyAdvanceEnum.CodeOfLaws, TechnologyAdvanceEnum.BronzeWorking, TechnologyAdvanceEnum.CeremonialBurial, TechnologyAdvanceEnum.Masonry,
				TechnologyAdvanceEnum.Pottery, TechnologyAdvanceEnum.HorsebackRiding, TechnologyAdvanceEnum.TheWheel, TechnologyAdvanceEnum.IronWorking };

			foreach (ScenarioNation nation in builder.Nations)
			{
				builder.Technologies(nation.PlayerID, known);

				if (nation.PlayerID != gaul)
				{
					builder.Technologies(nation.PlayerID, TechnologyAdvanceEnum.Currency, TechnologyAdvanceEnum.Writing, TechnologyAdvanceEnum.Mapmaking, TechnologyAdvanceEnum.Mathematics, TechnologyAdvanceEnum.Monarchy);
				}
			}

			int City(int playerID, string name, int size, ImprovementEnum[] improvements, params UnitTypeEnum[] units) =>
				builder.City(playerID, name, ScenarioMaps.MediterraneanPlaces[name], size, improvements, units);

			builder.Technologies(rome, TechnologyAdvanceEnum.TheRepublic, TechnologyAdvanceEnum.Construction);
			builder.Government(rome, GovernmentTypeEnum.Monarchy, 200);
			City(rome, "Rome", 8, capital, Legion, Phalanx, Legion, Legion, Catapult, Settler);
			City(rome, "Capua", 5, city, Phalanx, Legion, Legion);
			City(rome, "Tarentum", 4, town, Phalanx, Legion, Trireme);
			City(rome, "Ariminum", 4, town, Phalanx, Legion);
			City(rome, "Pisae", 3, town, Phalanx, Trireme);
			City(rome, "Brundisium", 3, none, Militia);
			// The landing on Sicily
			City(rome, "Syracuse", 5, new[] { Temple, CityWalls, MarketPlace }, Phalanx, Legion, Legion, Catapult);

			builder.Technologies(carthage, TechnologyAdvanceEnum.Trade, TechnologyAdvanceEnum.Astronomy);
			builder.Government(carthage, GovernmentTypeEnum.Monarchy, 600);
			int carthageID = City(carthage, "Carthage", 9, capital, Phalanx, Phalanx, Legion, Catapult, Trireme, Trireme, Settler);
			City(carthage, "Panormus", 4, new[] { Temple, CityWalls }, Phalanx, Legion, Trireme);
			City(carthage, "Lilybaeum", 3, new[] { CityWalls, Barracks }, Phalanx, Phalanx, Catapult, Trireme);
			City(carthage, "Caralis", 3, town, Phalanx, Trireme);
			City(carthage, "Aleria", 2, none, Militia);
			City(carthage, "Hippo Regius", 4, town, Phalanx, Cavalry);
			City(carthage, "Thapsus", 4, town, Phalanx);
			City(carthage, "Leptis Magna", 3, town, Phalanx, Cavalry);
			City(carthage, "Icosium", 2, none, Militia);
			City(carthage, "Tingis", 2, none, Phalanx);
			City(carthage, "Gades", 4, town, Phalanx, Trireme);
			City(carthage, "Ebusus", 1, none, Militia);
			builder.Wonder(WonderEnum.Lighthouse, carthageID);

			builder.Government(gaul, GovernmentTypeEnum.Despotism, 50);
			City(gaul, "Bibracte", 5, new[] { Barracks, Granary }, Phalanx, Legion, Legion, Cavalry, Settler);
			City(gaul, "Gergovia", 4, new[] { CityWalls }, Phalanx, Legion);
			City(gaul, "Lutetia", 4, none, Phalanx, Cavalry, Settler);
			City(gaul, "Lugdunum", 4, none, Phalanx, Legion);
			City(gaul, "Burdigala", 3, none, Militia, Cavalry);
			City(gaul, "Tolosa", 3, none, Militia, Legion);
			City(gaul, "Mediolanum", 4, none, Phalanx, Legion, Legion);
			City(gaul, "Vindobona", 2, none, Militia, Cavalry);

			builder.Technologies(egypt, TechnologyAdvanceEnum.Literacy, TechnologyAdvanceEnum.Astronomy, TechnologyAdvanceEnum.Mysticism, TechnologyAdvanceEnum.Philosophy);
			builder.Government(egypt, GovernmentTypeEnum.Monarchy, 500);
			int alexandria = City(egypt, "Alexandria", 9, capital, Phalanx, Phalanx, Catapult, Trireme, Trireme, Settler);
			int memphis = City(egypt, "Memphis", 7, city, Phalanx, Chariot);
			City(egypt, "Ptolemais", 5, town, Phalanx);
			City(egypt, "Pelusium", 3, new[] { CityWalls }, Phalanx);
			City(egypt, "Cyrene", 3, town, Phalanx);
			City(egypt, "Jerusalem", 4, new[] { Temple, CityWalls }, Phalanx, Chariot);
			City(egypt, "Tyre", 4, new[] { MarketPlace, CityWalls }, Phalanx, Trireme);
			City(egypt, "Salamis", 3, town, Phalanx);
			builder.Wonder(WonderEnum.Pyramids, memphis);
			builder.Wonder(WonderEnum.GreatLibrary, alexandria);

			builder.Technologies(greece, TechnologyAdvanceEnum.Literacy, TechnologyAdvanceEnum.Philosophy, TechnologyAdvanceEnum.Construction, TechnologyAdvanceEnum.Mysticism);
			builder.Government(greece, GovernmentTypeEnum.Monarchy, 250);
			City(greece, "Pella", 6, capital, Phalanx, Phalanx, Legion, Catapult, Settler);
			int athens = City(greece, "Athens", 7, new[] { Temple, Library, MarketPlace, CityWalls }, Phalanx, Phalanx, Trireme);
			City(greece, "Corinth", 4, town, Phalanx, Legion);
			City(greece, "Epidamnus", 3, none, Phalanx);
			City(greece, "Byzantium", 4, new[] { MarketPlace, CityWalls }, Phalanx, Trireme);
			City(greece, "Knossos", 3, town, Phalanx);
			builder.Wonder(WonderEnum.Oracle, athens);

			builder.Technologies(syria, TechnologyAdvanceEnum.Literacy, TechnologyAdvanceEnum.Trade);
			builder.Government(syria, GovernmentTypeEnum.Monarchy, 300);
			City(syria, "Antioch", 8, capital, Phalanx, Phalanx, Chariot, Catapult, Settler);
			City(syria, "Sardis", 4, city, Phalanx, Chariot);
			City(syria, "Ephesus", 4, town, Phalanx, Trireme);
			City(syria, "Tarsus", 3, town, Phalanx);
			City(syria, "Edessa", 4, town, Phalanx, Cavalry);
			City(syria, "Dura Europos", 3, none, Phalanx, Chariot);
			City(syria, "Nisibis", 3, none, Militia, Cavalry);
			City(syria, "Ancyra", 3, none, Phalanx, Cavalry);

			foreach (ScenarioNation nation in builder.Nations)
			{
				builder.Connect(nation.PlayerID, TerrainImprovementFlagsEnum.Road, 7);
				builder.Explore(nation.PlayerID, 5);
			}

			builder.War(rome, carthage, gaul);
			builder.War(egypt, syria);
			builder.Peace(rome, greece, egypt);
			builder.Peace(carthage, gaul, egypt, greece);
			builder.Peace(greece, egypt, syria);
		}
	}
}
