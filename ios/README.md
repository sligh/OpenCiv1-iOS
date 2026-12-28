# OpenCiv1 for iPad

Hosts the shared game code from `../src` on iPadOS. The game code is compiled in place, only the UI in this folder is
specific to iPad. The original game files are not included and must never be committed.

## Build

Requires the .NET 10 SDK with the `ios` workload, and the Xcode version that the workload supports (27.3 at this time).

    dotnet build -c Debug -r iossimulator-arm64      # simulator, interpreted, quick to build
    dotnet build -c Release -r ios-arm64             # device, AOT compiled, needs a signing identity

Use `-p:ApplicationId=<your identifier>` if the default one can't be signed by your team.

Or open `xcode/OpenCiv1.xcodeproj`, choose the iPad and press Run. The project builds the .NET app with
`xcode/build-game.sh`, Xcode only signs and installs it. Run uses the Debug configuration, without a debugger.

## Game files

The app looks for the files in its Documents folder ('On My iPad/OpenCiv1' in the Files app). Names can be in any letter
case and in any sub folder, they are sorted into `Civ1` at start. Existing files are never replaced by an import.
Saved games (`CIVIL*.SVE` and `CIVIL*.MAP`) are in the same folder and are compatible with the desktop version.

## Start screen

`LauncherView.cs` shows one card for each part of the app: the game, a second game with more of everything ([EXPANDED.md](EXPANDED.md)), multiplayer ([MULTIPLAYER.md](MULTIPLAYER.md)), the map and saved game editor ([EDITOR.md](EDITOR.md)), a
card for playing scenarios and continuing saved games, and the map of the advances ([RESEARCH.md](RESEARCH.md)). Everything the original game doesn't have can be switched on and off, see [ENHANCEMENTS.md](ENHANCEMENTS.md). The pictures come from the player's own game files.
Quitting the game returns to the screen where it was started.

Maps and scenarios from `ios/Maps` and `ios/Scenarios` are compiled into the app, see [Scenarios/README.md](Scenarios/README.md).

## iPhone

The app also runs on iPhone. In landscape the orders and the direction pad are beside the picture, because there is no height to lose, in portrait they are below it (`GameView.ArrangeControls`). Landscape shows a larger picture. The game files have to be imported on each device.

## Controls

| Touch | Game |
|---|---|
| Tap | Left click, or 'press a key' where the game waits only for a key |
| Long press | Right click: move to an adjacent cell, terrain information, help in menus |
| Direction pad | Move the active unit, the center button shows the active unit |
| Order buttons | The same as the keyboard shortcuts, depends on the unit |
| Hold *Disband* | The button fills with red for 1.5 seconds, then the unit is disbanded. Letting go earlier cancels it |
| *Plan* | Opens the map of the advances, see [RESEARCH.md](RESEARCH.md) |
| Hold *Pillage* | The same. The button is only there if the unit stands on irrigation, a mine, a road or a railroad outside of a city |

## Sound

The music and effects come from `ASOUND.CVL`, the AdLib driver of the original game. `src/Audio` runs it with a small 8086 interpreter and emulates the sound chip, `SoundOutput.cs` plays the result. Without this file the game is silent.

The button on the start screen and the sound option in the game change the same setting, which is more important than the one in a saved game. The mute switch of the device also works, and music from other apps continues.

`ios/Audio` is an own assembly, because it's also compiled to machine code in Debug. Start the app with the environment variable `OPENCIV1_SOUND_TEST` to measure its speed.

## Sharing

*Share* beside a saved game or an own scenario, in the menu of a file in the editor and at a plan for the advances sends one `.openciv1` file with AirDrop, Messages, Mail or Files. Tapping such a file opens the app, which shows what it is. Nothing is stored before the player chooses it, a game goes to a free slot, and a replaced one is kept in the backups. While a game is running the file waits in `Received`.

The file is a ZIP file (`src/Game/Editor/SharedFile.cs`) with `CIVIL0.SVE` and `CIVIL0.MAP`, so it can also be unpacked for the original game. The other direction works with *Open a shared file…* and both files of a saved game. It never contains files of the original game. A received file is limited in size and opened completely before it's offered, a damaged one is refused.

## Recovery

`CIVIL10` is written at the start of each turn and when the app goes to the background. It is the 'Resume' item in the
load menu.

## Testing

Debug builds run the commands from `Documents/automation.txt`, see `Automation.cs`.
