'use strict';
/* The game page and the session report. */

const OV_ROWS = [['fps', 'FPS', '144'], ['low', '1% low', '111'], ['gpu', 'GPU', '62°  97%'], ['cpu', 'CPU', '58°  44%'], ['ram', 'RAM', '9.8 GB'], ['vram', 'VRAM', '6.2 GB'], ['time', 'Time', '01:12:09']];
const OV_COLORS = ['#FFFFFF', '#C8FF3D', '#4FD8FF', '#FFB547', '#FF7BC8', '#B7A3FF'];
const OV_FONTS = [['Bahnschrift', 'Bahnschrift'], ['Segoe UI', 'Segoe'], ['Consolas', 'Mono'], ['Impact', 'Impact']];
const reel = { id: 0, at: 0 };

pages.game = {
  bleed: true,
  load: (route) => call('view', { page: 'game', id: +route[1] || 0 }),
  html(d) {
    const g = d.game;
    if (reel.id !== g.id) { reel.id = g.id; reel.at = 0; }
    if (reel.at >= d.banners.length) reel.at = 0;
    const banner = d.banners[reel.at] || 'img/banner-default.svg';
    const t = d.totals;
    const tags = [
      g.genre && `<span class="pill">${esc(g.genre)}</span>`,
      g.developer && `<span class="pill">${esc(g.developer)}</span>`,
      g.year && `<span class="pill">${esc(g.year)}</span>`,
      `<span class="pill cyan">${g.launcher === 'Added by you' ? 'Added by you' : 'Found in ' + esc(g.launcher)}</span>`,
      `<span class="pill volt">${g.playing ? '● Playing now' : g.sessions ? 'Played ' + esc(g.lastText.toLowerCase()) : 'Never played'}</span>`,
    ].filter(Boolean).join('');
    const chips = (id, list, value, extra = '') => `<div class="chips" data-pick id="${id}" ${extra}>${list.map(([v, l]) => `<button type="button" class="chip ${String(value) === String(v) ? 'on' : ''}" data-v="${v}">${l}</button>`).join('')}</div>`;
    const o = d.overlay;
    return `
  <section class="hero banner">
    <img class="art" id="art" src="${esc(banner)}" alt="">
    <img class="art off" id="art2" src="${esc(banner)}" alt="">
    <a class="btn onart sm back" href="#library">${ic('back')}Library</a>
    <div class="tools">
      <button class="iconbtn more" data-menu="bmenu" aria-label="Banner and game options" style="background:rgba(8,10,16,.6);color:#fff;border-color:rgba(255,255,255,.2)">${ic('dots')}</button>
      <div class="menu" id="bmenu" style="right:0;top:52px">
        <button data-banner="upload">${ic('up')}Upload a new banner</button>
        <button data-banner="replace">${ic('swap')}Replace my banner</button>
        <button data-banner="official">${ic('download')}Use the game's own art</button>
        <button data-banner="default">${ic('reset')}Back to Gamer Buddy banner</button>
        <button data-edit="rename">${ic('edit')}Rename or fix detection</button>
        <button data-edit="exe">${ic('folder')}Change game file</button>
        <button data-edit="remove" style="color:var(--hot)">${ic('trash')}Remove from library</button>
      </div>
    </div>
    ${d.banners.length > 1 ? `<div class="reel" role="group" aria-label="Banner pictures">${d.banners.map((_, i) => `<button type="button" class="${i === reel.at ? 'on' : ''}" data-reel="${i}" aria-label="Picture ${i + 1}"></button>`).join('')}</div>` : ''}
  </section>

  <div class="head-row">
    <img class="square" src="${esc(g.poster || g.hero || 'img/banner-default.svg')}" alt="${esc(g.name)}">
    <div class="col" style="gap:10px;flex:1;min-width:320px;padding-bottom:4px"><h1>${esc(g.name)}</h1><div class="row wrap">${tags}</div></div>
    <div class="row" style="padding-bottom:8px">
      <button class="play" data-play="${g.id}">${PLAY}${g.playing ? 'BACK TO GAME' : 'PLAY'}</button>
      <button class="iconbtn" style="width:70px;height:70px;border-radius:22px" id="timerbtn" aria-label="Session timer">${ic('clock')}</button>
      <button class="iconbtn" style="width:70px;height:70px;border-radius:22px" id="fav" aria-pressed="${g.fav}" aria-label="Favourite">${ic('heart')}</button>
    </div>
  </div>

  <div class="page" style="padding-top:26px">
    <section class="card pre rv">
      <span class="pill volt">PRE-FLIGHT</span>
      ${d.checks.map((c) => `<span class="ok ${c.ok ? '' : 'bad'}">${c.ok ? ic('check') : `<span style="color:var(--warm);display:flex">${ic('warn')}</span>`}${esc(c.text)}</span>`).join('')}
      ${d.heavy ? `<span class="ok bad" id="heavy"><span style="color:var(--warm);display:flex">${ic('warn')}</span>${esc(d.heavy.text)}</span><button class="btn sm" id="closeheavy" style="margin-left:auto">Close ${esc(d.heavy.name)} before playing</button>` : ''}
    </section>

    <div class="tabs" role="tablist" id="tabs">
      <button class="tab" role="tab" data-tab="overview">${ic('home')}Overview</button>
      <button class="tab" role="tab" data-tab="performance">${ic('fps')}Performance</button>
      <button class="tab" role="tab" data-tab="overlay">${ic('layers')}On-screen overlay</button>
      <button class="tab" role="tab" data-tab="sessions">${ic('clock')}Sessions</button>
    </div>

    <div class="panel" id="panel-overview">
      <div class="grid">
        <div class="card stat s3 lift"><span class="eyebrow">Total played</span><div class="num">${esc(t.hours)}</div><span class="mu small">${t.sessions} session${t.sessions === 1 ? '' : 's'}${t.pastHours ? ` · ${t.pastHours} h from before` : ''}</span></div>
        <div class="card stat s3 lift"><span class="eyebrow">Average FPS</span><div class="num">${t.fps ? `<span data-count="${t.fps}">0</span>` : '–'}</div>${t.low ? `<span class="pill ${t.low >= t.fps * 0.6 ? 'good' : 'warm'}" style="width:max-content">1% low ${t.low} · ${t.low >= t.fps * 0.6 ? 'smooth' : 'uneven'}</span>` : `<span class="mu small">${esc(d.fpsWords)}</span>`}</div>
        <div class="card stat s3 lift"><span class="eyebrow">Peak temperature</span><div class="num">${t.peak ? `<span data-count="${t.peak}">0</span><small>°C</small>` : '–'}</div>${t.peak ? `<span class="pill ${t.peakOk ? 'good' : 'hot'}" style="width:max-content">Graphics · ${t.peakOk ? 'safe' : 'over the limit'}</span>` : '<span class="mu small">No readings yet</span>'}</div>
        <div class="card stat s3 lift"><span class="eyebrow">Slowdowns</span><div class="num">${t.slowdowns}</div><span class="mu small">${t.slowdowns ? 'sessions where heat slowed the PC' : t.sessions ? 'PC kept full speed' : 'Nothing measured yet'}</span></div>

        <section class="card s8">
          <div class="head"><div><h2>Heat in this game</h2><p class="mu">Average per week, last 12 weeks</p></div><span class="pill ${d.heat.note.cls}">${esc(d.heat.note.text)}</span></div>
          <div id="heat"></div>
        </section>
        <section class="card s4" style="align-items:center;text-align:center">
          <h2 style="align-self:flex-start">Smoothness</h2>
          <div id="smooth"></div>
          <p class="mu small">${esc(d.smooth ? d.smooth.text : d.fpsWords)}</p>
        </section>

        <section class="card s7"><h2>When you play it</h2><div id="days"></div></section>
        <section class="card s5">
          <h2>Best session</h2>
          ${d.best ? `<div class="row" style="gap:16px">${buddy('cheering', 84)}<div><h3>${esc(d.best.title)}</h3><p class="mu small">${esc(d.best.text)}</p></div></div><a class="btn" href="#session/${d.best.id}">Open that session</a>`
          : `<div class="row" style="gap:16px">${buddy('sleeping', 84)}<div><h3>No session yet</h3><p class="mu small">Play for a few minutes and your best one shows up here.</p></div></div>`}
        </section>
      </div>
    </div>

    <div class="panel" id="panel-performance" hidden>
      <div class="grid">
        <section class="card s12">
          <div class="head"><div><h2>Last session</h2><p class="mu">${esc(d.last ? d.last.when : 'No session yet')}</p></div>${chips('metric', [['fps', 'FPS'], ['gpu', 'GPU temp'], ['cpu', 'CPU temp'], ['load', 'GPU load'], ['ram', 'Memory']], 'fps')}</div>
          <div id="big"></div>
        </section>
        <section class="card s6"><h2>Time by temperature</h2>
          ${d.zones ? `<div class="row" style="gap:3px;height:26px"><i style="flex:${d.zones.cool};background:var(--good);border-radius:8px 0 0 8px;height:100%"></i><i style="flex:${d.zones.warm};background:var(--warm);height:100%"></i><i style="flex:${d.zones.hot};background:var(--hot);border-radius:0 8px 8px 0;height:100%"></i></div>
          <div class="row wrap"><span class="pill good">Cool ${d.zones.cool}%</span><span class="pill warm">Warm ${d.zones.warm}%</span><span class="pill hot">Hot ${d.zones.hot}%</span></div>` : '<p class="mu">Appears after your first session.</p>'}
        </section>
        <section class="card s6"><h2>Can your PC run it?</h2>
          <div class="col" style="gap:10px">${d.needs.length ? d.needs.map((n) => `<div class="row between"><span>${esc(n.text)}</span><span class="pill ${n.cls}">${esc(n.pill)}</span></div>`).join('') : '<p class="mu">No store details for this game.</p>'}</div>
        </section>
      </div>
    </div>

    <div class="panel" id="panel-overlay" hidden>
      <div class="grid">
        <div class="s8 col" style="gap:16px">
          <div class="stage" id="screen"><img src="${esc(d.banners[0] || g.hero || 'img/banner-default.svg')}" alt="Preview of the game screen"><div class="hud" id="hud" tabindex="0" aria-label="Overlay. Drag it, or use the arrow keys."></div></div>
          <p class="mu small">Drag the numbers anywhere on the screen, or pick a spot. This look is saved for <b>${esc(g.short)}</b> only. ${d.hideKeys.map((k) => `<kbd>${esc(k)}</kbd>`).join(' ')} hides it in the game.</p>
          <section class="card">
            <div class="head"><h3>Where it sits</h3>${chips('preset', [['full', 'Full'], ['slim', 'Slim line'], ['fps', 'FPS only']], o.layout)}</div>
            <div class="row wrap" style="gap:40px">
              <div class="pos" id="pos" aria-label="Screen position"></div>
              <div class="col" style="flex:1;min-width:240px;gap:6px">
                <label class="small mu">Size<input type="range" id="size" min="11" max="28" value="${o.size}"></label>
                <label class="small mu">Background<input type="range" id="back" min="0" max="90" value="${Math.round(o.back * 100)}"></label>
              </div>
            </div>
          </section>
        </div>
        <section class="card s4">
          <h2>What it shows</h2>
          <div id="items">${OV_ROWS.map((r) => `<div class="line-item"><span>${r[1]}</span><button type="button" class="sw" role="switch" aria-checked="${o.items.includes(r[0])}" data-m="${r[0]}" aria-label="Show ${r[1]}"></button></div>`).join('')}</div>
          <span class="eyebrow">Font</span>
          ${chips('font', OV_FONTS, o.font)}
          <span class="eyebrow">Colour</span>
          <div class="row wrap" id="colors">${OV_COLORS.map((c) => `<button type="button" class="swatch ${o.color === c ? 'on' : ''}" style="background:${c}" data-c="${c}" aria-label="Colour ${c}"></button>`).join('')}</div>
          <div class="line-item"><span>Turn red when hot</span><button type="button" class="sw" id="red" role="switch" aria-checked="${o.red}" aria-label="Turn red when hot"></button></div>
          <div class="line-item"><span>Show in this game</span><button type="button" class="sw" id="show" role="switch" aria-checked="${o.show}" aria-label="Show in this game"></button></div>
          <button class="btn volt" id="save">${ic('check')}Save for this game</button>
          <button class="btn" id="usedefault">Use my default look</button>
        </section>
      </div>
    </div>

    <div class="panel" id="panel-sessions" hidden>
      <section class="card">
        <div class="head"><h2>Every session</h2><button class="btn sm" id="past">${ic('plus')}Add past play time</button></div>
        ${d.sessions.length ? `<table class="table"><thead><tr><th>When</th><th>Length</th><th>Avg FPS</th><th>Peak</th><th>Markers</th><th>Verdict</th><th><span style="position:absolute;opacity:0">Delete</span></th></tr></thead><tbody>
        ${d.sessions.map((s) => `<tr ${s.imported ? '' : `data-href="session/${s.id}" tabindex="0"`}><td><b>${esc(s.when)}</b></td><td>${esc(s.length)}</td><td>${dash(s.fps)}</td><td>${dash(s.peak, '°')}</td><td class="mu">${s.markers}</td><td><span class="pill ${s.cls}">${esc(s.word)}</span></td><td style="text-align:right"><button type="button" class="btn sm" data-del="${s.id}" aria-label="Delete session of ${esc(s.when)}">${ic('trash')}</button></td></tr>`).join('')}</tbody></table>`
        : '<p class="mu">Your sessions appear here after the first time you play.</p>'}
      </section>
    </div>
  </div>`;
  },
  mount(d, route) {
    const g = d.game, id = g.id;
    /* banner pictures take turns */
    if (d.banners.length > 1) {
      let front = $('#art'), back = $('#art2');
      const show = (i) => {
        reel.at = (i + d.banners.length) % d.banners.length;
        back.onload = () => { back.classList.remove('off'); front.classList.add('off'); [front, back] = [back, front]; };
        if (back.getAttribute('src') === d.banners[reel.at]) back.onload();
        else back.src = d.banners[reel.at];
        $$('.reel button').forEach((b, n) => b.classList.toggle('on', n === reel.at));
      };
      let timer = still() ? null : every(() => { if (!document.hidden) show(reel.at + 1); }, 7000);
      $$('.reel button').forEach((b) => (b.onclick = () => { clearInterval(timer); show(+b.dataset.reel); if (!still()) timer = every(() => { if (!document.hidden) show(reel.at + 1); }, 7000); }));
    }

    $('#fav').onclick = async (e) => {
      const b = e.currentTarget, yes = b.getAttribute('aria-pressed') !== 'true';
      b.setAttribute('aria-pressed', yes);
      await call('favorite', { id, on: yes });
      toast({ title: yes ? 'Added to favourites' : 'Removed from favourites', text: yes ? `${g.name} now comes first in your lists.` : `${g.name} goes back to its usual place.`, time: 3500 });
    };
    $('#timerbtn').onclick = () => timerDialog(id);
    $('#closeheavy')?.addEventListener('click', () => confirmBox(`Close ${d.heavy.name}?`, 'It is asked to close, the same as clicking its X. Save your work in it first.', 'Close it', async () => {
      if (await act('closeApp', { process: d.heavy.process })) { $('#heavy')?.remove(); $('#closeheavy')?.remove(); toast({ mood: 'cheering', title: `${d.heavy.name} was asked to close`, text: 'More memory for your game.' }); }
    }));

    $$('[data-banner]').forEach((b) => (b.onclick = async () => { reel.at = 0; if (await act('banner', { id, action: b.dataset.banner })) render(true); }));
    $$('[data-edit]').forEach((b) => (b.onclick = () => {
      if (b.dataset.edit === 'remove') return confirmBox(`Remove ${g.name}?`, 'Its history and graphs are deleted from Gamer Buddy. The game itself stays on your PC. This cannot be undone.', 'Remove', async () => { await call('removeGame', { id }); go('library'); }, true);
      if (b.dataset.edit === 'exe') return act('changeExe', { id }).then(() => render(true));
      modal(`<h2>Rename or fix detection</h2><label class="small mu">Name<input class="field" id="rn" maxlength="100" value="${esc(g.name)}"></label>
        <label class="small mu">Real game process (only if play time is not counted)<input class="field" id="rp" maxlength="80" placeholder="for example RDR2"></label>
        <p class="small mu">File: ${esc(d.exe)}</p><div class="row" style="justify-content:flex-end"><button class="btn" data-close>Cancel</button><button class="btn volt" data-ok>Save</button></div>`,
      (m) => ($('[data-ok]', m).onclick = async () => { const name = $('#rn', m).value, process = $('#rp', m).value; closeModals(true); await call('rename', { id, name, process }); render(true); }), { label: 'Rename game' });
    }));

    /* charts */
    chart('#heat', { data: d.heat.data, color: 'var(--warm)', limit: d.heat.limit, unit: '°', h: 240, marks: d.heat.marks, labels: d.heat.labels });
    if (d.smooth) ring('#smooth', { value: d.smooth.score, size: 170, width: 14, center: `<div class="num" style="font-size:46px">${d.smooth.score}</div><div class="eyebrow">of 100</div>` });
    else ring('#smooth', { value: 0, size: 170, width: 14, center: '<div class="num" style="font-size:46px">–</div><div class="eyebrow">no FPS yet</div>' });
    chart('#days', { bars: true, data: d.days, labels: DAYS, hi: d.days.indexOf(Math.max(...d.days)), color: 'var(--violet)', unit: ' h', h: 180, empty: 'No play yet.' });
    const metric = (k) => {
      const c = { fps: ['var(--data)', null, ' FPS'], gpu: ['var(--warm)', d.limits.gpu, '°'], cpu: ['var(--violet)', d.limits.cpu, '°'], load: ['var(--cyan)', null, '%'], ram: ['var(--good)', null, ' GB'] }[k];
      return { data: d.last ? d.last[k] : [], color: c[0], limit: c[1], unit: c[2], labels: d.last?.labels, h: 320, empty: k === 'fps' ? d.fpsWords : k === 'cpu' ? 'No processor temperature. Settings shows how to turn it on.' : 'No readings yet.' };
    };
    chart('#big', metric('fps'));
    $('#metric').addEventListener('pick', (e) => $('#big')._set(metric(e.detail)));

    this.editor(d);

    $$('tr[data-href]').forEach((r) => r.addEventListener('keydown', (e) => { if (e.key === 'Enter') go(r.dataset.href); }));
    $$('[data-del]').forEach((b) => (b.onclick = (e) => { e.stopPropagation(); confirmBox('Delete this session?', 'Its graphs are removed too. This cannot be undone.', 'Delete', async () => { await call('deleteSession', { id: +b.dataset.del }); render(true); }, true); }));
    $('#past').onclick = () => modal(`<h2>Hours you already played</h2><p class="mu">One number is enough. It adds to your total and stays out of graphs and streaks.</p>
      <label class="small mu">Hours<input class="field" type="number" id="ph" min="0" max="50000" step="0.5" value="${d.totals.pastHours}"></label>
      <div class="row" style="justify-content:flex-end"><button class="btn" data-close>Cancel</button><button class="btn volt" data-ok>Save</button></div>`,
    (m) => ($('[data-ok]', m).onclick = async () => { const hours = +$('#ph', m).value || 0; closeModals(true); await call('pastHours', { id, hours }); render(true); }), { label: 'Hours already played', width: 480 });

    const show = tabs($('#tabs'), (name) => { history.replaceState(null, '', `#game/${id}/${name}`); app.busy = name === 'overlay'; if (name === 'overlay') this.paint?.(); });
    requestAnimationFrame(() => show(route[2] || 'overview'));
  },
  /* the drag and drop editor for the in-game numbers */
  editor(d) {
    const id = d.game.id;
    const o = { ...d.overlay, items: [...d.overlay.items] };
    const hud = $('#hud'), screen = $('#screen');
    const place = () => {
      const W = screen.clientWidth - hud.offsetWidth - 28, H = screen.clientHeight - hud.offsetHeight - 28;
      hud.style.transform = `translate(${14 + o.x * Math.max(0, W)}px,${14 + o.y * Math.max(0, H)}px)`;
      $$('#pos button').forEach((b) => b.classList.toggle('on', Math.abs(o.x - b.dataset.x) < 0.02 && Math.abs(o.y - b.dataset.y) < 0.02));
    };
    const paint = () => {
      const keys = o.layout === 'fps' ? ['fps'] : OV_ROWS.map((r) => r[0]).filter((k) => o.items.includes(k) && (o.layout !== 'slim' || (k !== 'low' && k !== 'vram')));
      hud.classList.toggle('line', o.layout === 'slim');
      hud.classList.toggle('hidden-in-game', !o.show);
      hud.innerHTML = keys.map((k) => { const r = OV_ROWS.find((x) => x[0] === k); return `<span class="l"><span class="k">${r[1]}</span><span>${r[2]}</span></span>`; }).join('') || '<span class="l">Nothing selected</span>';
      Object.assign(hud.style, { fontFamily: o.font, color: o.color, fontSize: o.size * Math.min(1, Math.max(0.55, screen.clientWidth / 900)) + 'px', background: `rgba(6,8,14,${o.back})` });
      place();
    };
    this.paint = paint;
    $('#pos').innerHTML = [0, 0.5, 1].flatMap((y) => [0, 0.5, 1].map((x) => `<button type="button" aria-label="${['Top', 'Middle', 'Bottom'][y * 2]} ${['left', 'centre', 'right'][x * 2]}" data-x="${x}" data-y="${y}"></button>`)).join('');
    $('#pos').onclick = (e) => { const b = e.target.closest('button'); if (b) { o.x = +b.dataset.x; o.y = +b.dataset.y; place(); } };
    hud.onpointerdown = (e) => {
      hud.setPointerCapture(e.pointerId);
      hud.classList.add('drag');
      const r = hud.getBoundingClientRect(), dx = e.clientX - r.left, dy = e.clientY - r.top;
      const clamp = (v) => Math.max(0, Math.min(1, v));
      hud.onpointermove = (m) => { const s = screen.getBoundingClientRect(); o.x = clamp((m.clientX - s.left - dx - 14) / Math.max(1, s.width - r.width - 28)); o.y = clamp((m.clientY - s.top - dy - 14) / Math.max(1, s.height - r.height - 28)); place(); };
      hud.onpointerup = () => { hud.onpointermove = null; hud.classList.remove('drag'); };
    };
    hud.onkeydown = (e) => {
      const step = { ArrowLeft: [-0.02, 0], ArrowRight: [0.02, 0], ArrowUp: [0, -0.02], ArrowDown: [0, 0.02] }[e.key];
      if (step) { e.preventDefault(); o.x = Math.max(0, Math.min(1, o.x + step[0])); o.y = Math.max(0, Math.min(1, o.y + step[1])); place(); }
    };
    $('#items').addEventListener('flip', (e) => { const k = e.target.dataset.m; o.items = e.detail ? [...o.items, k] : o.items.filter((x) => x !== k); paint(); });
    $('#red').addEventListener('flip', (e) => { o.red = e.detail; });
    $('#show').addEventListener('flip', (e) => { o.show = e.detail; paint(); });
    $('#colors').onclick = (e) => { const b = e.target.closest('.swatch'); if (!b) return; o.color = b.dataset.c; $$('.swatch').forEach((x) => x.classList.toggle('on', x === b)); paint(); };
    $('#font').addEventListener('pick', (e) => { o.font = e.detail; paint(); });
    $('#preset').addEventListener('pick', (e) => { o.layout = e.detail; paint(); });
    $('#size').oninput = (e) => { o.size = +e.target.value; paint(); };
    $('#back').oninput = (e) => { o.back = +e.target.value / 100; paint(); };
    $('#save').onclick = async () => { if (await act('overlay', { id, ...o })) toast({ mood: 'cheering', title: 'Saved', text: `${d.game.name} now uses this look.` }); };
    $('#usedefault').onclick = async () => { await call('overlayDefault', { id }); toast({ title: 'Default look', text: 'This game follows the standard overlay again.' }); app.busy = false; render(true); };
    const watcher = new ResizeObserver(() => { if (screen.clientWidth) paint(); });
    watcher.observe(screen);
    app.cleanup.push(() => watcher.disconnect());
  },
};

/* ---------- session report ---------- */
pages.session = {
  bleed: true,
  load: async (route) => (await call('view', { page: 'session', id: +route[1] || 0 })),
  html(d) {
    const delta = (v, up, cls) => (v === null || v === undefined || v === 0 ? '' : `<span class="pill ${(v > 0) === up ? 'good' : cls}" style="width:max-content">${v > 0 ? '+' : ''}${v} vs your usual</span>`);
    return `
  <section class="hero strip">
    <img class="art" src="${esc(d.hero || 'img/banner-default.svg')}" alt="">
    <div style="flex:1;min-width:320px">
      <a class="btn onart sm" href="#game/${d.gameId}/sessions">${ic('back')}${esc(d.short)}</a>
      <h1 style="margin-top:18px">${esc(d.title)}</h1>
      <div class="row wrap" style="margin-top:10px"><span class="pill glass">${esc(d.range)}</span><span class="pill glass">${esc(d.game)}</span>${d.score === null ? '' : `<span class="pill ${d.score >= 80 ? 'good' : d.score >= 60 ? 'warm' : 'hot'}">Session score ${d.score}</span>`}</div>
    </div>
    ${buddy(d.mood, 140)}
  </section>
  <div class="page" style="padding-top:28px">
    <div class="grid">
      <div class="card stat s3 lift"><span class="eyebrow">Average FPS</span><div class="num">${d.fps ? `<span data-count="${d.fps}">0</span>` : '–'}</div>${delta(d.fpsDelta, true, 'warm')}</div>
      <div class="card stat s3 lift"><span class="eyebrow">1% low</span><div class="num">${d.low ? `<span data-count="${d.low}">0</span>` : '–'}</div><span class="mu small">${d.stutters === null || d.stutters === undefined ? 'No frame readings' : d.stutters ? `about ${d.stutters} stutters per hour` : 'no stutters seen'}</span></div>
      <div class="card stat s3 lift"><span class="eyebrow">Graphics peak</span><div class="num">${d.gpuPeak ? `<span data-count="${d.gpuPeak}">0</span><small>°C</small>` : '–'}</div><span class="mu small">${d.gpuAvg ? `average ${d.gpuAvg}°` : 'No readings'}</span></div>
      <div class="card stat s3 lift"><span class="eyebrow">Processor peak</span><div class="num">${d.cpuPeak ? `<span data-count="${d.cpuPeak}">0</span><small>°C</small>` : '–'}</div>${d.cpuPeak ? delta(d.cpuDelta, false, 'warm') : '<span class="mu small">Needs the sensor driver</span>'}</div>
      <section class="card s12 rv">
        <div class="head"><div><h2>Frames per second</h2><p class="mu">Move over the line to read any moment</p></div>${d.pins.length ? `<span class="pill volt">${d.pins.length} marker${d.pins.length === 1 ? '' : 's'}</span>` : ''}</div>
        <div id="fps"></div>
        ${d.pins.length ? `<div class="moments" aria-label="Moments in this session">${d.pins.map((p) => `<button type="button" class="pin" style="left:${p.pos}%" title="${esc(p.title)}" aria-label="${esc(p.title)}" data-pin="${esc(p.title)}">${ic(p.icon)}</button>`).join('')}</div>` : ''}
      </section>
      <section class="card s6 rv"><h2>Graphics temperature</h2><div id="gpu"></div></section>
      <section class="card s6 rv" style="--d:.08s"><h2>Processor temperature</h2><div id="cpu"></div></section>
      <section class="card s4 rv"><h2>Graphics load</h2><div id="load"></div></section>
      <section class="card s4 rv" style="--d:.08s"><h2>Memory used</h2><div id="ram"></div></section>
      <section class="card s4 rv" style="--d:.16s"><h2>Fan speed</h2><div id="fan"></div></section>
    </div>
  </div>`;
  },
  mount(d) {
    const s = d.series, t = d.labels;
    chart('#fps', { data: s.fps, color: 'var(--data)', unit: ' FPS', h: 300, labels: t, empty: 'No FPS in this session.' });
    chart('#gpu', { data: s.gpu, color: 'var(--warm)', limit: d.limits.gpu, unit: '°', h: 200, labels: t });
    chart('#cpu', { data: s.cpu, color: 'var(--violet)', limit: d.limits.cpu, unit: '°', h: 200, labels: t, empty: 'No processor temperature in this session.' });
    chart('#load', { data: s.load, color: 'var(--cyan)', unit: '%', h: 160 });
    chart('#ram', { data: s.ram, color: 'var(--good)', unit: ' GB', h: 160 });
    chart('#fan', { data: s.fan, color: 'var(--mu)', unit: ' rpm', h: 160, empty: 'Your card does not report fan speed.' });
    $$('[data-pin]').forEach((b) => (b.onclick = () => toast({ title: 'This moment', text: b.dataset.pin, time: 4000 })));
  },
};
