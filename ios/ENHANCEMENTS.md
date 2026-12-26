# Enhancements

Everything that isn't a part of the original game has a switch on the page *Enhancements*, on the start screen and at the end of a turn (*Settings*). All of them are off at first, and then the game is the original one.

| | |
|---|---|
| Map to zoom | The whole known world, moved with one finger and zoomed with two, while the game waits for orders. A touch does the same as on the original map, holding a cell beside the unit moves it there. Everything else, like battles, the moves of the others and the pages of the game, is still in the original picture |
| City list | All cities with their food, shields, trade, production and problems. A touch opens the city |
| Check before the turn ends | The turn doesn't end by itself if a city has a new problem: disorder now or in the next turn, hunger, not enough shields for its units, an enemy within two cells, no defender, or nothing useful to build. A problem that was there in the last turn doesn't stop the game again |
| Build queue | What a city builds next, one after the other, on a page of the city list. The city screen doesn't open while there is something left in the queue. Items that can't be built any more are skipped with a message |
| Chance to win | Shown before an attack of the player, who can still cancel. Not with several people, because it would show the defenders of a city |
| Vibration | After battles and captured cities of the player, only on the iPhone |

## House rules

These change the rules, so they are chosen before a game starts, on the same page or when a multiplayer game is created. They are stored with the game and stay the same until it ends. They also count for scenarios.

| | |
|---|---|
| Nuclear weapons | Nobody can build the Manhattan Project or nuclear weapons. Nuclear plants are still possible |
| End of the game | After 50 to 400 turns. With several people the strongest civilization wins, alone the score counts and you can play on |
| Peaceful start | No attacks between civilizations for 20 to 100 turns, also no theft, sabotage or revolts, and no barbarian landings. Barbarians from villages can still attack |

The rules and the build queues are written after the end of the original saved game (`SaveExtension`), where the original doesn't read any more. Without them the file is the same as before. A multiplayer game with house rules has another file ID, so older versions of the app refuse it instead of playing without the rules.

## Rules for new ones

- Without the switch nothing changes, not even the random numbers. The test *same game with enhancements* plays the same game with and without them and compares the saved games byte by byte. The test *fingerprint* prints a hash of two games, and can be copied to an older version of the source to compare it: with everything off, the games are the same as before the first enhancement.
- The ones above only show something. An enhancement that changes the rules has to be stored with the game, so it can't change in the middle, and everybody in a multiplayer game has the same rules.
- `Assistant` runs on the game thread while the game waits for orders. The screens ask with `Request()` and read the result later.

## Code

| | |
|---|---|
| `src/Game/Enhancements/Enhancements.cs` | The list with the texts, and the setting in `Documents/Enhancements.json` |
| `src/Game/Enhancements/Assistant.cs` | The city list and the check of the turn |
| `src/Game/Enhancements/BattleOdds.cs` | The chance of an attack |
| `src/Game/Enhancements/BuildQueue.cs`, `GameRules.cs` | The queues and the house rules |
| `src/Game/Enhancements/SaveExtension.cs` | The part of a saved game the original doesn't have |
| `src/Game/Enhancements/WorldMap.cs` | Draws the known world with the functions of the game on a screen of its own, and gives touches to the game as clicks |
| `ios/Enhancements` | The pages |

## Next

1. Backup of the saved games
2. Multiplayer: immediate notifications, reminders, teams, spectators
3. Automatic settlers, better computer players
4. Statistics, film of the whole game, campaign, challenge
5. Guide for beginners, VoiceOver
