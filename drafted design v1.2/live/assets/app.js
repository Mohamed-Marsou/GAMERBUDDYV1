/* Prototype only: navigation, motion and fake data. Nothing here reads your PC or saves anything. */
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
  bolt: 'M13 2L4 14h6l-1 8 9-12h-6z', user: 'M12 4a4 4 0 100 8 4 4 0 000-8zM4 21c1-4 4-6 8-6s7 2 8 6', folder: 'M3 6h6l2 2h10v11H3z', flame: 'M12 3c1 4 6 5 6 11a6 6 0 01-12 0c0-3 2-4 3-6 0 2 1 3 2 3 1-2 0-5 1-8z'
};
const ic = (n, cls = '') => `<svg class="i ${cls}" viewBox="0 0 24 24" aria-hidden="true"><path d="${ICONS[n] || ''}"/></svg>`;

const GAMES = {
  rdr2: { name: 'Red Dead Redemption 2', short: 'Red Dead 2', genre: 'Action · Adventure', hours: '2 h 56 m', sessions: 4, last: 'Yesterday', launcher: 'Steam', fps: 74, low: 52, gpu: 76, dev: 'Rockstar Games', year: '2019' },
  fc25: { name: 'EA SPORTS FC 25', short: 'FC 25', genre: 'Sports · Simulation', hours: '362 h', sessions: 214, last: '2 hours ago', launcher: 'EA app', fps: 143, low: 111, gpu: 64, dev: 'EA Canada', year: '2024' },
  r6: { name: "Rainbow Six Siege", short: 'R6 Siege', genre: 'Tactical shooter', hours: '48 h', sessions: 61, last: '4 days ago', launcher: 'Ubisoft Connect', fps: 188, low: 132, gpu: 71, dev: 'Ubisoft Montreal', year: '2015' },
  hoi4: { name: 'Hearts of Iron IV', short: 'HOI IV', genre: 'Grand strategy', hours: '17 h', sessions: 9, last: 'Last week', launcher: 'Steam', fps: 96, low: 70, gpu: 58, dev: 'Paradox', year: '2016' }
};
const art = (g, kind) => `assets/art/${g}-${kind}.webp`;
const buddy = (mood, size = 72) => `<img class="buddy" src="assets/img/max-male-${mood}.svg" width="${size}" height="${size}" alt="Your buddy, ${mood}">`;

const reduce = matchMedia('(prefers-reduced-motion: reduce)').matches;
const $ = (s, r = document) => r.querySelector(s);
const $$ = (s, r = document) => [...r.querySelectorAll(s)];

function theme(set) {
  if (set) { try { localStorage.setItem('gb-theme', set); } catch (e) {} }
  let t = set; try { t = t || localStorage.getItem('gb-theme'); } catch (e) {}
  document.documentElement.dataset.theme = t || 'dark';
}
theme();

/* ---------- shell ---------- */
function shell(page, { onArt = false } = {}) {
  const nav = [['index', 'Home', 'home'], ['library', 'Library', 'library'], ['health', 'Health', 'health'], ['recap', 'Recap', 'recap'], ['shortcuts', 'Keys', 'keys'], ['settings', 'Settings', 'settings']];
  const rail = `<nav class="rail" aria-label="Main"><a class="logo" href="index.html" aria-label="Gamer Buddy home"><img src="assets/img/max-male-watching.svg" alt=""></a>
    ${nav.map(([f, n, i]) => `<a class="nav ${page === f ? 'on' : ''}" href="${f}.html">${ic(i)}<span>${n}</span></a>`).join('')}
    <div class="grow"></div><a class="nav" href="moments.html">${ic('layers')}<span>In game</span></a><a class="nav" href="welcome.html">${ic('bolt')}<span>First run</span></a></nav>`;
  const top = `<header class="top ${onArt ? 'onart' : ''}">
    <button class="search" data-palette>${ic('search')}<span>Search games and actions</span><kbd>Ctrl K</kbd></button>
    <div style="flex:1"></div>
    <a class="live" href="health.html" aria-label="Live readings, open health"><span class="dot"></span><span>GPU <b data-live="41" data-j="2">41</b>°</span><span>CPU <b data-live="46" data-j="3">46</b>°</span><span class="opt">RAM <b data-live="7.1" data-j="0.2">7.1</b> GB</span></a>
    <button class="iconbtn" data-theme-btn aria-label="Switch light or dark">${ic('sun')}</button>
    <button class="iconbtn" data-toast="found" aria-label="Notifications">${ic('bell')}</button>
    <a class="me" href="profile.html"><img src="assets/img/max-male-watching.svg" alt="">Mohammed</a></header>`;
  document.body.insertAdjacentHTML('afterbegin', rail + top);
  document.body.insertAdjacentHTML('beforeend', `<div class="toasts" aria-live="polite"></div>
    <div class="veilbg" id="palette"><div class="modal" role="dialog" aria-label="Search" style="padding:16px;gap:8px">
      <input class="field" placeholder="Type a game or an action…" aria-label="Search"><div class="menu open" style="position:static;box-shadow:none;border:0;padding:0"></div></div></div>`);
}

/* ---------- toasts ---------- */
const TOASTS = {
  found: ['cheering', '2 new games found', 'Red Dead Redemption 2 and R6 Siege were added from Steam and Ubisoft Connect.', ['See library|library.html', 'Undo']],
  hot: ['worried', 'Graphics card at 86 °C', 'Over your 83 °C limit for 20 seconds. Try capping FPS at 120.', ['OK', 'Mute this session']],
  timer: ['cheering', "Time's up, Mohammed", 'Your 1 hour timer for FC 25 is done.', ['Done', '+ 10 min']],
  water: ['watching', 'Water time', 'You have been playing for 30 minutes.', ['Done', 'In 10 min']],
  saved: ['cheering', 'Saved', 'This game now uses its own overlay.', ['OK']],
  demo: ['watching', 'Prototype', 'This button only shows motion in this preview.', ['OK']]
};
function toast(key) {
  const [mood, title, text, acts] = TOASTS[key] || TOASTS.demo;
  const el = document.createElement('div');
  el.className = 'toast';
  el.innerHTML = `${buddy(mood, 56)}<div class="col" style="gap:8px;min-width:0"><div><h3>${title}</h3><p class="small mu">${text}</p></div><div class="row" style="gap:8px">${acts.map((a, i) => { const [l, h] = a.split('|'); return h ? `<a class="btn sm ${i ? '' : 'volt'}" href="${h}">${l}</a>` : `<button class="btn sm ${i ? '' : 'volt'}" data-dismiss>${l}</button>`; }).join('')}</div></div><span class="life"></span>`;
  $('.toasts').prepend(el);
  const bye = () => { el.classList.add('bye'); setTimeout(() => el.remove(), 260); };
  el.addEventListener('click', e => { if (e.target.closest('[data-dismiss]')) bye(); });
  setTimeout(bye, 7000);
  $$('.toasts .toast').slice(3).forEach(t => t.remove());
}

/* ---------- command palette ---------- */
const ACTIONS = [
  ...Object.entries(GAMES).map(([k, g]) => ({ l: 'Open ' + g.name, h: 'game.html?g=' + k, i: 'play' })),
  { l: 'PC health', h: 'health.html', i: 'health' }, { l: 'Overlay editor for FC 25', h: 'game.html?g=fc25#overlay', i: 'layers' },
  { l: 'Last session report', h: 'session.html', i: 'fps' }, { l: 'Monthly recap', h: 'recap.html', i: 'recap' },
  { l: 'Shortcuts', h: 'shortcuts.html', i: 'keys' }, { l: 'Settings', h: 'settings.html', i: 'settings' }, { l: 'Profile', h: 'profile.html', i: 'user' }
];
let pick = 0;
function drawPalette() {
  const q = $('#palette input').value.toLowerCase();
  const list = ACTIONS.filter(a => a.l.toLowerCase().includes(q)).slice(0, 8);
  pick = Math.min(pick, Math.max(0, list.length - 1));
  $('#palette .menu').innerHTML = list.map((a, i) => `<a href="${a.h}" style="${i === pick ? 'background:var(--raise)' : ''}">${ic(a.i)}${a.l}</a>`).join('') || '<p class="mu" style="padding:12px">Nothing matches.</p>';
}
function openPalette() { $('#palette').classList.add('open'); $('#palette input').value = ''; pick = 0; drawPalette(); setTimeout(() => $('#palette input').focus(), 60); }

/* ---------- charts ---------- */
const wave = (n, base, amp, seed = 1, trend = 0) => Array.from({ length: n }, (_, i) => +(base + amp * Math.sin(i * .41 + seed) + amp * .45 * Math.sin(i * 1.37 + seed * 2) + trend * i / Math.max(1, n - 1)).toFixed(1));

function chart(el, o) {
  el = typeof el === 'string' ? $(el) : el;
  if (!el) return;
  const draw = () => {
    const W = Math.max(120, el.clientWidth), H = o.h || 220, mini = !!o.mini;
    const L = mini ? 2 : 40, R = mini ? 2 : 10, T = mini ? 4 : 18, B = mini ? 4 : 26;
    const v = o.data, n = v.length, iw = W - L - R, ih = H - T - B;
    let lo = o.min ?? (o.bars ? 0 : Math.min(...v, o.limit ?? Infinity)), hi = o.max ?? Math.max(...v, o.limit ?? -Infinity);
    const pad = (hi - lo || 1) * (o.bars ? 0 : .12); if (o.min == null && !o.bars) lo -= pad; if (o.max == null) hi += pad || hi * .1 || 1;
    const x = i => L + (o.bars ? (i + .5) * iw / n : i * iw / (n - 1)), y = a => T + ih - (a - lo) / (hi - lo) * ih;
    const c = o.color || 'var(--data)', u = o.unit || '', id = 'g' + Math.random().toString(36).slice(2, 7);
    let s = `<svg viewBox="0 0 ${W} ${H}" height="${H}" role="img" aria-label="${o.label || 'chart'}"><defs><linearGradient id="${id}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" style="stop-color:${c};stop-opacity:.3"/><stop offset="1" style="stop-color:${c};stop-opacity:0"/></linearGradient></defs>`;
    if (!mini) for (let k = 0; k <= 3; k++) { const val = lo + (hi - lo) * k / 3; s += `<line x1="${L}" x2="${W - R}" y1="${y(val)}" y2="${y(val)}" style="stroke:var(--line)"/><text x="${L - 8}" y="${y(val) + 4}" text-anchor="end">${Math.round(val)}</text>`; }
    if (o.bars) {
      const bw = Math.min(46, iw / n * .62);
      v.forEach((a, i) => s += `<rect class="bar" x="${x(i) - bw / 2}" y="${y(a)}" width="${bw}" height="${Math.max(2, T + ih - y(a))}" rx="6" style="fill:${c};opacity:${i === o.hi ? 1 : .42};transition-delay:${i * 40}ms"><title>${a}${u}</title></rect>`);
    } else {
      const d = v.map((a, i) => `${i ? 'L' : 'M'}${x(i).toFixed(1)} ${y(a).toFixed(1)}`).join(' ');
      s += `<path class="fade" d="${d} L${x(n - 1)} ${T + ih} L${x(0)} ${T + ih}Z" fill="url(#${id})"/>`;
      s += `<path class="draw" pathLength="1" d="${d}" fill="none" stroke-linejoin="round" stroke-linecap="round" style="stroke:${c};stroke-width:${mini ? 2 : 2.6}"/>`;
      (o.marks || []).forEach(m => s += `<g class="fade"><line x1="${x(m.i)}" x2="${x(m.i)}" y1="${T}" y2="${T + ih}" style="stroke:var(--tx);stroke-dasharray:3 4;opacity:.5"/><text x="${x(m.i) + 6}" y="${T + 10}" style="fill:var(--tx)">${m.t}</text></g>`);
    }
    if (o.limit != null) s += `<line x1="${L}" x2="${W - R}" y1="${y(o.limit)}" y2="${y(o.limit)}" style="stroke:var(--hot);stroke-width:1.5;stroke-dasharray:6 5"/><text x="${W - R}" y="${y(o.limit) - 6}" text-anchor="end" style="fill:var(--hot)">LIMIT ${o.limit}${u}</text>`;
    if (!mini && o.labels) o.labels.forEach((t, k) => { const px = o.bars ? x(k) : L + k * iw / (o.labels.length - 1); s += `<text x="${px}" y="${H - 6}" text-anchor="${o.bars ? 'middle' : k === 0 ? 'start' : k === o.labels.length - 1 ? 'end' : 'middle'}">${t}</text>`; });
    if (!mini && !o.bars) s += `<line class="cross" y1="${T}" y2="${T + ih}" style="stroke:var(--tx);opacity:0"/><circle class="pt" r="5" style="fill:var(--solid);stroke:${c};stroke-width:3;opacity:0"/>`;
    el.innerHTML = s + '</svg><div class="tip"></div>';
    if (!mini && !o.bars) {
      const svg = $('svg', el), tip = $('.tip', el), cross = $('.cross', el), pt = $('.pt', el);
      svg.onpointermove = e => { const r = svg.getBoundingClientRect(); const i = Math.max(0, Math.min(n - 1, Math.round((e.clientX - r.left - L) / iw * (n - 1)))); cross.setAttribute('x1', x(i)); cross.setAttribute('x2', x(i)); cross.style.opacity = .35; pt.setAttribute('cx', x(i)); pt.setAttribute('cy', y(v[i])); pt.style.opacity = 1; tip.style.left = x(i) + 'px'; tip.style.top = y(v[i]) + 'px'; tip.style.opacity = 1; tip.textContent = v[i] + u; };
      svg.onpointerleave = () => { cross.style.opacity = pt.style.opacity = tip.style.opacity = 0; };
    }
  };
  el.classList.add('chart'); draw();
  el._redraw = () => { el.classList.remove('in'); draw(); requestAnimationFrame(() => requestAnimationFrame(() => el.classList.add('in'))); };
  el._set = patch => { Object.assign(o, patch); el._redraw(); };
  watch.observe(el);
}

function ring(el, { value, max = 100, color = 'var(--data)', size = 150, width = 12, center = '' }) {
  el = typeof el === 'string' ? $(el) : el; if (!el) return;
  const r = (size - width) / 2, C = 2 * Math.PI * r;
  el.classList.add('ring'); el.style.width = el.style.height = size + 'px';
  el.innerHTML = `<svg width="${size}" height="${size}"><circle cx="${size / 2}" cy="${size / 2}" r="${r}" fill="none" stroke-width="${width}" style="stroke:var(--raise)"/><circle class="arc" cx="${size / 2}" cy="${size / 2}" r="${r}" fill="none" stroke-width="${width}" stroke-linecap="round" style="stroke:${color};stroke-dasharray:${C};stroke-dashoffset:${C}"/></svg><div class="mid">${center}</div>`;
  el._to = v => $('.arc', el).style.strokeDashoffset = C * (1 - Math.max(0, Math.min(1, v / max)));
  setTimeout(() => el._to(value), 200);
}

function heatmap(el, weeks = 26) {
  el = typeof el === 'string' ? $(el) : el; if (!el) return;
  el.classList.add('heat');
  el.innerHTML = Array.from({ length: weeks * 7 }, (_, i) => { const h = ((i * 2654435761) >>> 0) % 100; let k = h < 34 ? 0 : h < 56 ? 1 : h < 74 ? 2 : h < 90 ? 3 : 4; if (i % 7 > 4 && k) k = Math.min(4, k + 1); return `<i title="${k ? k * .9 + ' h played' : 'No play'}" style="${k ? `background:color-mix(in srgb,var(--data) ${k * 24}%,var(--raise))` : ''}"></i>`; }).join('');
}

/* ---------- motion ---------- */
const watch = new IntersectionObserver(es => es.forEach(e => {
  if (!e.isIntersecting) return;
  e.target.classList.add('in');
  $$('[data-count]', e.target).concat(e.target.matches('[data-count]') ? [e.target] : []).forEach(count);
  watch.unobserve(e.target);
}), { threshold: .12 });

function count(el) {
  const to = parseFloat(el.dataset.count), dec = (el.dataset.count.split('.')[1] || '').length;
  if (reduce) { el.textContent = to.toFixed(dec); return; }
  const t0 = performance.now();
  const step = t => { const p = Math.min(1, (t - t0) / 900); el.textContent = (to * (1 - Math.pow(1 - p, 3))).toFixed(dec); if (p < 1) requestAnimationFrame(step); };
  requestAnimationFrame(step);
}

function tilt() {
  if (reduce) return;
  document.addEventListener('pointermove', e => {
    const p = e.target.closest('.poster:not(.add)');
    $$('.poster[data-tilted]').forEach(o => { if (o !== p) { o.style.transform = ''; delete o.dataset.tilted; } });
    if (!p) return;
    const r = p.getBoundingClientRect(), dx = (e.clientX - r.left) / r.width - .5, dy = (e.clientY - r.top) / r.height - .5;
    p.dataset.tilted = 1;
    p.style.transform = `perspective(700px) rotateY(${dx * 12}deg) rotateX(${-dy * 12}deg) translateY(-8px)`;
  }, { passive: true });
}

function poster(k, extra = '') {
  const g = GAMES[k];
  return `<a class="poster" href="game.html?g=${k}" aria-label="${g.name}, ${g.hours} played"><img src="${art(k, 'poster')}" alt="" loading="lazy">
    <span class="veil"></span><span class="go" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="M7 4l13 8-13 8z"/></svg></span>${extra}
    <span class="info"><strong style="font:600 17px/1.15 var(--disp)">${g.short}</strong><span class="small">${g.hours} · ${g.last}</span><span class="row" style="gap:6px"><span class="pill glass">${g.fps} FPS</span><span class="pill glass">${g.gpu}°</span></span></span></a>`;
}

/* ---------- wiring ---------- */
function boot() {
  $$('[data-icon]').forEach(e => e.outerHTML = ic(e.dataset.icon));
  $$('.rv,.card,.meter').forEach(e => watch.observe(e));
  $$('[data-count]').forEach(e => watch.observe(e));
  tilt();

  const top = $('.top');
  const onScroll = () => top && top.classList.toggle('solid', scrollY > 24);
  addEventListener('scroll', onScroll, { passive: true }); onScroll();

  $$('.tabs').forEach(tabs => {
    const ink = document.createElement('span'); ink.className = 'ink'; tabs.appendChild(ink);
    const show = t => {
      $$('.tab', tabs).forEach(b => { const on = b === t; b.classList.toggle('on', on); b.setAttribute('aria-selected', on); const p = $('#' + b.dataset.tab); if (p) { p.hidden = !on; if (on) $$('.chart', p).forEach(c => c._redraw && c._redraw()); } });
      ink.style.transform = `translateX(${t.offsetLeft}px) scaleX(${t.offsetWidth})`;
    };
    tabs.addEventListener('click', e => { const t = e.target.closest('.tab'); if (t) { show(t); history.replaceState(null, '', '#' + t.dataset.tab); } });
    const want = $$('.tab', tabs).find(t => '#' + t.dataset.tab === location.hash) || $('.tab', tabs);
    requestAnimationFrame(() => show(want));
  });

  document.addEventListener('click', e => {
    const t = e.target;
    const chip = t.closest('.chips[data-pick] .chip');
    if (chip) { $$('.chip', chip.parentElement).forEach(c => c.classList.toggle('on', c === chip)); chip.parentElement.dispatchEvent(new CustomEvent('pick', { detail: chip.dataset.v || chip.textContent.trim() })); }
    const sw = t.closest('.sw'); if (sw) sw.setAttribute('aria-checked', sw.getAttribute('aria-checked') !== 'true');
    const mb = t.closest('[data-menu]');
    $$('.menu[id]').forEach(m => { if (mb && m.id === mb.dataset.menu) m.classList.toggle('open'); else if (!t.closest('#' + m.id)) m.classList.remove('open'); });
    const op = t.closest('[data-open]'); if (op) { e.preventDefault(); $('#' + op.dataset.open).classList.add('open'); }
    if (t.closest('[data-close]') || t.classList.contains('veilbg')) $$('.veilbg.open').forEach(v => v.classList.remove('open'));
    const tt = t.closest('[data-toast]'); if (tt) { e.preventDefault(); toast(tt.dataset.toast); }
    if (t.closest('[data-palette]')) openPalette();
    if (t.closest('[data-theme-btn]')) { theme(document.documentElement.dataset.theme === 'dark' ? 'light' : 'dark'); $$('.chart').forEach(c => c._redraw && c._redraw()); }
    const row = t.closest('[data-href]'); if (row && !t.closest('a,button')) go(row.dataset.href);
    const a = t.closest('a[href]');
    if (a && !e.ctrlKey && !e.metaKey) { const h = a.getAttribute('href'); if (/^[a-z]+\.html/.test(h)) { e.preventDefault(); go(h); } }
  });

  addEventListener('keydown', e => {
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); openPalette(); }
    else if (e.key === 'Escape') { $$('.veilbg.open,.menu[id].open').forEach(v => v.classList.remove('open')); }
    else if ($('#palette.open')) {
      const links = $$('#palette .menu a');
      if (e.key === 'ArrowDown') { pick = Math.min(links.length - 1, pick + 1); drawPalette(); e.preventDefault(); }
      if (e.key === 'ArrowUp') { pick = Math.max(0, pick - 1); drawPalette(); e.preventDefault(); }
      if (e.key === 'Enter' && links[pick]) go(links[pick].getAttribute('href'));
    } else if (e.key === '?' && !/INPUT/.test(document.activeElement.tagName)) go('shortcuts.html');
  });
  const pi = $('#palette input'); if (pi) pi.addEventListener('input', () => { pick = 0; drawPalette(); });

  let rt; addEventListener('resize', () => { clearTimeout(rt); rt = setTimeout(() => $$('.chart').forEach(c => c._redraw && c._redraw()), 180); });
  document.addEventListener('visibilitychange', () => document.body.classList.toggle('still', document.hidden));
  if (!reduce) setInterval(() => { if (!document.hidden) $$('[data-live]').forEach(el => { const b = +el.dataset.live, j = +el.dataset.j; const v = b + (Math.random() * 2 - 1) * j; el.textContent = j < 1 ? v.toFixed(1) : Math.round(v); }); }, 1800);
}
function go(href) {
  const same = href.split('#')[0] === location.pathname.split('/').pop();
  if (same) { location.href = href; location.reload(); return; }
  document.body.classList.add('leaving'); setTimeout(() => location.href = href, 160);
}
addEventListener('pageshow', () => document.body.classList.remove('leaving'));
