// Resizing cards on the phone (#1831). Off unless Settings › Display › "Resize cards on the phone" is on, and only on the
// landscape layout: an upright panel arranges its widgets by itself. A long press on a card starts an edit mode; a drag on
// a card's corner resizes it, snapped to the grid (a card is not moved). A drop sends the card's id and the new place to
// the agent, which checks it again (grid, minimum size, other cards) and saves only that place.
// The phone never sends anything else.
import { BROWSER, PREVIEW, api, cfg, cfgVersion, h, haptic, isPortrait, loadConfig, mounted, noteFrameTouch, pager, reflowPage, t, toast } from './main.js';
import { landscapePlace, placeWidget } from './grid.js';

const HOLD_MS = 600;
const IDLE_EXIT_MS = 45_000; // an edit mode left behind on a wall panel ends by itself
const clamp = (v, lo, hi) => Math.min(hi, Math.max(lo, v));
const overlaps = (a, b) => a.x < b.x + b.w && b.x < a.x + a.w && a.y < b.y + b.h && b.y < a.y + a.h;

let active = false;
let bar = null;
let exitTimer = 0;
let drag = null;
const watchers = new Set(); // one observer per card: a widget that redraws its box must not take the cover with it

/** Whether the panel may start the edit mode now. The agent checks the same switch again on every write. */
const allowed = () => cfg.display?.phoneCardEdit === true && !PREVIEW && !BROWSER && !isPortrait();
export const cardEditActive = () => active;

function gridSize() {
  const cs = getComputedStyle(document.documentElement);
  return { cols: parseInt(cs.getPropertyValue('--pb-cols'), 10) || 12, rows: parseInt(cs.getPropertyValue('--pb-rows'), 10) || 6 };
}

/** Draws every page again: the cells hidden widgets gave away are taken back or handed over (see reflowPage). */
function reflowAll() {
  for (const pi of new Set(mounted.map((m) => m.pi))) reflowPage(pi);
}

function keepAlive() {
  noteFrameTouch(); // a touch for the idle return and dimming, which would otherwise end the edit mode under the finger
  clearTimeout(exitTimer);
  exitTimer = setTimeout(exit, IDLE_EXIT_MS);
}

function enter() {
  if (active || !allowed()) return;
  active = true;
  document.body.classList.add('card-edit');
  reflowAll();
  bar = h('div', null, h('span', 'ce-text', t('cardEdit.bar')));
  bar.id = 'cardEditBar';
  const done = h('button', 'ce-done', t('cardEdit.done'));
  done.type = 'button';
  done.addEventListener('click', exit);
  bar.append(done);
  document.body.append(bar);
  decorate();
  keepAlive();
  haptic();
  // the finger that held the card lifts over it: the click that follows must not reach the widget
  const swallow = (e) => { if (e.target.closest?.('#cardEditBar')) return; e.stopPropagation(); e.preventDefault(); };
  document.addEventListener('click', swallow, true);
  setTimeout(() => document.removeEventListener('click', swallow, true), 400);
}

export { exit as exitCardEdit };
export function exit() {
  if (!active) return;
  active = false;
  drag = null;
  watchers.forEach((o) => o.disconnect());
  watchers.clear();
  clearTimeout(exitTimer);
  document.body.classList.remove('card-edit');
  reflowAll();
  bar?.remove();
  bar = null;
  pager.querySelectorAll('.ce-cover, .ce-ghost').forEach((el) => el.remove());
}

/** Called when the layout is reused (the settings changed, the cards did not): the switch may have gone off. */
export function cardEditCheck() {
  if (active && !allowed()) exit();
}

/** Called after every layout build: the new boxes get their covers again. */
export function cardEditRebuilt() {
  if (!active) return;
  if (!allowed()) { exit(); return; }
  cancelDrag(); // its card was just replaced: the gesture can no longer end
  for (const w of watchers) { w.disconnect(); watchers.delete(w); } // the old cards are gone; decorate() watches the new ones
  decorate();
}

/** Drops a drag that can no longer end (its card was rebuilt or the browser lost the gesture). Nothing is sent. */
function cancelDrag() {
  if (!drag) return;
  drag.off();
  drag.ghost.remove();
  drag = null;
}

function decorate() {
  for (const box of pager.querySelectorAll('.grid > .w[data-wid]')) {
    if (box.querySelector('.ce-cover')) continue;
    const cover = h('div', 'ce-cover');
    const handle = h('div', 'ce-handle');
    handle.setAttribute('role', 'button');
    handle.setAttribute('aria-label', t('cardEdit.resize'));
    cover.append(handle);
    cover.addEventListener('pointerdown', (e) => { if (e.target === handle) begin(e, box); }); // the rest of the card only blocks the widget under it
    // a tap on the cover must not reach the card's own handlers (a Note opens its editor, for one)
    cover.addEventListener('click', (e) => { e.stopPropagation(); e.preventDefault(); });
    box.append(cover);
    // widgets that redraw by replacing their children (Agenda, Slack, Discord) would remove the cover: put it back
    // (never for a card that left the page: appending to it would queue the very notification this reacts to, forever)
    const watch = new MutationObserver(() => {
      if (!active || !box.isConnected) { watch.disconnect(); watchers.delete(watch); return; }
      if (!cover.isConnected) box.append(cover);
    });
    watch.observe(box, { childList: true });
    watchers.add(watch);
  }
}

/** The saved widget behind a box, its page and the grid it is drawn on. */
function lookup(box) {
  const pageId = box.closest('.page')?.dataset.id;
  const page = (cfg.pages || []).find((p) => p.id === pageId);
  const w = page?.widgets?.find((x) => x.id === box.dataset.wid);
  const { cols, rows } = gridSize();
  const at = w && landscapePlace(w) && placeWidget(w, cols, rows);
  return at ? { pageId, page, w, at, cols, rows } : null;
}

function begin(e, box) {
  if (!active || (e.pointerType === 'mouse' && e.button !== 0)) return;
  cancelDrag(); // a gesture whose end never came (its cover was replaced) must not block the next one
  const found = lookup(box);
  if (!found) return;
  e.preventDefault();
  e.stopPropagation();
  const target = e.currentTarget; // gone once this handler returns
  const grid = box.parentElement;
  const rect = grid.getBoundingClientRect();
  const cs = getComputedStyle(grid);
  const gapX = parseFloat(cs.columnGap) || 0, gapY = parseFloat(cs.rowGap) || 0;
  const ghost = h('div', 'ce-ghost');
  grid.append(ghost);
  drag = {
    ...found, box, grid, ghost, id: e.pointerId, x0: e.clientX, y0: e.clientY,
    // the saved size, which can be taller than what this screen shows (a tablet's rows): a drag along one axis keeps the other
    saved: { x: found.at.x, y: found.at.y, w: found.w.w, h: found.w.h }, next: { x: found.at.x, y: found.at.y, w: found.w.w, h: found.w.h },
    // one cell and the gap after it
    stepX: (rect.width + gapX) / found.cols, stepY: (rect.height + gapY) / found.rows,
    minW: clamp(found.w.minW | 0, 1, found.cols), minH: clamp(found.w.minH | 0, 1, found.rows),
  };
  try { target.setPointerCapture(e.pointerId); } catch (_) {}
  const move = (ev) => onMove(ev), end = (ev) => onEnd(ev, true), cancel = (ev) => onEnd(ev, false);
  drag.off = () => { for (const [n, f] of [['pointermove', move], ['pointerup', end], ['pointercancel', cancel]]) target.removeEventListener(n, f); };
  target.addEventListener('pointermove', move);
  target.addEventListener('pointerup', end);
  target.addEventListener('pointercancel', cancel);
  keepAlive();
  paint();
  haptic();
}

/** Whether a place leaves every other card of the page alone (the settings page refuses an overlap the same way). */
function fits(d, place) {
  return d.page.widgets.every((o) => {
    if (o === d.w || !landscapePlace(o)) return true;
    const at = placeWidget(o, d.cols, d.rows);
    return !at || !overlaps(place, at);
  });
}

/** The part of a size this screen shows. */
const shown = (d, p) => ({ ...p, w: Math.min(p.w, d.cols - p.x), h: Math.min(p.h, d.rows - p.y) });

function paint() {
  const { ghost } = drag;
  const next = shown(drag, drag.next);
  ghost.style.gridArea = `${next.y + 1} / ${next.x + 1} / span ${next.h} / span ${next.w}`;
  ghost.classList.toggle('bad', !fits(drag, next));
}

function onMove(e) {
  if (!drag || e.pointerId !== drag.id) return;
  const dx = Math.round((e.clientX - drag.x0) / drag.stepX), dy = Math.round((e.clientY - drag.y0) / drag.stepY);
  const { at, cols, rows } = drag;
  const next = { x: at.x, y: at.y,
    w: dx === 0 ? drag.saved.w : clamp(at.w + dx, drag.minW, cols - at.x), h: dy === 0 ? drag.saved.h : clamp(at.h + dy, drag.minH, rows - at.y) };
  if (next.x === drag.next.x && next.y === drag.next.y && next.w === drag.next.w && next.h === drag.next.h) return;
  drag.next = next;
  paint();
  keepAlive();
  haptic();
}

async function onEnd(e, drop) {
  if (!drag || e.pointerId !== drag.id) return;
  const d = drag;
  drag = null;
  d.off();
  d.ghost.remove();
  keepAlive();
  const { next, saved } = d;
  if (!drop || (next.w === saved.w && next.h === saved.h)) return;
  if (!fits(d, shown(d, next))) {
    toast(t('cardEdit.noFit'), 'warn');
    return;
  }
  const path = `/widget/${encodeURIComponent(d.pageId)}/${encodeURIComponent(d.w.id)}/place?x=${next.x}&y=${next.y}&w=${next.w}&h=${next.h}`
    // the saved place this drag started from: the agent refuses (409) when the card is no longer as this panel drew it
    + `&bx=${saved.x}&by=${saved.y}&bw=${saved.w}&bh=${saved.h}&version=${encodeURIComponent(cfgVersion ?? '')}`;
  try {
    await api(path, 'POST', 8000);
  } catch (err) {
    toast(t(err?.status === 409 ? 'cardEdit.changed' : err?.status === 400 ? 'cardEdit.noFit' : 'cardEdit.failed'), 'err');
  }
  // the agent's layout, saved or not: it is what every phone shows
  await loadConfig();
  if (active && !allowed()) exit();
}

export function startCardEdit() {
  let hold = 0, from = null;
  const cancel = () => { clearTimeout(hold); hold = 0; from = null; };
  pager.addEventListener('pointerdown', (e) => {
    cancel();
    if (active || !allowed() || (e.pointerType === 'mouse' && e.button !== 0) || !e.isPrimary) return;
    const box = e.target.closest?.('.grid > .w[data-wid]');
    // a control keeps its own long press (a key's hold action, a slider, a text field)
    if (!box || e.target.closest('button, a, input, select, textarea, iframe, [role="button"], [role="slider"]')) return;
    from = [e.clientX, e.clientY];
    hold = setTimeout(() => { cancel(); enter(); }, HOLD_MS);
  });
  pager.addEventListener('pointermove', (e) => { if (from && Math.hypot(e.clientX - from[0], e.clientY - from[1]) > 10) cancel(); });
  ['pointerup', 'pointercancel'].forEach((ev) => pager.addEventListener(ev, cancel));
  pager.addEventListener('pointerdown', () => { if (active) keepAlive(); }, true);
  window.addEventListener('resize', () => { if (active && !allowed()) exit(); });
}
