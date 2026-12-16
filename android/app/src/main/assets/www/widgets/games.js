import { D, ago, gpusOf, h, haptic, r1, t } from '../main.js';
import { W } from '../registry.js';
import { gameInitials } from './steam-library.js';

// ---------------------------------------------------------------- games (live FPS and play time, pushed by the collector)
// The companion collector is PhoneBox Games Tab by lucasaz (https://github.com/lucasaz/phonebox-games-tab, MIT):
// it counts frames through Windows ETW, works out which game is in front (Steam, Xbox/Game Pass, Epic, GOG or a
// plain program) and pushes "game" (every second while playing), "playing" and "gamestats" to /api/push. This
// widget only draws what it pushes, next to the computer's own hardware numbers from the agent state. Without the
// collector it says so instead of staying empty, like the push value widget.

// Durations in seconds, as the add-on's widget showed them ("6 min", "1 h 05 min", a 0:31 session timer).
const hm = (s) => {
  s = Math.max(0, Math.round(Number(s) || 0));
  const h = Math.floor(s / 3600), m = Math.floor(s / 60) % 60;
  return h ? `${h} h ${m < 10 ? '0' : ''}${m} min` : `${m} min`;
};
const hms = (s) => {
  s = Math.max(0, Math.floor(Number(s) || 0));
  const h = Math.floor(s / 3600), m = Math.floor(s / 60) % 60, x = s % 60;
  return `${h ? h + ':' : ''}${h && m < 10 ? '0' : ''}${m}:${x < 10 ? '0' : ''}${x}`;
};
const nf1 = { format: (v) => { const n = Number(v) || 0; return Number.isInteger(n) ? String(n) : n.toFixed(1); } };

// The fields of one pushed game, read defensively: an unknown or older collector must degrade, not throw.
const num = (v) => (typeof v === 'number' && Number.isFinite(v) ? v : null);
const cleanGame = (g) => (g && typeof g === 'object' ? {
  // an exe-derived fallback name keeps its build suffix ("FortniteClient-Win64-Shipping"): show the game, not the binary
  id: g.id ?? null, name: String(g.n || '').replace(/-(Win64|Win32)-Shipping$/i, '').replace(/-Shipping$/i, '').replace(/-Win64$/i, ''), exe: String(g.exe || ''), store: String(g.store || ''),
  appid: g.appid ?? null, img: typeof g.img === 'string' ? g.img : '', icon: typeof g.icon === 'string' ? g.icon : '',
  start: num(g.start), steamMin: num(g.steamMin),
} : null);
const cleanLive = (d) => ({
  fps: num(d?.fps), ft: num(d?.ft), low1: num(d?.low1), low01: num(d?.low01), avg: num(d?.avg),
  max: num(d?.max), min: num(d?.min), api: typeof d?.api === 'string' ? d.api : '',
  hist: Array.isArray(d?.hist) ? d.hist.filter((v) => typeof v === 'number' && Number.isFinite(v)) : [],
  cpu: num(d?.cpu), ram: num(d?.ram), gpu: num(d?.gpu),
});
const cleanSession = (s) => (s && typeof s === 'object' ? {
  n: String(s.n || ''), start: num(s.start), sec: num(s.sec) || 0,
  avg: num(s.avg), low1: num(s.low1), img: typeof s.img === 'string' ? s.img : '',
  icon: typeof s.icon === 'string' ? s.icon : '',
} : null);

/** A pushed image may be loaded only when it is local (collector icon) or an HTTPS cover from Steam/Microsoft:
 *  a pushed URL from anywhere else would make the phone fetch an undisclosed third party. */
const imgOk = (src) => {
  if (typeof src !== 'string' || !src) return false;
  if (src.startsWith('data:image/')) return true;
  try {
    const u = new URL(src);
    return u.protocol === 'https:' && (/(^|\.)steamstatic\.com$/.test(u.hostname) || /(^|\.)s-microsoft\.com$/.test(u.hostname) || /(^|\.)unrealengine\.com$/.test(u.hostname) || /(^|\.)epicgames\.com$/.test(u.hostname));
  } catch (_) { return false; }
};
/** The one image to load for a game: an approved cover when covers are on, else the pushed local icon only. */
const pickImg = (game, coversOn) => {
  const icon = imgOk(game.icon) && (coversOn || game.icon.startsWith('data:image/')) ? game.icon : '';
  return coversOn && imgOk(game.img) ? game.img : icon;
};

function coverEl(game, coversOn) {
  const wrap = h('div', 'gm-cover', h('span', 'gm-initials', gameInitials(game.name)));
  const src = pickImg(game, coversOn);
  if (src) {
    const img = h('img', 'gm-art');
    img.alt = '';
    img.decoding = 'async';
    img.loading = 'lazy';
    img.addEventListener('load', () => wrap.classList.add('has-art'), { once: true });
    img.addEventListener('error', () => img.remove(), { once: true });
    img.src = src;
    wrap.append(img);
  }
  return wrap;
}

const fpsClass = (v) => v == null ? '' : v >= 60 ? 'good' : v >= 30 ? 'mid' : 'bad';

/** The 2-minute FPS chart: filled area, average and max dashed. Only redrawn when the history changes. */
function drawChart(cv, hist, avg, max) {
  const dpr = Math.min(2, window.devicePixelRatio || 1);
  const w = cv.clientWidth, hgt = cv.clientHeight;
  if (!w || !hgt) return;
  if (cv.width !== Math.round(w * dpr) || cv.height !== Math.round(hgt * dpr)) { cv.width = Math.round(w * dpr); cv.height = Math.round(hgt * dpr); }
  const g = cv.getContext('2d');
  g.setTransform(dpr, 0, 0, dpr, 0, 0);
  g.clearRect(0, 0, w, hgt);
  const top = Math.max(max || 0, avg || 0, ...hist);
  const ceil = [30, 60, 120, 144, 240, 360, 480, 720, 1000].find((v) => v >= top * 1.15) || Math.ceil(top * 1.2);
  const yOf = (v) => hgt - 4 - Math.min(v, ceil) / ceil * (hgt - 12);
  const accent = getComputedStyle(cv).getPropertyValue('--accent').trim() || '#60a5fa';
  // --accent is rgb(...) on the panel: appending a hex alpha would be an invalid color and throw
  const withAlpha = (a, hexSuffix, numAlpha) => {
    if (/^#[0-9a-f]{6}$/i.test(a)) return a + hexSuffix;
    const m = a.match(/(\d+)[^\d]+(\d+)[^\d]+(\d+)/);
    return m ? `rgba(${m[1]},${m[2]},${m[3]},${numAlpha})` : a;
  };
  const n = Math.max(2, hist.length);
  const x0 = w - Math.min(w, n * 3) + 8;   // the window is the pushed samples: a young session fills from the left edge of its own window
  const grad = g.createLinearGradient(0, 0, 0, hgt);
  grad.addColorStop(0, withAlpha(accent, '55', 0.33));
  grad.addColorStop(1, withAlpha(accent, '08', 0.03));
  g.beginPath();
  hist.forEach((v, i) => {
    const x = x0 + (w - x0 - 8) * (i / (n - 1));
    i ? g.lineTo(x, yOf(v)) : g.moveTo(x, yOf(v));
  });
  g.strokeStyle = accent;
  g.lineWidth = 1.6;
  g.stroke();
  if (hist.length) {
    g.lineTo(w - 8, hgt);
    g.lineTo(x0, hgt);
    g.closePath();
    g.fillStyle = grad;
    g.fill();
  }
  const dash = (v, color) => {
    if (v == null || !hist.length) return;
    g.beginPath();
    g.setLineDash([4, 4]);
    g.strokeStyle = color;
    g.lineWidth = 1;
    g.moveTo(0, yOf(v));
    g.lineTo(w, yOf(v));
    g.stroke();
    g.setLineDash([]);
  };
  dash(max, '#f87171');
  dash(avg, '#4ade80');
}

export const gamesWidgetForTest = { cleanGame, cleanLive, cleanSession, fpsClass };

W.games = {
  needs: ['push', 'state', 'tick'],
  create(box, { o }) {
    const coversOn = o.covers === true;   // opt-in: a cover address carries the Steam app id (PRIVACY.md)
    const chartOn = o.chart !== false;
    const hardwareOn = o.hardware !== false;
    const lowsOn = o.lows !== false;
    const totalsOn = o.totals !== false;
    const pickerOn = o.picker !== false;
    let period = o.period === 'total' ? 'total' : 'week';
    let tab = 'session';            // narrow containers only: session / totals / pc
    let pinnedId = null;            // the background game the picker opened, if any
    let openGame = null;            // the totals row whose sessions are shown
    let seenT = null, seenAt = 0;   // when this device first saw the current payload (the PC clock may differ)
    let lastKey = '';

    const root = h('div', 'gm-root');
    box.append(h('div', 'w-title', o.title || t('w.games.title')), root);

    const payload = () => {
      const item = Object.prototype.hasOwnProperty.call(D.push, 'game') ? D.push.game : null;
      const d = item?.data;
      return d && typeof d === 'object' ? d : null;
    };
    const statsPayload = () => {
      const item = Object.prototype.hasOwnProperty.call(D.push, 'gamestats') ? D.push.gamestats : null;
      const d = item?.data;
      return d && typeof d === 'object' ? d : null;
    };

    const meter = (label, value, max, text, color) => {
      const row = h('div', 'gm-meter', h('span', 'gm-meter-label', label), h('span', 'gm-meter-value', text ?? '—'));
      const track = h('div', 'track', h('i'));
      track.querySelector('i').style.width = `${Math.max(0, Math.min(100, (Number(value) || 0) / (Number(max) || 1) * 100))}%`;
      if (color) track.style.setProperty('--c', color);
      row.append(track);
      return row;
    };

    const sysCol = (live) => {
      const col = h('div', 'gm-col gm-sys');
      const pc = D.state?.pc;
      const gpu = pc?.gpu || gpusOf(D.state)[0] || null;
      const gcol = h('div', 'gm-sys-group');
      gcol.append(h('div', 'gm-lbl', `GPU${gpu?.name ? ' · ' + gpu.name.replace(/NVIDIA |GeForce |Laptop GPU/g, '').trim() : ''}`));
      gcol.append(meter(t('w.games.load'), gpu?.util, 100, gpu?.util != null ? `${Math.round(gpu.util)}%` : null));
      gcol.append(meter(t('w.games.temp'), gpu?.temp, gpu?.tempMax || 95, gpu?.temp != null ? `${Math.round(gpu.temp)} °C` : null,
        gpu?.temp >= 85 ? '#f87171' : gpu?.temp >= 75 ? '#fbbf24' : '#4ade80'));
      gcol.append(meter('VRAM', gpu?.vramUsed, gpu?.vramTotal || 1, gpu?.vramUsed != null ? `${nf1.format(gpu.vramUsed)}/${gpu.vramTotal ? Math.round(gpu.vramTotal) : '?'} GB` : null));
      if (live?.gpu != null) gcol.append(meter(t('w.games.game'), live.gpu, 100, `${Math.round(live.gpu)}%`));
      if (gpu?.power != null) gcol.append(meter(t('w.games.power'), gpu.power, gpu.powerLimit || 130, `${Math.round(gpu.power)} W`));
      col.append(gcol);
      const ccol = h('div', 'gm-sys-group');
      ccol.append(h('div', 'gm-lbl', t('w.games.cpuMem')));
      ccol.append(meter('CPU', pc?.cpu, 100, pc?.cpu != null ? `${Math.round(pc.cpu)}%` : null));
      if (live?.cpu != null) ccol.append(meter(t('w.games.game'), live.cpu, 100, `${Math.round(live.cpu)}%`));
      ccol.append(meter('RAM', pc?.ramUsedGb, pc?.ramTotalGb || 1, pc ? `${nf1.format(pc.ramUsedGb)}/${Math.round(pc.ramTotalGb)} GB` : null));
      if (live?.ram) ccol.append(meter(t('w.games.game'), live.ram, pc?.ramTotalGb || 16, `${nf1.format(live.ram)} GB`));
      col.append(ccol);
      return col;
    };

    const kpi = (value, label, cls) => h('div', 'gm-kpi', h('div', 'gm-kpi-value' + (cls ? ' ' + cls : ''), value ?? '—'), h('div', 'gm-kpi-label', label));

    const totalsFor = (d, currentName) => {
      const st = statsPayload();
      const p = st?.[period === 'total' ? 'total' : 'week'];
      if (p && Array.isArray(p.games)) {
        const cur = st.cur && currentName && st.cur.n === currentName ? (st.cur.sec || 0) : 0;
        return { sec: (p.sec || 0), since: p.since, games: p.games, others: p.others, live: cur, fromStats: true };
      }
      // an older collector without gamestats: rebuild the week from the game push alone
      const recent = Array.isArray(d?.recent) ? d.recent.map(cleanSession).filter(Boolean) : [];
      const byName = new Map();
      for (const s of recent) {
        const cur = byName.get(s.n) || { n: s.n, sec: 0, avg: s.avg, last: s.start, img: s.img, icon: s.icon, ss: [] };
        cur.sec += s.sec;
        cur.ss.push([s.start, s.sec, s.avg != null ? Math.round(s.avg) : null]);
        byName.set(s.n, cur);
      }
      if (currentName && d?.sec != null) {
        const cur = byName.get(currentName) || { n: currentName, sec: 0, avg: num(d.avg), last: d.t, img: cleanGame(d.g)?.img || '', icon: '', ss: [] };
        cur.sec += d.sec;
        byName.set(currentName, cur);
      }
      const games = [...byName.values()].sort((a, b) => b.sec - a.sec).slice(0, 5);
      return { sec: games.reduce((a, x) => a + x.sec, 0), since: null, games, others: null, live: 0, fromStats: false };
    };

    const totalsCol = (d, currentName) => {
      const col = h('div', 'gm-col gm-totals');
      const p = totalsFor(d, currentName);
      const head = h('div', 'gm-totals-head');
      for (const [value, label] of [['week', t('w.games.week')], ['total', t('w.games.total')]]) {
        const b = h('button', 'gm-chip' + (period === value ? ' on' : ''), label);
        b.type = 'button';
        b.dataset.fk = 'period:' + value;
        b.setAttribute('aria-pressed', String(period === value));
        b.addEventListener('click', (e) => { e.stopPropagation(); period = value; openGame = null; lastKey = ''; paint(); });
        head.append(b);
      }
      col.append(head);
      if (openGame) {
        const g = p.games.find((x) => x.n === openGame);
        const back = h('button', 'gm-back', '‹ ' + (g?.n || openGame));
        back.type = 'button';
        back.dataset.fk = 'back';
        back.addEventListener('click', (e) => { e.stopPropagation(); openGame = null; lastKey = ''; paint(); });
        const list = h('div', 'gm-sessions');
        list.append(back);
        if (g) {
          if (g.ssMore > 0) list.append(h('div', 'gm-sub', t('w.games.moreSessions', { n: g.ssMore })));
          for (const s of [...(g.ss || [])].reverse()) {
            const row = h('div', 'gm-session-row',
              h('span', 'gm-session-when', s[0] ? ago(s[0]) : ''),
              h('span', 'gm-session-len', hm(s[1] || 0)),
              h('span', 'gm-session-fps', s[2] != null ? `${Math.round(s[2])} fps` : ''));
            list.append(row);
          }
          if (!(g.ss || []).length) list.append(h('div', 'gm-sub', t('w.games.noSessions')));
        }
        col.append(list);
        return col;
      }
      const rows = h('div', 'gm-trows');
      const top = Math.max(1, ...p.games.map((x) => x.sec));
      for (const g of p.games.slice(0, 5)) {
        const sec = g.sec + (g.n === currentName && p.fromStats ? p.live : 0);
        const row = h('button', 'gm-trow');
        row.type = 'button';
        row.dataset.fk = 'game:' + g.n;
        const thumb = h('span', 'gm-thumb', h('span', 'gm-initials', gameInitials(g.n)));
        const src = pickImg(g, coversOn);
        if (src) {
          const img = h('img', 'gm-art');
          img.alt = '';
          img.decoding = 'async';
          img.loading = 'lazy';
          img.addEventListener('error', () => img.remove(), { once: true });
          img.src = src;
          thumb.append(img);
        }
        const bar = h('i');
        bar.style.width = `${Math.min(100, sec / top * 100)}%`;
        row.append(thumb,
          h('span', 'gm-trow-main', h('span', 'gm-trow-name', g.n), h('span', 'gm-trow-bar', bar)),
          h('span', 'gm-trow-meta', h('span', 'gm-trow-time', hm(sec)), h('span', 'gm-trow-avg', g.avg != null ? `${Math.round(g.avg)} fps` : '')));
        row.addEventListener('click', (e) => { e.stopPropagation(); openGame = g.n; lastKey = ''; paint(); });
        rows.append(row);
      }
      col.append(rows);
      if (p.others && (p.others.count > 0 || p.others.sec > 0)) {
        col.append(h('div', 'gm-sub', t('w.games.others', { count: p.others.count, time: hm(p.others.sec || 0) })));
      }
      if (p.since) col.append(h('div', 'gm-sub', t('w.games.since', { date: ago(p.since) })));
      return col;
    };

    const picker = (games, displayedId) => {
      const bar = h('div', 'gm-picker');
      for (const item of games) {
        const g = item.g;
        const b = h('button', 'gm-game-chip' + (String(g.id) === String(displayedId) ? ' on' : ''), `${g.name} · ${Math.round(item.live.fps || 0)} fps`);
        b.type = 'button';
        b.dataset.fk = 'chip:' + g.id;
        b.setAttribute('aria-pressed', String(String(g.id) === String(displayedId)));
        b.addEventListener('click', (e) => {
          e.stopPropagation();
          haptic();
          pinnedId = String(g.id) === String(displayedId) ? null : String(g.id);
          lastKey = '';
          paint();
        });
        bar.append(b);
      }
      bar.hidden = !pickerOn || games.length < 2;
      return bar;
    };

    const paint = () => {
      const d = payload();
      const st = statsPayload();
      // staleness is judged before the unchanged-key return: a tick after 15 s of silence must still turn the
      // playing display into the stopped one even though the payload itself never changed
      if (d && d.t !== seenT) { seenT = d.t; seenAt = performance.now(); }
      const stale = !!d?.on && performance.now() - seenAt > 15000;
      const key = JSON.stringify([d, st, D.state?.pc, box.clientWidth, box.clientHeight, pinnedId, period, openGame, tab, stale,
        coversOn, chartOn, hardwareOn, lowsOn, totalsOn, pickerOn]);
      if (key === lastKey) return;
      lastKey = key;
      // the agent sends a fresh pc sample about every second: keep list scroll and focus across the rebuild
      const scrolls = [...root.querySelectorAll('.gm-trows,.gm-sessions,.gm-sys,.gm-body')].map((el) => [el.className, el.scrollTop]);
      const focusKey = document.activeElement && root.contains(document.activeElement) ? document.activeElement.dataset?.fk : null;
      root.replaceChildren();
      if (!d) {
        root.append(h('div', 'gm-note', t('w.games.noCollector')));
        return;
      }
      const frontGame = d.on === true && !stale ? cleanGame(d.g) : null;
      const games = frontGame && frontGame.id != null
        ? [{ g: frontGame, live: cleanLive(d) }, ...(Array.isArray(d.background) ? d.background : [])
            .map((b) => ({ g: cleanGame(b?.g), live: cleanLive(b?.live) })).filter((x) => x.g)]
        : [];
      const pinned = games.find((x) => String(x.g.id) === String(pinnedId));
      if (!pinned) pinnedId = null;
      const bgOnly = games.length > 0 && !pinned && d.sec == null;
      const displayedId = bgOnly ? null : pinned ? String(pinned.g.id) : games.length ? String(games[0].g.id) : null;
      const live = !!(d.on === true && !stale && !bgOnly && games.length);
      const shown = pinned && pinned !== games[0] ? { ...d, g: pinned.g, front: false, fps: pinned.live.fps, ft: pinned.live.ft, low1: pinned.live.low1, low01: pinned.live.low01, avg: pinned.live.avg, max: pinned.live.max, hist: pinned.live.hist, cpu: pinned.live.cpu, ram: pinned.live.ram, gpu: pinned.live.gpu, api: pinned.live.api, sec: null } : d;
      const shownGame = pinned && pinned !== games[0] ? pinned.g : cleanGame(shown.g);   // a pinned game is already cleaned
      const liveData = cleanLive(shown);

      box.classList.toggle('gm-play', live);
      box.classList.toggle('gm-bgonly', bgOnly);
      root.classList.toggle('gm-narrow-tab-totals', !live && tab === 'totals');
      root.append(picker(games, displayedId));

      const body = h('div', 'gm-body');
      if (live && shownGame) {
        const a = h('div', 'gm-col gm-id');
        a.append(coverEl(shownGame, coversOn), h('div', 'gm-name', shownGame.name));
        const tags = h('div', 'gm-tags');
        if (shownGame.store) tags.append(h('span', 'gm-tag', shownGame.store));
        if (liveData.api) tags.append(h('span', 'gm-tag', liveData.api));
        if (!shown.front) tags.append(h('span', 'gm-tag gm-tag-bg', t('w.games.background')));
        a.append(tags);
        if (shown.sec != null) a.append(h('div', 'gm-lbl gm-accent', t('w.games.session')), h('div', 'gm-timer', hms(shown.sec)));
        const s1 = h('div', 'gm-sub'); s1.append(t('w.games.today') + ' '); s1.append(h('b', null, hm(shown.today || 0))); a.append(s1);
        if (shownGame.steamMin != null) {
          const s2 = h('div', 'gm-sub'); s2.append(t('w.games.steam') + ' '); s2.append(h('b', null, hm(shownGame.steamMin * 60 + (shown.sec || 0)))); a.append(s2);
        } else {
          // Epic/Xbox expose no played total the way Steam does: the collector's own all-time for this game is the honest number
          const tot = statsPayload()?.total?.games?.find((x) => x.n === shownGame.name)?.sec;
          if (tot != null) {
            const s2 = h('div', 'gm-sub'); s2.append(t('w.games.total') + ' '); s2.append(h('b', null, hm(tot))); a.append(s2);
          }
        }
        body.append(a);

        const b = h('div', 'gm-col gm-fpscol');
        b.append(h('div', 'gm-lbl', t('w.games.now')));
        const fb = h('div', 'gm-fpsbox');
        fb.append(h('span', 'gm-fps ' + fpsClass(liveData.fps), liveData.fps != null ? Math.round(liveData.fps) : '—'), h('span', 'gm-fps-unit', 'FPS'));
        if (liveData.ft) fb.append(h('span', 'gm-sub gm-ft', `${r1(liveData.ft)} ms`));
        b.append(fb);
        const kpis = h('div', 'gm-kpis');
        if (lowsOn) kpis.append(kpi(liveData.low1 != null ? Math.round(liveData.low1) : null, '1% low', fpsClass(liveData.low1)), kpi(liveData.low01 != null ? Math.round(liveData.low01) : null, t('w.games.low01'), fpsClass(liveData.low01)));
        kpis.append(kpi(liveData.avg != null ? Math.round(liveData.avg) : null, t('w.games.avg'), fpsClass(liveData.avg)), kpi(liveData.max != null ? Math.round(liveData.max) : null, t('w.games.max'), ''));
        b.append(kpis);
        if (chartOn) {
          const chartBox = h('div', 'gm-chart');
          chartBox.append(h('div', 'gm-lbl', t('w.games.chart')), h('canvas', 'gm-canvas'));
          b.append(chartBox);
        }
        body.append(b);
        if (totalsOn) body.append(totalsCol(shown, shown.sec != null ? shownGame.name : null));
        if (hardwareOn) body.append(sysCol(liveData));
        root.append(body);
        const cv = body.querySelector('.gm-canvas');
        if (cv) requestAnimationFrame(() => drawChart(cv, liveData.hist, liveData.avg, liveData.max));
      } else {
        const a = h('div', 'gm-col gm-idle');
        if (stale) a.append(h('div', 'gm-lbl gm-warn', t('w.games.stale')));
        const last = cleanSession(d.last) || (Array.isArray(d.recent) ? d.recent.map(cleanSession).filter(Boolean)[0] : null);
        if (last) {
          const lastGame = { name: last.n, img: last.img, icon: d.last ? (typeof d.lastIcon === 'string' ? d.lastIcon : '') : last.icon };
          a.append(h('div', 'gm-lbl gm-accent', t('w.games.lastSession')), coverEl(lastGame, coversOn), h('div', 'gm-name', last.n));
          const ls = h('div', 'gm-sub'); ls.append(h('b', null, hm(last.sec)), ' · ' + (last.start ? ago(last.start) : '')); a.append(ls);
          if (last.avg) { const la = h('div', 'gm-sub'); la.append(t('w.games.avgFps') + ' '); la.append(h('b', null, `${Math.round(last.avg)} fps`)); if (last.low1) la.append(` · 1% low ${Math.round(last.low1)}`); a.append(la); }
        } else if (!bgOnly) {
          a.append(h('div', 'gm-idle', t('w.games.open')));
        }
        if (typeof d.err === 'string' && d.err) a.append(h('div', 'gm-warn', t('w.games.noFps') + d.err));
        a.append(h('div', 'gm-lbl gm-today-l', t('w.games.todayL')), h('div', 'gm-today', hm(d.today || 0)));
        if (bgOnly) a.append(h('div', 'gm-lbl gm-warn', t('w.games.bgOpen')));
        body.append(a);
        if (totalsOn) body.append(totalsCol(d, null));
        if (hardwareOn) body.append(sysCol(null));
        root.append(body);
      }

      // narrow containers: session / play time / pc tabs, like the add-on's portrait layout
      if ((tab === 'totals' && !totalsOn) || (tab === 'pc' && !hardwareOn)) tab = 'session';
      const tabs = h('div', 'gm-tabs');
      const tabList = [['session', t('w.games.sessionTab')], ...(totalsOn ? [['totals', t('w.games.playTime')]] : []), ...(hardwareOn ? [['pc', t('w.games.pc')]] : [])];
      for (const [value, label] of tabList) {
        const b = h('button', 'gm-tab' + (tab === value ? ' on' : ''));
        b.type = 'button';
        b.dataset.fk = 'tab:' + value;
        b.textContent = label;
        b.setAttribute('aria-pressed', String(tab === value));
        b.addEventListener('click', (e) => { e.stopPropagation(); tab = value; lastKey = ''; paint(); });
        tabs.append(b);
      }
      root.prepend(tabs);
      root.dataset.tab = tab;
      for (const el of root.querySelectorAll('.gm-trows,.gm-sessions,.gm-sys,.gm-body')) {
        const s = scrolls.find(([c]) => c === el.className);
        if (s) el.scrollTop = s[1];
      }
      if (focusKey) root.querySelector(`[data-fk="${CSS.escape(focusKey)}"]`)?.focus({ preventScroll: true });
    };

    paint();
    return {
      update() { paint(); },
      destroy() { lastKey = ''; },
    };
  },
};
