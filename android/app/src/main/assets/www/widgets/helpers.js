import { $, LOCALE, PREVIEW, cfg, h, ringSvg, safeFetch, sizeCanvas, store } from '../main.js';

// ---------------------------------------------------------------- more widgets: helpers
/** The widget's "Hide when ..." option (autoHide) (off by default): a widget with nothing to show hides itself, the way the Discord
 *  bar does, and the page gives its cells to a neighbour (reflowPage; the widget's "Give its space to" picks which one).
 *  The settings preview keeps it in place so the layout can still be arranged. Returns a function: call it with
 *  true when there is nothing to show and with false when there is something. */
export function emptyHider({ o, box, reflow }) {
  const can = o.autoHide === true && !!reflow && !PREVIEW;
  return (empty) => {
    if (!can) return;
    const on = !!empty;
    if (box.hidden === on) return;
    box.hidden = on;
    // later: the first call can come while the widget is being created, before the page knows it is there
    queueMicrotask(reflow);
  };
}

export const inflight = {};
// The old copies cached() handed back because the refresh failed. A widget that shows one returns fresh(d) from its
// every() load, so a panel that started before its network was up retries within a minute instead of showing stale
// prices or rates for the whole interval.
const staleAnswers = new WeakSet();
export const fresh = (data) => !staleAnswers.has(data);
const staleDaily = new Set();
export const dailyFresh = (key) => !staleDaily.has(key);
/** fetch() + JSON with a localStorage cache; returns stale data when offline (fresh() tells it apart). */
export function cached(key, url, maxAgeMs) {
  const c = store.get('nc:' + key, null);
  if (c && Date.now() - c.at < maxAgeMs) return Promise.resolve(c.data);
  if (inflight[key]) return inflight[key];
  const ctl = new AbortController();
  let timer;
  const deadline = new Promise((_, reject) => {
    timer = setTimeout(() => { ctl.abort(); reject(new Error('timeout')); }, 10_000);
  });
  const request = safeFetch(url, { signal: ctl.signal })
    .then((r) => { if (!r.ok) throw new Error('HTTP ' + r.status); return r.json(); });
  inflight[key] = Promise.race([request, deadline])
    .then((data) => { store.set('nc:' + key, { at: Date.now(), data }); return data; })
    .catch((e) => {
      if (!c) throw e;
      if (c.data && typeof c.data === 'object') staleAnswers.add(c.data);
      return c.data;
    })
    .finally(() => { clearTimeout(timer); delete inflight[key]; });
  return inflight[key];
}


// The agent's feed proxy gives the central banks 18 s; the panel waits a little longer, never more than 20 s.
const PROVIDER_WAIT_MS = 20_000;

/** Fetches and caches validated text responses for a bounded interval; stale data is marked for retry. */
export function cachedText(key, url, maxAgeMs, validate = null) {
  const cacheKey = 'nc:' + key;
  const c = store.get(cacheKey, null);
  const cachedData = typeof c?.data?.text === 'string' ? c.data : null;
  if (cachedData && c.url === url && Date.now() - c.at < maxAgeMs) return Promise.resolve(cachedData);
  if (inflight[key]) return inflight[key];
  const ctl = new AbortController();
  let timer;
  const deadline = new Promise((_, reject) => {
    timer = setTimeout(() => { ctl.abort(); reject(new Error('timeout')); }, PROVIDER_WAIT_MS);
  });
  const request = safeFetch(url, { signal: ctl.signal })
    .then((r) => { if (!r.ok) throw new Error('HTTP ' + r.status); return r.text(); })
    .then((text) => {
      if (validate) validate(text);
      return { text };
    });
  inflight[key] = Promise.race([request, deadline])
    .then((data) => { store.set(cacheKey, { at: Date.now(), url, data }); return data; })
    .catch((e) => {
      if (cachedData) { staleAnswers.add(cachedData); return cachedData; }
      throw e;
    })
    .finally(() => { clearTimeout(timer); delete inflight[key]; });
  return inflight[key];
}

/** Fetches a provider history at most once per local calendar day after a successful response. */
export function cachedDaily(key, url, responseType = 'json', validate = null) {
  const now = new Date();
  const day = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
  const cacheKey = 'nc:' + key;
  const c = store.get(cacheKey, null);
  if (c?.day === day && c.data) { staleDaily.delete(key); return Promise.resolve(c.data); }
  if (inflight[key]) return inflight[key];
  // Do not cache an attempt before it succeeds: transient network/provider failures must be retryable.
  const ctl = new AbortController();
  let timer;
  const deadline = new Promise((_, reject) => {
    timer = setTimeout(() => { ctl.abort(); reject(new Error('timeout')); }, PROVIDER_WAIT_MS);
  });
  const request = safeFetch(url, { signal: ctl.signal })
    .then((r) => { if (!r.ok) throw new Error('HTTP ' + r.status); return responseType === 'text' ? r.text() : r.json(); });
  inflight[key] = Promise.race([request, deadline])
    .then((data) => {
      if (validate) validate(data);
      store.set(cacheKey, { day, data });
      staleDaily.delete(key);
      return data;
    })
    .catch((e) => {
      // Keep any older successful cache untouched, but expose its stale status so the widget retries soon.
      if (c?.data) { staleDaily.add(key); return c.data; }
      staleDaily.delete(key);
      throw e;
    })
    .finally(() => { clearTimeout(timer); delete inflight[key]; });
  return inflight[key];
}

/** Calls load() now and then every intervalMs while the widget is on a visible page. */
export function every(intervalMs, load, retryMs = 60_000) {
  let next = 0;
  return () => {
    if (Date.now() < next) return;
    next = Date.now() + intervalMs;
    // a load that returns false failed (offline, service down): try again soon, not after the whole interval
    Promise.resolve(load()).then((ok) => { if (ok === false) next = Math.min(next, Date.now() + retryMs); }, () => {});
  };
}

export function sparkLine(canvas, data, col) {
  if (!canvas.clientWidth || !data || data.length < 2) return;
  const [g, w, hh, dpr] = sizeCanvas(canvas);
  g.clearRect(0, 0, w, hh);
  const min = Math.min(...data), max = Math.max(...data), span = max - min || 1;
  g.beginPath();
  data.forEach((v, i) => { const x = (i / (data.length - 1)) * w, y = hh - 2 * dpr - ((v - min) / span) * (hh - 4 * dpr); i ? g.lineTo(x, y) : g.moveTo(x, y); });
  g.strokeStyle = col; g.lineWidth = 1.5 * dpr; g.lineJoin = 'round'; g.stroke();
}

export const fmtNum = (v) => (v == null ? '—' : v >= 1000 ? v.toLocaleString(LOCALE, { maximumFractionDigits: 0 }) : v >= 10 ? v.toFixed(2) : v.toPrecision(4));
export const pctSpan = (p) => { const e = h('span', 'chg ' + (p >= 0 ? 'up' : 'down'), `${p >= 0 ? '▲' : '▼'} ${Math.abs(p).toFixed(2)}%`); return e; };
export const lines = (v, d) => (Array.isArray(v) ? v : typeof v === 'string' ? v.split('\n') : d).map((x) => String(x).trim()).filter(Boolean);

/** Gauge-style dial used by several widgets. */
export function dialEl() {
  const dial = h('div', 'g-dial'), val = h('div', 'g-val');
  dial.append(val);
  let svg = null;
  dial.set = (pct, text, unit, elapsed) => {
    if (svg) svg.remove();
    dial.insertAdjacentHTML('afterbegin', ringSvg(pct, elapsed)); // numbers only
    svg = dial.firstElementChild;
    val.replaceChildren(String(text), unit ? h('small', null, unit) : '');
  };
  return dial;
}

export function canKillAnywhere() {
  return (cfg.pages || []).some((p) => p.enabled !== false && (p.widgets || []).some((w) => w.type === 'processes' && w.options?.allowKill !== false));
}
