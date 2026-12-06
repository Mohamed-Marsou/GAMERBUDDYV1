# Gamer Buddy

A small Windows app that watches your PC while you play and tells you, in plain words, if it is getting hotter over time.

It lives in the tray, notices when one of your games starts, and keeps time, FPS and temperatures for every session. Everything stays on your computer.

## What it does

- **Library** that finds your games in Steam, Epic, GOG, Ubisoft Connect, the EA app, Xbox and the usual game folders on every drive, and brings your Steam and GOG hours played (Epic, Ubisoft and EA keep no hours on the PC)
- **Game page** with a banner, box art, logo, facts, pictures and a "can your PC run it" check from Steam's store pages, kept on your PC. Games Steam does not know get a generic cover and banner you can replace with your own pictures. Adding a game by hand asks if it is new to you or how many hours you already played.
- **Stats on screen** while you play: FPS, 1% low, temperatures, load, memory
- **Heat alerts** that stay until you solve or ignore them, plus water, walk and eye reminders
- **Session timer** per game, with a pop-up when time is up
- **PC health**: heat trend per game, before and after (for example after cleaning your PC), slowdown detection, play calendar, per-part table, exportable report
- **While you were away**: keeps reading temperatures and speeds when no game runs and tells you if a program keeps the PC busy. It can be turned off in Settings. A sleeping PC cannot be measured, so sleep and wake times are only logged.
- **Shortcuts** you can switch off or rebind, with a quick tour
- **Profile** with photo, cover, bio, extra details, badges and your buddy
- **Buddy**: a pink girl for female profiles, a blue boy for male profiles, with four moods
- **Background mode**: closing the window keeps the app running in the tray. Only Quit in the tray menu stops it. It can be switched off in Settings.
- Dark and light themes, keyboard friendly, backup and restore

## Try it

Run `final/GamerBuddy/GamerBuddy.exe` (no installer yet). Windows may ask about the unknown publisher.

- FPS needs administrator rights. Settings has a button to restart as administrator.
- Processor temperature also needs the free PawnIO driver (pawnio.eu).
- The stats show over borderless or windowed games, not always over exclusive full screen.

## Build it

You need the .NET 10 SDK on Windows.

```powershell
dotnet test tests/GamerBuddy.Tests
dotnet run --project src/GamerBuddy.App
dotnet publish src/GamerBuddy.App -c Release -r win-x64 --self-contained true -o final/GamerBuddy
```

Handy switches:

```powershell
GamerBuddy.exe --shots some-folder          # saves a picture of every page using sample data
GamerBuddy.exe --export-mascot some-folder  # saves the buddy pictures and icon files
```

Set `GAMERBUDDY_DATA` to a folder to keep a test copy of the data away from the real one. The real data lives in `%LOCALAPPDATA%\GamerBuddy`.

## Folders

- `src/GamerBuddy.Core`: rules, database, trends, shortcuts, mascot art (tested)
- `src/GamerBuddy.App`: window, pages, tray, sensors, FPS, game watching
- `tests/GamerBuddy.Tests`: unit tests
- `final design`: the design screens, the buddy pictures and pictures of the real app
- `BUILD-README.md`: the plan, including the installer that is still to do
