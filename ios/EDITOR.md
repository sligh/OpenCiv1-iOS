# Map and saved game editor

Open it with the *Map & Save Editor* card. All changes are made by the shared code in `src/Game/Editor`, which doesn't depend on the iPad, the screens are in `ios/Editor`.

## Features

### Files
- [x] List of maps, scenarios, saved games and the ones included in the app, with leader, year, turn and difficulty
- [x] New map: random, Earth or empty ocean, opens ready to paint
- [x] Duplicate, rename and delete maps and scenarios, delete saved games
- [x] Save to a slot of the game, as a scenario, or only the terrain as a map
- [x] A replaced or deleted saved game is copied to the backups first (the last 30), which can be opened again
- [x] Unsaved changes are kept when the app goes to the background, and offered again after a restart
- [x] Maps and scenarios can be compiled into the app, see [Scenarios/README.md](Scenarios/README.md)

### Map view
- [x] Drawn with the graphics of the game, continues over the left and right edge
- [x] One finger paints or moves the map, two fingers always move and zoom it, small map for the overview
- [x] Grid, city names, colors for continents, city sites and land owners
- [x] Details of the selected cell
- [x] Tools next to the map in landscape and below it in portrait
- [x] Undo and redo of the last 60 changes

### Maps
- [x] All 12 terrain types with brush (1 to 9 cells), line, box, fill and pick
- [x] Add and remove roads, railroads, irrigation, mines, fortresses and pollution
- [x] Generate a random map from land mass, temperature, climate, age and seed
- [x] Polar caps, mirror, shift, replace with ocean, land or Earth
- [x] Seed for the special resources and huts
- [x] Start positions for the 7 civilizations, the free ones are chosen automatically
- [x] Name and description
- [x] Play a new game on the map, and return to the editor after it

### Saved games
- [x] Everything from the map view and terrain tools, remove and restore huts
- [x] Units: add, delete, move, type, veteran, orders, moves left, home city
- [x] Cities: add, delete, rename, owner, size, food, shields, production, state, improvements, wonders, trade routes, garrison, reset workers
- [x] Civilizations: add, remove, choose the one you play, nation and names, money, government, taxes
- [x] Technologies with their requirements, research, future technologies
- [x] Diplomacy: contact, war, peace, embassies, revenge
- [x] Explored part of the map for each civilization
- [x] Game: turn and year, difficulty, options, seed, pollution, warming, turns of peace, all wonders
- [x] Rules of the units: name, strength, moves, cost, range, capacity, technologies
- [x] For all cities and units at once: finish production, fill food, end disorder, add improvements, veterans, restore moves
- [x] Save and play in one step

### Safety
- [x] A change which the game doesn't allow is refused with the reason, for example a ship on land
- [x] Check for problems before saving, and repair
- [x] Files are written completely before they replace the old ones
- [x] Continents, city sites, land owners and paths of the computer players are recalculated like the game does it

### Not included
- Spaceships, the palace picture, the replay and the hall of fame
- Rules other than the units (terrain, buildings, technologies): they are not stored in a saved game
- A size other than 80 × 50. Games of Civilization Expanded with a large world can be played, but not opened in the editor yet
- Loading a scenario directly from the start screen, this is planned for the third card. Until then open it in the editor and choose *Play*

## Limits of the game
128 cities, 127 units for each civilization, 8 civilizations including the barbarians, two nations to choose from for each of them.
