import { h, haptic, t, tp } from '../main.js';
import { W, widgetDef, isPluginType, typeClass } from '../registry.js';

// Only a Custom HTML card with its own page code, or a plugin's card, can ask for attention: one that shows a web address
// (the same test as widgets/pc.js) has no way to, so "only when it asks" would hide it for good. An imported page may carry
// that mix.
const canAsk = (type, options) => (String(type).trim() === 'html'
  && !(typeof options?.url === 'string' && /^https?:\/\/[^\s]+$/i.test(options.url.trim())))
  || isPluginType(String(type).trim());

/** The cards a Smart Stack shows: its list parsed, without nested stacks or commands, and without cards turned off. */
export function parseWidgets(raw) {
  let list = [];
  if (Array.isArray(raw)) {
    list = raw;
  } else if (typeof raw === 'string') {
    const s = raw.trim();
    if (s.startsWith('[') && s.endsWith(']')) {
      try { list = JSON.parse(s); } catch (_) { list = s.split('\n'); }
    } else {
      list = s.split(/[\n,]+/).map((x) => x.trim()).filter(Boolean);
    }
  }

  if (!list || (list.length === 0 && !Array.isArray(raw))) {
    return [
      { type: 'clock', options: {}, enabled: true },
      { type: 'weather', options: {}, enabled: true },
      { type: 'media', options: {}, enabled: true }
    ];
  }

  const normalized = list.slice(0, 12).map((item, index) => {
    if (!item) return null;
    if (typeof item === 'object') {
      if (!item.type) return null;
      return {
        id: String(item.id || `card-${index}`),
        type: String(item.type).trim(),
        options: item.options || {},
        enabled: item.enabled !== false && item.active !== false,
        attentionOnly: item.attentionOnly === true && canAsk(item.type, item.options)
      };
    }
    const str = String(item).trim();
    if (str.startsWith('{') && str.endsWith('}')) {
      try {
        const obj = JSON.parse(str);
        if (obj.type) {
          return {
            id: String(obj.id || `card-${index}`),
            type: String(obj.type).trim(),
            options: obj.options || {},
            enabled: obj.enabled !== false && obj.active !== false,
            attentionOnly: obj.attentionOnly === true && canAsk(obj.type, obj.options)
          };
        }
      } catch (_) {}
    }
    return { id: `card-${index}`, type: str, options: {}, enabled: true };
  }).filter((x) => x && x.type && !['stack', 'command'].includes(x.type));

  return normalized.filter((x) => x.enabled);
}

W.stack = {
  needs: ['tick'],
  /**
   * Creates the Smart Stack widget instance with rotation, swipe, and pause controls.
   */
  create(box, ctx) {
    const o = ctx.o || {};
    const subDefs = parseWidgets(o.widgets);
    const wrap = h('div', 'stack-wrap');
    box.appendChild(wrap);

    if (subDefs.length === 0) {
      wrap.appendChild(h('div', 'empty', t('w.stackEmpty')));
      return {
        needs: ['tick'],
        update() {},
        destroy() {}
      };
    }

    const children = [];
    const collectedNeeds = new Set(['tick']);
    let ready = false; // requests made while the cards are still being created are settled once they all exist
    let destroyed = false;
    // the first card that does not wait for attention starts shown, as before (-1: every card waits for attention)
    let currentIndex = subDefs.findIndex((d) => !d.attentionOnly);
    let holding = false; // a card asked and has not let go yet
    let shownBefore = -1; // the card shown when the first request came, shown again when the last one ends
    let winner = -1; // the asking card the stack went to last; the user's own swipe stays until this changes

    subDefs.forEach((item, i) => {
      const def = widgetDef(item.type);
      const itemEl = h('div', `stack-item${i === currentIndex ? ' active' : ''}`);
      itemEl.setAttribute('aria-hidden', String(i !== currentIndex));
      itemEl.inert = i !== currentIndex;
      const child = { item, inst: {}, needs: [], always: false, el: itemEl, asking: false };
      const subBox = h('div', `w w-${typeClass(item.type)}${def?.bare ? ' bare' : ' card'}`);
      PhoneBoxAppearance.widget(subBox, ctx.appearance, ctx.w.appearance);
      itemEl.appendChild(subBox);
      wrap.appendChild(itemEl);

      const subW = { ...ctx.w, id: `${ctx.w.id}:${item.id || `card-${i}`}`, type: item.type, options: item.options || {} };
      const subCtx = {
        page: ctx.page,
        w: subW,
        o: subW.options,
        box: subBox,
        at: ctx.at,
        // a card asks to be shown while it has something to say, and lets go when it is done (#1491)
        attention: (on) => setAttention(child, on === true),
      };

      let inst = {};
      if (def) {
        try {
          inst = def.create(subBox, subCtx) || {};
        } catch (err) {
          console.warn(`stack: error creating child ${item.type}`, err);
          subBox.replaceChildren(h('div', 'empty', `${item.type}: ${err.message}`));
        }
      } else {
        subBox.replaceChildren(h('div', 'empty', tp('Unknown widget: ') + item.type));
      }

      // Children can narrow their needs for their current options.
      const needs = inst.needs || def?.needs || [];
      for (const need of needs) collectedNeeds.add(need);
      Object.assign(child, { inst, needs, always: inst.always ?? def?.always });
      children.push(child);
    });

    let lastRotate = Date.now();
    let paused = false;
    let dots = null;
    let pauseBtn = null;
    let clearHold = () => {};

    /**
     * Synchronizes DOM attributes and pause indicator state with `paused`.
     */
    function syncPauseUi() {
      if (paused) box.dataset.stackPaused = '1';
      else delete box.dataset.stackPaused;
      if (dots) dots.classList.toggle('paused', paused);
      if (pauseBtn) {
        pauseBtn.classList.toggle('on', paused);
        pauseBtn.setAttribute('aria-pressed', String(paused));
        pauseBtn.title = paused ? t('w.stackPaused') : t('w.stackPause');
      }
    }

    /**
     * Toggles the stack rotation paused state and resets the rotation timer.
     */
    function togglePaused() {
      if (children.length <= 1 || !dots) return;
      paused = !paused;
      lastRotate = Date.now();
      syncPauseUi();
      haptic();
    }

    // A card marked "only when it asks" (attentionOnly) stays out of the rotation, the swipes and the dots until it asks.
    const shownable = (c) => !!c && (!c.item.attentionOnly || c.asking);

    /** Shows card `target` (-1: none) in place of the current one. */
    function show(target, dir = 'next') {
      if (target === currentIndex) return;
      const prevChild = children[currentIndex];
      const nextChild = children[target];

      if (prevChild) {
        prevChild.el.classList.remove('active', 'prev');
        prevChild.el.setAttribute('aria-hidden', 'true');
        prevChild.el.inert = true;
        if (dir === 'next' && nextChild) prevChild.el.classList.add('prev');
      }
      if (nextChild) {
        nextChild.el.classList.remove('prev');
        nextChild.el.classList.add('active');
        nextChild.el.setAttribute('aria-hidden', 'false');
        nextChild.el.inert = false;
      }

      currentIndex = nextChild ? target : -1;
      syncDots();

      if (nextChild) {
        for (const need of nextChild.needs) {
          try { nextChild.inst.update?.(need); } catch (_) {}
        }
      }
    }

    /** The next (or previous) card that may be shown; none at all hides the current one. */
    function step(dir = 'next') {
      const n = children.length;
      const from = currentIndex >= 0 ? currentIndex : dir === 'next' ? n - 1 : 0;
      for (let k = 1; k <= n; k++) {
        const i = (from + (dir === 'next' ? k : -k) + n * 2) % n;
        if (shownable(children[i])) { show(i, dir); return; }
      }
      if (!shownable(children[currentIndex])) show(-1);
    }

    /** One dot per card that may be shown; no dots for fewer than two. */
    function syncDots() {
      if (!dots) return;
      let count = 0;
      dots.querySelectorAll('.stack-dot').forEach((d, idx) => {
        const on = shownable(children[idx]);
        d.hidden = !on;
        if (on) count++;
        d.classList.toggle('active', idx === currentIndex);
        d.classList.toggle('on', idx === currentIndex);
      });
      dots.hidden = count < 2;
    }

    function setAttention(child, on) {
      if (destroyed || child.asking === on) return;
      child.asking = on;
      if (ready) settle();
    }

    /**
     * While a card asks, the first asking card in stack order is shown and rotation waits; a swipe or a dot still
     * shows another card, until the asking card changes. When the last one lets go, the card shown before comes back.
     */
    function settle() {
      const first = children.findIndex((c) => c.asking);
      if (first >= 0) {
        if (!holding) { holding = true; shownBefore = currentIndex; }
        if (first !== winner) { winner = first; show(first, 'next'); }
      } else if (holding) {
        holding = false;
        winner = -1;
        if (shownable(children[shownBefore])) show(shownBefore, 'prev');
        lastRotate = Date.now();
      }
      // an "only when it asks" card that let go while it was shown gives way to the card that still asks, if any,
      // else to the next card
      if (!shownable(children[currentIndex])) { if (first >= 0) show(first, 'next'); else step('next'); }
      syncDots();
    }

    if (o.showDots !== false && children.length > 1) {
      dots = h('nav', 'stack-dots');
      children.forEach((c, idx) => {
        const dot = h('button', 'stack-dot');
        dot.type = 'button';
        dot.title = c.item.type;
        dot.setAttribute('aria-label', c.item.type);
        dot.addEventListener('click', (e) => {
          e.stopPropagation();
          haptic();
          show(idx, idx > currentIndex ? 'next' : 'prev');
          resetTimer();
        });
        dots.appendChild(dot);
      });
      pauseBtn = h('button', 'stack-pause');
      pauseBtn.type = 'button';
      pauseBtn.setAttribute('aria-label', tp('Pause stack rotation'));
      pauseBtn.innerHTML =
        '<svg class="i-pause" viewBox="0 0 24 24" aria-hidden="true"><path d="M7 5h4v14H7zM13 5h4v14h-4z"/></svg>' +
        '<svg class="i-play" viewBox="0 0 24 24" aria-hidden="true"><path d="M8 5v14l11-7z"/></svg>';
      pauseBtn.addEventListener('click', (e) => {
        e.stopPropagation();
        togglePaused();
      });
      dots.appendChild(pauseBtn);
      syncPauseUi();
      box.appendChild(dots);

      // Long-press on the dots bar (excluding the pause toggle button) toggles rotation pause.
      let holdTimer = 0, holdStart = null, heldDots = false;
      clearHold = () => {
        if (holdTimer) { clearTimeout(holdTimer); holdTimer = 0; }
        holdStart = null;
      };
      dots.addEventListener('pointerdown', (e) => {
        heldDots = false;
        clearHold();
        if (e.pointerType === 'mouse' && e.button !== 0) return;
        if (e.target.closest('.stack-pause')) return;
        holdStart = [e.clientX, e.clientY];
        holdTimer = setTimeout(() => {
          holdTimer = 0;
          holdStart = null;
          heldDots = true;
          togglePaused();
        }, 450);
      });
      dots.addEventListener('pointermove', (e) => {
        if (holdStart && Math.hypot(e.clientX - holdStart[0], e.clientY - holdStart[1]) > 10) clearHold();
      });
      ['pointerup', 'pointercancel', 'pointerleave'].forEach((ev) => dots.addEventListener(ev, clearHold));
      dots.addEventListener('click', (e) => {
        if (heldDots) {
          heldDots = false;
          if (!e.target.closest('.stack-pause')) {
            e.preventDefault();
            e.stopPropagation();
          }
        }
      }, true);
    }

    // Vertical swipes cycle the stack; horizontal swipes remain page navigation.
    wrap.style.touchAction = 'pan-x';
    let startX = 0, startY = 0, startT = 0, swiping = false;
    wrap.addEventListener('touchstart', (e) => {
      // a list that scrolls keeps its vertical swipes (News feeds); one that fits still lets the stack cycle
      const scroller = e.target.closest('.fd-list, .q-list');
      swiping = e.touches.length === 1 && !e.target.closest('button, input, textarea, select, a, [contenteditable], .s-list')
        && !(scroller && scroller.scrollHeight > scroller.clientHeight + 1);
      if (!swiping) return;
      startX = e.touches[0].clientX;
      startY = e.touches[0].clientY;
      startT = Date.now();
    }, { passive: true });

    wrap.addEventListener('touchend', (e) => {
      if (!swiping || !e.changedTouches || e.changedTouches.length !== 1) return;
      swiping = false;
      const dx = e.changedTouches[0].clientX - startX;
      const dy = e.changedTouches[0].clientY - startY;
      const dt = Date.now() - startT;

      if (dt < 600) {
        if (Math.abs(dy) > 30 && Math.abs(dy) > Math.abs(dx)) {
          // Vertical swipe
          haptic();
          step(dy < 0 ? 'next' : 'prev');
          resetTimer();
        }
      }
    }, { passive: true });

    // Rotation timer
    // 0 = only when swiped or a dot is tapped; anything else is 3 s to 10 minutes (unset: 10 s)
    let intervalSec = o.interval === undefined || o.interval === null || o.interval === '' ? 10 : Number(o.interval);
    if (!Number.isFinite(intervalSec)) intervalSec = 10;
    else if (intervalSec > 0) intervalSec = Math.min(600, Math.max(3, intervalSec));
    else intervalSec = 0;

    function resetTimer() {
      lastRotate = Date.now();
    }

    ready = true;
    if (children.some((c) => c.asking)) settle();
    syncDots();

    return {
      needs: Array.from(collectedNeeds),
      always: children.some(child => child.always),
      theme() {
        for (const child of children) {
          try { child.inst.theme?.(); } catch (e) { console.warn(child.item.type, e); }
        }
      },
      /**
       * Handles periodic tick and widget data updates for the stack and its children.
       */
      update(kind, background) {
        if (destroyed) return;
        if (kind === 'tick' && !background) {
          const r = box.getBoundingClientRect();
          const visible = r.right > 0 && r.left < innerWidth && r.bottom > 0 && r.top < innerHeight && !document.hidden;
          const activeChildEl = children[currentIndex]?.el;
          if (!visible || paused) lastRotate = Date.now();
          else if (holding) lastRotate = Date.now(); // a card that asked for attention holds the stack
          else if (intervalSec > 0 && Date.now() - lastRotate >= intervalSec * 1000 && !activeChildEl?.contains(document.activeElement)) {
            step('next');
            lastRotate = Date.now();
          }
        }
        for (const child of children) {
          if ((!background || child.always) && child.needs.includes(kind)) {
            try { child.inst.update?.(kind); } catch (e) { console.warn(child.item.type, e); }
          }
        }
      },
      /**
       * Cleans up timers, DOM state, and child widget instances.
       */
      destroy() {
        destroyed = true;
        clearHold();
        delete box.dataset.stackPaused;
        for (const child of children) {
          try { child.inst.destroy?.(); } catch (_) {}
        }
        children.length = 0;
      },
    };
  },
};
