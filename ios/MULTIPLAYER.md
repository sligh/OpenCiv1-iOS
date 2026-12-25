# Multiplayer

2 to 7 people play one game, the computer plays the other civilizations. Everybody has an own turn, one after the other.

**On this iPad**: a black screen asks to pass the iPad on before each turn. The game is saved all the time, quit in the game menu to continue later.

**Online**: one player creates the game and gives the code and the password to the others. The devices remember the password for the next game. When everybody has joined, the host starts the game. Players can be in the same room or far away, and a game can take days. While the others play you can look around in the world as it was at the end of your turn. Without a connection the finished turn stays on the iPad, and is sent later.

- A turn only ends with 'End turn', also when no unit has moves left. An online game then goes to the next player and closes.
- What happened while you were away is reported at the start of your turn: attacks, captured cities, wonders, treaties. Computer leaders who want to talk wait until then.
- 'Offers' (key K) proposes peace, embassies, or a trade of technologies and gold to another person. The answer comes with their next turn.
- The host can replace a missing player with the computer, after a week the others can do it too. Whoever leaves can't come back.
- iOS shows a notification when it's your turn. The app asks the server in the background, iOS decides how often. It can take hours, and doesn't work after the app was closed in the app switcher.
- Everybody needs the app and the original game files.

## Code

| | |
|---|---|
| `src/Game/Multiplayer/MultiplayerGame*.cs` | The rounds, what each player sees, reports, and offers. The original functions ask it when `OpenCiv1Game.Multiplayer` is set |
| `src/Game/Multiplayer/MultiplayerState.cs` | The file format: the original saved game and everything for each person |
| `src/Game/Multiplayer/MultiplayerFiles.cs` | The games on this device, and what's sent to the server |
| `src/Game/Multiplayer/OnlineClient.cs` | The requests to the [server](../server/README.md) |
| `ios/Multiplayer/MultiplayerView.cs` | The screens |
| `ios/TurnNotifications.cs` | The check in the background |

The games are in `Documents/Multiplayer`. An address in `Multiplayer/server.txt` replaces the default server.

## Between the turns

- After 'End turn' an online game stays on the screen (`MultiplayerSession.StayOpen`). The engine loads what the player saw at the end of the turn, and the player can look at everything but not change it (`LookOnly`). `OnlineTurn` sends the turn, asks the server for news, and hands the next turn to the running engine (`MultiplayerSession.Next`).
- The bar above the picture shows whose turn it is, and who has the game open. The server learns that from the `activity` of the requests, an older server simply doesn't tell it.
- `MultiplayerGame.Moves.cs` records the moves, attacks and captured cities each person can see while the others play, also those of the computer players. They are at the end of the game file, so older versions can still read it. At the beginning of the turn the player can play them back, and again during the turn with 'Moves'.
- The device that plays also sends these moves to the server during the turn (`moves`), and the devices that wait play them on the open map (`MultiplayerSession.OutgoingMoves`, `IncomingMoves`). The turn itself always contains all of them, so nothing depends on this. What was seen live is not offered again at the beginning of the turn.
- Messages between the players: `MultiplayerChat` keeps them on the device, `ChatView` shows them on the page of the game and over the running game. New ones also come as a notification when iOS lets the app look for a new turn.
- A game the server doesn't have any more is marked with `Gone` and not asked for again, because the server counts wrong codes.
