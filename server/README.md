# The game server

Keeps online games and passes them from player to player. The devices do all the playing, the server only stores the game file, and knows whose turn it is.

It's one PHP file for any web server with PHP 7.4 or later. There is no database: each game is a folder in `data`.

## Installation

1. Copy the content of `public`, with the hidden `.htaccess` files, to the folder of the domain.
2. The domain needs HTTPS, iOS refuses anything else.
3. PHP must be able to write to `data`. If possible keep it outside of the public folder: create a `config.php` next to `index.php`, with `<?php return ['data' => '/path/to/data'];`. The other settings are at the top of `index.php`.
4. Check that `/` shows that the server is running, `/?action=info` answers with JSON, and that `/data/games/` is **forbidden**.

An update only replaces `index.php`. A backup of `data` is a backup of all games.

## Test

    cd tests/Multiplayer
    SERVER=https://address/ dotnet run -c Release -- <original game files> <saved games>

'online rules' creates a game on that server, tries everything that is allowed and forbidden, and deletes it again. 'online game' plays three rounds with three devices. Without `SERVER` they use a stand-in with the same rules.

## Protocol

`?action=...&code=...`, the key of the player is in the header `X-Player-Key`. The answers are JSON, errors are `{"error": type, "message": text}` with a HTTP status.

| Action | | |
|---|---|---|
| `info` | GET | `features`: what this version can do |
| `create` | POST JSON | `name`, `difficulty`, `civilizations`, `map`, `player`, `nation`, `password`, `limit` (hours for a turn, 0 without a limit). Returns the key of the player, and the code for the others |
| `look` | POST JSON | `password`. The players of a game, for somebody with the code. GET for games without a password |
| `join` | POST JSON | `player`, `nation`, `password`. Returns the key |
| `state` | GET | |
| `start` | POST file | The host sends the new world, for `revision` of the player list |
| `file` | GET | `version` of the game |
| `turn` | POST file | The turn made from `version`, `next` is the next player. With `skip=1` it can come from any other player, but only when the time for the turn is over (`overdue` in the state) |
| `replace` | POST | The computer continues for `player`. The host can do it at any time, the others after a week |
| `leave` | POST | |
| `watch` | POST | The host gets a code for people who only watch, as `watch` in the state. A new one replaces it, `off=1` removes it |
| `push` | POST JSON | `token` of the device and `sandbox`, for notifications. An empty token stops them |
| `delete` | POST | The host removes the game for everybody |
| `chat` | GET, POST JSON | Messages after the id `after`. POST adds one first: `to` (a player, 0 for everybody), `text`, `submission` |

`start` and `turn` have a `submission` text, a repeated one isn't counted twice. The device of the next player lets the computer play for somebody who has left.

## Safety

- The code (4 characters) and the password allow joining until the game starts, afterwards only the players' keys give access. Games created without a password, by older versions of the app, have a code of 8 characters instead. The server stores only hashes of the keys and the password. Wrong attempts are limited per address, wrong passwords also per game.
- Every player's device gets the whole game file. Somebody who changes the app could see more than allowed, play only with people you trust.
- The names of the players and the games and the last 300 messages of a game are stored, nothing else about them. A message to one player is only given to the two of them, but it's readable for somebody with access to the server. The limits use hashes of the addresses, which are deleted after two hours.
- Games are deleted after 180 days without a turn, finished ones after 30 days, and games that weren't started after 14 days.

## Who is there

A `state` request can contain `activity=open`, `playing` or `online` (the app shows the list of games). The time and the activity are kept in the file `seen-<player>` of the game, and the other players get them as `seen` and `activity`. They are no change of the game, so the revision stays the same.

## Watching

Somebody who watches sends the `watch` code in the header `X-Watch-Key` instead of a key. Only `state`, `file` and `moves` can be read with it, and nothing can be changed. The game file contains everything about all players, so the host should only give the code to people who don't tell.

## Notifications

They are off until `config.php` has the key of an Apple developer account:

    'push' => ['key' => '/path/outside/of/the/public/folder/AuthKey_XXXXXXXXXX.p8', 'key_id' => 'XXXXXXXXXX', 'team_id' => 'XXXXXXXXXX', 'topic' => 'the.id.of.the.app']

PHP needs the extensions `openssl` and `curl` with HTTP/2. The next player gets one for the turn, and everybody for messages and the end of the game. The name of the game and of the sender go through Apple, but not the text of a message.

## Live moves

`POST ?action=moves&version=N` appends data to the file `N.moves` while the player has the turn. The others see its length as `moves` in the state, and get the rest with `GET ?action=moves&version=N&start=LENGTH`. The server doesn't look into it. The files are deleted some versions later.

## Messages

They are in the file `chat.json` of the game, and are deleted together with it. `chat` in the state is the last message the player may read, so the app only asks for messages when there is a new one. They are no change of the game either.
