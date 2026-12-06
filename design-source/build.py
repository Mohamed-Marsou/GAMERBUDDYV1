"""Gamer Buddy screen mockups. Builds HTML and renders PNGs with headless Chrome.
Run:  python build.py          (all data is sample data, all games are made up)
"""
import math, random, subprocess, tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent
OUT = ROOT.parent / "design"
CHROME = r"C:\Program Files\Google\Chrome\Application\chrome.exe"
W, H = 1440, 900

CSS = """
:root{--bg:#07090f;--side:#0a0d15;--card:#0f1320;--card2:#151a2a;--line:#ffffff12;--line2:#ffffff22;
--text:#eef2ff;--soft:#a7b0c8;--faint:#6b7492;--blue:#3d8bff;--cyan:#35e6ff;--green:#34e39a;--amber:#ffb020;--red:#ff4d6a;--vio:#8f7bff}
.light{--bg:#eef1f8;--side:#ffffff;--card:#ffffff;--card2:#f3f5fb;--line:#0b102012;--line2:#0b102024;
--text:#0d1224;--soft:#47506b;--faint:#7a839e;--blue:#1f6feb;--cyan:#0098c7;--green:#0b9d64;--amber:#c27c00;--red:#e0264a;--vio:#6a55e0}
*{box-sizing:border-box;margin:0;padding:0}
body{width:1440px;height:900px;overflow:hidden;font:14px 'Segoe UI',sans-serif;color:var(--text);background:var(--bg)}
h1,h2,h3,.num,.brand{font-family:Bahnschrift,'Segoe UI',sans-serif}
.app{width:1440px;height:900px;display:flex;position:relative;background:radial-gradient(900px 500px at 85% -10%,#3d8bff1f,transparent),var(--bg)}
.side{width:224px;background:var(--side);border-right:1px solid var(--line);padding:20px 14px;display:flex;flex-direction:column;gap:4px;flex:none}
.brand{display:flex;gap:10px;align-items:center;font-size:19px;font-weight:700;padding:0 8px 22px;letter-spacing:.5px}
.nav{display:flex;gap:12px;align-items:center;padding:11px 12px;border-radius:10px;color:var(--soft);position:relative}
.nav.on{background:linear-gradient(90deg,#3d8bff30,#3d8bff08);color:var(--text)}
.nav.on:before{content:"";position:absolute;left:-14px;top:9px;bottom:9px;width:3px;border-radius:3px;background:var(--cyan);box-shadow:0 0 12px var(--cyan)}
.me{margin-top:auto;display:flex;gap:10px;align-items:center;padding:12px;border:1px solid var(--line);border-radius:12px}
.av{width:36px;height:36px;border-radius:11px;background:linear-gradient(135deg,var(--blue),var(--cyan));display:grid;place-items:center;color:#04101f;font:700 16px Bahnschrift}
main{flex:1;padding:22px 28px;display:flex;flex-direction:column;gap:16px;min-width:0}
.top{display:flex;justify-content:space-between;align-items:center;min-height:52px}
h1{font-size:28px;font-weight:600}h2{font-size:17px;font-weight:600}
.sub{color:var(--faint);margin-top:2px}
.row{display:flex;gap:16px}.col{display:flex;flex-direction:column;gap:16px}.f{flex:1;min-width:0}
.card{background:var(--card);border:1px solid var(--line);border-radius:16px;padding:18px;position:relative}
.head{display:flex;justify-content:space-between;align-items:center;margin-bottom:12px}
.lbl{font-size:11px;letter-spacing:1.4px;text-transform:uppercase;color:var(--faint)}
.num{font-size:30px;font-weight:600;line-height:1.15}.num small{font-size:14px;color:var(--faint);margin-left:3px}
.btn{display:inline-flex;gap:8px;align-items:center;justify-content:center;padding:10px 18px;border-radius:10px;border:1px solid var(--line2);font-weight:600;white-space:nowrap}
.btn.pri{background:linear-gradient(100deg,var(--blue),var(--cyan));color:#03101f;border:0;box-shadow:0 6px 24px #35e6ff35}
.light{color:var(--text)}
.light .btn.pri{color:#fff}
.pill{display:inline-block;padding:4px 10px;border-radius:99px;font-size:12px;border:1px solid var(--line2);color:var(--soft);white-space:nowrap}
.ok{color:var(--green)}.warn{color:var(--amber)}.bad{color:var(--red)}.cy{color:var(--cyan)}.dim{color:var(--faint)}.soft{color:var(--soft)}
.art{border-radius:12px;position:relative;overflow:hidden}
.art svg{position:absolute;inset:0;width:100%;height:100%}
.art b{position:absolute;left:14px;bottom:12px;font:700 18px Bahnschrift;color:#fff;letter-spacing:1px;text-shadow:0 2px 10px #000c;text-transform:uppercase}
.line{display:flex;justify-content:space-between;align-items:center;gap:12px;padding:10px 0;border-bottom:1px solid var(--line)}
.line:last-child{border:0}
.bar{height:6px;border-radius:9px;background:var(--line);overflow:hidden}.bar i{display:block;height:100%;border-radius:9px;background:linear-gradient(90deg,var(--blue),var(--cyan))}
.tg{display:inline-block;vertical-align:middle;width:42px;height:24px;border-radius:99px;background:var(--line2);position:relative;flex:none}
.tg:after{content:"";position:absolute;width:18px;height:18px;border-radius:99px;top:3px;left:3px;background:#fff}
.tg.on{background:var(--blue)}.tg.on:after{left:21px}
.field{background:var(--card2);border:1px solid var(--line2);border-radius:10px;padding:11px 14px;color:var(--soft)}
.seg{display:inline-flex;background:var(--card2);border:1px solid var(--line);border-radius:10px;padding:3px}
.seg span{padding:7px 14px;border-radius:8px;color:var(--soft);white-space:nowrap}.seg span.on{background:var(--blue);color:#fff}
.banner{display:flex;align-items:center;gap:16px;border-radius:14px;padding:14px 18px;border:1px solid #ffb02066;background:linear-gradient(90deg,#ffb02022,transparent)}
.dot{width:8px;height:8px;border-radius:9px;background:var(--green);box-shadow:0 0 10px var(--green);display:inline-block;margin-right:7px}
.modal{position:absolute;inset:0;background:#03050bc4;backdrop-filter:blur(5px);display:grid;place-items:center}
.box{background:var(--card);border:1px solid var(--line2);border-radius:20px;padding:30px;width:520px;box-shadow:0 30px 90px #000a}
"""

ICONS = {
 "Home": "M3 11l9-8 9 8M5 9v12h14V9", "Library": "M4 4h6v16H4zM14 4h6v16h-6z",
 "Hardware": "M7 7h10v10H7zM9 3v4M15 3v4M9 17v4M15 17v4M3 9h4M3 15h4M17 9h4M17 15h4",
 "History": "M4 20V10M10 20V4M16 20v-7M22 20H2", "Reminders": "M6 17V10a6 6 0 0112 0v7l2 2H4zM10 22h4",
 "Safe limits": "M12 3l8 3v6c0 5-4 8-8 9-4-1-8-4-8-9V6z", "Settings": "M4 6h16M4 12h16M4 18h16M9 4v4M15 10v4M8 16v4",
}

def icon(d, s=18, c="currentColor"):
    return f'<svg width="{s}" height="{s}" viewBox="0 0 24 24" fill="none" stroke="{c}" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="{d}"/></svg>'

def logo(s=30):
    # symbol only: a buddy face inside a hexagon
    return (f'<svg width="{s}" height="{s}" viewBox="0 0 32 32"><defs><linearGradient id="lg" x1="0" y1="0" x2="1" y2="1"><stop stop-color="#3d8bff"/><stop offset="1" stop-color="#35e6ff"/></linearGradient></defs>'
            '<path d="M16 1l13 7.500v15L16 31 3 23.500v-15z" fill="url(#lg)"/><rect x="9" y="12" width="4" height="7" rx="2" fill="#06101f"/><rect x="19" y="12" width="4" height="7" rx="2" fill="#06101f"/><path d="M11 22q5 4 10 0" stroke="#06101f" stroke-width="2" fill="none" stroke-linecap="round"/></svg>')

GAMES = {"Neon Drift": ("#2b0f5e", "#ff3d9a", 3), "Iron Frontier": ("#2a1606", "#ff8a2a", 11), "Void Harbor": ("#04263a", "#22d3c5", 7),
         "Skyforge": ("#10245c", "#5aa8ff", 5), "Ashen Vale": ("#1b0d12", "#e0485e", 9), "Pixel Rally": ("#12351f", "#8be04a", 2)}

def art(name, h, w="100%", title=True):
    a, b, seed = GAMES[name]
    r = random.Random(seed)
    def ridge(base, amp):
        pts = " ".join(f"{x},{base + r.uniform(-amp, amp):.0f}" for x in range(0, 401, 40))
        return f"0,200 {pts} 400,200"
    gid = f"g{seed}"
    svg = (f'<svg viewBox="0 0 400 200" preserveAspectRatio="xMidYMid slice"><defs><linearGradient id="{gid}" x1="0" y1="0" x2="0" y2="1"><stop stop-color="{a}"/><stop offset="1" stop-color="{b}"/></linearGradient></defs>'
           f'<rect width="400" height="200" fill="url(#{gid})"/><circle cx="{r.randint(200,320)}" cy="70" r="38" fill="#fff" opacity=".35"/>'
           f'<polygon points="{ridge(125,28)}" fill="{a}" opacity=".6"/><polygon points="{ridge(158,18)}" fill="#05060c" opacity=".78"/></svg>')
    return f'<div class="art" style="height:{h}px;width:{w}">{svg}{f"<b>{name}</b>" if title else ""}</div>'

def spark(color="var(--cyan)", h=60, base=.5, amp=.18, seed=1, limit=None, fill=True):
    r = random.Random(seed); v = base; pts = []
    for i in range(61):
        v = min(.95, max(.05, v + r.uniform(-amp, amp) / 2 + (base - v) * .2))
        pts.append((i * 10, h - v * h))
    p = " ".join(f"{x},{y:.1f}" for x, y in pts)
    lim = f'<line x1="0" x2="600" y1="{h-limit*h}" y2="{h-limit*h}" stroke="var(--red)" stroke-dasharray="6 6" opacity=".7" vector-effect="non-scaling-stroke"/>' if limit else ""
    area = f'<polygon points="0,{h} {p} 600,{h}" fill="{color}" opacity=".12"/>' if fill else ""
    return f'<svg width="100%" height="{h}" viewBox="0 0 600 {h}" preserveAspectRatio="none" style="display:block">{area}<polyline points="{p}" fill="none" stroke="{color}" stroke-width="2" vector-effect="non-scaling-stroke"/>{lim}</svg>'

def ring(pct, big, small, color="var(--cyan)", s=120):
    c = 2 * math.pi * 52
    return (f'<svg width="{s}" height="{s}" viewBox="0 0 120 120"><circle cx="60" cy="60" r="52" fill="none" stroke="var(--line)" stroke-width="9"/>'
            f'<circle cx="60" cy="60" r="52" fill="none" stroke="{color}" stroke-width="9" stroke-linecap="round" stroke-dasharray="{c*pct} {c}" transform="rotate(-90 60 60)" style="filter:drop-shadow(0 0 6px {color})"/>'
            f'<text x="60" y="64" text-anchor="middle" fill="var(--text)" font-family="Bahnschrift" font-size="27">{big}</text><text x="60" y="83" text-anchor="middle" fill="var(--faint)" font-size="11">{small}</text></svg>')

def bars(vals, labels, h=120):
    m = max(vals) or 1
    return '<div style="display:flex;gap:10px;align-items:flex-end">' + "".join(
        f'<div style="flex:1;text-align:center"><div style="height:{h}px;display:flex;align-items:flex-end"><div style="width:100%;height:{v/m*100:.0f}%;border-radius:6px 6px 2px 2px;background:linear-gradient(var(--cyan),var(--blue))"></div></div><div class="dim" style="font-size:11px;margin-top:6px">{l}</div></div>'
        for v, l in zip(vals, labels)) + "</div>"

def stat(label, value, unit="", note="", cls="ok"):
    return f'<div class="card f"><div class="lbl">{label}</div><div class="num">{value}<small>{unit}</small></div><div class="{cls}" style="font-size:12px">{note}</div></div>'

def line(a, b): return f'<div class="line"><span class="soft">{a}</span><span>{b}</span></div>'
def tg(on=True): return f'<span class="tg {"on" if on else ""}"></span>'
def head(t, right=""): return f'<div class="head"><h2>{t}</h2>{right}</div>'

def shell(active, title, sub, body, actions="", extra=""):
    nav = "".join(f'<div class="nav {"on" if k == active else ""}">{icon(d)}{k}</div>' for k, d in ICONS.items())
    return (f'<div class="app"><aside class="side"><div class="brand">{logo()}Gamer Buddy</div>{nav}'
            '<div class="me"><div class="av">M</div><div><div>Mohamed</div><div class="dim" style="font-size:12px"><span class="dot"></span>Watching for games</div></div></div></aside>'
            f'<main><div class="top"><div><h1>{title}</h1><div class="sub">{sub}</div></div><div class="row" style="align-items:center">{actions}</div></div>{body}</main>{extra}</div>')

def btn(t, pri=False): return f'<span class="btn {"pri" if pri else ""}">{t}</span>'

# ---------------- screens ----------------
def welcome():
    steps = "".join(f'<div style="height:4px;width:70px;border-radius:4px;background:{"var(--cyan)" if i == 0 else "var(--line2)"}"></div>' for i in range(3))
    return (f'<div class="app" style="align-items:center;justify-content:center;flex-direction:column;gap:22px;background:radial-gradient(700px 500px at 50% 25%,#3d8bff33,transparent),var(--bg)">'
            f'{logo(64)}<h1 style="font-size:34px">Hey, I am your Gamer Buddy</h1><div class="soft" style="font-size:17px">Let\'s make your profile. It stays on this PC.</div>'
            '<div class="card col" style="width:460px;gap:12px"><div class="lbl">Your first name</div><div class="field" style="border-color:var(--cyan);color:var(--text)">Mohamed<span class="cy">|</span></div>'
            '<div class="lbl">Last name</div><div class="field">Tmarsou</div><div class="row"><div class="f col" style="gap:6px"><div class="lbl">Gender</div><div class="seg"><span class="on">Male</span><span>Female</span><span>Skip</span></div></div><div class="f col" style="gap:6px"><div class="lbl">Birthday</div><div class="field">DD / MM / YYYY</div></div></div><div class="lbl">Avatar colour</div><div class="row" style="gap:10px">' + "".join(f'<div class="av" style="background:{c};{"outline:2px solid #fff;outline-offset:2px" if i == 0 else ""}"></div>' for i, c in enumerate(["#35e6ff", "#8f7bff", "#34e39a", "#ffb020", "#ff4d6a"])) +
            f'</div>{line("Start with Windows", tg())}{line("Follow Windows light or dark mode", tg())}{btn("Create my profile", True)}</div><div class="row" style="gap:8px">{steps}</div></div>')

def home(alert=False):
    banner = (f'<div class="banner">{icon("M12 3L2 21h20zM12 10v5M12 18v.1", 26, "var(--amber)")}<div class="f"><b>GPU ran hot in Neon Drift: 86 °C (limit 83 °C)</b><div class="soft">Today 21:14, for 2 min 10 s. Stays here until solved, ignored or a later check passes.</div></div>{btn("Solved", True)}{btn("Ignore")}{btn("See graph")}</div>') if alert else ""
    hero = (f'<div class="card f" style="padding:0;overflow:hidden">{art("Neon Drift", 250 if not alert else 210, title=False)}<div style="position:absolute;left:24px;bottom:22px;color:#fff"><div class="lbl" style="color:#fff">Continue playing</div><h1 style="font-size:36px">Neon Drift</h1>'
            f'<div style="margin-bottom:12px">42 h played · last played yesterday</div>{btn("▶  Play", True)}</div></div>')
    health = f'<div class="card" style="width:320px;text-align:center">{head("PC health")}{ring(.92 if not alert else .74, "92" if not alert else "74", "out of 100", "var(--green)" if not alert else "var(--amber)", 140)}<div class="{"ok" if not alert else "warn"}">{"Last session was within safe zones" if not alert else "One thing needs a look"}</div></div>'
    stats = f'<div class="row">{stat("This week", "11.4", "h", "▲ 2.1 h vs last week")}{stat("Average session", "1:38", "", "5 days played", "dim")}{stat("Peak GPU temp", "72" if not alert else "86", "°C", "Safe" if not alert else "Above limit", "ok" if not alert else "warn")}{stat("Average FPS", "141", "", "1% low 96", "dim")}</div>'
    lib = "".join(f'<div class="f">{art(n, 105)}<div class="dim" style="margin-top:6px;font-size:12px">{t}</div></div>' for n, t in [("Iron Frontier", "18 h · 2 days ago"), ("Void Harbor", "9 h · Monday"), ("Skyforge", "27 h · last week"), ("Ashen Vale", "4 h · last week")])
    body = f'{banner}<div class="row">{hero}{health}</div>{stats}<div class="card">{head("Recent games", "<span class=cy>Open library →</span>")}<div class="row">{lib}</div></div>'
    return shell("Home", "Good evening, Mohamed", "Sunday · no game running", body, btn("+ Add game"))

def library():
    data = [("Neon Drift", "42 h"), ("Iron Frontier", "18 h"), ("Void Harbor", "9 h"), ("Skyforge", "27 h"), ("Ashen Vale", "4 h"), ("Pixel Rally", "Never played")]
    cards = "".join(f'<div class="card" style="padding:10px;{"border-color:var(--cyan);box-shadow:0 0 30px #35e6ff30" if i == 0 else ""}">{art(n, 215)}<div class="head" style="margin:10px 4px 2px"><span class="soft">{t}</span>{btn("▶ Play", i == 0)}</div></div>' for i, (n, t) in enumerate(data))
    body = f'<div class="row" style="justify-content:space-between"><div class="field" style="width:340px">Search games and apps…</div><div class="seg"><span class="on">All 6</span><span>Games</span><span>Apps</span><span>Favourites</span></div></div><div style="display:grid;grid-template-columns:repeat(3,1fr);gap:16px">{cards}</div>'
    return shell("Library", "Library", "Only what you add is tracked", body, btn("+ Add game", True))

def add_game():
    box = (f'<div class="modal"><div class="box col" style="width:640px"><div class="head"><h2>Add a game or app</h2><span class="dim">✕</span></div>'
           f'<div style="border:2px dashed #35e6ff77;border-radius:14px;padding:26px;text-align:center">{icon("M12 16V4M7 9l5-5 5 5M4 20h16", 36, "var(--cyan)")}<div style="margin:8px">Pick the .exe file of the game</div>{btn("Choose .exe", True)}</div>'
           f'<div class="field">D:\Games\Void Harbor\VoidHarbor.exe</div>'
           f'<div class="lbl">Searching: exe name, then folder name</div>'
           f'<div class="row">{art("Void Harbor", 90, "160px", False)}<div class="f"><h2>Void Harbor</h2><div class="soft">Details found from the exe name</div><div class="dim">Nothing found? A generic icon is used. <span class="cy">Add a cover</span> or skip.</div></div></div>'
           f'<div class="row" style="justify-content:flex-end">{btn("Cancel")}{btn("Add to library", True)}</div></div></div>')
    return library().replace('</main></div>', f'</main>{box}</div>')

def game_page(light=False):
    hero = (f'<div style="position:relative">{art("Neon Drift", 230, title=False)}<div style="position:absolute;left:24px;bottom:20px;color:#fff;text-shadow:0 2px 12px #000a"><h1 style="font-size:40px">NEON DRIFT</h1><div>Racing · Sample Studio · 2025</div></div>'
            f'<div style="position:absolute;right:20px;bottom:20px" class="row">{btn("▶  PLAY", True)}<span class="btn" style="color:#fff;background:#0008">⋯</span></div></div>')
    tabs = '<div class="seg" style="align-self:flex-start"><span class="on">Overview</span><span>Performance</span><span>Sessions</span><span>Settings</span></div>'
    stats = f'<div class="row">{stat("Total played", "42", "h 10 m", "31 sessions", "dim")}{stat("Average session", "1:21", "", "Longest 3:48", "dim")}{stat("Average FPS", "141", "", "1% low 96", "dim")}{stat("GPU peak", "78", "°C", "Safe")}{stat("CPU peak", "71", "°C", "Safe")}</div>'
    low = (f'<div class="row"><div class="card f">{head("FPS, last session", "<span class=pill>1 h 52 m</span>")}{spark(h=130, base=.65, seed=4)}</div>'
           f'<div class="card" style="width:300px">{head("Days played")}{bars([1.2,0,2.1,.8,1.5,3.4,2.4], ["Mon","Tue","Wed","Thu","Fri","Sat","Sun"], 112)}</div>'
           f'<div class="card" style="width:290px">{head("About")}<div class="soft" style="line-height:1.6">Race through a rain-soaked city at night, tune your car and outrun rival crews.</div>{line("Opened from", "Gamer Buddy / itself")}{line("File", "NeonDrift.exe")}</div></div>')
    h = shell("Library", "Neon Drift", "Library / Neon Drift", hero + tabs + stats + low, btn("♡ Favourite"))
    return f'<div class="light">{h}</div>' if light else h

def generic():
    body = (f'<div class="card row" style="align-items:center;gap:22px;padding:26px"><div style="width:130px;height:130px;border-radius:22px;background:var(--card2);display:grid;place-items:center">{logo(70)}</div><div class="f"><h1>MyIndieGame</h1><div class="soft">No details found online. Tracking works the same.</div><div class="dim">D:\\Games\\MyIndieGame\\MyIndieGame.exe</div></div>{btn("▶  PLAY", True)}{btn("Search again")}{btn("Edit name and cover")}</div>'
            f'<div class="row">{stat("Total played", "0", "h", "Row created on first launch", "dim")}{stat("Sessions", "0")}{stat("Average FPS", "–")}{stat("GPU peak", "–")}</div>'
            f'<div class="card" style="height:420px;display:grid;place-items:center;text-align:center"><div>{icon(ICONS["History"], 56, "var(--faint)")}<h2 style="margin:12px">Your graphs appear after the first session</h2><div class="dim">Press Play, or start the game yourself.</div></div></div>')
    return shell("Library", "MyIndieGame", "Library / generic game page", body)

def scene():
    r = random.Random(8)
    towers = "".join(f'<rect x="{x}" y="{y}" width="{r.randint(50,120)}" height="900" fill="#{r.choice(["0b1030","131a45","090c22"])}"/>' for x, y in ((i * 90, r.randint(130, 430)) for i in range(17)))
    lights = "".join(f'<rect x="{r.randint(0,1440)}" y="{r.randint(220,600)}" width="6" height="10" fill="{r.choice(["#ff3d9a","#35e6ff","#ffd36b"])}" opacity=".7"/>' for _ in range(220))
    return ('<svg width="1440" height="900" style="position:absolute;inset:0"><defs><linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop stop-color="#1a0b45"/><stop offset=".7" stop-color="#b0397f"/></linearGradient></defs>'
            f'<rect width="1440" height="900" fill="url(#sky)"/>{towers}{lights}<polygon points="0,900 600,560 840,560 1440,900" fill="#16131f"/><path d="M720 570v40M720 650v70M720 780v100" stroke="#ffd36b" stroke-width="9"/>'
            '<path d="M560 790q40-90 100-90h120q60 0 100 90v50H560z" fill="#05060c"/><rect x="585" y="795" width="60" height="12" fill="#ff3d5a"/><rect x="795" y="795" width="60" height="12" fill="#ff3d5a"/></svg>')

def hud():
    rows = [("GPU", ["62 °C", "97 %", "1905 MHz"]), ("GPU FAN", ["1650 RPM"]), ("VRAM", ["6.2 / 12 GB"]), ("CPU", ["58 °C", "44 %", "4450 MHz"]), ("RAM", ["9.8 / 16 GB"]), ("FPS", ["144", "1% low 98"]), ("FRAME", ["6.9 ms"])]
    r = "".join(f'<div style="display:flex;gap:16px"><span style="width:84px">{k}</span>' + "".join(f"<span>{v}</span>" for v in vs) + "</div>" for k, vs in rows)
    return (f'<div style="position:absolute;left:22px;top:18px;color:#fff;font:600 18px/1.45 Bahnschrift;text-shadow:0 0 3px #000,1px 1px 2px #000">'
            f'<div style="margin-bottom:8px">Mr. Mohamed is playing Neon Drift for 01:24:09</div>{r}</div>')

def overlay():
    return f'<div class="app">{scene()}{hud()}<div style="position:absolute;right:20px;bottom:16px;color:#fffa;font-size:12px">Ctrl + Shift + H hides the stats</div></div>'

def game_alert():
    pop = (f'<div style="position:absolute;right:24px;top:24px;width:420px;background:#0d111ef2;border:1px solid #ffb020;border-radius:16px;padding:20px;box-shadow:0 0 40px #ffb02055">'
           f'<div class="row" style="align-items:center;gap:12px">{icon("M12 3L2 21h20zM12 10v5M12 18v.1", 30, "var(--amber)")}<div><div class="lbl warn">Warning · sound played</div><h2>Your GPU is too hot</h2></div></div>'
           f'<div class="num warn" style="font-size:46px;margin:6px 0">86<small>°C · limit 83 °C</small></div><div class="soft">Lower graphics settings or check the fans and airflow.</div>'
           f'<div class="row" style="margin-top:14px;align-items:center">{btn("OK", True)}<span class="dim">or press Ctrl + Shift + O. Your game keeps focus.</span></div></div>')
    return f'<div class="app">{scene()}{hud().replace("62 °C", "<span style=color:#ffb020>86 °C</span>")}{pop}</div>'

def app_alert():
    box = (f'<div class="modal"><div class="box col" style="width:620px;border-color:var(--amber);box-shadow:0 0 80px #ffb02040"><div class="row" style="align-items:center">{icon("M12 3L2 21h20zM12 10v5M12 18v.1", 40, "var(--amber)")}<div><div class="lbl warn">While you were playing Neon Drift</div><h1>GPU reached 86 °C</h1></div></div>'
           f'{spark("var(--amber)", 120, .65, .2, 12, .74)}<div class="row">{stat("Limit", "83", "°C")}{stat("Peak", "86", "°C")}{stat("Time above", "2:10")}</div>'
           f'<div class="soft">Try first: clean dust filters, check GPU fans spin, set a frame rate limit.</div><div class="row" style="justify-content:flex-end">{btn("See details")}{btn("OK", True)}</div></div></div>')
    return home(True).replace('</main></div>', f'</main>{box}</div>')

def hardware():
    def part(n, model, temp, load, extra, seed, col):
        return (f'<div class="card"><div class="head"><div><h2>{n}</h2><div class="dim">{model}</div></div><span class="pill ok">● Safe</span></div><div class="row" style="align-items:flex-end"><div class="num">{temp}</div><div class="num soft" style="font-size:22px">{load}</div><div class="dim f" style="text-align:right">{extra}</div></div>{spark(col, 110, .5, .2, seed)}</div>')
    cards = "".join([part("Processor", "AMD Ryzen 5 5600", "46°", "18%", "3.9 GHz · 41 W", 2, "var(--cyan)"), part("Graphics card", "NVIDIA RTX 3060", "41°", "9%", "Fan 0 RPM · 0.9 GB VRAM", 5, "var(--vio)"),
                     part("Memory", "16 GB", "7.1 GB", "44%", "8.9 GB free", 7, "var(--green)"), part("Motherboard", "MSI A520M-A PRO", "35°", "", "3 fans · 12.1 V", 9, "var(--blue)"),
                     part("Storage", "Sample SSD 1 TB", "38°", "2%", "612 GB free", 11, "var(--amber)"), part("Network", "Ethernet", "24 ms", "", "▼ 1.2 MB/s ▲ 0.1", 13, "var(--cyan)")])
    return shell("Hardware", "Your hardware", "Live only while this page is open or a game runs", f'<div style="display:grid;grid-template-columns:repeat(3,1fr);gap:16px">{cards}</div>', '<div class="seg"><span class="on">Live</span><span>Last session</span><span>30 days</span></div>')

def gpu():
    def g(t, v, col, seed, lim=None): return f'<div class="card">{head(t, f"<span class=num style=font-size:20px>{v}</span>")}{spark(col, 115, .55, .2, seed, lim)}</div>'
    body = (f'<div class="row"><div class="card" style="width:300px;text-align:center">{ring(.62, "62°", "limit 83°", "var(--cyan)", 170)}<div class="ok">Well inside the safe zone</div></div><div class="card f">{head("Card details")}{line("Model", "NVIDIA GeForce RTX 3060")}{line("Memory", "12 GB")}{line("Driver", "32.0.16.2101")}{line("Hottest this month", "78 °C in Neon Drift")}</div>'
            f'<div class="card f">{head("Buddy says")}<div class="soft" style="line-height:1.7">This card averages 3 °C warmer than last month in the same games. Dust may be building up.</div><br>{btn("Remind me to clean it")}</div></div>'
            f'<div style="display:grid;grid-template-columns:1fr 1fr;gap:16px">{g("Temperature","62 °C","var(--amber)",3,.83)}{g("Load","97 %","var(--cyan)",4)}{g("Core speed","1905 MHz","var(--vio)",6)}{g("Fan speed","1650 RPM","var(--green)",8)}</div>')
    return shell("Hardware", "Graphics card", "Hardware / RTX 3060 · sample session", body, '<div class="seg"><span>Live</span><span class="on">Session</span><span>30 days</span></div>')

def history():
    r = random.Random(4)
    heat = '<div style="display:grid;grid-template-columns:repeat(26,1fr);grid-auto-flow:column;grid-template-rows:repeat(7,16px);gap:5px">' + "".join(f'<div style="border-radius:4px;background:rgba(61,139,255,{r.choice([.08,.08,.25,.5,.75,1])})"></div>' for _ in range(182)) + "</div>"
    top = "".join(f'<div style="padding:9px 0"><div class="head" style="margin-bottom:5px"><span>{n}</span><span class="dim">{h} h</span></div><div class="bar"><i style="width:{h/42*100:.0f}%"></i></div></div>' for n, h in [("Neon Drift", 42), ("Skyforge", 27), ("Iron Frontier", 18), ("Void Harbor", 9)])
    ses = "".join(line(a, b) for a, b in [("Today · Neon Drift · 1 h 52 m", "141 FPS · 78 °C"), ("Yesterday · Skyforge · 2 h 05 m", "117 FPS · 71 °C"), ("Friday · Neon Drift · 0 h 48 m", "138 FPS · 74 °C")])
    body = (f'<div class="row">{stat("Total played","100","h","since 1 October","dim")}{stat("Sessions","74")}{stat("Average session","1:21")}{stat("Favourite day","Saturday")}{stat("Longest streak","9","days")}</div>'
            f'<div class="card">{head("Play days, last 6 months")}{heat}</div><div class="row"><div class="card f">{head("Hours per week")}{bars([6,9,7,12,10,8,9,11], ["W42","W43","W44","W45","W46","W47","W48","W49"], 150)}</div><div class="card" style="width:330px">{head("Most played")}{top}</div></div>'
            f'<div class="card">{head("Latest sessions", "<span class=cy>Export →</span>")}{ses}</div>')
    return shell("History", "Your gaming history", "Everything is stored on this PC", body, '<div class="seg"><span>Week</span><span>Month</span><span class="on">All time</span></div>')

def report():
    body = (f'<div class="card row" style="align-items:center">{art("Neon Drift", 110, "210px", False)}<div class="f"><div class="lbl">Session finished</div><h1>Nice run, Mohamed</h1><div class="soft">Neon Drift · 19:22 to 21:14 · 1 h 52 m</div></div>{ring(.88,"88","session score","var(--green)")}</div>'
            f'<div class="row">{stat("Average FPS","141","","1% low 96","dim")}{stat("GPU max","78","°C","Safe")}{stat("CPU max","71","°C","Safe")}{stat("RAM peak","11.2","GB","of 16 GB","dim")}</div>'
            f'<div class="card">{head("FPS over time")}{spark(h=100, base=.65, seed=15)}</div><div class="card">{head("Temperature over time", "<span class=dim>red line = GPU limit</span>")}{spark("var(--amber)", 100, .55, .15, 16, .83)}</div>'
            f'<div class="card">{head("Breaks")}<div class="soft">You took 1 of 2 water breaks. No walk in 1 h 52 m.</div></div>')
    return shell("History", "Session report", "History / today", body, btn("Open game page"))

def reminders():
    def rem(name, every, on, col, pct, left): return f'<div class="card f" style="text-align:center"><div class="head"><h2>{name}</h2>{tg(on)}</div>{ring(pct, left, "until next", col, 150)}<div class="soft" style="margin:10px">Every {every}</div>{btn("Change")}</div>'
    body = (f'<div class="row">{rem("Drink water","30 min",True,"var(--cyan)",.6,"12:00")}{rem("Take a walk","90 min",True,"var(--green)",.35,"58:00")}{rem("Rest your eyes","20 min",False,"var(--vio)",0,"Off")}</div>'
            f'<div class="row"><div class="card f">{head("Session timer")}<div class="soft">Tell me when I have played this long</div><div class="num" style="font-size:54px">02:00<small>hours</small></div><div class="seg"><span>1 h</span><span class="on">2 h</span><span>3 h</span><span>Custom</span></div></div>'
            f'<div class="card f">{head("How reminders show")}{line("Small pop-up over the game", tg())}{line("Play a soft sound", tg())}{line("Count only while a game is running", tg())}{line("Hold during critical heat alerts", tg())}</div></div>'
            f'<div class="card">{head("Preview")}<div class="field row" style="justify-content:space-between;align-items:center"><span>💧 Mohamed, water time. You have been playing for 30 minutes.</span><span class="row">{btn("Done", True)}{btn("In 10 min")}</span></div></div>')
    return shell("Reminders", "Take care of yourself", "Gentle reminders while you play", body, btn("+ New reminder", True))

def limits():
    def row(p, m, warn, crit, pct): return f'<div class="line" style="padding:20px 0"><div style="width:250px"><h2>{p}</h2><div class="dim">{m}</div></div><div class="f"><div style="height:10px;border-radius:9px;background:linear-gradient(90deg,var(--green) 0 {pct}%,var(--amber) {pct}% {pct+9}%,var(--red) {pct+9}%)"></div></div><span class="field warn">Warn {warn}</span><span class="field bad">Critical {crit}</span></div>'
    body = (f'<div class="banner" style="border-color:#34e39a55;background:#34e39a14"><div class="f"><b>Set automatically for your parts</b><div class="soft">Starting values are suggestions. Change any of them.</div></div>{btn("Reset to automatic")}</div>'
            f'<div class="card">{row("Processor","Ryzen 5 5600","80 °C","88 °C",72)}{row("Graphics card","RTX 3060","83 °C","90 °C",74)}{row("Storage","SSD","65 °C","75 °C",62)}{row("Motherboard","A520M-A PRO","70 °C","80 °C",66)}{row("Memory use","16 GB","90 %","96 %",80)}</div>'
            f'<div class="card">{head("Alert rules")}{line("Only check while a game is running", tg())}{line("Wait before alerting", "<span class=field>10 seconds</span>")}{line("Sound", "<span class=field>Soft chime ▾</span>")}{line("Show pop-up over the game without taking focus", tg())}</div>')
    return shell("Safe limits", "Safe limits", "When should your buddy speak up?", body)

def settings():
    body = (f'<div class="row"><div class="col f"><div class="card">{head("Appearance")}{line("Theme", "<div class=seg><span class=on>Follow Windows</span><span>Dark</span><span>Light</span></div>")}{line("Animations", tg())}{line("Reduce motion", tg(False))}</div>'
            f'<div class="card">{head("Start and updates")}{line("Start with Windows", tg())}{line("Check for updates monthly", tg())}{line("Version 1.0.0", btn("Check now"))}</div>'
            f'<div class="card">{head("Your data")}{line("Stored on this PC only", "<span class=ok>● No telemetry</span>")}{line("Backup", btn("Export"))}{line("History", "<span class=\'btn bad\'>Delete all</span>")}</div></div>'
            f'<div class="col f"><div class="card">{head("In-game overlay")}{line("Show automatically when a game starts", tg())}{line("Position", "<div class=seg><span class=on>Top left</span><span>Top right</span><span>Bottom</span></div>")}{line("Text colour", "White ▾")}{line("Size", "<span class=field>100 %</span>")}{line("Show or hide", "<span class=pill>Ctrl + Shift + H</span>")}</div>'
            f'<div class="card">{head("What the overlay shows")}{line("Play timer and my name", tg())}{line("FPS and 1% low", tg())}{line("GPU temperature, load, speed", tg())}{line("CPU temperature, load, speed", tg())}{line("RAM and VRAM", tg())}{line("Fan speed", tg(False))}</div></div></div>')
    return shell("Settings", "Settings", "Make it yours", body)

def profile():
    badges = "".join(f'<div class="card f" style="text-align:center;background:var(--card2)">{logo(48)}<h2>{a}</h2><div class="dim">{b}</div></div>' for a, b in [("Night owl","10 late sessions"),("Cool runner","7 days in safe zone"),("Hydrated","20 water breaks"),("Collector","5 games added")])
    body = (f'<div class="card row" style="align-items:center;gap:22px;padding:30px"><div class="av" style="width:110px;height:110px;border-radius:30px;font-size:52px">M</div><div class="f"><h1 style="font-size:36px">Mohamed</h1><div class="soft">Playing with Gamer Buddy since October 2026</div></div>{btn("Edit profile")}</div>'
            f'<div class="row">{stat("Hours","100","h")}{stat("Games","6")}{stat("Sessions","74")}{stat("Breaks taken","83","%")}</div><div class="card">{head("Badges (idea, optional)")}<div class="row">{badges}</div></div>'
            f'<div class="card">{head("This PC")}{line("Processor","AMD Ryzen 5 5600")}{line("Graphics","NVIDIA RTX 3060")}{line("Memory","16 GB")}{line("Board","MSI A520M-A PRO")}{line("System","Windows 10")}</div>')
    return shell("Home", "Profile", "Stored on this PC", body)

def tray():
    menu = (f'<div style="position:absolute;right:150px;bottom:62px;width:260px" class="card">{line("<b>Gamer Buddy</b>", "<span class=dot></span>")}{line("Open","")}{line("Play Neon Drift","▶")}{line("Overlay", tg())}{line("Pause reminders", tg(False))}{line("Quit","")}</div>')
    toast = (f'<div style="position:absolute;right:20px;bottom:62px;width:0"></div><div class="card" style="position:absolute;right:20px;top:40px;width:380px"><div class="row" style="align-items:center">{logo(40)}<div><b>Neon Drift detected</b><div class="soft">Tracking started. Have fun, Mohamed.</div></div></div></div>'
             f'<div class="card" style="position:absolute;right:20px;top:136px;width:380px"><b>Update available: 1.1.0</b><div class="soft" style="margin:6px 0 12px">New safe limits and fixes. Signed download.</div><div class="row">{btn("Update", True)}{btn("Later")}</div></div>')
    bar = f'<div style="position:absolute;left:0;right:0;bottom:0;height:48px;background:#0b0e17;border-top:1px solid var(--line);display:flex;justify-content:flex-end;align-items:center;padding-right:20px;gap:18px">{logo(24)}<span>21:14</span></div>'
    return f'<div class="app" style="background:linear-gradient(135deg,#0d1b3a,#05070d)">{toast}{menu}{bar}</div>'

SCREENS = {
 "01-welcome-create-profile": welcome, "02-home": home, "03-library": library, "04-add-game": add_game, "05-game-page": game_page,
 "06-game-page-generic": generic, "07-in-game-overlay": overlay, "08-in-game-alert": game_alert, "09-alert-after-minimize": app_alert,
 "10-home-with-pinned-alert": lambda: home(True), "11-hardware-overview": hardware, "12-hardware-graphics-card": gpu, "13-history": history,
 "14-session-report": report, "15-reminders-and-timers": reminders, "16-safe-limits": limits, "17-settings": settings, "18-profile": profile,
 "19-home-light-mode": lambda: f'<div class="light">{home()}</div>', "20-game-page-light-mode": lambda: game_page(True), "21-tray-and-notifications": tray,
}

if __name__ == "__main__":
    OUT.mkdir(exist_ok=True)
    html_dir = ROOT / "html"; html_dir.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory() as prof:
        for name, fn in SCREENS.items():
            page = html_dir / f"{name}.html"
            page.write_text(f'<!DOCTYPE html><meta charset="utf-8"><style>{CSS}</style><body>{fn()}</body>', encoding="utf-8")
            subprocess.run([CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars", f"--user-data-dir={prof}", f"--window-size={W},{H}",
                            f"--screenshot={OUT / (name + '.png')}", page.as_uri()], check=True, capture_output=True, timeout=60)
            print("ok", name)
