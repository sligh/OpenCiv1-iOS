# OpenCiv1 for iPad and iPhone

A touch version of [OpenCivOne](https://codeberg.org/rhorvat/OpenCivOne), the open source rewrite of the 1991 DOS strategy game, for iPadOS and iOS. You build it yourself on a Mac, install it on your own devices, and add the files of your own copy of the original game.

**This project is unofficial.** It isn't affiliated with or endorsed by MicroProse, Firaxis Games, Take-Two Interactive, or the OpenCivOne project. It contains **no files of the original game**. You need your own legal copy, please don't ask for the files here or share them.

## What it adds

- **A second game, Civilization Expanded**: 16 more advances, 16 units, 12 buildings and 7 wonders with new pictures, and short, standard or long games. It's a separate copy with its own saved games, the original stays as it was. See [ios/EXPANDED.md](ios/EXPANDED.md)
- Touch controls, for portrait and landscape
- Sound and music, from the AdLib driver in your game files
- A map and saved game editor
- A map of all advances, which finds the quickest way to the ones you want and saves it as a plan
- Eight scenarios, from 4000 BC to 1962
- Multiplayer for 2 to 7 people, on one device or online with your own small server
- Saved games, scenarios, maps and plans can be shared with friends as one file
- Optional help that the original doesn't have, each with its own switch and all off at first: a guide for beginners, a map you can zoom and move, a city list, a check before the turn ends, build queues, automatic settlers, the chance to win before an attack, vibration, statistics of all your games
- A campaign with medals through the scenarios, and a challenge every week that's the same for everybody
- The text size of the device for all pages, and the messages of the game in large letters and for VoiceOver
- A film of each game on the map, to watch or to share as a GIF
- Automatic backup of everything you have made to a folder you choose, for example in iCloud Drive
- House rules for new games: no nuclear weapons, a turn limit, a peaceful start, stronger computer players who defend threatened cities and attack over the sea, teams who win together
- In online games: a time limit for turns, reminders, and a code for people who only watch
- Saved games that also work in the original game and in the desktop version

## How close is it to the original?

The rules come from OpenCivOne, whose author studied the disassembled DOS program, version 475.05, and rewrote it in C#. Pictures, lettering, texts, music and sounds are read from your own game files when the app runs. The sound driver of the original game runs in a small 8086 interpreter with an emulated AdLib chip. Saved games have the original format.

It isn't a perfect replica. OpenCivOne deliberately changed the random number generator, the *go to* command, a detail of the map generator, and the distance used for trade income, see [the list](CONTRIBUTING/changes.md). This version also fixes some crashes and freezes, and two wonders that worked the wrong way round in OpenCivOne: Women's Suffrage and the Great Library now do the same as in the DOS program. The scenarios and the multiplayer mode are new.

## What you need

- A Mac with Apple silicon, and [Xcode](https://apps.apple.com/app/xcode/id497799835)
- The .NET 10 SDK with the `ios` workload. It has to fit the version of Xcode, the check below tells you
- An Apple ID. With a free one the app stops working after 7 days and has to be installed again, your saved games stay. With a paid developer account it's a year
- An iPad or iPhone with iOS 16 or later
- The files of the DOS game, version 475.05 in English is the tested one

**Using an AI assistant?** Open this folder with it and say: *"Follow AGENTS.md and install this on my iPad."*

## Installation

1. **Install the tools.** Xcode from the App Store, open it once. Then in Terminal:

       curl -sSL https://dot.net/v1/dotnet-install.sh -o dotnet-install.sh
       bash dotnet-install.sh --channel 10.0
       ~/.dotnet/dotnet workload install ios

2. **Check everything.** The folder with the game files is optional:

       ./check-setup.sh ~/path/to/your/game/files

3. **Set up signing.** In Xcode choose *Settings > Accounts* and add your Apple ID. Open `ios/xcode/OpenCiv1.xcodeproj`, select the project and the target *OpenCiv1*, and under *Signing & Capabilities* choose your team. If the bundle identifier is taken, change it to something of your own, like `com.yourname.openciv1`.

4. **Prepare the device.** Connect it with a cable, tap *Trust*, and turn on *Settings > Privacy & Security > Developer Mode*. The entry appears after Xcode has seen the device.

5. **Press Run.** The first build takes several minutes. If the app is refused at the first start, allow your Apple ID in *Settings > General > VPN & Device Management*.

6. **Add the game files.** Copy the folder to the device, for example with AirDrop or iCloud Drive, start the app and choose it there. Or connect the device, select it in Finder, and drag the folder to *OpenCiv1* under *Files*.

## Your saved games

They stay on the device when you install a new version over the old one. **Deleting the app deletes them too**, so copy the folder *OpenCiv1* in the Files app first.

## Online games

The app comes without a server and asks for its address when you start or join an online game. One person of your group needs web space with PHP and HTTPS, see [server/README.md](server/README.md).

## More

- [ios/README.md](ios/README.md): how the app works, all controls
- [ios/EDITOR.md](ios/EDITOR.md), [ios/RESEARCH.md](ios/RESEARCH.md), [ios/ENHANCEMENTS.md](ios/ENHANCEMENTS.md), [ios/MULTIPLAYER.md](ios/MULTIPLAYER.md), [ios/Scenarios/README.md](ios/Scenarios/README.md)
- [tests/README.md](tests/README.md): the tests, they need the game files too

## License and thanks

The game engine is by Rajko Horvat and the contributors of OpenCivOne, see their project for its history. The code is under the MIT license, some parts are under GPLv2, see [LICENSE](LICENSE). The rules in `CONTRIBUTING` are those of the original project and apply there. Please report problems of this version here and not to them.

The coastlines of the scenarios are from [Natural Earth](https://www.naturalearthdata.com) (public domain). Large parts of the iOS version were written with an AI assistant.
