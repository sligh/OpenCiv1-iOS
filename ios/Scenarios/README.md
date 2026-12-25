# Maps and scenarios included in the app

Everything in `ios/Maps` and `ios/Scenarios` becomes a part of the app when it's compiled. The editor lists these files as "Included in the app", they can be opened and copied there but not changed.

1. Make the map or scenario in the editor on the iPad and save it.
2. In the Files app open *On My iPad > OpenCiv1 > Maps* or *Scenarios* and send the files to the Mac, for example with AirDrop.
3. Copy them here and compile the app again.

Keep the files with the same name together: `.MAP` and `.json` for a map, `.MAP`, `.SVE` and `.json` for a scenario. The name shown in the app is in the `.json` file.

## Scenarios defined in the code

The scenarios with a choice of the nation and the difficulty are in `src/Game/Scenarios`. They are made with the functions of the editor each time they are started, and can also be used as the map of a multiplayer game.

To add one, derive a class from `Scenario`, add it to `Scenario.All`, and run the tests in `tests/Editor`, they check every nation (`scenario <number>` plays them).

`make-maps.py` draws the maps in `ScenarioMaps.cs`. The coastlines are from [Natural Earth](https://www.naturalearthdata.com) (public domain): download `ne_50m_land.geojson` and `ne_50m_lakes.geojson` into a folder and run `make-maps.py <folder>`.
