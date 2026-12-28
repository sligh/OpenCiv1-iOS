# Tests

The tests need .NET 10 and the original game files, they work on copies in a temporary folder.

Editor, EditorUi and Multiplayer test the original, or Civilization Expanded if they are built with `dotnet build -c Release -p:Expanded=true`. The environment variable `PART=1/4` runs a quarter of Editor or Multiplayer, to have several parts side by side, and `ONLY="map to zoom"` only the tests with this name.

    cd tests/Editor
    dotnet run -c Release -- <original game files> <folder with CIVIL*.SVE and CIVIL*.MAP> [folder for pictures]

Tests the shared code without a window: saving without changes gives exactly the same file, recalculated data is the same as from the game, every kind of change, random changes, undo, damaged files, maps and backups. Also the enhancements: what they show must not change the game, and with all of them off the saved games are the same as before they existed.

    dotnet run -c Release -- <original game files> <saved games> play <number>

Makes random changes to a saved game and lets the game continue with the result for up to 40 turns while keys are pressed. Each number gives other changes, the lowest ones play the saved games without a change. The random events of the game differ each time.

    dotnet run -c Release -- portable

Runs only the tests that don't need the original game files.

    cd tests/EditorUi
    dotnet run -c Release -- <original game files> <saved games> [folder for pictures]

Opens the screens of the iPad app without a window, and touches the buttons and the map like a user.

    cd tests/Sound
    dotnet run -c Release -- <original game files> [folder for WAV files] [seconds] [tune ...]

Plays all tunes and effects with the original driver, checks that there is something to hear, and that the music can be stopped. The environment variable `NOTES` also prints the notes.

    cd tests/Multiplayer
    dotnet run -c Release -- <original game files> <saved games>

Tests games with several people: the order of the turns, handing the game over to another device, what each player sees and is told, offers, attacks, captured cities, players who leave, lose or win, and damaged files.

    dotnet run -c Release -- <original game files> <saved games> play <number> ...

Several people press random keys, in new games, saved games, and late games with many armies. With the environment variable `SHOW_REPORTS` it also prints the reports the absent players get.

    dotnet run -c Release -- <original game files> <saved games> partner <port>

Runs a stand-in for the game server, and a partner who joins and plays each new game, to try online games in the simulator. The app needs the address in `Multiplayer/server.txt`, and `NSAllowsLocalNetworking` in its Info.plist.

## Tournament of the computer players

The house rule "Stronger computer players" was measured in complete games without a person: the stronger civilizations against the original ones in the same game, and then with the sides swapped.

    EditorTests <game files> <saved games> tournament <scenario 0-7> <flags> <turns> <seed>

The flags have a bit for each stronger civilization, 170 and 84 are the two halves. 50 turns take a few seconds. In 80 games from the scenarios with armies (80 turns each) the stronger side captured 253 cities, 76 of them over the sea, and the original side 159 and 4. In 48 games from 4000 BC (260 turns) it had 25% more cities at the end.

That was before Women's Suffrage and the Great Library were corrected, which makes wars harder for a republic or a democracy. In 20 games afterwards (60 turns each) the stronger side captured 30 cities, 15 of them over the sea, and the original side 34 and 1, and it had 449 cities to 421 at the end. In the same games before the correction it was 50 to 24 captured cities.
