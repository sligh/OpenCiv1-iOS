# Enhancements

Everything that isn't a part of the original game has a switch on the page *Enhancements*, on the start screen and at the end of a turn (*Settings*). All of them are off at first, and then the game is the original one.

| | |
|---|---|
| Guide for beginners | Tips in the first 80 turns of a new game. Each follows from the situation, like a city without a defender, and 'Got it' hides it for good. Switching the guide on again starts from the beginning |
| Map to zoom | The whole known world, moved with one finger and zoomed with two, while the game waits for orders. A touch does the same as on the original map, holding a cell beside the unit moves it there. Everything else, like battles, the moves of the others and the pages of the game, is still in the original picture |
| City list | All cities with their food, shields, trade, production and problems. A touch opens the city |
| Check before the turn ends | The turn doesn't end by itself if a city has a new problem: disorder now or in the next turn, hunger, not enough shields for its units, an enemy within two cells, no defender, or nothing useful to build. A problem that was there in the last turn doesn't stop the game again |
| Build queue | What a city builds next, one after the other, on a page of the city list or with 'Queue' in the city screen. The city screen doesn't open while there is something left in the queue. Items that can't be built any more are skipped with a message |
| Automatic settlers | With the order 'Auto' settlers clean, irrigate, mine and build roads on the fields of the cities, the best gain for the time first. They give the same orders as a player, never change the kind of the terrain, and stay away from visible enemies. The game asks again if an enemy is near or nothing is left to do. A touch on the unit takes over |
| Chance to win | Shown before an attack of the player, who can still cancel. Not with several people, because it would show the defenders of a city |
| Vibration | After battles and captured cities of the player, only on the iPhone |
| Campaign and weekly challenge | The eight scenarios one after the other, each with a goal in a limited time and three medals. A medal opens the next one, and the scenarios can still be played freely. The challenge of the week follows from the date alone: the same scenario, nation and difficulty for everybody, so points can be compared without a server. The goal is stored with the game, and the button 'Goal' shows how far it is |
| Film of a game | The records which the original keeps for its replay become a film of the map: territories, cities, wars and wonders, with a slider and as an animated GIF to share. Saved games only show what the player knows. When a game ends, a film of the whole world is kept with the statistics |
| Reminder of your turn | When an online game waits a day for the player, or before the time limit of the game is over, the device shows a notification |
| Text size of the device | The start screen, the menus and all pages around the game follow the text size of iOS, up to twice as large. The editor and the plan of the advances keep their own zoom |
| Readable messages | Messages, questions and the newspaper also appear in large letters over the lower part of the picture, with buttons for the choices. VoiceOver reads them aloud. The original dialog stays and works as before |
| Statistics of all games | Every game the player finishes alone, with its result, rating, cities, wonders and advances, in `Documents/Statistics.json` |

## Backup

On the page of the enhancements the player chooses a folder, for example in iCloud Drive. When they leave the app and something has changed, everything they have made is written there as a ZIP file: saved games, hall of fame, maps, scenarios, plans, settings and the access to online games. The newest ten of each device are kept, other files in the folder are never touched. The files of the original game and the password of the server are never included. 'Send a backup' makes the same file for another device. Restoring is only possible while no game runs, keeps what was there before in `Documents/Backups`, and doesn't replace online games that are still on the device.

## House rules

These change the rules, so they are chosen before a game starts, on the same page or when a multiplayer game is created. They are stored with the game and stay the same until it ends. They also count for scenarios.

| | |
|---|---|
| Nuclear weapons | Nobody can build the Manhattan Project or nuclear weapons. Nuclear plants are still possible |
| End of the game | After 50 to 400 turns. With several people the strongest civilization wins, alone the score counts and you can play on |
| Peaceful start | No attacks between civilizations for 20 to 100 turns, also no theft, sabotage or revolts, and no barbarian landings. Barbarians from villages can still attack |
| Computer players | 'Stronger' ones keep defenders where enemies are near, gather an army in a port, sail with full ships and attack a city together. They know nothing more and get nothing for free. `tests/README.md` has the results against the original ones |
| Teams | Only with several people: all of them together against the computer, or two teams in the order of the players. Allies can't attack each other, begin with peace and embassies, learn at the beginning of each turn what the others see, and win together. If somebody leaves, the computer leads an ally |

The rules, the build queues and the automatic settlers are written after the end of the original saved game (`SaveExtension`), where the original doesn't read any more. Without them the file is the same as before. A multiplayer game with house rules or teams has another file ID, so older versions of the app refuse it instead of playing without the rules.

## Online games

These need the current version of the server (`server/README.md`). With an older one the app doesn't show them.

- Time for a turn: from one day to one week, chosen for a new game. When it is over, nothing happens by itself, but each of the others can let the computer play that one turn. It builds and defends, but attacks nobody, and doesn't change taxes or the government. The player who was late continues with the next turn.
- Watching: the player who created the game makes a longer code for people who only watch. They choose whose eyes they see the world with, and get the moves live and the new world after each turn. The server only lets them read. The code can be removed at any time.

## Rules for new ones

- Without the switch nothing changes, not even the random numbers. The test *same game with enhancements* plays the same game with and without them and compares the saved games byte by byte. The test *fingerprint* prints a hash of two games, and can be copied to an older version of the source to compare it: with everything off, the games are the same as before the first enhancement.
- The ones above only show something. An enhancement that changes the rules has to be stored with the game, so it can't change in the middle, and everybody in a multiplayer game has the same rules.
- `Assistant` runs on the game thread while the game waits for orders. The screens ask with `Request()` and read the result later.

## Code

| | |
|---|---|
| `src/Game/Enhancements/Enhancements.cs` | The list with the texts, and the setting in `Documents/Enhancements.json` |
| `src/Game/Enhancements/Assistant.cs` | The city list and the check of the turn |
| `src/Game/Enhancements/AutoSettlers.cs` | Which work the settlers choose |
| `src/Game/Enhancements/Missions.cs` | Goals, medals and the challenge of the week |
| `src/Game/Enhancements/MapFilm.cs`, `GifWriter.cs`, `ios/Enhancements/FilmPlayer.cs` | The film of a game |
| `src/Game/Enhancements/Guide.cs` | The tips and when they appear |
| `src/Game/Enhancements/BattleOdds.cs` | The chance of an attack |
| `src/Game/Enhancements/BuildQueue.cs`, `GameRules.cs` | The queues and the house rules |
| `src/Game/Enhancements/SmartOpponents.cs` | The plans and moves of the stronger computer players |
| `src/Game/Enhancements/SaveExtension.cs` | The part of a saved game the original doesn't have |
| `src/Game/Enhancements/WorldMap.cs` | Draws the known world with the functions of the game on a screen of its own, and gives touches to the game as clicks |
| `src/Game/Enhancements/GameBackup.cs`, `AutoBackup.cs`, `ios/BackupFolder.cs` | What is in a backup, when and where it's written, and the access to the folder on iOS |
| `src/Game/Enhancements/GameStatistics.cs` | The finished games |
| `ios/Enhancements` | The pages |

## Next

1. Immediate notifications for online games
2. The city screen and the reports for VoiceOver
