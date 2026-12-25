# Instructions for AI assistants

The goal is usually: build this app on the person's Mac and install it on their own iPad or iPhone. Do the steps in this order, and check each result before the next step. Tell the person in plain words what they have to do themselves.

## Rules

- **Game files:** the app needs the files of the original DOS game. Use only the ones the person already has. Never download them, search for them, or suggest where to get them. Never commit, upload or share them, also not in a bug report.
- **Accounts:** never ask for an Apple ID password. The person signs in to Xcode themselves.
- **Saved games:** never delete the app from a device, that also deletes the saved games. Install over the existing version. Make a backup first if the app is already there (step 6).
- **System changes:** ask before you install tools, and before you install the app on a device.

## 1. Check the Mac

    ./check-setup.sh [folder with the game files]

It changes nothing. Each line starts with `ok`, `missing` or `warning`, and `missing` tells you how to fix it. The exit code is 0 if the app can be built. Repeat it until that's the case.

- Xcode comes from the App Store, the person has to install it and open it once.
- .NET without administrator rights:

      curl -sSL https://dot.net/v1/dotnet-install.sh -o dotnet-install.sh
      bash dotnet-install.sh --channel 10.0
      ~/.dotnet/dotnet workload install ios

## 2. Try it in the simulator (optional, needs no Apple ID)

    cd ios/xcode
    xcodebuild -project OpenCiv1.xcodeproj -scheme OpenCiv1 -configuration Debug \
      -destination 'generic/platform=iOS Simulator' -derivedDataPath build build

Expect `** BUILD SUCCEEDED **`. The first build takes several minutes, so use a long time limit. The app is in `build/Build/Products/Debug-iphonesimulator/OpenCiv1.iOS.app`, install it with `xcrun simctl install booted <app>` and start it with `xcrun simctl launch booted local.openciv1.app` (or the identifier from step 3). It shows the start screen with empty pictures. Without game files *Play* asks for them, that's correct. For the simulator, copy them to `$(xcrun simctl get_app_container booted local.openciv1.app data)/Documents/Import`.

## 3. Signing

The person adds their Apple ID in *Xcode > Settings > Accounts*. They find the Team ID (10 letters and digits) in the build settings of the target after choosing the team, or you find it with `security find-identity -v -p codesigning` followed by the *OU* of the certificate. The code in brackets after the name isn't always the Team ID. Then:

    ios/xcode/configure-signing.sh TEAMID [bundle.identifier]

Without the second value it makes an identifier that belongs to the team. Keep it for later versions: another identifier is another app without the saved games.

## 4. The device

The person connects it with a cable, unlocks it, taps *Trust*, and turns on *Settings > Privacy & Security > Developer Mode* (it restarts). The entry only appears after Xcode has seen the device. Get its identifier with `xcrun devicectl list devices`.

## 5. Build and install

    cd ios/xcode
    xcodebuild -project OpenCiv1.xcodeproj -scheme OpenCiv1 -configuration Debug \
      -destination generic/platform=iOS -derivedDataPath build -allowProvisioningUpdates build
    xcrun devicectl device install app --device DEVICE build/Build/Products/Debug-iphoneos/OpenCiv1.iOS.app

*Debug* is right for normal use: the game runs in an interpreter that is fast enough, and the sound is compiled.

## 6. Game files and backup

The person can choose the folder in the app, or you copy it with the device unlocked. The app sorts the files when the person taps *Play*, so sub folders and the letter case don't matter:

    xcrun devicectl device copy to --device DEVICE --domain-type appDataContainer --domain-identifier BUNDLE_ID \
      --source /path/to/game/files --destination Documents/Import

Backup of everything the app has stored, do this before each update:

    xcrun devicectl device copy from --device DEVICE --domain-type appDataContainer --domain-identifier BUNDLE_ID \
      --source Documents --destination ~/OpenCiv1-backup

Check that the backup contains files before you go on.

## 7. Done when

The app starts on the device, shows the start screen with four cards, and a new game reaches the map. Tell the person that a free Apple ID needs step 5 again every 7 days.

## Common errors

| Message | Reason |
|---|---|
| `This version of .NET for iOS requires Xcode ...` | The workload and Xcode don't fit. `~/.dotnet/dotnet workload update`, or install the version of Xcode it asks for |
| `The .NET 10 SDK was not found` | It has to be in `~/.dotnet` or in the `PATH` |
| `No Account for Team` or `No profiles for ... were found` | The Apple ID isn't added to Xcode, or the Team ID is wrong |
| `The app identifier ... cannot be registered` | Somebody else uses the identifier, run `configure-signing.sh` with another one |
| `Developer Mode disabled` | Step 4 |
| `invalid code signature` or `not trusted` at the start | The person allows it in *Settings > General > VPN & Device Management* |
| `The device is locked`, or connection errors of `devicectl` | Unlock the device and try again, a cable is more reliable than Wi-Fi |
| No sound | `ASOUND.CVL` is missing in the game files, or the sound is off on the start screen |

## Changing the code

- `src` is the engine of the OpenCivOne project, `ios` the app, `server` the PHP file for online games, `tests` the tests.
- Run the tests before and after a change, see `tests/README.md`. They don't compile `ios/GameView.cs` and the other files directly in `ios`, so also do step 2.
- Saved games keep the format of the original game. Don't change it.
- Use tabs, and keep the line endings of each file.
