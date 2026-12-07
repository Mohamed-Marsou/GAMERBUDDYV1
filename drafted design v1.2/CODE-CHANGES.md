# Code changes for v1.2 (waiting for design feedback)

Open `live/index.html` first. The PNGs beside this file are stills of the same screens.

## Fix first (found in your own app data and log, 7 Dec 2026)
- **FPS never worked on your PC.** `errors.log`: "Access Denied (Administrator rights required to start ETW)". 0 of 3,782 readings have FPS. The app runs from the normal start-up key, without rights.
- **No processor temperature either.** 0 of 3,781 readings have it (needs rights and the PawnIO driver). Without it the "your CPU is getting hotter" advice cannot work.
- **Blurry pictures.** Your 4 games only have the 460x215 store thumbnail. The old lookup cache returns the earlier result without the new details, so the 3840x1240 banner is never downloaded.
- **Timer display freezes.** `TimerBox` re-adds the same text element on each tick; the log shows "already the logical child of another element", and a timer that throws stops.
- **Past sessions can be dated in the future** ("today 20:00 + hours") and were added several times, which inflates FC 25's hours.
- **Library buttons and text get cut off** ("Open pa", the "Move in with one click" line).

## FPS plan (to agree)
1. One "Allow" button: creates a start-up task with highest rights (needs the app installed under Program Files), or adds the user to the Windows group "Performance Log Users" (then sign out once).
2. If frames still do not appear in a game, ship Intel's PresentMon next to the app and read its output.
3. Processor temperature: link to PawnIO; do not bundle it until its licence is read.

## Pictures
- Use Steam's `library_hero_2x.jpg` (3840x1240), `library_600x900_2x.jpg` and `logo.png`. Checked live for your 4 games.
- Games with no art get the original Gamer Buddy banner; "..." menu: upload, replace, back to default.

## Screens to build (match the prototype)
- Shell: left rail, top bar with search (Ctrl+K), live temperatures, theme, profile.
- Home: full-height continue playing, hover a cover to preview, click opens the game page; no "Set timer" or "Game page" buttons.
- Game: square game picture (not changeable), pre-flight check, tabs, per-game overlay editor with drag, position, metrics, font, size, colour, save.
- Health: 3-month trend per part with plain advice and a checklist; before/after; while-away reports.
- New: monthly recap, play budget, after-game note, auto-add of newly installed games, eco mode while a game runs.
- Removed: screenshots grid, "Change cover" under the game picture.

## Motion rules (so it stays light)
- Animate only position, scale and opacity. WPF: `RenderTransform` and `Opacity`, never width or margin.
- Stop all animation when the window is hidden, when a game is in front, and when Windows "reduce motion" is on.

## Open points
- Close-a-program button in pre-flight: ask before closing anything.
- Driver "up to date" check needs a source; leave out until we have one.
- Name, mascot and logo: revisit after friends have tried the build.
