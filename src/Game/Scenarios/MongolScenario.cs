using static OpenCiv1.ImprovementEnum;
using static OpenCiv1.TechnologyAdvanceEnum;
using static OpenCiv1.UnitTypeEnum;

namespace OpenCiv1.Scenarios
{
	public class MongolScenario : Scenario
	{
		private const int russia = 1, khwarezm = 2, empire = 3, delhi = 4, china = 5, mongols = 7;

		public override string Name => "The Mongol Storm";
		public override string Summary => "Asia and Europe, 1210. Genghis Khan rides against the rest of the world.";
		public override string Description => "The Mongols are united. They have few cities, but nobody has better horsemen. In the south lies China with its huge walled cities, in the west the rich Khwarezmian empire, " +
			"behind it the Russian princes and the Holy Roman Empire. China was divided at that time, here it's one country.";
		public override int Turn => 271;
		public override IReadOnlyList<ScenarioNation> Nations { get; } = new ScenarioNation[]
		{
			new(15, "Genghis Khan", "Mongols", "Mongol", "Many veteran knights and hardly any cities. Attack before the others have gunpowder! At war with China."),
			new(13, "Ningzong", "Chinese", "Chinese", "The largest cities and the best scholars, behind walls. At war with the Mongols."),
			new(2, "Muhammad II", "Khwarezm", "Khwarezm", "Rich cities on the Silk Road, in the middle of everything."),
			new(4, "Iltutmish", "Delhi", "Delhi", "Good land and a strong army, protected by mountains and desert."),
			new(9, "Vsevolod", "Russians", "Russian", "Wide forests and few people, between the steppe and the empire."),
			new(3, "Otto IV", "Germans", "German", "Far away from the Mongols, so there's time to prepare.")
		};

		protected override string Map => ScenarioMaps.Steppe;
		protected override int Seed => 1206;

		private static readonly ImprovementEnum[] camp = { Barracks };
		private static readonly ImprovementEnum[] town = { Temple, Granary };
		private static readonly ImprovementEnum[] city = { Temple, Granary, MarketPlace, CityWalls };
		private static readonly ImprovementEnum[] capital = { Temple, Granary, MarketPlace, CityWalls, Barracks, Library, Aqueduct };

		protected override void Build(ScenarioBuilder builder)
		{
			foreach (ScenarioNation nation in builder.Nations)
			{
				builder.Technologies(nation.PlayerID, CodeOfLaws, Mathematics, Masonry, IronWorking, Mapmaking, Trade, Feudalism, HorsebackRiding, TheWheel, Construction, Currency);
			}

			foreach (int playerID in new[] { khwarezm, empire, delhi, china })
			{
				builder.Technologies(playerID, Astronomy, Philosophy, Engineering, Chivalry);
			}

			int City(int playerID, string name, int size, ImprovementEnum[] improvements, params UnitTypeEnum[] units) =>
				builder.City(playerID, name, ScenarioMaps.SteppePlaces[name], size, improvements, units);

			void Riders(string name, params UnitTypeEnum[] units) => builder.Units(mongols, ScenarioMaps.SteppePlaces[name], true, units);

			builder.Technologies(mongols, Chivalry);
			builder.Government(mongols, GovernmentTypeEnum.Monarchy, 400);
			City(mongols, "Karakorum", 7, new[] { Barracks, Granary, Temple, MarketPlace, CityWalls }, Phalanx, Phalanx, Settler);
			Riders("Karakorum", Knights, Knights, Knights, Knights, Catapult, Catapult);
			City(mongols, "Avarga", 5, camp, Phalanx, Settler);
			Riders("Avarga", Knights, Knights, Knights, Catapult);
			City(mongols, "Kerulen", 4, camp, Phalanx);
			Riders("Kerulen", Knights, Knights, Knights, Catapult);
			City(mongols, "Chinqai", 3, camp, Phalanx);
			Riders("Chinqai", Knights, Cavalry);
			City(mongols, "Besh-Baliq", 4, town, Phalanx);
			Riders("Besh-Baliq", Knights, Knights, Cavalry);
			City(mongols, "Almaliq", 3, town, Phalanx);
			Riders("Almaliq", Knights, Cavalry);

			builder.Technologies(china, TechnologyAdvanceEnum.University, Banking);
			builder.Government(china, GovernmentTypeEnum.Monarchy, 800);
			int linan = City(china, "Linan", 11, capital, Phalanx, Phalanx, Legion, Catapult, Trireme, Settler);
			int zhongdu = City(china, "Zhongdu", 9, capital, Phalanx, Phalanx, Phalanx, Catapult, Knights);
			City(china, "Kaifeng", 10, city, Phalanx, Phalanx, Legion);
			City(china, "Jingzhao", 7, city, Phalanx, Phalanx);
			City(china, "Datong", 5, city, Phalanx, Phalanx, Catapult);
			City(china, "Chengdu", 7, city, Phalanx, Legion);
			City(china, "Ezhou", 6, town, Phalanx);
			City(china, "Guangzhou", 6, town, Phalanx, Trireme);
			City(china, "Quanzhou", 6, town, Phalanx, Trireme);
			City(china, "Yidu", 5, town, Phalanx);
			City(china, "Liaoyang", 4, new[] { Temple, CityWalls }, Phalanx, Cavalry);
			builder.Wonder(WonderEnum.GreatWall, zhongdu);
			builder.Wonder(WonderEnum.CopernicusObservatory, linan);

			builder.Technologies(khwarezm, TechnologyAdvanceEnum.University, Medicine);
			builder.Government(khwarezm, GovernmentTypeEnum.Monarchy, 900);
			City(khwarezm, "Gurganj", 8, capital, Phalanx, Phalanx, Knights, Catapult, Settler);
			int samarkand = City(khwarezm, "Samarkand", 8, city, Phalanx, Phalanx, Knights, Knights);
			City(khwarezm, "Otrar", 4, new[] { MarketPlace, CityWalls }, Phalanx, Cavalry);
			City(khwarezm, "Merv", 7, city, Phalanx, Cavalry);
			City(khwarezm, "Nishapur", 6, town, Phalanx);
			City(khwarezm, "Herat", 5, town, Phalanx, Cavalry);
			City(khwarezm, "Ghazni", 4, town, Phalanx, Knights);
			City(khwarezm, "Isfahan", 6, city, Phalanx);
			City(khwarezm, "Tabriz", 5, town, Phalanx, Cavalry);
			builder.Wonder(WonderEnum.GreatLibrary, samarkand);

			builder.Government(delhi, GovernmentTypeEnum.Monarchy, 500);
			City(delhi, "Delhi", 9, capital, Phalanx, Phalanx, Knights, Catapult, Settler);
			City(delhi, "Lahore", 6, city, Phalanx, Knights);
			City(delhi, "Multan", 5, city, Phalanx, Cavalry);
			City(delhi, "Ajmer", 5, town, Phalanx);
			City(delhi, "Varanasi", 7, town, Phalanx);
			City(delhi, "Lakhnauti", 6, town, Phalanx, Catapult);
			City(delhi, "Uch", 3, town, Phalanx);

			builder.Government(russia, GovernmentTypeEnum.Monarchy, 300);
			City(russia, "Vladimir", 7, capital, Phalanx, Phalanx, Knights, Settler);
			City(russia, "Novgorod", 6, city, Phalanx, Legion, Settler);
			City(russia, "Kiev", 7, city, Phalanx, Phalanx, Cavalry);
			City(russia, "Smolensk", 5, town, Phalanx);
			City(russia, "Ryazan", 4, new[] { Temple, CityWalls }, Phalanx, Cavalry);
			City(russia, "Chernigov", 5, town, Phalanx);
			City(russia, "Halych", 4, town, Phalanx, Legion);

			builder.Technologies(empire, Monarchy, Religion);
			builder.Government(empire, GovernmentTypeEnum.Monarchy, 400);
			City(empire, "Nuremberg", 7, capital, Phalanx, Phalanx, Knights, Knights, Settler);
			City(empire, "Vienna", 6, city, Phalanx, Knights);
			City(empire, "Prague", 6, city, Phalanx, Catapult);
			City(empire, "Magdeburg", 5, town, Phalanx, Knights);
			City(empire, "Milan", 7, city, Phalanx, Legion);
			int rome = City(empire, "Rome", 6, new[] { Temple, MarketPlace, Library, Cathedral }, Phalanx, Trireme);
			City(empire, "Breslau", 4, town, Phalanx, Settler);
			builder.Wonder(WonderEnum.MichelangelosChapel, rome);

			foreach (ScenarioNation nation in builder.Nations)
			{
				builder.Connect(nation.PlayerID, TerrainImprovementFlagsEnum.Road, 8);
				builder.Explore(nation.PlayerID, 6);
			}

			builder.War(mongols, china);
			builder.Peace(khwarezm, china);
			builder.Peace(russia, empire);
		}
	}
}
