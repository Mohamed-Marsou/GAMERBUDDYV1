'use strict';
/* The shell, the bridge to the program, charts and motion. Taken from the design and fed with real data.
   Every text that comes from the PC (game names, program names) goes through esc() before it is shown. */

const ICONS = {
  home: 'M3 11l9-8 9 8M5 9.5V20h5v-6h4v6h5V9.5', library: 'M4 4h6v16H4zM14 4h6v16h-6z', health: 'M3 12h4l3-8 4 16 3-8h4',
  recap: 'M12 3l2.6 5.6 6 .7-4.5 4.1 1.2 6L12 16.4 6.7 19.4l1.2-6L3.4 9.3l6-.7z', keys: 'M3 6h18v12H3zM7 10h.1M11 10h.1M15 10h.1M7 14h10',
  settings: 'M4 7h10M18 7h2M4 17h2M10 17h10M16 4.5v5M8 14.5v5', search: 'M11 4a7 7 0 100 14 7 7 0 000-14zM21 21l-5-5',
  sun: 'M12 8a4 4 0 100 8 4 4 0 000-8zM12 2v2M12 20v2M5 5l1.4 1.4M17.6 17.6L19 19M2 12h2M20 12h2M5 19l1.4-1.4M17.6 6.4L19 5',
  moon: 'M21 13A9 9 0 1111 3a7 7 0 0010 10z', play: 'M7 4l13 8-13 8z', dots: 'M4.5 12h1M11.5 12h1M18.5 12h1M4.5 12.8h1M11.5 12.8h1M18.5 12.8h1M4.5 11.2h1M11.5 11.2h1M18.5 11.2h1', plus: 'M12 5v14M5 12h14',
  up: 'M12 16V4M7 9l5-5 5 5M4 20h16', swap: 'M4 8h14l-4-4M20 16H6l4 4', reset: 'M4 9a8 8 0 111 8M4 4v5h5', heart: 'M12 20s-7-4.6-7-10a4 4 0 017-2.6A4 4 0 0119 10c0 5.4-7 10-7 10z',
  clock: 'M12 7v5l3.5 2M12 3a9 9 0 100 18 9 9 0 000-18z', back: 'M15 6l-6 6 6 6', next: 'M9 6l6 6-6 6', check: 'M5 12l5 5 9-10',
  warn: 'M12 3l10 18H2zM12 10v5M12 18h.1', temp: 'M10 14V5a2 2 0 014 0v9a4 4 0 11-4 0z', chip: 'M7 7h10v10H7zM10 3v4M14 3v4M10 17v4M14 17v4M3 10h4M3 14h4M17 10h4M17 14h4',
  fps: 'M3 18l5-6 4 3 5-8 4 5', ram: 'M3 8h18v8H3zM7 16v3M12 16v3M17 16v3M7 11h.1M12 11h.1M17 11h.1', bell: 'M6 17v-6a6 6 0 0112 0v6l2 2H4zM10 22h4',
  shield: 'M12 3l8 3v6c0 5-4 8-8 9-4-1-8-4-8-9V6z', download: 'M12 3v12M7 10l5 5 5-5M4 21h16', layers: 'M12 3l9 5-9 5-9-5zM3 13l9 5 9-5', x: 'M6 6l12 12M18 6L6 18',
  bolt: 'M13 2L4 14h6l-1 8 9-12h-6z', user: 'M12 4a4 4 0 100 8 4 4 0 000-8zM4 21c1-4 4-6 8-6s7 2 8 6', folder: 'M3 6h6l2 2h10v11H3z', flame: 'M12 3c1 4 6 5 6 11a6 6 0 01-12 0c0-3 2-4 3-6 0 2 1 3 2 3 1-2 0-5 1-8z',
  edit: 'M4 20h4L19 9l-4-4L4 16zM14 6l4 4', trash: 'M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13',
};
const ic = (n, cls = '') => `<svg class="i ${cls}" viewBox="0 0 24 24" aria-hidden="true"><path d="${ICONS[n] || ''}"/></svg>`;
const PLAY = '<span class="ico"><svg viewBox="0 0 24 24"><path d="M7 4l13 8-13 8z"/></svg></span>';

const $ = (s, r = document) => r.querySelector(s);
const $$ = (s, r = document) => [...r.querySelectorAll(s)];
const esc = (v) => String(v ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const dash = (v, unit = '') => (v === null || v === undefined ? '–' : esc(v) + unit);

/* ---------- the bridge to the program ---------- */
const host = window.chrome && window.chrome.webview;
const waiting = new Map();
const listeners = {};
let nextId = 1;
function send(cmd, args, files) {
  return new Promise((resolve) => {
    if (!host) return resolve(null);
    const id = nextId++;
    waiting.set(id, resolve);
    if (files) host.postMessageWithAdditionalObjects({ id, cmd, args }, files);
    else host.postMessage({ id, cmd, args });
  });
}
const call = (cmd, args = {}) => send(cmd, args);
const on = (name, fn) => (listeners[name] = fn);
host?.addEventListener('message', (e) => {
  const m = e.data;
  if (m.event) return listeners[m.event]?.(m.data);
  const done = waiting.get(m.id);
  waiting.delete(m.id);
  if (m.error) toast({ mood: 'worried', title: 'Something went wrong', text: m.error });
  done?.(m.error ? null : m.data);
});
/** A command that may refuse with a sentence for the player. */
async function act(cmd, args) {
  const r = await call(cmd, args);
  if (r && r.ok === false && r.message) toast({ mood: 'worried', title: 'Not done', text: r.message });
  return r && r.ok !== false;
}

/* ---------- state ---------- */
const app = { shell: null, route: [], page: '', live: {}, sparks: { gpu: [], cpu: [], ram: [] }, cleanup: [], stale: false };
const pages = {};
const buddy = (mood, size = 72, alt) => `<img class="buddy" src="${app.shell.buddy[mood] || app.shell.buddy.watching}" width="${size}" height="${size}" alt="${esc(alt ?? 'Gamer Buddy, ' + mood)}">`;
const still = () => document.documentElement.classList.contains('still') || matchMedia('(prefers-reduced-motion: reduce)').matches;
const later = (fn, ms) => { const t = setTimeout(fn, ms); app.cleanup.push(() => clearTimeout(t)); return t; };
const every = (fn, ms) => { const t = setInterval(fn, ms); app.cleanup.push(() => clearInterval(t)); return t; };

/* ---------- shell ---------- */
const NAV = [['home', 'Home', 'home'], ['library', 'Library', 'library'], ['health', 'Health', 'health'], ['recap', 'Recap', 'recap'], ['keys', 'Keys', 'keys'], ['settings', 'Settings', 'settings']];

function paintShell() {
  const s = app.shell;
  document.documentElement.dataset.theme = s.theme;
  document.documentElement.classList.toggle('still', !s.motion || s.eco);
  const name = app.page;
  const active = name === 'game' || name === 'session' ? 'library' : name === 'scan' ? 'library' : name;
  $('.rail')?.remove();
  $('.top')?.remove();
  const rail = s.welcome ? '' : `<nav class="rail" aria-label="Main"><a class="logo" href="#home" aria-label="Gamer Buddy home"><img src="${s.buddy.watching}" alt=""></a>
    ${NAV.map(([f, n, i]) => `<a class="nav ${active === f ? 'on' : ''}" href="#${f}" ${active === f ? 'aria-current="page"' : ''}>${ic(i)}<span>${n}</span></a>`).join('')}
    <div class="grow"></div><a class="nav ${name === 'welcome' ? 'on' : ''}" href="#welcome">${ic('bolt')}<span>First run</span></a></nav>`;
  const bare = s.welcome || name === 'welcome' || name === 'scan';
  const onArt = name === 'home' || name === 'game' || name === 'session' || name === 'profile';
  const count = s.notices.length + s.findings;
  const top = bare ? '' : `<header class="top ${onArt ? 'onart' : ''}">
    <button class="search" data-palette>${ic('search')}<span>Search games and actions</span><kbd>Ctrl K</kbd></button>
    <div style="flex:1"></div>
    ${s.playing ? `<a class="nowplaying" href="#game/${s.playing.id}" aria-label="You are playing ${esc(s.playing.name)}"><span class="dot"></span><span class="what"><span class="word">Playing </span><b>${esc(s.playing.name)}</b></span><span class="time" data-played>${clockText(s.playing.seconds)}</span></a>` : ''}
    <a class="live" href="#health" aria-label="Live readings, open health"><span class="dot"></span><span>GPU <b data-live="gpu">${dash(app.live.gpu)}</b>°</span><span>CPU <b data-live="cpu">${dash(app.live.cpu)}</b>°</span><span class="opt">RAM <b data-live="ram">${dash(app.live.ram)}</b> GB</span></a>
    <button class="iconbtn" data-theme-btn aria-label="Switch to ${s.theme === 'dark' ? 'light' : 'dark'} mode">${ic(s.theme === 'dark' ? 'sun' : 'moon')}</button>
    <div class="bellwrap"><button class="iconbtn" data-menu="bell" aria-label="Notifications${count ? ', ' + count + ' new' : ''}">${ic('bell')}</button>${count ? '<span class="dot"></span>' : ''}
      <div class="menu" id="bell">${s.notices.map((n) => `<div class="note"><b>${esc(n.title)}</b><span class="small mu">${esc(n.text)}</span><span class="row"><button class="btn sm" data-alert="${n.id}" data-state="solved">Solved</button><button class="btn sm" data-alert="${n.id}" data-state="ignored">Ignore</button></span></div>`).join('')}
      ${s.findings ? `<a href="#health">${ic('health')}${s.findings} report${s.findings === 1 ? '' : 's'} from while you were away</a>` : ''}
      ${count ? '' : '<p class="mu small" style="padding:12px">Nothing new. I will tell you here.</p>'}</div></div>
    <a class="me" href="#profile"><img ${s.avatar ? 'class="photo"' : ''} src="${esc(s.avatar || s.buddy.watching)}" alt="">${esc(s.name)}</a></header>`;
  document.body.insertAdjacentHTML('afterbegin', rail + top);
  $('#main').style.marginLeft = s.welcome ? '0' : '';
  onScroll();
}
function onScroll() { $('.top')?.classList.toggle('solid', scrollY > 24); }
addEventListener('scroll', onScroll, { passive: true });

async function loadShell() {
  const s = await call('shell');
  if (s) app.shell = s;
  return s;
}

/* ---------- router ---------- */
function parseRoute() { return location.hash.slice(1).split('/').filter(Boolean); }

let rendering = 0;
async function render(quiet = false) {
  const turn = ++rendering;
  const route = parseRoute();
  let name = route[0] || 'home';
  if (!(await loadShell())) return;
  if (app.shell.welcome) name = 'welcome';
  const page = pages[name] || pages.home;
  const data = await page.load(route);
  if (turn !== rendering) return;
  if (data === null && name !== 'welcome' && name !== 'scan') { location.hash = '#library'; return; }
  const y = scrollY;
  app.cleanup.splice(0).forEach((fn) => fn());
  app.route = route;
  app.page = pages[name] ? name : 'home';
  app.stale = false;
  const main = $('#main');
  const fresh = main.cloneNode(false);
  fresh.dataset.page = app.page;
  fresh.className = (page.bleed ? 'bleed ' : '') + (quiet ? 'quiet' : '');
  fresh.innerHTML = page.html(data, route);
  main.replaceWith(fresh);
  paintShell();
  document.body.classList.remove('leaving');
  page.mount?.(data, route, quiet);
  activate(fresh, quiet);
  document.title = 'Gamer Buddy';
  if (quiet) scrollTo(0, y); else scrollTo(0, 0);
}

/** Redraws after something changed, without the entrance animation. Waits while a dialog is open. */
function refresh() {
  if ($('.veilbg.open') || app.busy) { app.stale = true; return; }
  render(true);
}
function go(route) {
  if (location.hash === '#' + route) return render();
  location.hash = '#' + route;
}
addEventListener('hashchange', () => {
  closeModals(true);
  app.busy = false;
  document.body.classList.add('leaving');
  setTimeout(() => render(), still() ? 0 : 140);
});

on('changed', () => refresh());
on('go', (d) => go(d.route));
on('live', (d) => {
  app.live = d;
  for (const k of ['gpu', 'cpu', 'ram']) {
    if (d[k] !== null && d[k] !== undefined) { app.sparks[k].push(d[k]); if (app.sparks[k].length > 40) app.sparks[k].shift(); }
    $$(`[data-live="${k}"]`).forEach((el) => (el.textContent = d[k] ?? '–'));
  }
  if (d.playing) $$('[data-played]').forEach((el) => (el.textContent = clockText(d.playing.seconds)));
  // A game started or stopped while this page was open and the notice was missed.
  if (app.shell && (d.playing?.id ?? 0) !== (app.shell.playing?.id ?? 0)) refresh();
  pages[app.page]?.live?.(d);
  timerLive?.(d.timer);
});

/* ---------- toasts ---------- */
function toast({ mood = 'watching', title, text = '', actions = [], time = 7000 }) {
  if (!app.shell) return;
  let box = $('.toasts');
  if (!box) { box = document.createElement('div'); box.className = 'toasts'; box.setAttribute('aria-live', 'polite'); document.body.appendChild(box); }
  const el = document.createElement('div');
  el.className = 'toast';
  el.innerHTML = `${buddy(mood, 56)}<div class="col" style="gap:8px;min-width:0"><div><h3>${esc(title)}</h3><p class="small mu">${esc(text)}</p></div><div class="row" style="gap:8px">${(actions.length ? actions : [{ label: 'OK' }]).map((a, i) => `<button type="button" class="btn sm ${i ? '' : 'volt'}" data-a="${i}">${esc(a.label)}</button>`).join('')}</div></div><span class="life" style="animation-duration:${time}ms"></span>`;
  box.prepend(el);
  const bye = () => { el.classList.add('bye'); setTimeout(() => el.remove(), 260); };
  el.addEventListener('click', (e) => { const a = e.target.closest('[data-a]'); if (a) { actions[+a.dataset.a]?.run?.(); bye(); } });
  setTimeout(bye, time);
  $$('.toast', box).slice(3).forEach((t) => t.remove());
}

/* ---------- dialogs ---------- */
let modalClosed = null;
function modal(html, mount, { id = 'dialog', width = 620, label = 'Dialog', closed } = {}) {
  closeModals(true);
  const veil = document.createElement('div');
  veil.className = 'veilbg';
  veil.id = id;
  veil.innerHTML = `<div class="modal" role="dialog" aria-modal="true" aria-label="${esc(label)}" style="width:min(${width}px,100%)">${html}</div>`;
  document.body.appendChild(veil);
  modalClosed = closed || null;
  mount?.(veil.firstChild);
  requestAnimationFrame(() => veil.classList.add('open'));
  veil.classList.add('open');
  setTimeout(() => $('input,button', veil)?.focus(), 60);
  return veil;
}
function closeModals(silent) {
  const open = $$('.veilbg');
  if (!open.length) return;
  open.forEach((v) => { v.classList.remove('open'); setTimeout(() => v.remove(), 220); v.removeAttribute('id'); });
  const closed = modalClosed;
  modalClosed = null;
  timerLive = null;
  closed?.();
  if (!silent && app.stale) render(true);
}
function confirmBox(title, text, yes, onYes, danger) {
  modal(`<h2>${esc(title)}</h2><p class="mu">${esc(text)}</p><div class="row" style="justify-content:flex-end"><button class="btn" data-close>Cancel</button><button class="btn volt" data-yes ${danger ? 'style="background:var(--hot);color:#fff"' : ''}>${esc(yes)}</button></div>`,
    (m) => ($('[data-yes]', m).onclick = () => { closeModals(true); onYes(); }), { label: title, width: 520 });
}

/* ---------- command palette ---------- */
let pickRow = 0;
function paletteItems() {
  const s = app.shell;
  return [
    ...s.games.map((g) => ({ l: 'Open ' + g.name, i: g.fav ? 'heart' : 'play', run: () => go('game/' + g.id) })),
    { l: 'Add a game', i: 'plus', run: () => pickGame() },
    { l: 'Find my games', i: 'search', run: () => go('scan') },
    { l: 'PC health', i: 'health', run: () => go('health') },
    { l: 'Last session report', i: 'fps', run: () => go('session/0') },
    { l: 'Monthly recap', i: 'recap', run: () => go('recap') },
    { l: 'Shortcuts', i: 'keys', run: () => go('keys') },
    { l: 'Settings', i: 'settings', run: () => go('settings') },
    { l: 'Profile', i: 'user', run: () => go('profile') },
    ...s.games.slice(0, 6).map((g) => ({ l: 'On-screen stats for ' + g.name, i: 'layers', run: () => go(`game/${g.id}/overlay`) })),
  ];
}
function openPalette() {
  if (!app.shell || app.shell.welcome) return;
  modal(`<input class="field" placeholder="Type a game or an action…" aria-label="Search"><div class="menu open"></div>`, (m) => {
    m.style.padding = '16px';
    m.style.gap = '8px';
    const input = $('input', m), list = $('.menu', m);
    let shown = [];
    const draw = () => {
      const q = input.value.toLowerCase();
      shown = paletteItems().filter((a) => a.l.toLowerCase().includes(q)).slice(0, 8);
      pickRow = Math.min(pickRow, Math.max(0, shown.length - 1));
      list.innerHTML = shown.map((a, i) => `<button type="button" data-i="${i}" class="${i === pickRow ? 'sel' : ''}">${ic(a.i)}${esc(a.l)}</button>`).join('') || '<p class="mu" style="padding:12px">Nothing matches.</p>';
    };
    const choose = (i) => { const a = shown[i]; if (!a) return; closeModals(true); a.run(); };
    input.addEventListener('input', () => { pickRow = 0; draw(); });
    input.addEventListener('keydown', (e) => {
      if (e.key === 'ArrowDown') { pickRow = Math.min(shown.length - 1, pickRow + 1); draw(); e.preventDefault(); }
      if (e.key === 'ArrowUp') { pickRow = Math.max(0, pickRow - 1); draw(); e.preventDefault(); }
      if (e.key === 'Enter') choose(pickRow);
    });
    list.addEventListener('click', (e) => { const b = e.target.closest('[data-i]'); if (b) choose(+b.dataset.i); });
    pickRow = 0;
    draw();
  }, { id: 'palette', label: 'Search' });
}

/* ---------- adding games ---------- */
function told(result) {
  if (!result) return;
  const { added = [], messages = [], open } = result;
  if (added.length) {
    toast({
      mood: 'cheering',
      title: added.length === 1 ? `${added[0].name} added` : `${added.length} games added`,
      text: 'Cover and details arrive in a few seconds.',
      actions: [
        { label: added.length === 1 ? 'Open it' : 'See library', run: () => go(added.length === 1 ? 'game/' + added[0].id : 'library') },
        { label: 'Undo', run: async () => { await call('undoAdd', { ids: added.map((a) => a.id) }); refresh(); } },
      ],
    });
    refresh();
  }
  messages.forEach((m) => toast({ title: 'About that file', text: m, actions: open ? [{ label: 'Open it', run: () => go('game/' + open) }, { label: 'OK' }] : [] }));
}
/** A file is added at once. A folder first shows its best guess, which the player confirms or changes. */
function pickGame() {
  modal(`<h2>Add a game</h2><p class="mu">Pick the game's file, or just its folder and I will find the file.</p>
    <div class="row wrap"><button class="btn volt" data-how="pickGame">${ic('play')}Pick the game file</button><button class="btn volt" data-how="pickFolder">${ic('folder')}Pick the game folder</button><button class="btn" data-close style="margin-left:auto">Cancel</button></div>`,
  (m) => $$('[data-how]', m).forEach((b) => (b.onclick = async () => {
    closeModals(true);
    const r = await call(b.dataset.how);
    if (r?.choose) confirmFile(r.choose); else told(r);
  })), { label: 'Add a game', width: 560 });
}

function confirmFile({ name, folder, files }) {
  modal(`<h2>Add ${esc(name)}?</h2><p class="mu small">${esc(folder)}</p>
    <div class="choices">${files.map((f, i) => `<label><input type="radio" name="exe" value="${i}" ${i ? '' : 'checked'}><b>${esc(f.file)}</b><span class="mu small">${f.size} MB${i ? '' : ' · best guess'}</span></label>`).join('')}</div>
    <div class="row wrap" style="justify-content:flex-end"><button class="btn" data-other style="margin-right:auto">Pick another file</button><button class="btn" data-close>Cancel</button><button class="btn volt" data-ok>Add game</button></div>`,
  (m) => {
    $('[data-ok]', m).onclick = async () => { const index = +$('input[name=exe]:checked', m).value; closeModals(true); told(await call('addFromFolder', { index })); };
    $('[data-other]', m).onclick = async () => { const r = await call('browseFolder'); if (r) { closeModals(true); told(r); } };
  }, { label: 'Confirm the game file', width: 560 });
}

// Files dragged onto the window are ignored, so the page never navigates away.
addEventListener('dragover', (e) => e.preventDefault());
addEventListener('drop', (e) => e.preventDefault());

/* ---------- charts ---------- */
function chart(el, o) {
  el = typeof el === 'string' ? $(el) : el;
  if (!el) return;
  const draw = () => {
    const W = Math.max(120, el.clientWidth), H = o.h || 220, mini = !!o.mini;
    const L = mini ? 2 : 40, R = mini ? 2 : 10, T = mini ? 4 : 18, B = mini ? 4 : 26;
    let v = (o.data || []).filter((x) => x !== null && x !== undefined);
    if (!v.length || (o.bars && !v.some((x) => x > 0))) {
      el.innerHTML = `<div class="nodata" style="height:${H}px">${mini ? '' : esc(o.empty || 'No readings yet. They appear after you play.')}</div>`;
      return;
    }
    if (v.length === 1 && !o.bars) v = [v[0], v[0]];
    const n = v.length, iw = W - L - R, ih = H - T - B;
    let lo = o.min ?? (o.bars ? 0 : Math.min(...v, o.limit ?? Infinity)), hi = o.max ?? Math.max(...v, o.limit ?? -Infinity);
    const pad = (hi - lo || 1) * (o.bars ? 0 : 0.12);
    if (o.min == null && !o.bars) lo -= pad;
    if (o.max == null) hi += pad || hi * 0.1 || 1;
    const x = (i) => L + (o.bars ? (i + 0.5) * iw / n : i * iw / (n - 1)), y = (a) => T + ih - ((a - lo) / (hi - lo)) * ih;
    const c = o.color || 'var(--data)', u = o.unit || '', id = 'g' + Math.random().toString(36).slice(2, 7);
    let s = `<svg viewBox="0 0 ${W} ${H}" height="${H}" role="img" aria-label="${esc(o.label || `From ${Math.min(...v)} to ${Math.max(...v)}${u}`)}"><defs><linearGradient id="${id}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" style="stop-color:${c};stop-opacity:.3"/><stop offset="1" style="stop-color:${c};stop-opacity:0"/></linearGradient></defs>`;
    const fine = hi - lo < 6;
    if (!mini) for (let k = 0; k <= 3; k++) { const val = lo + ((hi - lo) * k) / 3; s += `<line x1="${L}" x2="${W - R}" y1="${y(val)}" y2="${y(val)}" style="stroke:var(--line)"/><text x="${L - 8}" y="${y(val) + 4}" text-anchor="end">${fine ? val.toFixed(1) : Math.round(val)}</text>`; }
    if (o.bars) {
      const bw = Math.min(46, (iw / n) * 0.62);
      v.forEach((a, i) => (s += `<rect class="bar" x="${x(i) - bw / 2}" y="${y(a)}" width="${bw}" height="${Math.max(2, T + ih - y(a))}" rx="6" style="fill:${c};opacity:${i === o.hi ? 1 : 0.42};transition-delay:${i * 40}ms"><title>${a}${esc(u)}</title></rect>`));
    } else {
      const d = v.map((a, i) => `${i ? 'L' : 'M'}${x(i).toFixed(1)} ${y(a).toFixed(1)}`).join(' ');
      s += `<path class="fade" d="${d} L${x(n - 1)} ${T + ih} L${x(0)} ${T + ih}Z" fill="url(#${id})"/>`;
      s += `<path class="draw" pathLength="1" d="${d}" fill="none" stroke-linejoin="round" stroke-linecap="round" style="stroke:${c};stroke-width:${mini ? 2 : 2.6}"/>`;
      (o.marks || []).forEach((m) => { if (m.i < n) s += `<g class="fade"><line x1="${x(m.i)}" x2="${x(m.i)}" y1="${T}" y2="${T + ih}" style="stroke:var(--tx);stroke-dasharray:3 4;opacity:.5"/><text x="${x(m.i) > W - 100 ? x(m.i) - 6 : x(m.i) + 6}" y="${T + 10}" text-anchor="${x(m.i) > W - 100 ? 'end' : 'start'}" style="fill:var(--tx)">${esc(m.t)}</text></g>`; });
    }
    if (o.limit != null) s += `<line x1="${L}" x2="${W - R}" y1="${y(o.limit)}" y2="${y(o.limit)}" style="stroke:var(--hot);stroke-width:1.5;stroke-dasharray:6 5"/><text x="${W - R}" y="${y(o.limit) - 6}" text-anchor="end" style="fill:var(--hot)">LIMIT ${o.limit}${esc(u)}</text>`;
    if (!mini && o.labels) o.labels.forEach((t, k) => { const px = o.bars ? x(k) : L + (o.labels.length > 1 ? (k * iw) / (o.labels.length - 1) : 0); s += `<text x="${px}" y="${H - 6}" text-anchor="${o.bars ? 'middle' : k === 0 ? 'start' : k === o.labels.length - 1 ? 'end' : 'middle'}">${esc(t)}</text>`; });
    if (!mini && !o.bars) s += `<line class="cross" y1="${T}" y2="${T + ih}" style="stroke:var(--tx);opacity:0"/><circle class="pt" r="5" style="fill:var(--solid);stroke:${c};stroke-width:3;opacity:0"/>`;
    el.innerHTML = s + '</svg><div class="tip"></div>';
    if (!mini && !o.bars) {
      const svg = $('svg', el), tip = $('.tip', el), cross = $('.cross', el), pt = $('.pt', el);
      svg.onpointermove = (e) => { const r = svg.getBoundingClientRect(); const i = Math.max(0, Math.min(n - 1, Math.round(((e.clientX - r.left - L) / iw) * (n - 1)))); cross.setAttribute('x1', x(i)); cross.setAttribute('x2', x(i)); cross.style.opacity = 0.35; pt.setAttribute('cx', x(i)); pt.setAttribute('cy', y(v[i])); pt.style.opacity = 1; tip.style.left = x(i) + 'px'; tip.style.top = y(v[i]) + 'px'; tip.style.opacity = 1; tip.textContent = v[i] + u; };
      svg.onpointerleave = () => { cross.style.opacity = pt.style.opacity = tip.style.opacity = 0; };
    }
  };
  el.classList.add('chart');
  draw();
  el._redraw = () => { el.classList.remove('in'); draw(); requestAnimationFrame(() => requestAnimationFrame(() => el.classList.add('in'))); };
  el._set = (patch) => { Object.assign(o, patch); el._redraw(); };
  el._opts = o;
  watch.observe(el);
}

function ring(el, { value, max = 100, color = 'var(--data)', size = 150, width = 12, center = '' }) {
  el = typeof el === 'string' ? $(el) : el;
  if (!el) return;
  const r = (size - width) / 2, C = 2 * Math.PI * r;
  el.classList.add('ring');
  el.style.width = el.style.height = size + 'px';
  el.innerHTML = `<svg width="${size}" height="${size}"><circle cx="${size / 2}" cy="${size / 2}" r="${r}" fill="none" stroke-width="${width}" style="stroke:var(--raise)"/><circle class="arc" cx="${size / 2}" cy="${size / 2}" r="${r}" fill="none" stroke-width="${width}" stroke-linecap="round" style="stroke:${color};stroke-dasharray:${C};stroke-dashoffset:${C}"/></svg><div class="mid">${center}</div>`;
  el._to = (v) => { const part = Math.max(0, Math.min(1, v / max || 0)); const arc = $('.arc', el); arc.style.strokeDashoffset = C * (1 - part); arc.style.opacity = part > 0 ? 1 : 0; };
  setTimeout(() => el._to(value), still() ? 0 : 200);
}

/** One square per day, brighter for more hours. -1 is a day that has not happened yet. */
function heatmap(el, days) {
  el = typeof el === 'string' ? $(el) : el;
  if (!el) return;
  el.classList.add('heat');
  el.style.gridAutoColumns = 'minmax(10px, 1fr)';
  el.innerHTML = days.map((h) => { const k = h <= 0 ? 0 : h < 1 ? 1 : h < 2 ? 2 : h < 4 ? 3 : 4; return `<i title="${h > 0 ? h + ' h played' : h < 0 ? '' : 'No play'}" style="${k ? `background:color-mix(in srgb,var(--data) ${k * 24}%,var(--raise))` : h < 0 ? 'opacity:.3' : ''}"></i>`; }).join('');
}

/* ---------- motion ---------- */
const watch = new IntersectionObserver((es) => es.forEach((e) => {
  if (!e.isIntersecting) return;
  e.target.classList.add('in');
  $$('[data-count]', e.target).concat(e.target.matches('[data-count]') ? [e.target] : []).forEach(count);
  watch.unobserve(e.target);
}), { threshold: 0.08 });

function count(el) {
  const to = parseFloat(el.dataset.count), dec = (el.dataset.count.split('.')[1] || '').length;
  if (Number.isNaN(to)) { el.textContent = '–'; return; }
  if (still()) { el.textContent = to.toFixed(dec); return; }
  const t0 = performance.now();
  const step = (t) => { const p = Math.max(0, Math.min(1, (t - t0) / 900)); el.textContent = (to * (1 - Math.pow(1 - p, 3))).toFixed(dec); if (p < 1) requestAnimationFrame(step); };
  requestAnimationFrame(step);
}

document.addEventListener('pointermove', (e) => {
  if (still()) return;
  const p = e.target.closest?.('.poster:not(.add)');
  $$('.poster[data-tilted]').forEach((o) => { if (o !== p) { o.style.transform = ''; delete o.dataset.tilted; } });
  if (!p) return;
  const r = p.getBoundingClientRect(), dx = (e.clientX - r.left) / r.width - 0.5, dy = (e.clientY - r.top) / r.height - 0.5;
  p.dataset.tilted = 1;
  p.style.transform = `perspective(700px) rotateY(${dx * 12}deg) rotateX(${-dy * 12}deg) translateY(-8px)`;
}, { passive: true });

/** A game cover with the hover card. Games without art get the Gamer Buddy banner and their name. */
function poster(g, extra = '', cls = '') {
  const art = g.poster || g.hero;
  const heart = g.fav ? `<span class="fav" aria-hidden="true">${ic('heart')}</span>` : '';
  return `<a class="poster ${art ? '' : 'noart'} ${cls}" href="#game/${g.id}" data-g="${g.id}" aria-label="${esc(g.name)}, ${esc(g.hoursText)} played${g.fav ? ', favourite' : ''}"><img src="${esc(art || 'img/banner-default.svg')}" alt="" loading="lazy">
    ${art ? '' : `<span class="t">${esc(g.short)}</span>`}<span class="veil"></span><span class="go" data-play="${g.id}" role="button" tabindex="0" aria-label="Play ${esc(g.name)}"><svg viewBox="0 0 24 24"><path d="M7 4l13 8-13 8z"/></svg></span>${extra}${heart}
    <span class="info"><strong style="font:600 17px/1.15 var(--disp)">${esc(g.short)}</strong><span class="small">${esc(g.hoursText)} · ${esc(g.lastText)}</span><span class="row" style="gap:6px">${g.fps ? `<span class="pill glass">${g.fps} FPS</span>` : ''}${g.peak ? `<span class="pill glass">${g.peak}°</span>` : ''}</span></span></a>`;
}

async function play(id) {
  const r = await call('play', { id: +id });
  if (r?.ok && r.running) toast({ mood: 'watching', title: `${r.name} is already running`, text: 'I brought it to the front instead of starting a second copy.', time: 4000 });
  else if (r?.ok) toast({ mood: 'cheering', title: `Starting ${r.name}`, text: 'Tracking starts when the game window opens.' });
  else if (r) toast({ mood: 'worried', title: 'It did not start', text: r.message });
}

/* ---------- wiring ---------- */
function activate(root, quiet) {
  $$('[data-icon]', root).forEach((e) => (e.outerHTML = ic(e.dataset.icon)));
  const shown = $$('.rv,.card,.meter', root);
  if (quiet || still()) { shown.forEach((e) => e.classList.add('in')); $$('.chart', root).forEach((e) => e.classList.add('in')); $$('[data-count]', root).forEach((e) => (e.textContent = e.dataset.count)); }
  else { shown.forEach((e) => watch.observe(e)); $$('[data-count]', root).forEach((e) => watch.observe(e)); }
}

/** Underlined tabs. Returns a function that opens one by name. */
function tabs(bar, onOpen) {
  const ink = document.createElement('span');
  ink.className = 'ink';
  bar.appendChild(ink);
  const show = (name) => {
    const t = $(`.tab[data-tab="${name}"]`, bar) || $('.tab', bar);
    $$('.tab', bar).forEach((b) => { const yes = b === t; b.classList.toggle('on', yes); b.setAttribute('aria-selected', yes); const p = $('#panel-' + b.dataset.tab); if (p) p.hidden = !yes; });
    ink.style.transform = `translateX(${t.offsetLeft}px) scaleX(${t.offsetWidth})`;
    const panel = $('#panel-' + t.dataset.tab);
    if (panel) { $$('.card', panel).forEach((c) => c.classList.add('in')); $$('.chart', panel).forEach((c) => c._redraw?.()); }
    onOpen?.(t.dataset.tab);
  };
  bar.addEventListener('click', (e) => { const t = e.target.closest('.tab'); if (t) show(t.dataset.tab); });
  return show;
}

document.addEventListener('click', async (e) => {
  const t = e.target;
  const playing = t.closest('[data-play]');
  if (playing) { e.preventDefault(); e.stopPropagation(); play(playing.dataset.play); return; }
  const chip = t.closest('.chips[data-pick] .chip');
  if (chip) { $$('.chip', chip.parentElement).forEach((c) => c.classList.toggle('on', c === chip)); chip.parentElement.dispatchEvent(new CustomEvent('pick', { detail: chip.dataset.v ?? chip.textContent.trim() })); }
  const sw = t.closest('.sw');
  if (sw) { const yes = sw.getAttribute('aria-checked') !== 'true'; sw.setAttribute('aria-checked', yes); sw.dispatchEvent(new CustomEvent('flip', { detail: yes, bubbles: true })); }
  const mb = t.closest('[data-menu]');
  $$('.menu[id]').forEach((m) => { if (mb && m.id === mb.dataset.menu) m.classList.toggle('open'); else if (!t.closest('#' + m.id) || t.closest('a,button')) m.classList.remove('open'); });
  if (t.closest('[data-close]') || t.classList.contains('veilbg')) closeModals();
  if (t.closest('[data-palette]')) openPalette();
  if (t.closest('[data-add-game]')) pickGame();
  if (t.closest('[data-theme-btn]')) { await call('theme', { mode: app.shell.theme === 'dark' ? 'light' : 'dark' }); render(true); }
  const al = t.closest('[data-alert]');
  if (al) { await call('alert', { id: +al.dataset.alert, state: al.dataset.state }); render(true); }
  const row = t.closest('[data-href]');
  if (row && !t.closest('a,button')) go(row.dataset.href);
});

addEventListener('keydown', (e) => {
  if (!app.shell || app.capturing) return;
  const keys = app.shell.keys;
  const typing = /INPUT|SELECT|TEXTAREA/.test(document.activeElement?.tagName);
  const combo = [e.ctrlKey && 'Ctrl', e.shiftKey && 'Shift', e.altKey && 'Alt', e.code.startsWith('Key') ? e.code.slice(3) : e.code === 'Slash' ? '/' : e.code.startsWith('Digit') ? e.code.slice(5) : e.key].filter(Boolean).join('+');
  if (keys.find && combo === keys.find) { e.preventDefault(); openPalette(); return; }
  if (e.key === 'Escape' && keys.esc) { if ($('.veilbg.open')) closeModals(); else $$('.menu[id].open').forEach((m) => m.classList.remove('open')); return; }
  if (e.ctrlKey && !e.shiftKey && !e.altKey && /^Digit[1-6]$/.test(e.code) && !app.shell.welcome) { e.preventDefault(); go(NAV[+e.code.slice(5) - 1][0]); return; }
  if (!typing && keys.help && combo === keys.help && !app.shell.welcome) { e.preventDefault(); go('keys'); return; }
  if ((e.key === 'Enter' || e.key === ' ') && document.activeElement?.matches('[data-play][role=button]')) { e.preventDefault(); play(document.activeElement.dataset.play); }
});

let resizeTimer;
addEventListener('resize', () => { clearTimeout(resizeTimer); resizeTimer = setTimeout(() => { $$('.chart').forEach((c) => c._redraw?.()); }, 180); });
document.addEventListener('visibilitychange', () => document.body.classList.toggle('still', document.hidden));

/* The session timer dialog, used from Home and the game page. */
let timerLive = null;
const clockText = (s) => { const h = Math.floor(s / 3600), m = Math.floor((s % 3600) / 60), x = s % 60; return (h ? h + ':' + String(m).padStart(2, '0') : String(m).padStart(2, '0')) + ':' + String(x).padStart(2, '0'); };
async function timerDialog(gameId) {
  const data = await call('view', { page: 'game', id: gameId });
  if (!data) return;
  let t = data.timer;
  const lengths = [[30, '30 min'], [60, '1 h'], [120, '2 h'], [180, '3 h']];
  modal(`<h2>Session timer</h2><p class="mu small" style="text-align:center">I tell you when time is up, without stealing focus from the game. It counts only while the game runs.</p>
    <div id="tring"></div>
    <div class="chips" data-pick id="mins" style="justify-content:center">${lengths.map(([v, l]) => `<button type="button" class="chip ${t.minutes === v ? 'on' : ''}" data-v="${v}">${l}</button>`).join('')}<button type="button" class="chip ${lengths.some((l) => l[0] === t.minutes) ? '' : 'on'}" data-v="custom">Custom</button></div>
    <div class="row" id="custom" hidden><input class="field" type="number" min="1" max="1440" aria-label="Minutes" value="${t.minutes}" style="width:130px"><button type="button" class="btn" data-set>Set minutes</button></div>
    <div class="row"><button type="button" class="btn" data-close>Close</button><button type="button" class="btn" data-reset>Reset</button><button type="button" class="btn volt" data-go></button></div>
    <p class="small mu">${data.keys.map((k) => `<kbd>${esc(k)}</kbd>`).join(' ')} works in the game</p>`, (m) => {
    m.style.alignItems = 'center';
    const state = () => (t.done ? 'done' : t.running ? 'running' : t.armed ? 'waiting' : t.remaining < t.total ? 'paused' : 'ready');
    ring($('#tring', m), { value: t.remaining, max: t.total, size: 180, width: 14, center: '<div class="num" style="font-size:38px"></div><div class="eyebrow"></div>' });
    const paint = () => {
      $('#tring .num', m).textContent = clockText(t.remaining);
      $('#tring .eyebrow', m).textContent = state();
      $('#tring', m)._to(t.remaining);
      $('[data-go]', m).textContent = t.armed ? 'Pause' : t.remaining < t.total && t.remaining > 0 ? 'Resume' : 'Start timer';
    };
    paint();
    const reload = async () => { const d = await call('view', { page: 'game', id: gameId }); if (d) { t = d.timer; ring($('#tring', m), { value: t.remaining, max: t.total, size: 180, width: 14, center: '<div class="num" style="font-size:38px"></div><div class="eyebrow"></div>' }); paint(); } };
    $('#mins', m).addEventListener('pick', async (e) => {
      $('#custom', m).hidden = e.detail !== 'custom';
      if (e.detail !== 'custom') { await call('timer', { id: gameId, action: 'set', minutes: +e.detail }); reload(); }
    });
    $('[data-set]', m).onclick = async () => { const v = +$('#custom input', m).value; if (v >= 1 && v <= 1440) { await call('timer', { id: gameId, action: 'set', minutes: v }); reload(); } };
    $('[data-go]', m).onclick = async () => { await call('timer', { id: gameId, action: 'toggle' }); reload(); };
    $('[data-reset]', m).onclick = async () => { await call('timer', { id: gameId, action: 'reset' }); reload(); };
    timerLive = (live) => { if (live && live.gameId === gameId) { t = { ...t, ...live }; paint(); } };
  }, { id: 'timer', width: 440, label: 'Session timer' });
}
