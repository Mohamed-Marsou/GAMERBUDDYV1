'use strict';
/* Home and Library. */

const DAYS = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'];
const hm = (min) => `${Math.floor(min / 60)}:${String(Math.round(min % 60)).padStart(2, '0')}`;

/* ---------- home ---------- */
const metaPills = (g) => [
  g.genre && `<span class="pill glass">${esc(g.genre)}</span>`,
  `<span class="pill glass">${esc(g.hoursText)} played</span>`,
  `<span class="pill glass">${esc(g.lastText)}</span>`,
  g.fps && `<span class="pill glass">${g.fps} FPS avg</span>`,
  g.peak && `<span class="pill ${g.heatClass || 'good'}">${g.peak}° peak · ${g.heatClass === 'hot' ? 'hot' : g.heatClass === 'warm' ? 'warm' : 'safe'}</span>`,
].filter(Boolean).join('');

const titleArt = (g) => (g.logo ? `<img class="gamelogo" src="${esc(g.logo)}" alt="${esc(g.name)}">` : `<h1 class="herotitle">${esc(g.name)}</h1>`);

pages.home = {
  bleed: true,
  load: () => call('view', { page: 'home' }),
  html(d) {
    const g = d.games.find((x) => x.id === d.current) || d.games[0];
    const delta = d.week.delta;
    const hero = g
      ? `<div id="who" class="col" style="gap:14px;align-items:flex-start">
          <span class="pill volt" id="tag">${g.playing ? '● PLAYING NOW' : 'CONTINUE PLAYING'}</span>
          <a id="logolink" href="#game/${g.id}" aria-label="Open the game page">${titleArt(g)}</a>
          <div class="row wrap" id="meta">${metaPills(g)}</div></div>
        <div class="row" style="gap:14px">
          <button class="play" id="playbtn" data-play="${g.id}">${PLAY}<span id="playword">${g.playing ? 'BACK TO GAME' : 'PLAY'}</span></button>
          <button class="btn onart" id="timerbtn" style="height:70px;width:70px;border-radius:22px" aria-label="Session timer">${ic('clock')}</button>
        </div>`
      : `<h1 class="herotitle">Add your first game</h1><p>I find games from Steam, Epic, the EA app, Ubisoft and your game folders.</p>
        <div class="row"><a class="btn volt" href="#scan">${ic('search')}Find my games</a><button class="btn onart" data-add-game>${ic('plus')}Add a game</button></div>`;
    const read = (href, label, value, spark) => `<a class="read" href="${href}"><span class="mu small">${label}</span><span class="num">${value}</span><div data-spark="${spark}"></div></a>`;
    return `
  <section class="hero home" aria-label="Continue playing">
    <img class="art" id="art" src="${esc(g?.hero || 'img/banner-default.svg')}" alt="">
    <div class="stage">
      <div class="col" style="gap:18px;align-items:flex-start">
        <div class="say glass rv">${buddy(d.mood, 64)}<div><div class="eyebrow">${esc(d.greeting)}</div><div style="font:600 18px/1.3 var(--disp)">${esc(d.say)}</div></div></div>
        ${hero}
      </div>
      <aside class="rig glass rv" style="--d:.12s" aria-label="Your rig right now">
        <div class="row between"><div><div class="eyebrow">Your rig right now</div><h2 style="margin-top:6px">${esc(d.rig.state)}</h2></div><div id="score"></div></div>
        ${read('#health', 'Graphics', `<span data-live="gpu">${dash(app.live.gpu)}</span>°`, 'gpu')}
        ${read('#health', 'Processor', `<span data-live="cpu">${dash(app.live.cpu)}</span>°`, 'cpu')}
        ${read('#health', 'Memory GB', `<span data-live="ram">${dash(app.live.ram)}</span>`, 'ram')}
        ${read('#session/0', 'Last FPS', dash(d.rig.lastFps), 'fps')}
        <a class="btn onart" href="#health">${ic('health')}Open health story</a>
      </aside>
    </div>
    ${g ? `<div>
      <div class="row between"><span class="eyebrow" style="color:#C6CDE0">Your games · hover to preview, click to open</span><a class="small" href="#library" style="color:#fff">See library →</a></div>
      <div class="switcher" id="switcher">${d.games.map((x) => poster(x, x.playing ? '<span class="badge pill volt">PLAYING</span>' : '', x.id === g.id ? 'now' : '')).join('')}<a class="poster add" href="#scan"><span>${ic('plus')}<br>Find my games</span></a></div>
    </div>` : ''}
    <button class="hint" id="down" type="button">YOUR WEEK ↓</button>
  </section>

  <div class="page" id="week" style="padding-top:48px">
    <div class="grid">
      <section class="card s7 rv">
        <div class="head"><div><h2>This week</h2><p class="mu">Hours played per day</p></div><div style="text-align:right"><div class="num" style="font-size:44px"><span data-count="${d.week.total}">0</span> h</div><span class="pill ${delta >= 0 ? 'good' : ''}">${delta >= 0 ? '▲' : '▼'} ${Math.abs(delta)} h vs last week</span></div></div>
        <div id="weekbars"></div>
      </section>
      <section class="card s5 rv" style="--d:.1s">
        ${d.attention ? `<div class="head"><h2>Needs your attention</h2><span class="pill warm">1 thing</span></div>
        <div class="row" style="align-items:flex-start;gap:16px">${buddy('worried', 76)}<div><h3>${esc(d.attention.title)}</h3><p class="mu small" style="margin-top:6px">${esc(d.attention.text)}</p></div></div>
        <div id="trend"></div>
        <div class="row wrap"><a class="btn volt" href="#health">Show me why</a><button class="btn" id="cleaned">I cleaned it</button><button class="btn" id="snooze">Remind me later</button></div>`
        : `<div class="head"><h2>Needs your attention</h2><span class="pill good">Nothing</span></div>
        <div class="row" style="align-items:flex-start;gap:16px">${buddy('cheering', 76)}<div><h3>Nothing to look after right now</h3><p class="mu small" style="margin-top:6px">I speak up when a part gets steadily hotter or goes over its limit.</p></div></div>
        <a class="btn" href="#health">Open PC health</a>`}
      </section>

      <section class="card s8 rv">
        <div class="head"><div><h2>Temperatures, last 12 weeks</h2><p class="mu">Average while playing</p></div>
          <div class="chips" data-pick id="tchips"><button class="chip on" data-v="gpu">Graphics</button><button class="chip" data-v="cpu">Processor</button></div></div>
        <div id="temps"></div>
      </section>
      <section class="card s4 rv" style="--d:.1s">
        <h2>Today's goal</h2>
        <div class="row" style="justify-content:center"><div id="goal"></div></div>
        <p class="mu small" style="text-align:center" id="goaltext"></p>
        <div class="chips" data-pick id="budget" style="justify-content:center">${[[60, '1 h'], [120, '2 h'], [180, '3 h'], [0, 'Off']].map(([v, l]) => `<button class="chip ${d.goal.budget === v ? 'on' : ''}" data-v="${v}">${l}</button>`).join('')}</div>
      </section>

      <section class="card s8 rv">
        <div class="head"><h2>Latest sessions</h2><a class="btn sm" href="#recap">Monthly recap</a></div>
        ${d.latest.length ? `<table class="table"><thead><tr><th>Game</th><th>When</th><th>Length</th><th>FPS</th><th>Peak</th><th>Verdict</th></tr></thead><tbody>${d.latest.map((r) => `<tr data-href="session/${r.id}" tabindex="0"><td><a class="row" href="#game/${r.gameId}"><img src="${esc(r.image || 'img/banner-default.svg')}" width="40" height="40" style="border-radius:10px;object-fit:cover;object-position:50% 25%;height:40px" alt=""><b>${esc(r.game)}</b></a></td><td class="mu">${esc(r.when)}</td><td>${esc(r.length)}</td><td>${dash(r.fps)}</td><td>${dash(r.peak, '°')}</td><td><span class="pill ${r.cls}">${esc(r.word)}</span></td></tr>`).join('')}</tbody></table>`
        : '<p class="mu">Your sessions appear here after the first time you play.</p>'}
      </section>
      <section class="card s4 rv" style="--d:.1s">
        <h2>While you were away</h2>
        <div class="col" style="gap:10px">${d.away.map((a) => `<a class="row" href="#health" style="align-items:flex-start"><span class="pill ${a.cls}">${esc(a.tag)}</span><span class="small">${esc(a.text)}</span></a>`).join('')}</div>
        <a class="btn" href="#health">All reports</a>
      </section>
    </div>
  </div>`;
  },
  mount(d) {
    let current = d.games.find((x) => x.id === d.current) || d.games[0];
    const show = (id) => {
      const g = d.games.find((x) => x.id === id);
      if (!g || g.id === current.id) return;
      current = g;
      const a = $('#art');
      a.style.opacity = 0;
      later(() => { a.onload = () => (a.style.opacity = 1); a.src = g.hero || 'img/banner-default.svg'; }, 180);
      $('#logolink').innerHTML = titleArt(g);
      $('#logolink').href = '#game/' + g.id;
      $('#tag').textContent = g.playing ? '● PLAYING NOW' : g.id === d.current ? 'CONTINUE PLAYING' : g.fav ? 'A FAVOURITE' : 'IN YOUR LIBRARY';
      $('#playword').textContent = g.playing ? 'BACK TO GAME' : 'PLAY';
      $('#meta').innerHTML = metaPills(g);
      $('#playbtn').dataset.play = g.id;
      $$('#switcher [data-g]').forEach((p) => p.classList.toggle('now', +p.dataset.g === id));
      const w = $('#who');
      w.classList.remove('fadeswap');
      void w.offsetWidth;
      w.classList.add('fadeswap');
    };
    let hover;
    $$('#switcher [data-g].poster').forEach((p) => {
      p.addEventListener('pointerenter', () => { clearTimeout(hover); hover = setTimeout(() => show(+p.dataset.g), 160); });
      p.addEventListener('focus', () => show(+p.dataset.g));
      p.addEventListener('pointerleave', () => clearTimeout(hover));
    });
    $('#switcher')?.addEventListener('wheel', (e) => { const s = e.currentTarget; if (s.scrollWidth > s.clientWidth && Math.abs(e.deltaY) > Math.abs(e.deltaX)) { s.scrollLeft += e.deltaY; e.preventDefault(); } }, { passive: false });
    $('#timerbtn')?.addEventListener('click', () => timerDialog(current.id));
    $('#down').onclick = () => $('#week').scrollIntoView();
    $$('tr[data-href]').forEach((r) => r.addEventListener('keydown', (e) => { if (e.key === 'Enter') go(r.dataset.href); }));

    this.sparks();
    chart('[data-spark="fps"]', { data: d.rig.fpsSpark, color: 'var(--data)', mini: true, h: 34 });
    ring('#score', { value: d.rig.score, color: d.rig.score >= 85 ? 'var(--data)' : 'var(--warm)', size: 66, width: 7, center: `<b style="font:700 20px var(--disp)">${d.rig.score}</b>` });
    chart('#weekbars', { bars: true, data: d.week.days, labels: DAYS, hi: d.week.days.indexOf(Math.max(...d.week.days)), unit: ' h', h: 220, label: 'Hours played per day this week', empty: 'No play yet this week.' });
    if (d.attention) chart('#trend', { data: d.attention.data, color: 'var(--hot)', h: 110, unit: '°', labels: d.attention.labels });
    const temps = (which) => ({ ...d.temps[which], color: which === 'cpu' ? 'var(--violet)' : 'var(--warm)', unit: '°', h: 250, empty: which === 'cpu' ? 'No processor temperature yet. Settings shows how to turn it on.' : 'The 12 week trend appears after you play.' });
    chart('#temps', temps('gpu'));
    $('#tchips').addEventListener('pick', (e) => $('#temps')._set(temps(e.detail)));

    const goal = (budget) => {
      ring('#goal', { value: budget ? d.goal.played : 0, max: budget || 1, size: 168, width: 14, center: `<div class="num" style="font-size:34px">${hm(d.goal.played)}</div><div class="eyebrow">${budget ? 'of ' + budget / 60 + ' h' : 'today'}</div>` });
      const played = d.goal.played >= 60 ? `${Math.floor(d.goal.played / 60)} h ${d.goal.played % 60} m` : `${d.goal.played} m`;
      $('#goaltext').textContent = budget ? (d.goal.played >= budget ? `You reached your ${budget / 60} h goal for today.` : `${played} of your ${budget / 60} h play budget. I will nudge you at ${budget / 60} h.`) : `${played} played today. No goal set.`;
    };
    goal(d.goal.budget);
    $('#budget').addEventListener('pick', async (e) => { d.goal.budget = +e.detail; goal(d.goal.budget); await call('budget', { minutes: d.goal.budget }); });
    $('#cleaned')?.addEventListener('click', async () => { await call('logEvent', { title: 'Cleaned dust' }); await call('snooze'); toast({ mood: 'cheering', title: 'Logged', text: 'I will compare your next sessions with the ones before.' }); render(true); });
    $('#snooze')?.addEventListener('click', async () => { await call('snooze'); toast({ title: 'Reminder set', text: 'I will bring it up again in a week.' }); render(true); });
  },
  sparks() {
    for (const [k, c] of [['gpu', 'var(--warm)'], ['cpu', 'var(--violet)'], ['ram', 'var(--good)']]) {
      const el = $(`[data-spark="${k}"]`);
      if (!el) continue;
      const data = app.sparks[k];
      if (el._opts) { el._opts.data = data; el._redraw(); el.classList.add('in'); }
      else chart(el, { data, color: c, mini: true, h: 34 });
    }
  },
  live() { this.sparks(); },
};

/* ---------- library ---------- */
const library = { filter: 'all', sort: 'last', scanning: false };

function wallCells(d) {
  const match = { all: () => true, fav: (g) => g.fav, week: (g) => g.thisWeek, hot: (g) => g.hot, never: (g) => !g.sessions }[library.filter];
  const order = { last: (a, b) => b.lastStamp - a.lastStamp, hours: (a, b) => b.hours - a.hours, name: (a, b) => a.name.localeCompare(b.name) }[library.sort];
  // Favourites stay first, whatever the sort.
  const list = d.games.filter(match).sort((a, b) => b.fav - a.fav || order(a, b));
  if (!list.length) return `<div class="card empty" style="grid-column:1/-1">${buddy('sleeping', 90)}<h3>${d.games.length ? 'No games match' : 'Nothing here yet'}</h3><p class="mu">${d.games.length ? 'Try another filter.' : 'Press Add game, or let me find your games.'}</p></div>`;
  return list.map((g, i) => {
    const badge = g.playing ? '<span class="badge pill volt">PLAYING</span>' : g.isNew ? '<span class="badge pill volt">NEW</span>' : '';
    const pill = g.playing ? '<span class="pill volt">Playing now</span>' : g.heat ? `<span class="pill ${g.heatClass}">${esc(g.heat)}</span>` : g.sessions ? '' : '<span class="pill">New</span>';
    return `<div class="cell rv" style="--d:${Math.min(i, 8) * 60}ms">${poster(g, badge)}<div class="meta"><b title="${esc(g.name)}">${esc(g.name)}</b>${pill}</div><div class="small mu">${esc(g.hoursText)} · ${esc(g.launcher)}${g.hasArt ? '' : ' · no art found'}</div></div>`;
  }).join('');
}

pages.library = {
  load: () => call('view', { page: 'library' }),
  html(d) {
    const chips = (id, list, value) => `<div class="chips" data-pick id="${id}">${list.map(([v, l]) => `<button class="chip ${value === v ? 'on' : ''}" data-v="${v}">${l}</button>`).join('')}</div>`;
    return `<div class="page">
    <div class="pagehead">
      <div><h1>Library</h1><p>${d.count} game${d.count === 1 ? '' : 's'} · ${d.hours} hours · ${d.auto ? 'new installs are added on their own' : 'scan when you install something'}</p></div>
      <div class="row"><a class="btn" href="#scan">${ic('search')}Find my games</a><button class="btn volt" data-add-game>${ic('plus')}Add game</button></div>
    </div>
    <section class="card watch rv">
      <span class="scan ${library.scanning ? 'on' : ''}" id="spinner"></span>
      <div style="flex:1;min-width:280px"><h3 id="watchtitle">${d.auto ? 'Watching your launchers' : 'Launcher watch is off'}</h3><p class="mu small" id="watchtext">${d.auto ? 'I look every time you open this page. New games show up here by themselves, with their art and your hours.' : 'Turn it on to look every time you open this page, or press Scan now.'}</p></div>
      <div class="row wrap">${d.launchers.map((l) => `<span class="pill ${l.installed ? 'good' : ''}">${esc(l.name)}${l.installed ? '' : ' · not installed'}</span>`).join('')}</div>
      <button class="btn sm" id="scannow">${ic('reset')}Scan now</button>
      <button class="sw" id="auto" role="switch" aria-checked="${d.auto}" aria-label="Look for new games when this page opens"></button>
    </section>
    <div class="row between wrap">
      ${chips('filter', [['all', 'All'], ['fav', 'Favourites'], ['week', 'This week'], ['hot', 'Runs hot'], ['never', 'Never played']], library.filter)}
      ${chips('sort', [['last', 'Last played'], ['hours', 'Most hours'], ['name', 'A to Z']], library.sort)}
    </div>
    <div class="wall" id="wall">${wallCells(d)}</div>
  </div>`;
  },
  mount(d, route, quiet) {
    const redraw = () => { $('#wall').innerHTML = wallCells(d); activate($('#wall'), true); };
    $('#filter').addEventListener('pick', (e) => { library.filter = e.detail; redraw(); });
    $('#sort').addEventListener('pick', (e) => { library.sort = e.detail; redraw(); });
    const scan = async (asked) => {
      if (library.scanning) return;
      library.scanning = true;
      $('#spinner')?.classList.add('on');
      const r = await call('scan');
      library.scanning = false;
      $('#spinner')?.classList.remove('on');
      if (!r) return;
      if (r.added.length) {
        const names = r.added.slice(0, 3).map((g) => g.name).join(', ') + (r.added.length > 3 ? ` and ${r.added.length - 3} more` : '');
        toast({
          mood: 'cheering', title: `${r.added.length} new game${r.added.length === 1 ? '' : 's'} found`, text: `Added: ${names}.`, time: 12000,
          actions: [{ label: 'OK' }, { label: 'Undo', run: async () => { await call('undoAdd', { ids: r.added.map((g) => g.id) }); refresh(); } }],
        });
        if (app.page === 'library') render(true);
      } else if (asked) toast({ title: 'Nothing new', text: `I checked your launchers: ${r.found} game${r.found === 1 ? '' : 's'} on this PC, all known.` });
    };
    $('#scannow').onclick = () => scan(true);
    $('#auto').addEventListener('flip', async (e) => { await call('toggle', { key: 'autoAdd', on: e.detail }); await render(true); if (e.detail) $('#scannow').click(); });
    if (d.auto && !quiet) later(() => scan(false), 500);
  },
};
