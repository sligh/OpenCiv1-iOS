# Enhancements

Everything that isn't a part of the original game has a switch on the page *Enhancements*, on the start screen and at the end of a turn (*Settings*). All of them are off at first, and then the game is the original one.

| | |
|---|---|
| City list | All cities with their food, shields, trade, production and problems. A touch opens the city |
| Check before the turn ends | The turn doesn't end by itself if a city has a new problem: disorder now or in the next turn, hunger, not enough shields for its units, an enemy within two cells, no defender, or nothing useful to build. A problem that was there in the last turn doesn't stop the game again |
| Chance to win | Shown before an attack of the player, who can still cancel. Not with several people, because it would show the defenders of a city |
| Vibration | After battles and captured cities of the player, only on the iPhone |

## Rules for new ones

- Without the switch nothing changes, not even the random numbers. The test *same game with enhancements* plays the same game with and without them and compares the saved games byte by byte.
- The ones above only show something. An enhancement that changes the rules has to be stored with the game, so it can't change in the middle, and everybody in a multiplayer game has the same rules.
- `Assistant` runs on the game thread while the game waits for orders. The screens ask with `Request()` and read the result later.

## Code

| | |
|---|---|
| `src/Game/Enhancements/Enhancements.cs` | The list with the texts, and the setting in `Documents/Enhancements.json` |
| `src/Game/Enhancements/Assistant.cs` | The city list and the check of the turn |
| `src/Game/Enhancements/BattleOdds.cs` | The chance of an attack |
| `ios/Enhancements` | The pages |

## Next

1. Rules for each game, stored with it: build queue, house rules
2. Zoom on the map of the game
3. Backup of the saved games
4. Multiplayer: immediate notifications, reminders, teams, spectators
5. Automatic settlers, better computer players
6. Statistics, film of the whole game, campaign, challenge
7. Guide for beginners, VoiceOver
