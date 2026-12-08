'use strict';
/* Health, Recap, Keys, Settings, Profile and the first run. */

/* ---------- health ---------- */
const health = { weeks: 12 };

pages.health = {
  load: () => call('view', { page: 'health', weeks: health.weeks }),
  html(d) {
    const left = d.steps.filter((s) => !s.done).length;
    const w = d.worked;
    return `<div class="page">
    <div class="pagehead">
      <div><h1>PC health</h1><p>${esc(d.subtitle)}</p></div>
      <div class="row"><div class="chips" data-pick id="range">${[[4, '4 weeks'], [12, '3 months'], [26, '6 months']].map(([v, l]) => `<button class="chip ${d.weeks === v ? 'on' : ''}" data-v="${v}">${l}</button>`).join('')}</div><button class="btn" id="report">${ic('download')}Report</button></div>
    </div>
    <section class="card verdict rv">
      <div id="score"></div>
      <div style="flex:1;min-width:300px"><span class="pill ${d.pillClass}">${esc(d.pill)}</span><h2 style="font-size:30px;margin:12px 0 8px">${esc(d.headline)}</h2><p class="mu">${esc(d.text)}</p>
        ${d.alerts.length ? `<div class="row wrap" style="margin-top:12px">${d.alerts.map((a) => `<span class="pill hot">${esc(a.title)}</span><button class="btn sm" data-alert="${a.id}" data-state="solved">Solved</button><button class="btn sm" data-alert="${a.id}" data-state="ignored">Ignore</button>`).join('')}</div>` : ''}</div>
      ${buddy(d.mood, 130)}
    </section>
    <div class="grid">${d.parts.map((p, i) => `<button class="card lift part s3 rv" style="--d:${i * 70}ms;text-align:left" data-part="${p.id}"><div class="row between" style="width:100%"><span class="eyebrow">${esc(p.name)}</span>${ic(p.icon)}</div><div class="num">${dash(p.value, p.unit)}</div><span class="pill ${p.cls}" style="width:max-content">${esc(p.note)}</span><div id="s-${p.id}" style="width:100%"></div></button>`).join('')}</div>
    <div class="grid">
      <section class="card s8 rv">
        <div class="head"><div><h2>Heat story</h2><p class="mu">Average temperature while playing, with the things you changed</p></div>
          <div class="chips" data-pick id="part">${[['cpu', 'Processor'], ['gpu', 'Graphics'], ['ssd', 'Storage']].map(([v, l]) => `<button class="chip ${d.startPart === v ? 'on' : ''}" data-v="${v}">${l}</button>`).join('')}</div></div>
        <div id="story"></div>
        <div class="row wrap"><button class="btn sm" id="changed">${ic('plus')}I changed something</button><span class="small mu">Cleaned, new paste, new driver, moved the PC… I compare before and after.</span></div>
        ${d.events.length ? `<div class="row wrap">${d.events.map((e) => `<span class="pill">${esc(e.title)} · ${esc(e.when)} <button type="button" data-unlog="${e.id}" aria-label="Delete ${esc(e.title)}" style="color:inherit">✕</button></span>`).join('')}</div>` : ''}
      </section>
      <section class="card s4 rv" style="--d:.1s">
        <div class="head"><h2>What to do</h2><span class="pill" id="left">${left ? left + ' left' : 'All done'}</span></div>
        <div class="steps">${d.steps.map((s) => `<div class="step ${s.done ? 'done' : ''}"><button class="tick" data-step="${s.id}" aria-pressed="${s.done}" aria-label="Mark done: ${esc(s.title)}">${ic('check')}</button><div><h3>${esc(s.title)}</h3><p class="small mu">${esc(s.sub)}</p></div><span class="pill ${s.cls}">${s.level}</span></div>`).join('')}</div>
        <p class="small mu">After you tick one, I compare your next sessions with the ones before and tell you if it worked.</p>
      </section>
      <section class="card s5 rv">
        ${w ? `<h2>${esc(w.title)}</h2><p class="mu small">${esc(w.subtitle)}</p>
        <div class="vs"><span>Before</span><div class="meter"><i style="width:${Math.min(100, w.before)}%;background:var(--warm)"></i></div><b>${w.before}°</b></div>
        <div class="vs"><span>After</span><div class="meter"><i style="width:${Math.min(100, w.after)}%;background:${w.delta <= 0 ? 'var(--good)' : 'var(--hot)'}"></i></div><b>${w.after}°</b></div>
        <div class="row"><span class="num" style="font-size:52px;color:${w.delta <= 0 ? 'var(--good)' : 'var(--hot)'}">${w.delta > 0 ? '+' : w.delta < 0 ? '−' : ''}${Math.abs(w.delta)}°</span><span class="mu">${esc(w.note)}</span></div>`
        : '<h2>Before and after</h2><p class="mu">Log something you changed, like cleaning your PC, then play at least three sessions before and after it. I compare them for you.</p>'}
      </section>
      <section class="card s7 rv" style="--d:.1s">
        <h2>Which games heat it most</h2>
        <div class="col" style="gap:14px">${d.hotGames.length ? d.hotGames.map((g) => `<a class="vs" href="#game/${g.id}"><span class="row" style="gap:10px;min-width:0"><img src="${esc(g.image || 'img/banner-default.svg')}" width="34" height="34" style="border-radius:9px;object-fit:cover;height:34px" alt=""><b style="overflow:hidden;text-overflow:ellipsis;white-space:nowrap">${esc(g.name)}</b></span><div class="meter"><i style="width:${Math.min(100, g.temp)}%;background:${g.color}"></i></div><b>${g.temp}°</b></a>`).join('') : '<p class="mu">Appears after you play with temperature readings.</p>'}</div>
      </section>
      <section class="card s12 rv" id="away">
        <div class="head"><div><h2>While you were away</h2><p class="mu">Light checks every 30 seconds when no game runs. Nothing leaves this PC.</p></div><div class="row"><span class="small mu">Keep watching</span><button class="sw" id="watching" role="switch" aria-checked="${d.watching}" aria-label="Keep watching while idle"></button></div></div>
        <div id="idle"></div>
        ${d.findings.length ? `<table class="table"><thead><tr><th>When</th><th>What I noticed</th><th>Type</th><th></th></tr></thead><tbody>${d.findings.map((f) => `<tr><td class="mu">${esc(f.when)}</td><td><b>${esc(f.title)}</b><br><span class="small mu">${esc(f.detail)}</span></td><td><span class="pill ${f.cls}">${esc(f.type)}</span></td><td style="text-align:right">${f.open ? (f.process ? `<button class="btn sm" data-ignore="${f.id}" data-process="${esc(f.process)}">Ignore ${esc(f.process)}</button> ` : '') + `<button class="btn sm" data-dismiss="${f.id}">Dismiss</button>` : ''}</td></tr>`).join('')}</tbody></table>`
        : '<p class="mu">Nothing suspicious so far.</p>'}
      </section>
      <section class="card s12 rv"><h2>Days you played, last 12 months</h2><div id="map" style="overflow-x:auto"></div></section>
    </div>
  </div>`;
  },
  mount(d) {
    ring('#score', { value: d.score, color: d.score >= 85 ? 'var(--good)' : 'var(--warm)', size: 170, width: 14, center: `<div class="num" style="font-size:48px">${d.score}</div><div class="eyebrow">health</div>` });
    d.parts.forEach((p) => chart('#s-' + p.id, { data: p.data, color: p.color, mini: true, h: 46 }));
    const story = (v) => ({ ...d.story[v], unit: '°', h: 300, empty: v === 'cpu' ? 'No processor temperature yet. Settings shows how to turn it on.' : 'The story appears after you play.' });
    chart('#story', story(d.startPart));
    const choose = (v) => { $('#story')._set(story(v)); $$('#part .chip').forEach((c) => c.classList.toggle('on', c.dataset.v === v)); };
    $('#part').addEventListener('pick', (e) => choose(e.detail));
    $$('[data-part]').forEach((b) => (b.onclick = () => { if (d.story[b.dataset.part]) { choose(b.dataset.part); $('#story').scrollIntoView({ block: 'center' }); } }));
    $('#range').addEventListener('pick', (e) => { health.weeks = +e.detail; render(true); });
    $('#report').onclick = async () => { if (await act('report')) toast({ mood: 'cheering', title: 'Report saved', text: 'A short text you can send to whoever helps with your PC.' }); };
    $$('[data-step]').forEach((b) => (b.onclick = async () => {
      const yes = b.getAttribute('aria-pressed') !== 'true';
      await call('step', { step: b.dataset.step, done: yes });
      if (yes) toast({ mood: 'cheering', title: 'Logged', text: 'I will compare your next sessions with the ones before.' });
      render(true);
    }));
    $('#changed').onclick = () => modal(`<h2>What did you change?</h2><div class="chips" data-pick id="what">${['Cleaned dust', 'New thermal paste', 'New driver', 'New part', 'Moved the PC'].map((t, i) => `<button class="chip ${i ? '' : 'on'}">${t}</button>`).join('')}</div>
      <div class="row" style="justify-content:flex-end"><button class="btn" data-close>Cancel</button><button class="btn volt" data-ok>Save, then compare</button></div>`,
    (m) => ($('[data-ok]', m).onclick = async () => { const title = $('#what .chip.on', m).textContent; closeModals(true); await call('logEvent', { title }); toast({ mood: 'cheering', title: 'Saved', text: 'I compare your sessions before and after it.' }); render(true); }), { label: 'Log a change' });
    $$('[data-unlog]').forEach((b) => (b.onclick = async () => { await call('deleteEvent', { id: +b.dataset.unlog }); render(true); }));
    $('#watching').addEventListener('flip', async (e) => { await call('toggle', { key: 'idleWatch', on: e.detail }); });
    $$('[data-dismiss]').forEach((b) => (b.onclick = async () => { await call('dismissFinding', { id: +b.dataset.dismiss }); render(true); }));
    $$('[data-ignore]').forEach((b) => (b.onclick = async () => { await call('ignoreProgram', { id: +b.dataset.ignore, process: b.dataset.process }); render(true); }));
    chart('#idle', { data: d.idle.data, color: 'var(--violet)', unit: '°', h: 170, marks: d.idle.marks, labels: d.idle.labels, empty: d.watching ? 'Idle readings appear after a few minutes without a game.' : 'Idle watching is off.' });
    heatmap('#map', d.map);
  },
};

/* ---------- recap ---------- */
const recap = { month: '' };

/** The share card is drawn here and saved on this PC. Nothing is uploaded. */
function shareCard(d) {
  const c = document.createElement('canvas');
  c.width = 1200;
  c.height = 630;
  const x = c.getContext('2d');
  x.fillStyle = '#C8FF3D';
  x.fillRect(0, 0, 1200, 630);
  x.fillStyle = '#0F1400';
  x.font = '700 30px Bahnschrift, Segoe UI';
  x.fillText('GAMER BUDDY · ' + d.title.toUpperCase(), 72, 100);
  x.font = '700 220px Bahnschrift, Segoe UI';
  x.fillText(String(d.hours), 64, 340);
  const w = x.measureText(String(d.hours)).width;
  x.font = '600 56px Bahnschrift, Segoe UI';
  x.fillText('hours', 96 + w, 340);
  x.font = '600 44px Bahnschrift, Segoe UI';
  const words = ('"' + d.quote + '"').split(' ');
  let line = '', y = 440;
  for (const word of words) {
    if (x.measureText(line + word).width > 1050) { x.fillText(line, 72, y); line = ''; y += 56; }
    line += word + ' ';
  }
  x.fillText(line, 72, y);
  x.font = '500 28px Segoe UI';
  x.fillText(d.top.map((t, i) => `${i + 1}. ${t.card.short}`).join('     '), 72, 580);
  return c.toDataURL('image/png');
}

pages.recap = {
  load: () => call('view', { page: 'recap', month: recap.month }),
  html(d) {
    const rank = ['first', 'second', 'third'];
    const tile = (delay, label, value, size, note, style = '') => `<div class="card tile s3 lift rv" style="--d:${delay}s"><span class="eyebrow">${label}</span><div class="num" style="font-size:${size}px;${style}">${value}</div><span class="mu small">${note}</span></div>`;
    return `<div class="page">
    <div class="pagehead"><div><span class="pill volt">MONTHLY RECAP</span><h1 style="margin-top:12px">${esc(d.title)}</h1><p>A month of play and what your PC did while you had fun.</p></div>
      <div class="chips" data-pick id="month">${d.months.map((m) => `<button class="chip ${m.key === d.month ? 'on' : ''}" data-v="${m.key}">${m.label}</button>`).join('')}</div></div>
    <section class="grid">
      <div class="card s5 rv" style="justify-content:center">
        <span class="eyebrow">You played</span>
        <div class="row" style="align-items:flex-end;gap:14px"><div class="num big" data-count="${d.hours}">0</div><h2 style="padding-bottom:14px">hours</h2></div>
        <p class="mu">${esc(d.text)}</p>
        <div id="weeks"></div>
      </div>
      <div class="card s7 rv" style="--d:.1s">
        <h2 style="text-align:center">Your top ${d.top.length === 1 ? 'game' : 'three'}</h2>
        ${d.top.length ? `<div class="top3">${d.top.map((t, i) => `<div class="${rank[i]}">${poster(t.card)}<div class="rank" style="${i === 0 ? 'color:var(--volt-t)' : ''}">${i + 1}</div><div class="small mu" style="text-align:center">${esc(t.text)}</div></div>`).join('')}</div>` : `<div class="empty">${buddy('sleeping', 90)}<p class="mu">No games played in this month yet.</p></div>`}
      </div>
      ${tile(0, 'Longest streak', `<span data-count="${d.streak}">0</span>`, 60, d.streak === 1 ? 'day in a row' : 'days in a row')}
      ${tile(0.07, 'Smoothest game', esc(d.smoothest ? d.smoothest.name : '–'), 34, d.smoothest ? d.smoothest.fps + ' FPS average' : 'Needs FPS readings')}
      ${tile(0.14, 'Breaks taken', d.breaks === null ? '–' : `<span data-count="${d.breaks}">0</span>%`, 60, d.breaks === null ? 'no reminders yet' : 'of the ones I asked for')}
      ${tile(0.21, 'PC health', d.change === null ? '–' : `${d.change > 0 ? '+' : d.change < 0 ? '−' : ''}${Math.abs(d.change)}°`, 60, 'graphics card, start to end of month', d.change !== null && d.change <= 0 ? 'color:var(--good)' : d.change > 0 ? 'color:var(--warm)' : '')}
      <div class="card share s12 rv">
        ${buddy('cheering', 110)}
        <div style="flex:1;min-width:300px"><span class="eyebrow">Share card</span><h2 style="font-size:30px;margin:8px 0">"${esc(d.quote)}"</h2><p class="mu small">Saved as a picture on your PC. Nothing is uploaded.</p></div>
        <button class="btn" id="savecard" style="background:var(--voltx);color:var(--volt);border-color:transparent">${ic('download')}Save as picture</button>
      </div>
    </section>
  </div>`;
  },
  mount(d) {
    $('#month').addEventListener('pick', (e) => { recap.month = e.detail; render(); });
    chart('#weeks', { bars: true, data: d.weeks, labels: d.weeks.map((_, i) => 'Week ' + (i + 1)), hi: d.weeks.indexOf(Math.max(...d.weeks)), unit: ' h', h: 150, empty: 'No play in this month.' });
    $('#savecard').onclick = async () => { if (await act('saveCard', { png: shareCard(d) })) toast({ mood: 'cheering', title: 'Picture saved', text: 'It is on your PC, ready to share if you want.' }); };
  },
};

/* ---------- keys ---------- */
const KB = [['Esc', '1', '2', '3', '4', '5', '6', '7', '8', '9', '0', 'Back|w2'], ['Tab|w2', 'Q', 'W', 'E', 'R', 'T', 'Y', 'U', 'I', 'O', 'P'], ['Caps|w2', 'A', 'S', 'D', 'F', 'G', 'H', 'J', 'K', 'L', 'Enter|w2'], ['Shift|w3', 'Z', 'X', 'C', 'V', 'B', 'N', 'M', '/', 'Shift|w3'], ['Ctrl|w2', 'Win', 'Alt', 'Space|space', 'Alt', 'Ctrl|w2']];
const keyName = (e) => ({ Control: 'Ctrl', Shift: 'Shift', Alt: 'Alt', Escape: 'Esc', ' ': 'Space', Meta: 'Win', Backspace: 'Back', CapsLock: 'Caps' }[e.key] || (e.code.startsWith('Key') ? e.code.slice(3) : e.code.startsWith('Digit') ? e.code.slice(5) : e.code === 'Slash' ? '/' : e.key));
const lightName = (cap) => (cap === '?' ? ['Shift', '/'] : [cap]);

/** Waits for a key combination. Global shortcuts are let go meanwhile, so the keys reach this window. */
function recorder(title, onKeys) {
  app.capturing = true;
  call('capture', { on: true });
  const down = new Set();
  const stop = () => { removeEventListener('keydown', press, true); removeEventListener('keyup', lift, true); app.capturing = false; call('capture', { on: false }); };
  const press = (e) => {
    e.preventDefault();
    e.stopPropagation();
    if (e.key === 'Escape' && !e.ctrlKey && !e.shiftKey && !e.altKey) { closeModals(); return; }
    down.add(keyName(e));
    const box = $('#pressed');
    if (box) box.innerHTML = [...down].map((k) => `<kbd>${esc(k)}</kbd>`).join('');
    if (onKeys && !['Control', 'Shift', 'Alt', 'Meta'].includes(e.key)) {
      const key = e.code.startsWith('Key') ? e.code.slice(3) : e.code.startsWith('Digit') ? e.code.slice(5) : e.code === 'Slash' ? '/' : e.key === 'Escape' ? 'Esc' : e.key;
      onKeys([e.ctrlKey && 'Ctrl', e.shiftKey && 'Shift', e.altKey && 'Alt', key].filter(Boolean).join('+'));
    }
  };
  const lift = (e) => down.delete(keyName(e));
  modal(`${buddy('watching', 110)}<h2>${esc(title)}</h2><div class="row wrap" id="pressed" style="justify-content:center;min-height:34px"><span class="mu">Waiting…</span></div><p class="small mu" id="recnote">${onKeys ? 'Esc cancels.' : 'Press any keys. Esc closes.'}</p><div class="row">${onKeys ? '<button class="btn" data-reset>Use the default</button>' : ''}<button class="btn" data-close>Close</button></div>`,
    (m) => { m.style.alignItems = 'center'; m.style.textAlign = 'center'; $('[data-reset]', m)?.addEventListener('click', () => onKeys('')); }, { id: 'rec', width: 460, label: title, closed: stop });
  addEventListener('keydown', press, true);
  addEventListener('keyup', lift, true);
}

pages.keys = {
  load: () => call('view', { page: 'keys' }),
  html(d) {
    const row = (s) => `<div class="sc ${s.on ? '' : 'off'}" data-keys="${esc(s.keys.join(' '))}" data-name="${esc(s.name)}">${ic(s.icon)}<b>${esc(s.name)}${s.failed ? ' <span class="pill warm">Used by another app</span>' : ''}</b><span class="row keys" style="gap:6px">${s.keys.map((k) => `<kbd>${esc(k)}</kbd>`).join('')}</span><button class="btn sm" data-change="${s.id}">Change</button><button class="sw" role="switch" aria-checked="${s.on}" data-sc="${s.id}" aria-label="${esc(s.name)}"></button></div>`;
    return `<div class="page">
    <div class="pagehead"><div><h1>Keys</h1><p>Do things without leaving your game. Hover a line to see it on the keyboard.</p></div>
      <div class="row"><button class="btn" id="try">${ic('keys')}Try a shortcut</button></div></div>
    <div id="sentinel" style="height:1px;margin-bottom:-29px"></div>
    <section class="card kbwrap" id="kbwrap" aria-hidden="true"><div class="kb">${KB.map((r) => `<div class="kr">${r.map((x) => { const [n, c] = x.split('|'); return `<span class="k ${c || ''}" data-k="${n}">${n}</span>`; }).join('')}</div>`).join('')}</div><p class="small mu" style="text-align:center" id="what">Hover a shortcut below</p></section>
    <section class="card rv"><h2>Anywhere, even over your game</h2><div>${d.global.map(row).join('')}</div></section>
    <section class="card rv"><h2>Inside Gamer Buddy</h2><div>${d.local.map(row).join('')}</div></section>
  </div>`;
  },
  mount(d) {
    const light = (keys) => $$('.k').forEach((k) => k.classList.toggle('lit', keys.includes(k.dataset.k)));
    $$('.sc').forEach((r) => {
      const enter = () => { light(r.dataset.keys.split(' ').flatMap(lightName)); $('#what').textContent = r.dataset.name; };
      const leave = () => { light([]); $('#what').textContent = 'Hover a shortcut below'; };
      r.addEventListener('pointerenter', enter);
      r.addEventListener('focusin', enter);
      r.addEventListener('pointerleave', leave);
      r.addEventListener('focusout', leave);
    });
    $$('[data-sc]').forEach((b) => b.addEventListener('flip', async (e) => { b.closest('.sc').classList.toggle('off', !e.detail); await call('shortcut', { key: b.dataset.sc, on: e.detail }); render(true); }));
    $$('[data-change]').forEach((b) => (b.onclick = () => {
      const row = [...d.global, ...d.local].find((x) => x.id === b.dataset.change);
      recorder('Press the new keys for "' + row.name + '"', async (keys) => {
        const r = await call('shortcutKeys', { key: row.id, keys });
        if (r?.ok === false) { const note = $('#recnote'); if (note) { note.textContent = r.message; note.style.color = 'var(--warm)'; } return; }
        closeModals();
        render(true);
      });
    }));
    $('#try').onclick = () => recorder('Press any keys');

    // The keyboard stays in view while you scroll, in a smaller size. Its old height is kept so nothing jumps.
    const wrap = $('#kbwrap');
    const stuck = () => {
      const should = $('#sentinel').getBoundingClientRect().top < 84 - 28;
      if (should === wrap.classList.contains('mini')) return;
      const before = wrap.offsetHeight + parseFloat(wrap.style.marginBottom || 0);
      wrap.classList.add('instant');
      wrap.classList.toggle('mini', should);
      wrap.style.marginBottom = '0px';
      $$('.k', wrap).forEach((k) => (k.style.transition = 'none'));
      if (should) wrap.style.marginBottom = Math.max(0, before - wrap.offsetHeight) + 'px';
      requestAnimationFrame(() => $$('.k', wrap).forEach((k) => (k.style.transition = '')));
    };
    addEventListener('scroll', stuck, { passive: true });
    const down = new Set();
    const press = (e) => { if (app.capturing) return; down.add(keyName(e)); light([...down]); };
    const lift = (e) => { down.delete(keyName(e)); light([...down]); };
    const blur = () => { down.clear(); light([]); };
    addEventListener('keydown', press);
    addEventListener('keyup', lift);
    addEventListener('blur', blur);
    app.cleanup.push(() => { removeEventListener('scroll', stuck); removeEventListener('keydown', press); removeEventListener('keyup', lift); removeEventListener('blur', blur); });
  },
};

/* ---------- settings ---------- */
pages.settings = {
  load: () => call('view', { page: 'settings' }),
  html(d) {
    const t = d.toggles;
    const sw = (key, label, text) => `<div class="opt"><div><h3>${label}</h3>${text ? `<p>${text}</p>` : ''}</div><button class="sw" role="switch" aria-checked="${t[key]}" data-t="${key}" aria-label="${label}"></button></div>`;
    const fpsDone = d.fps.ok, cpuDone = d.cpu.ok;
    return `<div class="page">
    <div class="pagehead"><div><h1>Settings</h1><p>Everything has a sensible default. Change only what you care about.</p></div></div>
    <div class="cols">
      <nav class="side" aria-label="Sections">${[['full', 'bolt', 'FPS and sensors'], ['bg', 'shield', 'Background'], ['look', 'sun', 'Appearance'], ['limits', 'temp', 'Safe limits'], ['care', 'heart', 'Breaks'], ['data', 'folder', 'Your data']].map(([id, i, l], n) => `<button type="button" class="${n ? '' : 'on'}" data-to="${id}">${ic(i)}${l}</button>`).join('')}</nav>
      <div class="col" style="gap:20px">
        <section class="card unlock" id="full">
          <div class="head"><div><span class="pill volt">${fpsDone && cpuDone ? 'ALL ON' : '2 STEPS, ONCE'}</span><h2 style="margin-top:10px">${fpsDone && cpuDone ? 'FPS and processor temperature are on' : 'Turn on FPS and processor temperature'}</h2><p class="mu">${app.shell.elevated ? 'Gamer Buddy has the administrator rights Windows asks for.' : 'Windows keeps both behind a permission. Do it once and never again.'}</p></div>${buddy(fpsDone && cpuDone ? 'cheering' : 'watching', 90)}</div>
          <div class="stepx"><span class="n ${fpsDone ? 'done' : ''}">${fpsDone ? ic('check') : '1'}</span><div><h3>Allow Gamer Buddy to count frames</h3><p class="small mu">${fpsDone ? 'Frame counting is allowed.' : d.fps.blocked ? 'Windows refused it even with administrator rights. A security program on this PC may be blocking it.' : d.fps.pending ? 'Allowed. Sign out of Windows once (or restart the PC) and FPS starts working.' : 'One Windows question, then sign out once. Fixes FPS.'}</p></div>${fpsDone ? '<span class="pill good">Done</span>' : d.fps.blocked ? '<span class="pill warm">Blocked</span>' : d.fps.pending ? '<span class="pill warm">Sign out once</span>' : '<button class="btn volt sm" id="allow">Allow</button>'}</div>
          <div class="stepx"><span class="n ${cpuDone ? 'done' : ''}">${cpuDone ? ic('check') : '2'}</span><div><h3>Install the free sensor driver</h3><p class="small mu">${cpuDone ? 'Processor temperature is being read.' : app.shell.elevated ? 'PawnIO, from its own site. Restart Gamer Buddy after installing it.' : 'PawnIO, from its own site. Processor temperature also needs Gamer Buddy to run as administrator.'}</p></div>${cpuDone ? '<span class="pill good">Done</span>' : `<span class="row"><button class="btn sm" id="driver">Get driver</button>${d.cpu.elevated ? '' : '<button class="btn sm" id="elevate">Run as administrator</button>'}</span>`}</div>
          <div class="meter"><i style="width:${(fpsDone ? 50 : d.fps.pending ? 25 : 0) + (cpuDone ? 50 : 0)}%;background:var(--volt)"></i></div>
        </section>
        <section class="card" id="bg"><h2>Background</h2>
          ${sw('background', 'Keep running when I close the window', 'Only Quit in the tray menu stops it.')}
          ${sw('startWithWindows', 'Start with Windows', 'Quietly, in the tray.')}
          ${sw('idleWatch', 'Watch while I am away', 'Reports programs that waste your PC.')}
          ${sw('autoAdd', 'Add new games by itself', 'Checks your launchers when you open the Library.')}
          ${sw('eco', 'Eco while gaming', 'No animations and fewer readings while a game runs.')}
          ${d.ignored.length ? `<div class="opt"><div><h3>Ignored programs</h3><p>${esc(d.ignored.join(', '))}</p></div><button class="btn sm" id="clearignored">Clear</button></div>` : ''}
        </section>
        <section class="card" id="look"><h2>Appearance</h2>
          <div class="opt"><div><h3>Theme</h3></div><div class="chips" data-pick id="theme">${[['dark', 'Dark'], ['light', 'Light'], ['system', 'Follow Windows']].map(([v, l]) => `<button class="chip ${d.theme === v ? 'on' : ''}" data-v="${v}">${l}</button>`).join('')}</div></div>
          ${sw('motion', 'Motion', 'Follows Windows "reduce motion" too.')}
        </section>
        <section class="card" id="limits"><div class="head"><h2>Safe limits</h2><button class="btn sm" id="auto">Set from my parts</button></div>
          ${d.limits.map((l) => `<div class="opt"><h3 style="width:150px">${l.name}</h3><input type="range" min="${l.min}" max="${l.max}" value="${l.value}" data-limit="${l.id}" data-unit="${l.unit}" aria-label="${l.name} limit"><b style="width:52px">${l.value}${l.unit}</b></div>`).join('')}
          ${sw('alertSound', 'Alert sound', 'A short sound with heat alerts.')}
        </section>
        <section class="card" id="care"><h2>Breaks</h2>
          ${d.reminders.map((r, i) => `<div class="opt"><div><h3>${esc(r.name)}</h3><p>Every ${r.minutes} minutes of play</p></div><div class="row">${i ? '' : '<button class="btn sm" id="preview">Preview</button>'}<button class="sw" role="switch" aria-checked="${r.on}" data-rem="${esc(r.name)}" aria-label="${esc(r.name)}"></button></div></div>`).join('')}
        </section>
        <section class="card" id="data"><h2>Your data</h2><p class="mu">On this PC only. No account, no tracking. Adding a game sends its name to Steam's public store to find its art.</p>
          <div class="row wrap"><button class="btn" id="backup">${ic('download')}Back up</button><button class="btn" id="restore">${ic('up')}Restore</button><button class="btn" id="folder">${ic('folder')}Open folder</button><button class="btn" id="wipe" style="color:var(--hot)">Delete history</button></div>
          ${sw('updates', 'Check for updates', 'Asks GitHub once a day whether there is a newer version.')}
          <div class="row between wrap"><p class="small mu">Gamer Buddy v${esc(d.version)}</p><button class="btn sm" id="checkupdate">Check now</button></div>
        </section>
      </div>
    </div>
  </div>`;
  },
  mount(d) {
    $$('[data-to]').forEach((b) => (b.onclick = () => { $$('[data-to]').forEach((o) => o.classList.toggle('on', o === b)); $('#' + b.dataset.to).scrollIntoView(); }));
    $$('[data-t]').forEach((b) => b.addEventListener('flip', async (e) => { await call('toggle', { key: b.dataset.t, on: e.detail }); if (b.dataset.t === 'motion') render(true); }));
    $('#theme').addEventListener('pick', async (e) => { await call('theme', { mode: e.detail }); render(true); });
    $$('[data-limit]').forEach((r) => { r.oninput = () => (r.nextElementSibling.textContent = r.value + r.dataset.unit); r.onchange = () => call('limit', { part: r.dataset.limit, value: +r.value }); });
    $('#auto').onclick = async () => { await call('limitsAuto'); render(true); toast({ title: 'Limits set', text: 'Suggested from your parts. Check them against the maker\'s figures.' }); };
    $$('[data-rem]').forEach((b) => b.addEventListener('flip', (e) => call('reminder', { name: b.dataset.rem, on: e.detail })));
    $('#preview')?.addEventListener('click', () => call('previewReminder'));
    $('#clearignored')?.addEventListener('click', async () => { await call('clearIgnored'); render(true); });
    $('#allow')?.addEventListener('click', async () => { if (await act('allowFps')) { toast({ mood: 'cheering', title: 'Allowed', text: 'Sign out of Windows once and FPS starts working.' }); render(true); } });
    $('#driver')?.addEventListener('click', () => call('getDriver'));
    $('#elevate')?.addEventListener('click', () => confirmBox('Restart as administrator?', 'Windows asks you to confirm.', 'Restart', () => call('restartElevated')));
    $('#backup').onclick = async () => { if (await act('backup')) toast({ mood: 'cheering', title: 'Backup saved', text: 'Keep it somewhere safe.' }); };
    $('#restore').onclick = () => confirmBox('Restore a backup?', 'Everything now in Gamer Buddy is replaced by the backup and the app restarts. Back up first if you want to keep today\'s data.', 'Pick the file', () => act('restore'), true);
    $('#folder').onclick = () => call('openFolder');
    $('#checkupdate').onclick = async () => { const r = await call('checkUpdate'); if (r) toast({ title: 'Updates', text: r.message }); };
    $('#wipe').onclick = () => confirmBox('Delete all history?', 'Every session, graph, alert and idle report is deleted. Your games and profile stay. This cannot be undone.', 'Delete', async () => { await call('deleteHistory'); render(true); }, true);
  },
};

/* ---------- profile ---------- */
function profileDialog(d) {
  modal(`<h2>Edit profile</h2>
    <label class="small mu">Name<input class="field" id="pn" maxlength="40" value="${esc(d.name)}"></label>
    <label class="small mu">About you<input class="field" id="pb" maxlength="160" value="${esc(d.bio)}"></label>
    <span class="eyebrow">Your buddy</span>
    <div class="chips" data-pick id="pg"><button class="chip ${d.gender === 'Male' ? 'on' : ''}" data-v="Male">Volt · for him</button><button class="chip ${d.gender === 'Male' ? '' : 'on'}" data-v="Female">Nova · for her</button></div>
    <div class="row" style="justify-content:flex-end"><button class="btn" data-close>Cancel</button><button class="btn volt" data-ok>Save</button></div>`,
  (m) => ($('[data-ok]', m).onclick = async () => {
    const args = { name: $('#pn', m).value, bio: $('#pb', m).value, gender: $('#pg .chip.on', m).dataset.v };
    if (await act('profile', args)) { closeModals(true); render(true); }
  }), { label: 'Edit profile' });
}
function detailDialog(d, index) {
  const x = d.extras[index] || { label: '', value: '' };
  modal(`<h2>${index < 0 ? 'Add a detail' : 'Edit detail'}</h2>
    <label class="small mu">Label<input class="field" id="dl" maxlength="30" value="${esc(x.label)}" placeholder="Controller, Main game…"></label>
    <label class="small mu">Value<input class="field" id="dv" maxlength="80" value="${esc(x.value)}"></label>
    <div class="row" style="justify-content:flex-end">${index < 0 ? '' : '<button class="btn" data-remove style="color:var(--hot);margin-right:auto">Delete</button>'}<button class="btn" data-close>Cancel</button><button class="btn volt" data-ok>Save</button></div>`,
  (m) => {
    $('[data-ok]', m).onclick = async () => { if (await act('extra', { index, label: $('#dl', m).value, value: $('#dv', m).value })) { closeModals(true); render(true); } };
    $('[data-remove]', m)?.addEventListener('click', async () => { await call('extra', { index, remove: true }); closeModals(true); render(true); });
  }, { label: 'Profile detail', width: 480 });
}

pages.profile = {
  bleed: true,
  load: () => call('view', { page: 'profile' }),
  html(d) {
    const stat = (label, value) => `<div class="card stat s3 lift"><span class="eyebrow">${label}</span><div class="num">${value}</div></div>`;
    return `
  <section class="hero cover">
    <img class="art" src="${esc(d.cover || 'img/banner-default.svg')}" alt="">
    <div class="tools"><button class="iconbtn" data-menu="cm" aria-label="Cover options" style="background:rgba(8,10,16,.6);color:#fff">${ic('dots')}</button>
      <div class="menu" id="cm" style="right:0;top:52px"><button data-pic="cover">${ic('up')}Upload a cover</button><button data-unpic="cover">${ic('reset')}Back to Gamer Buddy cover</button></div></div>
  </section>
  <div class="who">
    <div class="avatar">${d.avatar ? `<img class="photo" src="${esc(d.avatar)}" alt="Your photo">` : buddy('cheering', 140, 'Your buddy')}</div>
    <div style="flex:1;min-width:300px;padding-bottom:8px"><h1>${esc(d.name)}</h1><p class="mu">${esc(d.bio || 'Add a short line about you with Edit profile.')}</p><div class="row wrap" style="margin-top:10px"><span class="pill volt">Level ${d.level}</span><span class="pill">With Gamer Buddy since ${esc(d.since)}</span><span class="pill cyan">PC player</span></div></div>
    <div class="row" style="padding-bottom:12px">${d.avatar ? '<button class="btn" data-unpic="photo">Use my buddy</button>' : ''}<button class="btn" data-pic="photo">Change photo</button><button class="btn volt" id="editprofile">Edit profile</button></div>
  </div>
  <div class="page" style="padding-top:28px">
    <div class="grid">
      ${stat('Hours played', `<span data-count="${d.hours}">0</span>`)}
      ${stat('Games', `<span data-count="${d.games}">0</span>`)}
      ${stat('Best streak', `<span data-count="${d.streak}">0</span><small>${d.streak === 1 ? 'day' : 'days'}</small>`)}
      ${stat('Breaks taken', d.breaks === null ? '–' : `<span data-count="${d.breaks}">0</span><small>%</small>`)}
      <section class="card s7 rv"><div class="head"><h2>About me</h2><button class="btn sm" id="adddetail">${ic('plus')}Add detail</button></div>
        <div>${d.extras.length ? d.extras.map((x, i) => `<div class="fact"><span class="mu small">${esc(x.label)}</span><b>${esc(x.value)}</b><button class="btn sm" data-detail="${i}">Edit</button></div>`).join('') : '<p class="mu">Add your controller, headset, main game…</p>'}</div>
      </section>
      <section class="card s5 rv" style="--d:.1s"><div class="head"><h2>My rig</h2><a class="btn sm" href="#health">Health</a></div>
        <div>${d.rig.map((r) => `<div class="fact"><span class="mu small">${r.label}</span><b>${esc(r.value)}</b><span class="pill ${r.cls}">${r.pill}</span></div>`).join('')}</div>
      </section>
      <section class="s12"><h2 style="margin-bottom:16px">Badges</h2><div class="grid">${d.badges.map((b, i) => `<div class="card badge-card s3 lift rv ${b.got ? 'got' : ''}" style="--d:${i * 70}ms"><span class="hex">${ic(b.icon)}</span><h3>${b.name}</h3><span class="small mu">${esc(b.text)}</span></div>`).join('')}</div></section>
    </div>
  </div>`;
  },
  mount(d) {
    $('#editprofile').onclick = () => profileDialog(d);
    $('#adddetail').onclick = () => detailDialog(d, -1);
    $$('[data-detail]').forEach((b) => (b.onclick = () => detailDialog(d, +b.dataset.detail)));
    $$('[data-pic]').forEach((b) => (b.onclick = async () => { if (await act('picture', { kind: b.dataset.pic })) render(true); }));
    $$('[data-unpic]').forEach((b) => (b.onclick = async () => { await call('picture', { kind: b.dataset.unpic, remove: true }); render(true); }));
  },
};

/* ---------- first run and "find my games" ---------- */
function welcomeFlow(start) {
  return {
    load: async () => ({ name: app.shell.welcome ? '' : app.shell.name }),
    html(d) {
      const first = start === 1;
      return `<div class="full">
    <img class="bg" src="img/banner-default.svg" alt="">
    <div class="dots" aria-hidden="true"><i class="${first ? 'on' : ''}"></i><i class="${first ? '' : 'on'}"></i><i></i></div>
    <div class="wstep" id="s1" ${first ? '' : 'hidden'}>
      ${buddy('cheering', 150)}
      <h1 style="font-size:58px">Hey, I'm your gamer buddy.</h1>
      <p class="mu" style="font-size:18px">One name, one click, and I move your games in for you.</p>
      <input class="field" id="wname" maxlength="40" style="width:340px;height:58px;font-size:20px;text-align:center" value="${esc(d.name)}" placeholder="Your name" aria-label="Your name">
      <div class="chips" data-pick id="wg"><button class="chip ${app.shell.buddy.male || app.shell.welcome ? 'on' : ''}" data-v="Male">Boy buddy</button><button class="chip ${app.shell.buddy.male || app.shell.welcome ? '' : 'on'}" data-v="Female">Girl buddy</button></div>
      <button class="play" id="letsgo">${PLAY}LET'S GO</button>
    </div>
    <div class="wstep" id="s2" ${first ? 'hidden' : ''}>
      <h1 id="stitle">Looking for your games…</h1>
      <p class="mu" id="where">Steam, Epic, GOG, Ubisoft Connect, the EA app, Xbox and your game folders</p>
      <div class="wbar busy" id="bar"><i style="width:100%;height:100%;display:block"></i></div>
      <div class="found" id="found"></div>
      <button class="play" id="add" hidden>${PLAY}<span id="addn"></span></button>
      <a class="btn" href="#library" id="later">${app.shell.welcome ? 'Skip' : 'Back to the library'}</a>
      <p class="small mu">Click a game to leave it out. Hours come along where the launcher keeps them.</p>
    </div>
    <div class="wstep" id="s3" hidden>
      ${buddy('cheering', 150)}
      <h1>You're all set.</h1>
      <p class="mu" style="font-size:18px;max-width:520px">One last thing for FPS: Windows asks once, then you sign out once.</p>
      <div class="row"><a class="btn" href="#home">Maybe later</a><button class="btn volt" id="wallow">${ic('bolt')}Allow and open Gamer Buddy</button></div>
    </div>
  </div>`;
    },
    mount() {
      app.busy = true; // a background update must not restart the steps
      const step = (n) => {
        ['s1', 's2', 's3'].forEach((id, i) => ($('#' + id).hidden = i !== n - 1));
        $$('.dots i').forEach((x, i) => x.classList.toggle('on', i === n - 1));
        if (n === 2) scan();
      };
      const scan = async () => {
        const r = await call('scanPreview');
        if (!r || !$('#found')) return;
        $('#bar').hidden = true;
        $('#stitle').textContent = r.games.length ? `Found ${r.games.length} game${r.games.length === 1 ? '' : 's'}` : 'Nothing new to add';
        $('#where').textContent = r.games.length ? 'These are not in your library yet.' : r.total ? 'Every game I found is already in your library.' : 'No installed games in the usual places. You can add one by hand from the Library.';
        $('#found').innerHTML = r.games.map((g, i) => `<button type="button" class="pick" aria-pressed="true" data-key="${i}"><span class="tick">${ic('check')}</span><span class="poster noart" style="display:block"><img src="img/${i % 2 ? 'banner-alt' : 'banner-default'}.svg" alt=""><span class="t" style="font-size:18px">${esc(g.name)}</span></span><span class="small mu" style="display:block;margin-top:8px">${esc(g.source)}${g.hours ? ' · ' + g.hours + ' h' : ''}</span></button>`).join('');
        const label = () => { const n = $$('.pick:not(.skip)').length; $('#add').hidden = !n; $('#addn').textContent = `ADD ${n} GAME${n === 1 ? '' : 'S'}`; };
        $$('.pick').forEach((p, i) => {
          later(() => p.classList.add('in'), still() ? 0 : 100 + i * 90);
          p.onclick = () => { p.classList.toggle('skip'); p.setAttribute('aria-pressed', !p.classList.contains('skip')); label(); };
        });
        label();
        $('#add').onclick = async () => {
          const keys = $$('.pick:not(.skip)').map((p) => r.games[+p.dataset.key].key);
          const done = await call('addFound', { keys });
          if (!done) return;
          if (app.setup && !app.shell.elevated) step(3);
          else if (app.setup) { app.setup = false; go('home'); }
          else { toast({ mood: 'cheering', title: `${done.added} game${done.added === 1 ? '' : 's'} added`, text: 'Covers and details arrive in a few seconds.' }); go('library'); }
        };
      };
      $('#letsgo').onclick = async () => {
        const wasNew = app.shell.welcome;
        if (!(await act('welcome', { name: $('#wname').value, gender: $('#wg .chip.on').dataset.v }))) return;
        app.setup = true;
        await loadShell();
        if (wasNew) history.replaceState(null, '', '#welcome');
        step(2);
      };
      $('#wname').addEventListener('keydown', (e) => { if (e.key === 'Enter') $('#letsgo').click(); });
      $('#later').addEventListener('click', (e) => { if (!app.setup) return; e.preventDefault(); if (app.shell.elevated) { app.setup = false; go('home'); } else step(3); });
      $('#wallow').onclick = async () => { if (await act('allowFps')) toast({ mood: 'cheering', title: 'Allowed', text: 'Sign out of Windows once and FPS starts working.' }); app.setup = false; go('home'); };
      if (start === 2) { app.setup = false; scan(); }
    },
  };
}
pages.welcome = welcomeFlow(1);
pages.scan = welcomeFlow(2);

render();
