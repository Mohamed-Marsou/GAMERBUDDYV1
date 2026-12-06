# Gamer Buddy

Local Windows app: game library, in-game stats, heat alerts, play history, break reminders.

## Check it
```powershell
dotnet test tests/GamerBuddy.Tests
```
```powershell
dotnet run --project src/GamerBuddy.App -- --shots artifacts/shots
```
The second one draws every page, reads the real sensors, detects a stand-in game and runs one real store search. See `result.txt` in the folder.

## Where things are
- `src/GamerBuddy.Core`: rules, database, game search (tested)
- `src/GamerBuddy.App`: window, overlay, sensors, FPS, game watching
- `design/`: approved screens (sample data); `design-source/build.py` redraws them
- Data: `%LOCALAPPDATA%\GamerBuddy`

## Limits
- FPS needs administrator rights. Processor temperature also needs the PawnIO driver (installed by the user).
- The stats and pop-ups may not show over exclusive full screen; use borderless.
- If a game starts through a separate launcher, add the game's own .exe.
- One game is tracked at a time.
- The monthly update check does nothing until an update address is set.

## Not done yet
- Installer (the build is a folder: publish/; needs the .NET 10 desktop runtime)
- A test with a real game
- Idle memory and processor use not measured
- Licence notices for LibreHardwareMonitor (MPL 2.0), TraceEvent and SQLite

## Build
```powershell
dotnet publish src/GamerBuddy.App -c Release -r win-x64 --self-contained false -o publish
```
