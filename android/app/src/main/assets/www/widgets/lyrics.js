import { D, api, h, haptic, icon, media, mediaPosMs, scrollBehavior, seekMedia, t } from '../main.js';
import { W } from '../registry.js';
import { emptyHider } from './helpers.js';

// ---------------------------------------------------------------- lyrics (LRCLIB, asked by the agent)

/** Timed lyrics in LRC form ("[01:02.50] words") as [{ ms, text }] in time order; lines without a time are left out. */
export function parseLrc(text) {
  const lines = [];
  for (const raw of String(text || '').split(/\r?\n/)) {
    const lead = raw.match(/^\s*(?:\[\d{1,3}:\d{1,2}(?:[.:]\d{1,3})?\]\s*)+/);
    if (!lead) continue;
    const stamps = [...lead[0].matchAll(/\[(\d{1,3}):(\d{1,2}(?:[.:]\d{1,3})?)\]/g)];
    const words = raw.slice(lead[0].length).trim();
    // a line sung twice carries two times: "[00:10.00][01:20.00] chorus"
    for (const m of stamps) lines.push({ ms: Math.round((+m[1] * 60 + parseFloat(m[2].replace(':', '.'))) * 1000), text: words });
  }
  return lines.sort((a, b) => a.ms - b.ms);
}

/** The index of the line being sung at `ms` (the last one that has started), or -1 before the first. */
export function lyricAt(lines, ms) {
  let lo = 0, hi = lines.length - 1, at = -1;
  while (lo <= hi) {
    const mid = (lo + hi) >> 1;
    if (lines[mid].ms <= ms) { at = mid; lo = mid + 1; } else hi = mid - 1;
  }
  return at;
}

/** Per-player timing offsets from lines like "Apple Music=1000" (ms) as a Map of lower-case player name → clamped ms. */
export function parsePlayerOffsets(list) {
  const map = new Map();
  for (const raw of Array.isArray(list) ? list : []) {
    const at = String(raw).lastIndexOf('=');
    const value = String(raw).slice(at + 1).trim();
    const ms = Number(value);
    // "Spotify=" (no value) is skipped, not read as 0: Number('') is 0 and would replace the general offset
    if (at < 1 || value === '' || !Number.isFinite(ms)) continue;
    map.set(String(raw).slice(0, at).trim().toLowerCase(), Math.max(-5000, Math.min(5000, Math.round(ms))));
  }
  return map;
}

/** A song's identity for lyric purposes (the agent only knows the computer's songs): app, title, artist, album, length. */
export function lyricKeyOf(m) {
  return (m?.title && !m.phone ? [m.app, m.title, m.artist, m.album, m.durMs].join('\n') : '');
}

/**
 * One widget's LRCLIB asking, shared by the Synced lyrics widget and the media widget's lyric line: the
 * track-key dedupe, the newest-request guard and the retry pause after a failure live here, once. `load(m)`
 * resolves to a snapshot { status, lines (timed), plain, instrumental, attempted }; when a newer load (or
 * invalidate()) supersedes it, the snapshot is whatever the fetcher holds then and `attempted` is false.
 */
export function createLyricFetcher(wq, lookupOn) {
  let track = '', gen = 0, loading = false, done = false, retryAt = 0, inflight = null;
  let status = 'idle', lines = [], plain = '', instrumental = false;
  const snapshot = (attempted) => ({ status, lines, plain, instrumental, attempted });
  const load = async (m) => {
    const key = lyricKeyOf(m);
    // the same song already being asked: await that one answer instead of returning the loading snapshot
    if (key && key === track && loading && inflight) return inflight;
    if (key === track && (done || Date.now() < retryAt)) return snapshot(false);
    track = key; lines = []; plain = ''; instrumental = false; done = false;
    if (!key) {   // no (computer) track any more: supersede a pending answer, it must not paint on the next track
      gen++; loading = false; inflight = null; status = 'idle';
      return snapshot(false);
    }
    if (!lookupOn) { status = 'off'; done = true; return snapshot(false); }
    const g = ++gen;
    loading = true; status = 'loading';
    inflight = (async () => {
      let res = null;
      try { res = await api(`/lyrics?${wq}`, 'GET', 20_000); } catch (_) { res = null; }
      if (g !== gen) return snapshot(false);   // a newer load (or invalidate) superseded this one
      loading = false; inflight = null;
      if (!res || typeof res !== 'object' || res.status === 'error') {
        status = 'error'; retryAt = Date.now() + 30_000;
        return snapshot(true);
      }
      status = res.status;
      instrumental = !!res.instrumental;
      plain = res.plain || '';
      lines = res.synced ? parseLrc(res.synced) : [];
      done = true;
      return snapshot(true);
    })();
    return inflight;
  };
  return {
    load,
    invalidate: () => { gen++; loading = false; inflight = null; },
  };
}

/** The offset for the player named `app`: its own line when it has one, else the widget's general offset. */
export function offsetFor(perPlayer, app, general) {
  const own = perPlayer.get(String(app || '').trim().toLowerCase());
  return own === undefined ? general : own;
}

// Synced lyrics: the words of the song playing on the computer, the line being sung lit and kept in the middle. Timed
// lyrics follow the position; plain ones are shown as a page, and so are timed ones when the player reports no position
// (a note says why). The agent asks LRCLIB (free, no account) once per song, and only for a widget whose own "Look up
// lyrics on LRCLIB" is turned on (off by default): the phone names the widget, and the agent checks that widget's option.
W.lyrics = {
  needs: ['state', 'fast', 'media'],
  create(box, ctx) {
    const { o, page, w } = ctx;
    const hideWhenEmpty = emptyHider(ctx);
    const wq = 'widget=' + encodeURIComponent(`${page.id}/${w.id}`);
    const list = h('div', 'ly-list');
    const note = h('div', 'ly-note');
    box.append(h('div', 'w-title', o.title || t('w.lyrics.title')), list, note, h('div', 'ly-credit', 'LRCLIB'));
    const offset = Math.max(-5000, Math.min(5000, Number(o.offset) || 0)); // ms: a positive value shows the lines earlier
    const perPlayer = parsePlayerOffsets(o.playerOffsets); // a lead that depends on the player (Apple Music needs one, others don't)
    const plainToo = o.plain !== false;
    let track = '', result = null, lines = [], rows = [], shown = -2, loading = false, retryAt = 0, timedShown = null, requestGen = 0;
    const trackKey = (m) => (m?.title && !m.phone ? [m.app, m.title, m.artist, m.album, m.durMs].join('\n') : ''); // the agent only knows the computer's songs
    // a player that reports no timeline (no length) gives no position to follow
    const hasPosition = () => Number(media?.durMs) > 0;
    const say = (text) => { note.textContent = text; note.hidden = !text; };
    const asPage = (texts) => texts.map((l) => h('div', 'ly-line' + (l.trim() ? '' : ' gap'), l.trim() || ' '));
    // no words to show (nothing playing, no lyrics found, instrumental, lookup off): settled answers only, so a song that is
    // still being looked up keeps the card as it was
    const settle = () => {
      if (track && (loading || !result)) return;
      const words = !!track && result?.status === 'ok' && (lines.length > 0 || (plainToo && !!result.plain));
      hideWhenEmpty(!words);
    };
    const paintWords = () => {
      rows = []; shown = -2; timedShown = null; seekable = null;
      box.classList.remove('timed', 'plain');
      if (!track) { list.replaceChildren(); say(t('w.lyrics.idle')); return; }
      if (loading || !result) { list.replaceChildren(); say(t('w.lyrics.loading')); return; }
      const s = result.status;
      if (s === 'off') { list.replaceChildren(); say(t('w.lyrics.off')); return; }
      // the agent found nothing to look up (a title that is all "(Official Video)", say): as with nothing playing
      if (s === 'idle') { list.replaceChildren(); say(t('w.lyrics.idle')); return; }
      // an error, or a status this version of the panel does not know
      if (s !== 'ok' && s !== 'notfound') { list.replaceChildren(); say(t('w.lyrics.error')); return; }
      if (s === 'notfound' || (s === 'ok' && !result.instrumental && !lines.length && !(plainToo && result.plain))) {
        list.replaceChildren(); say(t('w.lyrics.notFound')); return;
      }
      if (result.instrumental && !lines.length) { list.replaceChildren(); say(t('w.lyrics.instrumental')); return; }
      if (lines.length && hasPosition()) {
        box.classList.add('timed');
        timedShown = true;
        rows = lines.map((l) => h('div', 'ly-line' + (l.text ? '' : ' gap'), l.text || icon('music')));
        list.replaceChildren(...rows);
        say('');
        follow(true);
        return;
      }
      box.classList.add('plain');
      if (lines.length) {
        // timed lyrics, but nothing to time them with: the words as a page, and why they don't move
        timedShown = false;
        list.replaceChildren(...asPage(lines.map((l) => l.text)));
        say(t('w.lyrics.noPosition'));
      } else {
        list.replaceChildren(...asPage(String(result.plain).split(/\r?\n/)));
        say(t('w.lyrics.plain'));
      }
      list.scrollTop = 0;
    };
    // settle() first: a hidden widget has no layout, so the lines would be scrolled to the current one before it is on screen
    // and follow() would then remember that line as already shown
    const paint = () => { settle(); paintWords(); };
    // a tap on a line plays the song from that line (#744), when the computer's player lets the agent move its position
    const canSeek = () => !!(media && !media.phone && media.canSeek && Number(media.durMs) > 0 && trackKey(media) === track);
    const seekTo = (row) => {
      const i = rows.indexOf(row);
      if (i < 0 || !canSeek()) return;
      // the line is lit when the position plus the offset reaches it, so the song goes to its time minus the offset
      const ms = Math.round(Math.max(0, Math.min(Number(media.durMs), lines[i].ms - offsetFor(perPlayer, media.app, offset))));
      haptic();
      // like the media bar: the new position stays until the agent's next samples have caught up with it
      seekMedia(ms);
      api('/media/seek?ms=' + ms, 'POST').catch(() => {});
      follow(true);
    };
    list.addEventListener('click', (e) => seekTo(e.target.closest('.ly-line')));
    // a keyboard reaches the lines too: each is a button while the player can be moved
    list.addEventListener('keydown', (e) => {
      if ((e.key === 'Enter' || e.key === ' ') && e.target.classList?.contains('ly-line')) { e.preventDefault(); seekTo(e.target); }
    });
    let seekable = null;
    const markSeekable = () => {
      const on = canSeek();
      if (on === seekable) return;
      seekable = on;
      box.classList.toggle('seekable', on);
      // a line without words (a music gap) stays a tap target only: as a button it would have nothing to say
      for (const r of rows) {
        if (on && !r.classList.contains('gap')) { r.tabIndex = 0; r.setAttribute('role', 'button'); } else { r.removeAttribute('tabindex'); r.removeAttribute('role'); }
      }
    };
    const follow = (jump = false) => {
      if (!rows.length || !media) return;
      markSeekable();
      const pos = mediaPosMs(media) + offsetFor(perPlayer, media.app, offset);
      const at = lyricAt(lines, pos);
      if (at === shown && !jump) return;
      shown = at;
      rows.forEach((r, i) => { r.classList.toggle('now', i === at); r.classList.toggle('past', i < at); });
      const el = rows[Math.max(0, at)];
      const top = el.offsetTop - list.clientHeight / 2 + el.offsetHeight / 2;
      if (jump) list.scrollTop = top; else list.scrollTo?.({ top, behavior: scrollBehavior() });
    };
    const fetcher = createLyricFetcher(wq, o.lookup === true);
    const fetchFor = async (key) => {
      // only the newest request counts: after A → B → A, the first request for A must not overwrite the second's answer
      const gen = ++requestGen;
      // each widget keeps to its own option, even when another one on the page has the lookup on
      if (o.lookup !== true) { loading = false; result = { status: 'off' }; lines = []; paint(); return; }
      loading = true; result = null; lines = []; paint();
      const snap = await fetcher.load(media);
      if (gen !== requestGen || key !== track) return; // a newer request (or another song) is under way
      loading = false;
      result = { status: snap.status, plain: snap.plain, instrumental: snap.instrumental };
      if (snap.status === 'error' && snap.attempted) retryAt = Date.now() + 30_000;
      lines = snap.lines;
      paint();
    };
    paint(); // nothing playing yet: the idle note until the first update brings a track
    return {
      update(kind) {
        const key = trackKey(media);
        if (key !== track) {
          track = key;
          if (key) fetchFor(key); else { result = null; lines = []; paint(); }
          return;
        }
        if (key && result?.status === 'error' && !loading && Date.now() > retryAt) { fetchFor(key); return; }
        // the player started or stopped reporting a position: follow the lines, or show them as a page
        if (timedShown !== null && timedShown !== hasPosition()) { paint(); return; }
        if (kind === 'fast' || kind === 'state') follow();
      },
    };
  },
};
