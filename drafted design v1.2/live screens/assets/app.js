/* Shared shell, icons, charts and small interactions. Plain script so it works straight from disk. */
(function () {
  const root = document.documentElement;
  const store = { get: (k, d) => { try { return JSON.parse(localStorage.getItem('gb.' + k)) ?? d; } catch { return d; } }, set: (k, v) => { try { localStorage.setItem('gb.' + k, JSON.stringify(v)); } catch {} } };
  const params = new URLSearchParams(location.search);
  root.dataset.theme = params.get('theme') || store.get('theme', 'dark');
  if (params.has('still') || store.get('still', false)) root.classList.add('still');
  const buddy = store.get('buddy', 'max-male');
  const still = () => root.classList.contains('still') || matchMedia('(prefers-reduced-motion: reduce)').matches;

  const GAMES = [
    { id: 'rdr', name: 'Red Dead Redemption 2', genre: 'Action · Adventure', launcher: 'Steam', hours: 48.2, last: 'Today, 01:12', fps: 72, low: 54, gpu: 76, cpu: 71, sessions: 31, fav: true, color: '#ff6a4d', note: 'Smooth and cool last time.' },
    { id: 'fc', name: 'EA SPORTS FC 25', genre: 'Sports · Simulation', launcher: 'Steam', hours: 362, last: 'Yesterday', fps: 144, low: 118, gpu: 62, cpu: 66, sessions: 214, color: '#45dcff', note: 'Memory reached 14 GB with apps open.' },
    { id: 'r6', name: 'Rainbow Six Siege', genre: 'Tactical shooter', launcher: 'Steam', hours: 21.5, last: '3 days ago', fps: 188, low: 141, gpu: 69, cpu: 74, sessions: 19, color: '#9d8cff', note: 'Your best frame rate of the week.' },
    { id: 'hoi', name: 'Hearts of Iron IV', genre: 'Grand strategy', launcher: 'Steam', hours: 112, last: 'Last week', fps: 96, low: 61, gpu: 58, cpu: 79, sessions: 67, color: '#d8b46a', note: 'Late game works your processor hard.' },
  ];
  const art = (id, kind) => `assets/art/${id}-${kind}.webp`;
  const gameUrl = (id, tab) => `game.html?id=${id}${tab ? '#' + tab : ''}`;

  const P = {
    home: 'M3 10.5 12 3l9 7.5M5 9v11h5v-6h4v6h5V9', library: 'M4 4h4v16H4zM10 4h4v16h-4zM16.5 4.5l3.8 1-3.6 14.8-3.8-1z', health: 'M3 12h4l2.5-7 5 14 2.5-7h4',
    keys: 'M3 6h18v12H3zM7 10h.01M11 10h.01M15 10h.01M7 14h10', gear: 'M12 8.5a3.5 3.5 0 1 0 0 7 3.5 3.5 0 0 0 0-7zM19 12l2 1.2-2 3.5-2.2-.8-1.7 1-.4 2.1h-4l-.4-2.1-1.7-1-2.2.8-2-3.5L4.4 12 2.4 10.8l2-3.5 2.2.8 1.7-1L8.7 5h4l.4 2.1 1.7 1 2.2-.8 2 3.5z',
    search: 'M11 4a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM21 21l-5-5', play: 'M7 4l13 8-13 8z', clock: 'M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18zM12 7v5l3.5 2', fire: 'M12 3c1 4 6 5.500 6 11a6 6 0 0 1-12 0c0-3 2-4 2-6 2 1 2 2 2 3 2-2 2-5 2-8z',
    thermo: 'M10 14.5V5a2 2 0 1 1 4 0v9.5a4 4 0 1 1-4 0z', cpu: 'M7 7h10v10H7zM10 10h4v4h-4zM9 3v4M15 3v4M9 17v4M15 17v4M3 9h4M3 15h4M17 9h4M17 15h4', gpu: 'M3 6h18v10H3zM3 16v4M8 9a2 2 0 1 0 0 4 2 2 0 0 0 0-4zM15 9a2 2 0 1 0 0 4 2 2 0 0 0 0-4z',
    ram: 'M3 7h18v9H3zM7 7v9M11 7v9M15 7v9M5 16v3M19 16v3', fps: 'M4 20a8 8 0 1 1 16 0M12 20l5-7', bell: 'M6 17V10a6 6 0 0 1 12 0v7l2 2H4zM10 22h4', plus: 'M12 5v14M5 12h14', check: 'M5 12l5 5L19 7', x: 'M6 6l12 12M18 6 6 18',
    chev: 'M9 6l6 6-6 6', back: 'M15 6l-6 6 6 6', dots: 'M12 5h.01M12 12h.01M12 19h.01', upload: 'M12 16V4M7 9l5-5 5 5M4 20h16', reset: 'M4 12a8 8 0 1 0 2.5-5.8M4 4v5h5', image: 'M4 5h16v14H4zM8 11a1.500 1.500 0 1 0 0-3 1.500 1.500 0 0 0 0 3zM4 17l5-4 4 3 3-3 4 4',
    sun: 'M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8zM12 2v3M12 19v3M2 12h3M19 12h3M5 5l2 2M17 17l2 2M5 19l2-2M17 7l2-2', moon: 'M20 14a8.500 8.500 0 1 1-10-10 7 7 0 0 0 10 10z', heart: 'M12 20S4 14.500 4 9a4.500 4.500 0 0 1 8-3 4.500 4.500 0 0 1 8 3c0 5.500-8 11-8 11z',
    overlay: 'M3 5h18v14H3zM6 8h6M6 11h4', trophy: 'M8 4h8v5a4 4 0 0 1-8 0zM8 6H4v2a4 4 0 0 0 4 4M16 6h4v2a4 4 0 0 1-4 4M12 13v4M8 20h8M10 17h4', bolt: 'M13 2 4 14h7l-1 8 9-12h-7z', shield: 'M12 3l8 3v6c0 5-4 8-8 9-4-1-8-4-8-9V6z',
    download: 'M12 4v11M7 11l5 5 5-5M4 20h16', wrench: 'M15 4a5 5 0 0 0-4.500 7L4 17.500 6.500 20l6.500-6.500A5 5 0 0 0 20 9l-3 3-4-1-1-4 3-3z', user: 'M12 4a4 4 0 1 0 0 8 4 4 0 0 0 0-8zM4 21a8 8 0 0 1 16 0', folder: 'M3 6h6l2 3h10v10H3z', grid: 'M4 4h7v7H4zM13 4h7v7h-7zM4 13h7v7H4zM13 13h7v7h-7z', list: 'M8 6h12M8 12h12M8 18h12M4 6h.01M4 12h.01M4 18h.01', disk: 'M4 5h16v14H4zM8 15h.01M12 15h6', fan: 'M12 12c0-5 1-9 4-8s1 6-4 8zm0 0c5 0 9 1 8 4s-6 1-8-4zm0 0c0 5-1 9-4 8s-1-6 4-8zm0 0c-5 0-9-1-8-4s6-1 8 4z',
  };
  const icon = (n, extra = '') => `<svg class="i ${extra}" viewBox="0 0 24 24" aria-hidden="true"><path d="${P[n] || P.x}"/></svg>`;

  // ---------- shell ----------
  const NAV = [['home', 'index.html', 'Home'], ['library', 'library.html', 'Library'], ['health', 'health.html', 'PC health'], ['keys', 'shortcuts.html', 'Shortcuts'], ['gear', 'settings.html', 'Settings']];
  function shell() {
    const b = document.body;
    if (b.dataset.shell === 'none') return;
    const page = b.dataset.page, title = b.dataset.title || '';
    b.insertAdjacentHTML('afterbegin', `
      <a class="skip" href="#main">Skip to content</a>
      <div class="ambient" aria-hidden="true"><i></i><i></i><i></i></div>
      <aside class="rail" aria-label="Main">
        <a class="logo" href="index.html" aria-label="Gamer Buddy home"><img src="assets/buddy/${buddy}-watching.svg" alt=""></a>
        <nav>${NAV.map(([i, href, label]) => `<a class="nav" href="${href}" ${page === i ? 'aria-current="page"' : ''}>${icon(i)}<span>${label}</span>${i === 'health' ? '<span class="badge-dot" title="1 thing to check"></span>' : ''}</a>`).join('')}</nav>
        <div class="spacer"></div>
        <nav><button class="nav" data-theme-toggle type="button">${icon(root.dataset.theme === 'dark' ? 'sun' : 'moon')}<span>${root.dataset.theme === 'dark' ? 'Light' : 'Dark'}</span></button></nav>
      </aside>
      <header class="top">
        <span class="crumb">${title}</span><span class="grow"></span>
        <button class="searchbtn" type="button" data-palette>${icon('search')}<span>Search games and actions</span><kbd>Ctrl K</kbd></button>
        <a class="chip-live" href="health.html"><span class="pulse-dot"></span>Watching · GPU <span class="num" data-live="gpu">46</span>°</a>
        <a class="btn icon" href="overlay.html" aria-label="Notifications and overlay demo">${icon('bell')}</a>
        <a class="avatar" href="profile.html" aria-label="Your profile"><img src="assets/buddy/${buddy}-watching.svg" alt=""></a>
      </header>
      <span class="sample">Design preview · sample data</span>`);
    const top = document.querySelector('.top');
    const onScroll = () => top.classList.toggle('solid', scrollY > 30 || !document.querySelector('main.bleed'));
    addEventListener('scroll', onScroll, { passive: true }); onScroll();
  }

  // ---------- palette ----------
  let palette;
  function openPalette() {
    if (!palette) {
      const items = [...NAV.map(([i, h, l]) => [i, h, l, 'Page']), ...GAMES.map((g) => ['play', gameUrl(g.id), g.name, 'Game']), ['search', 'find-games.html', 'Find my games', 'Action'], ['overlay', gameUrl('fc', 'overlay'), 'Change the in-game stats', 'Action'], ['clock', gameUrl('rdr'), 'Set a session timer', 'Action'], ['fps', 'session.html', 'Last session report', 'Page'], ['user', 'welcome.html', 'First-run welcome', 'Page']];
      document.body.insertAdjacentHTML('beforeend', `<dialog class="palette" aria-label="Search"><input type="search" placeholder="Type a game or an action…" aria-label="Search"><ul></ul></dialog>`);
      palette = document.querySelector('dialog.palette');
      const input = palette.querySelector('input'), list = palette.querySelector('ul');
      let sel = 0;
      const draw = () => {
        const q = input.value.toLowerCase();
        const found = items.filter((x) => x[2].toLowerCase().includes(q));
        sel = Math.min(sel, Math.max(0, found.length - 1));
        list.innerHTML = found.map((x, k) => `<li><a href="${x[1]}" class="${k === sel ? 'sel' : ''}">${icon(x[0])}<span>${x[2]}</span><small>${x[3]}</small></a></li>`).join('') || '<li class="muted" style="padding:14px">Nothing matches.</li>';
      };
      input.addEventListener('input', () => { sel = 0; draw(); });
      input.addEventListener('keydown', (e) => {
        if (e.key === 'ArrowDown') { sel++; draw(); e.preventDefault(); }
        if (e.key === 'ArrowUp') { sel = Math.max(0, sel - 1); draw(); e.preventDefault(); }
        if (e.key === 'Enter') list.querySelector('a.sel')?.click();
      });
      palette.addEventListener('click', (e) => { if (e.target === palette) palette.close(); });
      draw();
    }
    palette.showModal();
    palette.querySelector('input').select();
  }

  // ---------- toast ----------
  function toast({ title, text, mood = 'watching', accent = 'var(--volt)', actions = [], time = 6000 }) {
    let box = document.querySelector('.toasts');
    if (!box) { box = document.createElement('div'); box.className = 'toasts'; box.setAttribute('role', 'status'); document.body.appendChild(box); }
    const t = document.createElement('div');
    t.className = 'toast'; t.style.setProperty('--accent', accent);
    t.innerHTML = `<img src="assets/buddy/${buddy}-${mood}.svg" alt=""><div class="col" style="gap:8px;flex:1"><div><h3>${title}</h3><p class="muted small">${text}</p></div><div class="row">${actions.map((a, i) => `<button type="button" class="btn sm ${i === 0 ? 'primary' : ''}" data-a="${i}">${a.label}</button>`).join('')}</div></div><button type="button" class="btn sm icon ghost" aria-label="Dismiss" data-x style="width:36px">${icon('x')}</button><span class="bar" style="animation-duration:${time}ms"></span>`;
    const close = () => { t.classList.add('out'); setTimeout(() => t.remove(), 260); };
    t.addEventListener('click', (e) => { const a = e.target.closest('[data-a]'); if (a) { actions[+a.dataset.a].run?.(); close(); } if (e.target.closest('[data-x]')) close(); });
    box.appendChild(t);
    while (box.children.length > 3) box.firstChild.remove();
    setTimeout(close, time);
  }

  // ---------- charts ----------
  const gen = (n, base, amp, seed = 1, trend = 0) => Array.from({ length: n }, (_, i) => +(base + amp * Math.sin(i * 0.41 + seed) + amp * 0.5 * Math.sin(i * 1.37 + seed * 2.2) + amp * 0.25 * Math.sin(i * 2.9 + seed) + trend * (i / (n - 1))).toFixed(1));
  const smooth = (pts) => pts.reduce((d, p, i, a) => {
    if (!i) return `M${p[0]} ${p[1]}`;
    const p0 = a[i - 2] || a[i - 1], p1 = a[i - 1], p3 = a[i + 1] || p;
    return d + ` C${p1[0] + (p[0] - p0[0]) / 6} ${p1[1] + (p[1] - p0[1]) / 6} ${p[0] - (p3[0] - p1[0]) / 6} ${p[1] - (p3[1] - p1[1]) / 6} ${p[0]} ${p[1]}`;
  }, '');
  let gid = 0;
  /* series: [{name, values, color}], limit, labels, unit, height, marks:[{at, label}] */
  function line(el, o) {
    const W = Math.max(280, el.clientWidth || 600), H = o.height || 220, L = o.axis === false ? 0 : 38, R = 8, T = 18, B = o.axis === false ? 4 : 26;
    const all = o.series.flatMap((s) => s.values).concat(o.limit != null ? [o.limit] : []);
    let lo = o.min ?? Math.min(...all), hi = o.max ?? Math.max(...all);
    const pad = (hi - lo) * 0.12 || 1; if (o.min == null) lo = Math.floor(lo - pad); if (o.max == null) hi = Math.ceil(hi + pad);
    const n = o.series[0].values.length;
    const x = (i) => L + (i * (W - L - R)) / (n - 1), y = (v) => T + (H - T - B) * (1 - (v - lo) / (hi - lo));
    let s = '', defs = '';
    if (o.axis !== false) for (let k = 0; k < 5; k++) { const v = lo + ((hi - lo) * k) / 4; s += `<line class="gl" x1="${L}" x2="${W - R}" y1="${y(v)}" y2="${y(v)}"/><text x="${L - 8}" y="${y(v) + 4}" text-anchor="end">${Math.round(v)}</text>`; }
    (o.labels || []).forEach((t, k, a) => { s += `<text x="${L + (k * (W - L - R)) / (a.length - 1)}" y="${H - 6}" text-anchor="${k === 0 ? 'start' : k === a.length - 1 ? 'end' : 'middle'}">${t}</text>`; });
    o.series.forEach((se, k) => {
      const pts = se.values.map((v, i) => [x(i), y(v)]), d = smooth(pts), id = 'g' + ++gid;
      if (k === 0 && o.area !== false) { defs += `<linearGradient id="${id}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" style="stop-color:${se.color};stop-opacity:.34"/><stop offset="1" style="stop-color:${se.color};stop-opacity:0"/></linearGradient>`; s += `<path class="area" d="${d} L${x(n - 1)} ${H - B} L${x(0)} ${H - B}Z" fill="url(#${id})"/>`; }
      s += `<path class="draw" pathLength="1" d="${d}" fill="none" style="stroke:${se.color};stroke-width:2.5;stroke-linecap:round"/>`;
    });
    if (o.limit != null) s += `<line x1="${L}" x2="${W - R}" y1="${y(o.limit)}" y2="${y(o.limit)}" style="stroke:var(--danger);stroke-width:1.500;stroke-dasharray:6 5"/><text x="${W - R}" y="${y(o.limit) - 6}" text-anchor="end" style="fill:var(--danger);font-weight:700">Limit ${o.limit}${o.unit || ''}</text>`;
    (o.marks || []).forEach((m) => { s += `<line x1="${x(m.at)}" x2="${x(m.at)}" y1="${T}" y2="${H - B}" style="stroke:var(--violet);stroke-width:1.500;stroke-dasharray:3 4"/><circle cx="${x(m.at)}" cy="${T}" r="4" style="fill:var(--violet)"/><text x="${x(m.at) + 8}" y="${T + 4}" style="fill:var(--violet);font-weight:700">${m.label}</text>`; });
    s += `<line class="cross" y1="${T}" y2="${H - B}" style="stroke:var(--line-2);opacity:0"/>` + o.series.map((se) => `<circle class="dot" r="5" style="fill:var(--surface);stroke:${se.color};stroke-width:3;opacity:0"/>`).join('');
    el.classList.add('chart'); el.style.height = H + 'px';
    el.innerHTML = `<svg viewBox="0 0 ${W} ${H}" role="img" aria-label="${o.label || o.series.map((a) => `${a.name} from ${Math.min(...a.values)} to ${Math.max(...a.values)}${o.unit || ''}`).join(', ')}"><defs>${defs}</defs>${s}</svg><div class="tip"></div>`;
    const svg = el.firstChild, tip = el.lastChild, cross = svg.querySelector('.cross'), dots = svg.querySelectorAll('.dot');
    el.onpointermove = (e) => {
      const r = svg.getBoundingClientRect(), px = ((e.clientX - r.left) / r.width) * W;
      const i = Math.max(0, Math.min(n - 1, Math.round(((px - L) / (W - L - R)) * (n - 1))));
      cross.setAttribute('x1', x(i)); cross.setAttribute('x2', x(i)); cross.style.opacity = 1;
      dots.forEach((d, k) => { d.setAttribute('cx', x(i)); d.setAttribute('cy', y(o.series[k].values[i])); d.style.opacity = 1; });
      tip.innerHTML = `<div class="muted">${o.at ? o.at(i) : 'Point ' + (i + 1)}</div>` + o.series.map((se) => `<div><span style="color:${se.color}">●</span> ${se.name} <b>${se.values[i]}</b>${o.unit || ''}</div>`).join('');
      tip.style.opacity = 1; tip.style.left = Math.min((x(i) / W) * r.width + 14, r.width - tip.offsetWidth - 4) + 'px'; tip.style.top = '8px';
      o.onScrub?.(i);
    };
    el.onpointerleave = () => { tip.style.opacity = 0; cross.style.opacity = 0; dots.forEach((d) => (d.style.opacity = 0)); };
  }
  function bars(el, o) {
    const W = Math.max(240, el.clientWidth || 500), H = o.height || 180, T = 18, B = 24, n = o.values.length, slot = W / n, max = Math.max(...o.values) || 1;
    const hi = o.highlight ?? o.values.indexOf(max);
    el.classList.add('chart'); el.style.height = H + 'px';
    el.innerHTML = `<svg viewBox="0 0 ${W} ${H}" role="img" aria-label="${o.label || 'Bar chart'}">${o.values.map((v, i) => { const h = Math.max(4, ((H - T - B) * v) / max); return `<rect class="bar" x="${i * slot + slot * 0.18}" y="${H - B - h}" width="${slot * 0.64}" height="${h}" rx="6" style="fill:${o.color || 'var(--violet)'};opacity:${i === hi ? 1 : 0.45};animation-delay:${i * 45}ms"><title>${o.labels?.[i] || i}: ${v}${o.unit || ''}</title></rect><text x="${i * slot + slot / 2}" y="${H - 6}" text-anchor="middle">${o.labels?.[i] ?? ''}</text>${i === hi ? `<text x="${i * slot + slot / 2}" y="${H - B - h - 6}" text-anchor="middle" style="fill:var(--text);font-weight:700">${v}${o.unit || ''}</text>` : ''}`; }).join('')}</svg>`;
  }
  function ring(el, { value, max = 100, color = 'var(--volt-text)', size = 120, width = 10, main = value, sub = '' }) {
    const r = (size - width) / 2, c = 2 * Math.PI * r;
    el.classList.add('ring'); el.style.width = el.style.height = size + 'px';
    el.innerHTML = `<svg width="${size}" height="${size}" role="img" aria-label="${main} ${sub}"><circle cx="${size / 2}" cy="${size / 2}" r="${r}" fill="none" style="stroke:var(--line)" stroke-width="${width}"/><circle class="val" cx="${size / 2}" cy="${size / 2}" r="${r}" fill="none" stroke-linecap="round" stroke-width="${width}" style="stroke:${color}" stroke-dasharray="${c}" stroke-dashoffset="${still() ? c * (1 - value / max) : c}"/></svg><div class="mid"><span class="num" style="font-size:${size / 4.2}px">${main}</span><span class="muted" style="font-size:11px;font-weight:600">${sub}</span></div>`;
    if (!still()) requestAnimationFrame(() => requestAnimationFrame(() => (el.querySelector('.val').style.strokeDashoffset = c * (1 - value / max))));
  }

  // ---------- motion helpers ----------
  function countUp(el) {
    const to = parseFloat(el.dataset.count), dec = (el.dataset.count.split('.')[1] || '').length;
    if (still()) { el.textContent = to.toFixed(dec); return; }
    const t0 = performance.now();
    const step = (t) => { const k = Math.min(1, (t - t0) / 1100), e = 1 - Math.pow(1 - k, 3); el.textContent = (to * e).toFixed(dec); if (k < 1) requestAnimationFrame(step); };
    requestAnimationFrame(step);
  }
  function enhance(scope = document) {
    const io = new IntersectionObserver((es) => es.forEach((e) => { if (e.isIntersecting) { e.target.classList.add('in'); e.target.querySelectorAll('[data-count]').forEach(countUp); io.unobserve(e.target); } }), { threshold: 0.06 });
    scope.querySelectorAll('.reveal:not(.in)').forEach((e, i) => { if (!e.style.getPropertyValue('--d')) e.style.setProperty('--d', (i % 6) * 60 + 'ms'); io.observe(e); });
    scope.querySelectorAll('[data-count]').forEach((e) => { if (!e.closest('.reveal')) countUp(e); });
    scope.querySelectorAll('[data-icon]').forEach((e) => { e.insertAdjacentHTML('afterbegin', icon(e.dataset.icon, e.dataset.icon === 'play' ? 'fill' : '')); e.removeAttribute('data-icon'); });
  }

  document.addEventListener('pointermove', (e) => {
    const s = e.target.closest?.('.spot');
    if (s) { const r = s.getBoundingClientRect(); s.style.setProperty('--mx', e.clientX - r.left + 'px'); s.style.setProperty('--my', e.clientY - r.top + 'px'); }
    const p = e.target.closest?.('[data-tilt]');
    if (p && !still()) { const r = p.getBoundingClientRect(); p.style.setProperty('--ry', ((e.clientX - r.left) / r.width - 0.5) * 10 + 'deg'); p.style.setProperty('--rx', (0.5 - (e.clientY - r.top) / r.height) * 10 + 'deg'); }
  }, { passive: true });
  document.addEventListener('pointerout', (e) => { const p = e.target.closest?.('[data-tilt]'); if (p && !p.contains(e.relatedTarget)) { p.style.setProperty('--rx', '0deg'); p.style.setProperty('--ry', '0deg'); } });

  document.addEventListener('click', (e) => {
    const sw = e.target.closest('.switch');
    if (sw) sw.setAttribute('aria-checked', sw.getAttribute('aria-checked') !== 'true');
    const seg = e.target.closest('.seg:not([role="tablist"]) > button');
    if (seg) [...seg.parentElement.children].forEach((b) => b.setAttribute('aria-pressed', b === seg));
    if (e.target.closest('[data-palette]')) openPalette();
    if (e.target.closest('[data-theme-toggle]')) {
      root.dataset.theme = root.dataset.theme === 'dark' ? 'light' : 'dark';
      store.set('theme', root.dataset.theme);
      const b = e.target.closest('[data-theme-toggle]');
      if (b.classList.contains('nav')) b.innerHTML = icon(root.dataset.theme === 'dark' ? 'sun' : 'moon') + `<span>${root.dataset.theme === 'dark' ? 'Light' : 'Dark'}</span>`;
    }
    const m = e.target.closest('[data-menu]');
    document.querySelectorAll('.menu.open').forEach((x) => { if (!m || x.id !== m.dataset.menu) x.classList.remove('open'); });
    if (m) { const menu = document.getElementById(m.dataset.menu); menu.classList.toggle('open'); m.setAttribute('aria-expanded', menu.classList.contains('open')); }
    const pl = e.target.closest('[data-play]');
    if (pl) { e.preventDefault(); e.stopPropagation(); const g = GAMES.find((x) => x.id === pl.dataset.play) || GAMES[0]; toast({ title: `Starting ${g.name}`, text: 'Tracking starts when the game window opens.', mood: 'cheering' }); }
  });
  document.addEventListener('keydown', (e) => {
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); openPalette(); return; }
    if (e.ctrlKey && '12345'.includes(e.key)) { e.preventDefault(); location.href = NAV[+e.key - 1][1]; }
    if (e.key === 'Escape') document.querySelectorAll('.menu.open').forEach((x) => x.classList.remove('open'));
  });

  setInterval(() => document.querySelectorAll('[data-live]').forEach((el) => { const base = { gpu: 46, cpu: 52, ram: 38, fan: 1300 }[el.dataset.live] || 50; el.textContent = Math.round(base + Math.sin(Date.now() / 2600 + base) * (base > 500 ? 40 : 2)); }), 1500);

  window.GB = { GAMES, art, gameUrl, icon, toast, line, bars, ring, gen, enhance, store, buddy, still, openPalette };
  shell();
  addEventListener('DOMContentLoaded', () => enhance());
})();
