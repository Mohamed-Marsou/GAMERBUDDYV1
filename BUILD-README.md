# Gamer Buddy: build README (fastest path to a shareable v1)

## Where things stand

Done: new look (dark and light), girl and boy buddy by profile gender, timer, shortcuts and tour, health trends and before/after, slowdown detection, Steam import, edit game, manual sessions, backup and restore, tray mode with an on/off switch, idle watching with an on/off switch, profile with photo, cover and extra details, FPS status messages.
Not done yet: the installer (Phase 6) and a long test with real games. Run `final/GamerBuddy/GamerBuddy.exe` to try the app.


Goal: a working installer you can send to friends. Unit tests pass = good enough for now. Real-life testing happens through friends' reports.

Design reference: the PNG screens in the `final design` folder (app screens in light and dark, buddy characters and brand, in-game overlay and pop-ups).

---

## 0. Read this first

- **What I know about the code:** I read the code in this folder on 2026-12-06. At that time it did **not** contain heat trends, before/after, verdicts, slowdown detection, Steam import, idle detection, edit game, manual sessions, backup/import, the timer, or the shortcuts page. You say another agent added them. I have not seen that code.
  - So Phase 0 below is a 15-minute check: tick what is really there, build what is not.
- **Sample data:** every number in the design is made up. Wire real data in.
- **Scope rule:** if a task is not on this page, it waits for v1.1.

### Definition of "v1 done"
- [ ] `dotnet test tests/GamerBuddy.Tests` is green
- [ ] Installer installs, starts with Windows, uninstalls cleanly
- [ ] FPS shows in a DirectX game (see Phase 1)
- [ ] Dark and light themes both look right
- [ ] Timer, shortcuts page and tour exist and work
- [ ] Health page shows real trends from your own sessions
- [ ] In-app "Send feedback" exports a log zip friends can send you

---

## Phase 0. Check what exists (15 min)

Run the app on a clean copy of the data folder (`%LOCALAPPDATA%\GamerBuddy`, rename it first). Tick each item:

| Feature | Present? | If missing, go to |
|---|---|---|
| Heat trend per game and per part (weeks, months) | | Phase 4 |
| Before/after with events (cleaned PC, driver) | | Phase 4 |
| Plain-words verdict after each session | | Phase 4 |
| Slowdown (throttling) detection | | Phase 4 |
| Auto import from Steam | | Phase 5 |
| Idle and sleep detection | | Phase 4 |
| Edit game (name, exe path), manual session add/delete | | Phase 5 |
| Backup export and import | | Phase 5 |
| Launcher handling (follow the real game process) | | Phase 5 |
| Hours already played when re-adding a game | | optional |

Decide: keep what exists, rebuild only what fails.

---

## Phase 1. Fix FPS not showing (do this first, about half a day)

**What the code does today** (`src/GamerBuddy.App/Hardware.cs`, `Engine.cs`):
- `FpsMeter.Start` returns silently if the app is not running as administrator.
- It listens only to the DXGI and D3D9 event providers, and only for the game's process id.
- `Read()` returns nothing if no frame event arrived for 3 seconds.
- A crashed run can leave the trace session `GamerBuddyFps` alive, and the next start then fails silently.
- Per-game switch `CountFps` must be on.

**Most likely causes, in order (I have not confirmed which one hit you):**
1. The app was not elevated (started from the normal Run key, not the Program Files task).
2. A leftover trace session from an earlier crash.
3. Your game's frames are not reported by those two providers.
4. Anti-cheat blocking the trace (FIFA-type games use kernel anti-cheat).

**Steps**
1. Add an FPS status to the app and log it: `Off`, `NeedsRights`, `Starting`, `Receiving`, `NoFrames`, `Error: <message>`. Show a small "FPS: needs administrator" hint in the overlay and on the game page instead of a silent dash.
2. Use a unique trace name per run: `GamerBuddyFps-<process id>`. This removes cause 2.
3. Stop checking `Elevated` up front. Try to start the trace, and report the real error. Members of the Windows group **Performance Log Users** can trace without admin.
4. Quick test: run the app as administrator, start the game. If FPS appears, it was cause 1.
5. If still no FPS, run Intel's PresentMon on the same game.
   - Frames appear in PresentMon but not in Gamer Buddy: our provider list is the bug. Port PresentMon's provider and event list (it is MIT licensed, copy the IDs from its source, do not guess).
   - Nothing in PresentMon either: anti-cheat or exclusive full screen. Document "use borderless" and move on.
6. **Fastest robust option:** ship PresentMon's console tool next to the app and read its output stream instead of writing our own tracing. It handles every graphics API. Check its flags with `PresentMon.exe --help` (process id, output to stdout, stop existing session). Compute FPS and 1% low from its frame-time column with the existing `Frames.Compute`.
7. Installer fix for rights: see Phase 6 (installs to Program Files and starts through a highest-rights task, so no prompt each time).

Done when: FPS shows in your game, and the status line explains it when it does not.

---

## Phase 2. Design system in the app (1–2 days)

Source of truth: the design canvas, boards "App" and "Axo mascot and brand".

**Tokens** (put in `Theme.xaml` as two dictionaries, Dark and Light, bound with `DynamicResource`):

| Token | Dark | Light |
|---|---|---|
| Background | `#0B0F1A` | `#F3F5FA` |
| Surface | `#121828` | `#FFFFFF` |
| Surface raised | `#1A2236` | `#EAEEF7` |
| Border | `#2B3554` | `#C5CDE0` |
| Text | `#EEF2FF` | `#111827` |
| Muted text | `#A9B4D0` | `#4B556F` |
| Action | `#4CC9FF` (text on it `#031422`) | `#0B63E5` (text on it `#FFFFFF`) |
| Warm | `#FFB020` | `#8F5200` |
| Danger | `#FF6B81` | `#BE1E3A` |
| Good | `#3DDC97` | `#0B7547` |
| Violet | `#A99BFF` | `#5434D0` |

**Rules to follow everywhere**
- 8 px spacing. Cards: 24 px padding, 24 px gaps, radius 16. 12-column grid (a `Grid` with 12 columns, cards use `ColumnSpan`).
- Type: Space Grotesk for headings and big numbers, Inter for text (15 px on a 24 px line). Embed both fonts (OFL licence) as resources.
- Buttons, chips, nav items at least 44 px tall. One primary button per area.
- Visible keyboard focus: 3 px ring in the Action colour on every control.
- Status is always a word plus colour ("Safe", "Hot"), never colour alone.
- Set `AutomationProperties.Name` on every icon-only button, and use real `Button`/`ToggleButton`/`RadioButton`.
- Animation: page fade-in 350 ms, button hover lift, primary Play button pulse, mascot idle animation. Turn all off when `SystemParameters.ClientAreaAnimation` is false or the "reduce motion" setting is on.
- Theme switch: follow Windows by default, manual override in the sidebar.

**Build order for screens:** shell (sidebar + theme toggle) → Home → Game page → Library → Health → Shortcuts. Reuse the same `Card`, `Stat`, `Chip`, `Switch` and `Chart` controls everywhere.

**Charts**
- Use **ScottPlot 5** (MIT) for line, area and bar charts, or extend the existing `Chart` class. Needed features, taken from the design: 4–5 grid lines with value labels, dashed limit line (red), dashed average line, peak marker with label, time labels, chip row to switch metric (FPS, GPU temp, CPU temp, GPU load, memory).
- Donut (time by temperature zone), ring (timer) and heatmap (play days, 26 weeks × 7) are simple custom `Path`/`UniformGrid` controls. No library needed.
- Every chart gets an accessible text summary (`AutomationProperties.Name`), for example "GPU temperature from 66 to 78 °C, limit 83 °C".

---

## Phase 3. Timer and shortcuts (1 day)

### Game timer (game page, plus the shortcut)
- Choices: 30 min, 1 h, 2 h, 3 h, custom. Start/pause/resume. Ring with remaining time.
- Counts only while the game runs (reuse the existing "count only while a game is running" rule). If the game closes, the timer stops and keeps its remaining time.
- When it ends: toast with Axo cheering, sound if enabled, buttons **Dismiss** and **+ 10 min**. Pop-up must not take focus from the game.
- Settings per game: default length. Stored in `GameProfile`.

### Shortcuts
Build a small registry: `ShortcutDef { Id, Name, Description, DefaultKeys, Scope (Global | App), Enabled, Keys }`, saved in `Settings`.

| Id | What | Default | Scope |
|---|---|---|---|
| `h` | Show/hide stats overlay | Ctrl+Shift+H | Global (exists) |
| `o` | Dismiss newest pop-up | Ctrl+Shift+O | Global (exists) |
| `m` | Mute alerts this session | Ctrl+Shift+M | Global (reset when the next session starts) |
| `r` | Pause/resume reminders | Ctrl+Shift+R | Global |
| `t` | Start/stop session timer | Ctrl+Shift+T | Global |
| `k` | Mark this moment (marker on the graph) | Ctrl+Shift+K | Global |
| `g` | Open/hide Gamer Buddy | Ctrl+Shift+G | Global |
| `esc` | Close dialog / settings | Esc | App |
| `nav` | Jump to page | Ctrl+1 to 4 | App |
| `find` | Focus library search | / | App |
| `help` | Open Shortcuts page | ? | App |

- Global: `RegisterHotKey` / `UnregisterHotKey` when toggled or rebound. If registering fails (another app owns the keys), show "Used by another app" and switch it off.
- Each row: name, description, key caps, **Change** (capture the new keys), on/off switch. Plus "Turn all on/off".
- App shortcuts: `PreviewKeyDown` on the main window.
- Quick tour: 4 steps (add games, just play, use shortcuts, check health). Show once after the profile step, replay from the Shortcuts page.

---

## Phase 4. Data for trends, verdicts and idle (2–3 days)

Use `PRAGMA user_version` for migrations so friends' databases upgrade safely.

**Schema additions**
- `session`: `avg_gpu`, `p95_gpu`, `avg_cpu`, `p95_cpu`, `throttle_seconds`, `idle_seconds`.
- `event(id, at, title, kind, game_id NULL)`: cleaned PC, new driver, new paste, setting change.
- `marker(session_id, at, note)`: from the "mark this moment" shortcut.
- `daily(date, game_id, seconds, avg_gpu, p95_gpu, avg_cpu, p95_cpu, throttle_seconds)`: a rollup so charts stay fast.
- Retention: keep raw samples 90 days, rollups forever. Add a "Delete old detail" button in settings.

**Rules (put in `GamerBuddy.Core`, each with unit tests)**
- **Trend:** compare p95 temperature of the last N sessions of the same game against the previous N. Say "cooler / hotter / no change" only if the difference is 3 °C or more and there are at least 5 sessions on each side.
- **Before/after:** average p95 before and after an event, same game, same part, at least 3 sessions each side.
- **Slowdown (throttling):** GPU or CPU temperature within 3 °C of its warn limit, load 90% or more, and clock under 90% of the session's median clock for 30 seconds in a row.
- **Verdict text:** one sentence, one next step. Always add "Room temperature and game updates also change results."
- **Idle:** no keyboard or mouse input for 10 minutes (`GetLastInputInfo`) pauses the session clock. Detect sleep/resume with `SystemEvents.PowerModeChanged` and close the session at suspend time.
- **Alerts:** keep the existing 10-second rule. Mute shortcut stops new pop-ups but still records the alert.

---

## Phase 5. Library features (1–2 days)

- **Steam import:** read `libraryfolders.vdf` and `appmanifest_*.acf` files, pick each game's main exe (largest exe in the install folder, let the user fix it). No Steam login needed.
- **Edit game:** rename, change exe path, change cover.
- **Manual session:** add or delete a session (date, length) for games played before Gamer Buddy.
- **Backup:** export a single zip (database, settings, covers) and an import button that merges or replaces. Keep the existing JSON export as a second option.
- **Launcher games:** if an exe is only a launcher, let the user pick the "real" process name. Detect the process by name as well as by path.
- **Search box** and filters (All, Favourites, Recently played) as in the design.
- Remove from the public build: the update address text box and the RAWG key field (see Phase 6).

---

## Phase 6. Installer (1 day)

**Decision:** Inno Setup (free, simple, one `.iss` file). Installs for all users into Program Files, which is exactly what `App.SetAutostart` needs to create the highest-rights start-up task. That also gives FPS without a prompt each time.

**Publish**
```powershell
dotnet publish src/GamerBuddy.App -c Release -r win-x64 --self-contained true -o publish
```
- Self-contained, so friends do not need to install .NET. Expect roughly 150 MB of files, around 60 MB for the installer. Do not turn on trimming (WPF does not support it).

**Add two command-line switches to the app**
- `--install-autostart` calls `SetAutostart(true)` and exits.
- `--uninstall-autostart` calls `SetAutostart(false)` and exits.
This avoids fiddly quoting of the `schtasks` command inside the installer.

**`installer/GamerBuddy.iss` (starting point, adjust paths)**
```ini
[Setup]
AppId={{REPLACE-WITH-A-NEW-GUID}
AppName=Gamer Buddy
AppVersion=1.0.0
AppPublisher=Gamer Buddy
DefaultDirName={autopf}\Gamer Buddy
DefaultGroupName=Gamer Buddy
OutputBaseFilename=GamerBuddy-Setup-1.0.0
OutputDir=..\artifacts
SetupIconFile=..\src\GamerBuddy.App\app.ico
UninstallDisplayIcon={app}\GamerBuddy.exe
Compression=lzma2
SolidCompression=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
WizardStyle=modern

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
Name: "autostart"; Description: "Start Gamer Buddy with Windows"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\Gamer Buddy"; Filename: "{app}\GamerBuddy.exe"
Name: "{autodesktop}\Gamer Buddy"; Filename: "{app}\GamerBuddy.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\GamerBuddy.exe"; Parameters: "--install-autostart"; Flags: runhidden waituntilterminated; Tasks: autostart
Filename: "{app}\GamerBuddy.exe"; Description: "Start Gamer Buddy"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\GamerBuddy.exe"; Parameters: "--uninstall-autostart"; Flags: runhidden waituntilterminated
```
- On uninstall, ask whether to delete `%LOCALAPPDATA%\GamerBuddy` (Pascal `[Code]` section, default: keep).
- PawnIO (needed for CPU temperature): do not bundle until you have read its licence. For now, add a finish-page link "Enable CPU temperature" that opens pawnio.eu.
- Build script `build-installer.ps1`: run tests, publish, run `ISCC.exe installer\GamerBuddy.iss`, print the installer path and its SHA-256.
- Windows SmartScreen will warn about an unsigned installer. Tell friends to click "More info → Run anyway". Code signing comes later.

**Updates (simple, v1):** host a small JSON file (`{"version":"1.0.1","url":"https://…/GamerBuddy-Setup-1.0.1.exe"}`) on your own site. Hard-code its address in the app, remove the settings text box, check once a week, show the toast from the design with Update and Later.

---

## Phase 7. Branding assets (half a day)

- **Name:** Gamer Buddy. **Line:** "Your PC's health diary for gaming." Mascot: **Axo**, an axolotl with a headset and a controller (rename if you prefer).
- **Mascot states:** watching, cheering, worried, sleeping. Use them in Home, toasts, tray icon, the timer pop-up and empty states.
- **Files to export from the design (SVG source is in `Buddy.dc.html`):**
  - `app.ico` with 16, 24, 32, 48, 64, 128, 256 px layers
  - tray icons for the 4 moods at 16/20/24/32 px
  - PNGs of each mood at 128 and 256 px for in-app use
  - installer images: wizard 164×314 and small 55×55
  - website/social image 1200×630 and 5 screenshots at 1920×1080 (home, game, health, shortcuts, overlay)
- **In the app:** draw Axo as vector (convert SVG to XAML `DrawingImage`, or use SharpVectors) and animate with a `Storyboard` on a `TranslateTransform`/`RotateTransform`: watching bob 3.2 s, cheering bounce 0.9 s, worried shake 0.6 s, sleeping breathe 4 s.
- Credits file: list fonts (Space Grotesk, Inter: SIL OFL) and libraries (LibreHardwareMonitor MPL-2.0, TraceEvent, SQLite, ScottPlot MIT). The README already lists missing licence notices as a to-do.
- Per your global rule: any photo in the website or store listing must be free-licence, converted to WebP, with a CREDITS file. The app itself needs no photos.

---

## Phase 8. Ship to friends

1. Bump the version in the `.csproj` and the installer.
2. `dotnet test tests/GamerBuddy.Tests`
3. Run `build-installer.ps1`.
4. Install it on your own PC over the old build (tests upgrade), play 10 minutes, check FPS and the timer.
5. Send the installer plus a 5-line note: what it does, "click More info → Run anyway", where feedback goes.
6. **Feedback button** (Settings and tray): zips `errors.log`, app version, Windows version, CPU/GPU names, FPS status. No game history inside. Friends send you the zip.
7. Keep a `KNOWN-ISSUES.md`. Fix in this order: crashes, wrong numbers, FPS gaps, then polish.

---

## Order and rough time (one person)

| # | Phase | Time |
|---|---|---|
| 1 | FPS fix | 0.5 day |
| 2 | Design system and screens | 1–2 days |
| 3 | Timer and shortcuts | 1 day |
| 4 | Trend data, verdicts, idle | 2–3 days |
| 5 | Library features | 1–2 days |
| 6 | Installer and updates | 1 day |
| 7 | Branding assets | 0.5 day |
| 8 | Ship | 0.5 day |

These are my estimates, not measured. To shorten: do 1, 6, 2 (Home, Game, Shortcuts only), 3, then ship a first build to friends and continue with 4 and 5 from their feedback.

## Unit tests to add (this is the "done" gate)
- Trend, before/after and verdict rules (hotter, cooler, not enough data)
- Slowdown detection (sustained vs short spike)
- Timer clock (pause, resume, +10 min, game closes)
- Shortcut registry (conflict, disable, rebind, defaults)
- Database migration from the old schema
- Steam manifest parser, backup export/import round trip
- Idle/sleep closes a session at the right time

## Decisions still yours
- Keep the name "Axo" or pick another?
- Self-contained installer (about 60 MB, no prerequisites) or smaller installer that downloads .NET?
- Free vs paid split and price (my suggestion earlier: free core, one-time Pro for long history and reports).
- When to buy a code-signing certificate (removes the SmartScreen warning).
