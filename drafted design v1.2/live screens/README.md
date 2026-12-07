# Gamer Buddy – live screens (design v2)

Open `index.html` in Chrome or Edge. Everything is linked: the left rail, the covers, `Ctrl K`, and `Ctrl 1–5`.

| File | Screen |
|---|---|
| index.html | Home: full-screen "continue playing", live vitals, health advice |
| library.html | Covers with hover, filters, new-game detection |
| game.html?id=rdr | Game: banner menu, tabs (Overview, Performance, On-screen stats, Sessions) |
| session.html | Session report with a shared "moment" readout |
| health.html | Long-term health, advice, parts, events, idle watch |
| shortcuts.html | Interactive keyboard |
| settings.html | FPS and sensor check, theme, limits, background |
| profile.html | Cover, level, badges, PC |
| find-games.html | Launcher scan |
| welcome.html | First run |
| overlay.html | In-game stats and pop-ups |

Add `?theme=light` to any page for light mode, or `?still` to turn motion off.

All numbers are sample data. Fonts load from Google Fonts (falls back to Windows fonts offline).

## Motion in the desktop app (WPF)
- Cheap and safe: moving, scaling and fading (hover lift, play button shine, page entrance, tab underline, ring and line draw).
- Use with care: blur-behind panels and the drifting background glow. In WPF replace them with a flat translucent colour and a still gradient.
- Stop every animation while a game is running or the window is hidden.

## Credits
Gamer banners, Unsplash License (free):
- neon-room: Chuck Fortner, unsplash.com/photos/LFVBohYmtgc
- purple-rig: sdl sanjaya, unsplash.com/photos/2rQoMZLVXHc
- controller: Jose Gil, unsplash.com/photos/2pNdTBn4C7U
- desk-glow: Joshua Kettle, unsplash.com/photos/mHm1ASYNC0I
- screen-play: Fábio Magalhães, unsplash.com/photos/nmTm7knUnqs

Game artwork and logos (assets/art) come from Steam's store and belong to their publishers. They are placeholders for this private design review and must not be redistributed.
