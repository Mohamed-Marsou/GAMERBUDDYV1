# Gamer Buddy: the Windows app

A small Windows app that watches your PC while you play and tells you, in plain words, if it is getting hotter over time.

It lives in the tray, notices when one of your games starts, and keeps the time, FPS and temperatures of every session. Your history stays on your computer.

> **Status: in progress.** Version 0.1.0, shared with a few friends for testing.
>
> **This repository is the desktop app.** The website (landing page and demo request) is a separate project.

![Home screen](docs/screenshots/home.webp)

## Screens

| Library | Game page |
|---|---|
| ![Library](docs/screenshots/library.webp) | ![Game page](docs/screenshots/game.webp) |
| **PC health** | **Session report** |
| ![PC health](docs/screenshots/health.webp) | ![Session report](docs/screenshots/session.webp) |
| **In-game numbers editor** | **Shortcuts** |
| ![Overlay editor](docs/screenshots/overlay.webp) | ![Shortcuts](docs/screenshots/shortcuts.webp) |

The pictures use made-up games and made-up history.

## What it does

- Notices a running game, even one started before the app
- Records play time, FPS, graphics card and processor temperature, and memory
- Shows see-through numbers over the game
- Warns about heat, and shows how temperatures change over weeks
- Finds games from the common launchers; you can also add one by picking its file or its folder
- Session timer, break reminders, global shortcuts, monthly recap

## Install

1. Run `GamerBuddy-Setup-<version>.exe`.
2. Windows may show "Windows protected your PC", because the setup is not signed yet. Choose **More info**, then **Run anyway**.
3. Allow the administrator question and follow the screens.

**Needs:** Windows 10 or 11, 64-bit.

**Good to know**

- The app runs as administrator, because Windows requires it for FPS and processor temperature.
- Processor temperature also needs the free [PawnIO](https://pawnio.eu/) driver. Setup offers to download it.
- Some security software blocks the Windows feature used to count frames. FPS then stays empty.
- The in-game numbers show over borderless or windowed games, not always over exclusive full screen.

## Run from source

You need the .NET 10 SDK on Windows.

```powershell
dotnet run --project src/GamerBuddy.App
```

```powershell
dotnet test tests/GamerBuddy.Tests
```

Set the `GAMERBUDDY_DATA` environment variable to a folder to keep test data away from your real data.

## Build the setup file

You also need [Inno Setup](https://jrsoftware.org/isinfo.php).

```powershell
powershell -ExecutionPolicy Bypass -File build-installer.ps1
```

It runs the tests, publishes the app and writes the setup file into `final/` (not stored in git).

## Release an update

The installed app asks this repository's GitHub releases once a day whether there is a newer version. That only works if the releases are public.

1. Raise `<Version>` in `Directory.Build.props` and `Version` in `App.cs`.
2. Build the setup file.
3. Publish a GitHub release tagged `v<version>` with the setup file attached.

## Folders

| Folder | Contents |
|---|---|
| `src/GamerBuddy.App` | Tray, sensors, FPS, game watching, pop-ups |
| `src/GamerBuddy.App/ui` | The screens (HTML, CSS, JavaScript, shown with WebView2) |
| `src/GamerBuddy.Core` | Rules, database, trends, shortcuts, logo |
| `tests` | Unit tests |
| `installer` | Setup script and licence notices |
| `docs` | Pictures for this page |

**Built with:** C# on .NET 10, WPF, Microsoft Edge WebView2, SQLite.

## Privacy

No account and no tracking. The app goes online for two things: game names are sent to Steam's public store to find their art, and it asks GitHub whether there is an update.

## Credits

- Game art is fetched on each PC from Steam's public store, for that player's own library. It belongs to its publishers and is not part of this repository.
- Logo and banner artwork: made for this project.
- Fonts: Bahnschrift and Segoe UI, which come with Windows.
- Libraries and their licences: [installer/NOTICES.txt](installer/NOTICES.txt).
