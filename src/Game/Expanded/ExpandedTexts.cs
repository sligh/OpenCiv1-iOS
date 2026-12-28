#if EXPANDED
namespace OpenCiv1
{
	/// <summary>
	/// The encyclopedia of the things the original doesn't have. For each one a page about its history and one about the game
	/// </summary>
	public static class ExpandedTexts
	{
		private static readonly Dictionary<string, (string History, string Rules)> advances = new(StringComparer.OrdinalIgnoreCase)
		{
			["Warrior Code"] = ("The first soldiers were farmers with a spear. When a few men trained for nothing but war, they needed rules: whom to follow, when to stand, and what a warrior owes to his people. From these rules grew the first real armies, and with them the men who had time to master the bow.", ""),
			["Seafaring"] = ("Drawing a coast on a map is one thing, living from the sea is another. Seafarers learned to read the stars, the currents and the flight of birds. Harbours grew where rivers meet the ocean, fish fed whole cities, and curious men went ashore in lands nobody had described.", ""),
			["Sanitation"] = ("For thousands of years great cities lived with their own waste, and died of it. In the 19th century doctors proved that cholera came with dirty water. Engineers answered with sewers under every street. No medicine has saved more lives.", ""),
			["Economics"] = ("Why is water cheap and a diamond expensive? Scholars began to study trade as others studied the stars, and found laws in it: supply and demand, the division of labour, the use of competition. Whoever understood them could turn savings into factories.", ""),
			["Leadership"] = ("Gunpowder ended the age of the single hero. A battle was now won by the officer who kept hundreds of men and horses together under fire. Military schools began to teach what had been a matter of birth, and light riders with guns replaced the armoured knight.", ""),
			["Refrigeration"] = ("Cold was once a gift of winter, cut from lakes and stored in cellars. Machines that make cold changed what people eat. Meat could cross an ocean, milk could wait a week, and a field far away from the city was suddenly worth the work of a second harvest.", ""),
			["Tactics"] = ("When every soldier carries a rifle, a closed line is a target. Armies learned to spread out, to use the ground, and to let small groups decide for themselves. Special troops trained for the places where others could not even walk.", ""),
			["Espionage"] = ("Rulers have always paid for secrets. In the 20th century it became an office with a budget. Agents with false names, hidden cameras and broken codes did what an ambassador never could, and their governments knew nothing about them.", ""),
			["Amphibious Warfare"] = ("To land on a defended beach is one of the hardest things in war. Everything has to come from the ship: men, guns, water. It needs special boats, a precise plan and soldiers who can fight from the first step out of the surf.", ""),
			["Radio"] = ("In 1901 three short clicks crossed the Atlantic without a wire. Soon ships called for help, and music came out of a box in the living room. In the air radio did even more: a pilot could find a runway in the fog, and a hundred aircraft could share one sky.", ""),
			["Guerilla Warfare"] = ("The word means little war. Who is too weak for an open battle fights at night, in the forest, and disappears among the people. An army can take a city in a week and still not own the land around it after ten years.", ""),
			["Machine Tools"] = ("A machine can only be as exact as the tool that made it. Lathes and milling machines that cut steel to a hundredth of a millimetre made parts that fit without a file. Guns became longer, stronger and more precise, and so did everything else.", ""),
			["Combined Arms"] = ("Tanks alone get stuck, infantry alone is slow, and aircraft cannot hold a hill. Together they are more than their sum. Troops fell from the sky behind the front, and machines that need no runway carried them out again.", ""),
			["Miniaturization"] = ("The first computers filled a hall. When a transistor became smaller than a grain of dust, a better one fitted on a fingernail. Control systems could now be sent where no man can work, to the bottom of the sea for example.", ""),
			["Stealth"] = ("Radar sees what sends its waves back. An aircraft with the right angles and the right skin sends back almost nothing, and on the screen a bomber becomes a small bird. It costs more than its weight in gold.", ""),
			["Environmentalism"] = ("The first picture of the whole Earth from space showed a small blue ball without borders. It made many people think about what they do to it. Clean air became a political goal, and power from the sun more than a dream.", ""),
		};

		private static readonly Dictionary<string, (string History, string Rules)> buildings = new(StringComparer.OrdinalIgnoreCase)
		{
			["Harbour"] = ("Walls against the waves, places to unload, and a market where the fish is still fresh: a good harbour made the difference between a village on the shore and a rich city.", "Every ocean field that the city works gives one more food. Only a city at the coast can build it."),
			["Coastal Defense"] = ("As long as ships carried guns, ports had to carry bigger ones. Batteries behind thick walls kept enemy fleets away from the docks.", "Doubles the strength of all defenders in the city against attacks from ships. Only a city at the coast can build it."),
			["Sewer System"] = ("Nobody sees it and nobody wants to talk about it, but without its sewers no city could hold a million people for a single summer.", "A city needs it to grow beyond a size of 16. Needs an Aqueduct."),
			["Stock Exchange"] = ("People who never met put their money together for a ship, a railway or a mine. The place where they trade their shares can make a city rich, and sometimes poor in a day.", "Increases the taxes and the luxury of the city by 50%. Needs a Bank."),
			["Supermarket"] = ("Take what you want and pay at the door. With cold rooms and trucks the harvest of the whole country is on one shelf.", "Every irrigated field that the city works gives one more food."),
			["Police Station"] = ("When sons and daughters fight far away, people get restless. A visible and fair police keeps a protest from turning into a riot.", "In a Republic or a Democracy each unit away from home makes one citizen less unhappy."),
			["Superhighways"] = ("Several lanes in each direction, and not a single crossing. Goods that took a day now take an hour.", "Fields with roads that the city works give 50% more trade."),
			["Airport"] = ("What began as a meadow with a flag became a city of its own, with runways, hangars and a tower that never sleeps.", "New aircraft of the city are veterans. Once in a turn a land unit can fly from here to another city with an Airport: choose Go to, and then the other city."),
			["SAM Battery"] = ("Surface to air missiles find a bomber by its echo or its heat, long before anybody in the city hears it.", "Doubles the strength of all defenders in the city against attacks from the air, except nuclear weapons."),
			["Research Lab"] = ("The lonely genius became rare. Modern science needs teams, expensive machines and a building where the light stays on at night.", "Increases the science of the city by 50%. Needs a University."),
			["Offshore Platform"] = ("On steel legs in the open sea, men drill for the oil and gas below the ground of the ocean.", "Every ocean field that the city works gives one more shield. Only a city at the coast can build it."),
			["Solar Plant"] = ("Thousands of mirrors or cells turn the light of the sun into power. There is no smoke, no waste and no bill for the fuel.", "Increases the effect of a Factory by half like other power plants, but the city pollutes much less. Needs a Factory."),
			["Marco Polo's Embassy"] = ("In 1271 a merchant's son from Venice set out for China. He came back 24 years later and told of paper money, black stones that burn, and cities larger than any in Europe. Hardly anybody believed him, but everybody read his book.", "Its owner has an embassy with every civilization. The effect ends with Communism."),
			["Sun Tzu's War Academy"] = ("Know your enemy and know yourself, wrote the Chinese general Sun Tzu 2500 years ago, and you need not fear a hundred battles. Officers still study his thirteen short chapters.", "All new land units of its owner are veterans, without any Barracks."),
			["King Richard's Crusade"] = ("Richard of England spent six months of his ten years as a king in his own country. For his crusade he sold offices, land and rights. A whole kingdom worked for one goal.", "In its city every worked field that gives shields gives one more. The effect ends with Robotics."),
			["Leonardo's Workshop"] = ("Leonardo da Vinci painted, cut up bodies and drew machines nobody could build yet. In his workshop an old thing never stayed the way it was.", "In each turn one outdated unit of its owner becomes a modern one. The effect ends with the Automobile."),
			["A.Smith's Trading Co."] = ("In 1776 the Scottish professor Adam Smith described how everybody who looks after his own business also serves the others, as if led by an invisible hand. Merchants liked to hear that.", "Pays for all buildings of its owner that cost one coin in each turn."),
			["Eiffel Tower"] = ("Artists protested against the useless iron tower that was built for the world's fair of 1889. It was meant to stand for 20 years. Today nobody can think of Paris without it.", "The other leaders like its owner better. They forget old quarrels and ask for less."),
			["Statue of Liberty"] = ("A present from the French people for the 100th birthday of the United States. For millions who came by ship she was the first thing they saw of their new home.", "Its owner can choose any government, even one that isn't discovered yet, and change it without anarchy."),
		};

		private static readonly Dictionary<string, (string History, string Rules)> units = new(StringComparer.OrdinalIgnoreCase)
		{
			["Archers"] = ("A bow hits before the enemy can strike. It took years to train a good archer, so rulers held contests and forbade other games on Sundays.", "The first unit that is good at attack and at defense."),
			["Pikemen"] = ("A wall of spears five metres long is something no horse will run into. With it the farmers of Switzerland beat the knights of Burgundy.", "Defend with double strength against Cavalry, Chariots, Knights and Dragoons."),
			["Explorer"] = ("A few brave people with little luggage went where the map was still white. Many never came back, but the names they gave to rivers and mountains did.", "Crosses any terrain as if it were a road and walks past foreign units. Cannot attack or enter foreign cities, and costs nothing to support."),
			["Dragoons"] = ("They rode to the battle, and fought with guns. That made them faster than the infantry and more dangerous than the old knights.", "A mounted unit for the time between the Knights and the Armor."),
			["Engineers"] = ("Bridges, tunnels, railways: with explosives and heavy machines a few experts do in weeks what an army of farmers could not do in years.", "Work twice as fast as Settlers and move faster. They cannot found a city."),
			["Destroyer"] = ("Built to protect large ships from small torpedo boats, it became the hunter of the submarines, fast and cheap enough for a whole fleet.", "Fast and cheap. It is good against transports and sees submarines from two fields away."),
			["Alpine Troops"] = ("They ski, climb and carry their guns over passes that others only know from postcards.", "Cross any terrain as if it were a road. Strong in attack and defense."),
			["Spy"] = ("The good ones are in no history book. They came with a suitcase and a wrong name, and nobody noticed when they left.", "Does everything a Diplomat can do, but is faster, and comes home from every second mission."),
			["Marines"] = ("Soldiers of the sea. They are trained to go straight from the boat into the battle.", "The only land unit that can attack from a ship."),
			["Partisans"] = ("By day they are farmers and teachers. At night a bridge blows up.", "Appear for free around a city that you lose, if it has a size of three or more. They walk past foreign units."),
			["Field Gun"] = ("A steel barrel, a brake against the recoil and a new shell every four seconds. In the First World War such guns decided more than courage did.", "Attacks almost as strong as the Artillery, and is nearly helpless when it is attacked itself."),
			["Paratroopers"] = ("They jump out of a flying aircraft at night, land in the middle of the enemy, and hope that the others will come soon.", "Can jump from a city to a free field up to 10 fields away: choose Go to, and then the field."),
			["Helicopter"] = ("It can stand still in the air and land on a roof. Leonardo da Vinci drew one, and 450 years later it flew.", "Flies over land and sea, and is the only aircraft that can take a city. It has to land in every second turn."),
			["Cruise Missile"] = ("A small aircraft without a pilot. It flies low, follows the ground and does not come back.", "Attacks once with great strength and is used up. City Walls do not help against it."),
			["Stealth Fighter"] = ("It looks like nothing that should be able to fly, and without its computers it could not.", "Replaces the Fighter. Flies further and fights twice as well."),
			["Stealth Bomber"] = ("A flying wing with the echo of a pigeon. A single one costs as much as a fleet of ships.", "Replaces the Bomber. Flies further and hits harder, and City Walls do not help against it."),
		};

		/// <param name="section">The name of the original text file</param>
		/// <param name="key">Like in the original: a star, the name, and a 2 for the page with the rules</param>
		/// <returns>The text, or null if the original has it</returns>
		public static string? Find(string section, string key)
		{
			string name = key.TrimStart('*');

			switch (section.ToUpperInvariant())
			{
				case "BLURB0":
					return Find(advances, name);

				case "BLURB1":
					return Find(buildings, name);

				case "BLURB2":
					return Find(units, name);

				case "PRODUCE":
					// The advisors explain the choice
					return (units.TryGetValue(name, out (string History, string Rules) texts) || buildings.TryGetValue(name, out texts)) ? texts.Rules : null;

				default:
					return null;
			}
		}

		private static string? Find(Dictionary<string, (string History, string Rules)> items, string name)
		{
			if (items.TryGetValue(name, out (string History, string Rules) texts))
				return texts.History;

			return (name.EndsWith('2') && items.TryGetValue(name[..^1], out texts)) ? texts.Rules : null;
		}
	}
}
#endif
