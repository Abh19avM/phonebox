// The browser panel (#41): this panel in a browser on another device (an iPhone or iPad without the app, an old tablet,
// a desktop browser), served by the agent on its Wi-Fi / Tailscale port. Nothing here runs in the Android or iOS app or
// in the layout editor's preview (main.js decides, see BROWSER there).
//  - Pairing: without a session the agent answers 401 to /browser/session, and this shows a small screen for the
//    one-time code from Settings. The agent answers a good code with a cookie (HttpOnly: this script never sees the key).
//  - The screen stays on while the panel is shown (Screen Wake Lock), taken again whenever the page comes back.

let wakeLock = null;
async function keepAwake() {
  if (wakeLock || document.visibilityState !== 'visible' || !navigator.wakeLock?.request) return;
  try {
    const lock = await navigator.wakeLock.request('screen');
    wakeLock = lock;
    lock.addEventListener?.('release', () => { if (wakeLock === lock) wakeLock = null; });
  } catch (_) { /* refused (battery saver, no user gesture yet in some browsers): tried again on the next tap */ }
}

/** A short name for this device, for its entry in Settings (the user may change it on the pairing screen). */
function guessName() {
  const ua = navigator.userAgent || '';
  const device = /iPad/.test(ua) || (/Macintosh/.test(ua) && navigator.maxTouchPoints > 1) ? 'iPad'
    : /iPhone/.test(ua) ? 'iPhone' : /Android/.test(ua) ? 'Android' : /Mac OS X/.test(ua) ? 'Mac'
      : /Windows/.test(ua) ? 'Windows' : /CrOS/.test(ua) ? 'Chromebook' : /Linux/.test(ua) ? 'Linux' : '';
  const browser = /Edg\//.test(ua) ? 'Edge' : /Firefox\//.test(ua) ? 'Firefox' : /Chrome\//.test(ua) ? 'Chrome'
    : /Safari\//.test(ua) ? 'Safari' : '';
  return [device, browser].filter(Boolean).join(' · ') || 'Browser';
}

function el(tag, attrs = {}, ...kids) {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs)) {
    if (k === 'text') e.textContent = v;
    else if (k.startsWith('on')) e.addEventListener(k.slice(2), v);
    else e.setAttribute(k, v);
  }
  e.append(...kids.filter(Boolean));
  return e;
}

function pairingScreen(api, t) {
  const status = el('p', { class: 'bp-status', role: 'status' });
  const code = el('input', { id: 'bpCode', type: 'text', autocomplete: 'one-time-code', autocapitalize: 'characters', spellcheck: 'false', maxlength: '16', inputmode: 'text', required: '' });
  const name = el('input', { id: 'bpName', type: 'text', autocomplete: 'off', maxlength: '40' });
  name.value = guessName();
  const button = el('button', { type: 'submit', text: t('bp.pair') });
  const form = el('form', {
    onsubmit: async (e) => {
      e.preventDefault();
      button.disabled = true;
      status.textContent = '';
      try {
        const r = await fetch(api + '/pair/browser', {
          method: 'POST', cache: 'no-store', credentials: 'same-origin',
          headers: { 'Content-Type': 'application/json', 'X-PhoneBox-Panel': '1' },
          body: JSON.stringify({ code: code.value, name: name.value }),
        });
        if (r.ok) { location.reload(); return; }
        status.textContent = t(r.status === 403 ? 'bp.wrong' : 'bp.failed');
      } catch (_) {
        status.textContent = t('bp.failed');
      }
      button.disabled = false;
    },
  },
  el('label', { for: 'bpCode', text: t('bp.code') }), code,
  el('label', { for: 'bpName', text: t('bp.name') }), name,
  button, status);
  const screen = el('div', { id: 'browserPair', role: 'dialog', 'aria-modal': 'true', 'aria-labelledby': 'bpTitle' },
    el('div', { class: 'bp-card' },
      el('h1', { id: 'bpTitle', text: t('bp.title') }),
      el('p', { text: t('bp.lead') }),
      form));
  document.body.append(screen);
  code.focus();
}

/**
 * Starts the browser panel's own parts: the pairing screen when this browser has no session, and the wake lock.
 * @param {{ api: string, headers: Record<string, string>, t: (key: string) => string }} env
 */
export function startBrowserPanel({ api, headers, t }) {
  keepAwake();
  document.addEventListener('visibilitychange', keepAwake);
  // some browsers grant the lock only after a tap
  document.addEventListener('pointerdown', keepAwake, { passive: true });
  // asked at the start and again every minute: a browser revoked in Settings, or a cookie the browser dropped, shows
  // the pairing screen instead of "PC not connected" for good
  const check = () => {
    if (document.getElementById('browserPair') || document.hidden) return;
    fetch(api + '/browser/session', { cache: 'no-store', credentials: 'same-origin', headers })
      .then((r) => { if (r.status === 401 && !document.getElementById('browserPair')) pairingScreen(api, t); })
      .catch(() => { /* not reachable: the panel says "PC not connected" itself */ });
  };
  check();
  setInterval(check, 60_000);
}

/** True when a web-page widget's address is on this page's own origin: in a browser it would share the panel's session. */
export function sameOriginFrame(url) {
  try { return new URL(url, location.href).origin === location.origin; } catch (_) { return false; }
}
