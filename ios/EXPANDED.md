# Civilization Expanded

A second game in the same app, with its own card on the start screen: Civilization as it is, with 16 more advances, 16 units, 12 buildings and 7 wonders, and games of three lengths. The ideas come from later strategy games like Freeciv. The numbers, texts and pictures are made for this game, nothing is copied.

## The original stays the original

The source is compiled twice. Without the symbol `EXPANDED` it's the original game, with it, it's Expanded. The app contains both as two assemblies (`ios/OpenCiv1.iOS.csproj` and `ios/Expanded/OpenCiv1.Expanded.csproj`), so they share no numbers, no state and no files:

- Everything new is inside `#if EXPANDED`, or behind a number in `Limits` that is a constant with the old value in the original.
- Two complete games played by the computer are compared to the last byte in the tests (`fingerprint`). The ones of the original are the same as before Expanded existed.
- Expanded keeps its saved games, maps, scenarios, plans, settings, statistics and online games in `Documents/Expanded`. Only the pictures and sounds of the original game files are shared.
- A saved game of the original can be continued in Expanded, under *Scenarios & Saves*. It's copied. The other direction isn't possible, and the original refuses the files of Expanded with a message, also in online games and backups.

## Rules

- The advances of the original keep their places and what they need. The new ones are branches beside them.
- Battles are the ones of the original: one roll decides.
- A new game has 325, 650 or 975 turns, chosen on the start screen. Standard is as long as the original. In short games research is cheaper and in long ones more expensive, each turn covers more or fewer years.
- Computer players research, build and use everything here. In 16 test games, half of the players with the additions and half without, both sides had 8 wins and almost the same points. The additions give more ways to play and no way that always wins.
- The scenarios give each nation the new advances that fit its knowledge and the year.
- Two details that look like mistakes in the code this project is based on are different: Women's Suffrage makes people less unhappy about units abroad, and the Great Library gives advances its owner doesn't have.

## Advances

| Advance | Needs | Gives |
| --- | --- | --- |
| Warrior Code | nothing | Archers |
| Seafaring | Pottery, MapMaking | Explorer, Harbour |
| Sanitation | Engineering, Medicine | Sewer System |
| Economics | Banking, University | Stock Exchange |
| Leadership | Chivalry, Gunpowder | Dragoons |
| Refrigeration | Sanitation, Electricity | Supermarket |
| Tactics | Conscription, Leadership | Alpine Troops |
| Espionage | Communism, Democracy | Spy |
| Amphibious Warfare | Navigation, Tactics | Marines |
| Radio | Flight, Electricity | Airport |
| Guerilla Warfare | Communism, Tactics | Partisans |
| Machine Tools | Steel, Tactics | Field Gun |
| Combined Arms | Automobile, Advanced Flight | Paratroopers, Helicopter |
| Miniaturization | Machine Tools, Electronics | Offshore Platform |
| Stealth | SuperConductor, Advanced Flight | Stealth Fighter, Stealth Bomber |
| Environmentalism | Recycling, Space Flight | Solar Plant |

## Units

| Unit | Needs | Attack | Defense | Moves | Cost | |
| --- | --- | --- | --- | --- | --- | --- |
| Archers | Warrior Code | 3 | 2 | 1 | 30 | The first unit that is good at attack and at defense. |
| Pikemen | Feudalism | 1 | 2 | 1 | 20 | Defend with double strength against Cavalry, Chariots, Knights and Dragoons. |
| Explorer | Seafaring | 0 | 1 | 1 | 30 | Crosses any terrain as if it were a road and walks past foreign units. Cannot attack or enter foreign cities, and costs nothing to support. |
| Dragoons | Leadership | 5 | 2 | 2 | 50 | A mounted unit for the time between the Knights and the Armor. |
| Engineers | Explosives | 0 | 2 | 2 | 40 | Work twice as fast as Settlers and move faster. They cannot found a city. |
| Destroyer | Electricity | 4 | 4 | 6 | 60 | Fast and cheap. It is good against transports and sees submarines from two fields away. |
| Alpine Troops | Tactics | 5 | 5 | 1 | 50 | Cross any terrain as if it were a road. Strong in attack and defense. |
| Spy | Espionage | 0 | 0 | 3 | 30 | Does everything a Diplomat can do, but is faster, and comes home from every second mission. |
| Marines | Amphibious Warfare | 8 | 5 | 1 | 60 | The only land unit that can attack from a ship. |
| Partisans | Guerilla Warfare | 4 | 4 | 1 | 50 | Appear for free around a city that you lose, if it has a size of three or more. They walk past foreign units. |
| Field Gun | Machine Tools | 10 | 1 | 1 | 50 | Attacks almost as strong as the Artillery, and is nearly helpless when it is attacked itself. |
| Paratroopers | Combined Arms | 6 | 4 | 1 | 60 | Can jump from a city to a free field up to 10 fields away: choose Go to, and then the field. |
| Helicopter | Combined Arms | 10 | 3 | 6 | 100 | Flies over land and sea, and is the only aircraft that can take a city. It has to land in every second turn. |
| Cruise Missile | Rocketry | 18 | 0 | 12 | 60 | Attacks once with great strength and is used up. City Walls do not help against it. |
| Stealth Fighter | Stealth | 8 | 4 | 14 | 80 | Replaces the Fighter. Flies further and fights twice as well. |
| Stealth Bomber | Stealth | 18 | 5 | 12 | 160 | Replaces the Bomber. Flies further and hits harder, and City Walls do not help against it. |

## Buildings

| Building | Needs | Cost | Upkeep | |
| --- | --- | --- | --- | --- |
| Harbour | Seafaring | 60 | 1 | Every ocean field that the city works gives one more food. Only a city at the coast can build it. |
| Coastal Defense | Gunpowder | 80 | 1 | Doubles the strength of all defenders in the city against attacks from ships. Only a city at the coast can build it. |
| Sewer System | Sanitation | 120 | 2 | A city needs it to grow beyond a size of 16. Needs an Aqueduct. |
| Stock Exchange | Economics | 160 | 3 | Increases the taxes and the luxury of the city by 50%. Needs a Bank. |
| Supermarket | Refrigeration | 120 | 3 | Every irrigated field that the city works gives one more food. |
| Police Station | Communism | 80 | 2 | In a Republic or a Democracy each unit away from home makes one citizen less unhappy. |
| Superhighways | Automobile | 160 | 3 | Fields with roads that the city works give 50% more trade. |
| Airport | Radio | 160 | 3 | New aircraft of the city are veterans. Once in a turn a land unit can fly from here to another city with an Airport: choose Go to, and then the other city. |
| SAM Battery | Rocketry | 100 | 2 | Doubles the strength of all defenders in the city against attacks from the air, except nuclear weapons. |
| Research Lab | Computers | 160 | 3 | Increases the science of the city by 50%. Needs a University. |
| Offshore Platform | Miniaturization | 160 | 3 | Every ocean field that the city works gives one more shield. Only a city at the coast can build it. |
| Solar Plant | Environmentalism | 320 | 4 | Increases the effect of a Factory by half like other power plants, but the city pollutes much less. Needs a Factory. |

## Wonders

| Wonder | Needs | Cost | |
| --- | --- | --- | --- |
| Marco Polo's Embassy | Trade | 300 | Its owner has an embassy with every civilization. Ends with Communism. |
| Sun Tzu's War Academy | Feudalism | 300 | All new land units of its owner are veterans, without any Barracks. |
| King Richard's Crusade | Engineering | 300 | In its city every worked field that gives shields gives one more. Ends with Robotics. |
| Leonardo's Workshop | Invention | 400 | In each turn one outdated unit of its owner becomes a modern one. Ends with the Automobile. |
| A.Smith's Trading Co. | Economics | 400 | Pays for all buildings of its owner that cost one coin in each turn. |
| Eiffel Tower | Steam Engine | 300 | The other leaders like its owner better. They forget old quarrels and ask for less. |
| Statue of Liberty | Democracy | 400 | Its owner can choose any government, even one that isn't discovered yet, and change it without anarchy. |

## Building and testing

The app always contains both games. The tests run for one of them, `-p:Expanded=true` chooses Expanded:

    cd tests/Editor
    dotnet build -c Release -p:Expanded=true

The pictures are drawn by `tools/expanded_art.py` and packed into `src/Resources/ExpandedArt.bin`.
