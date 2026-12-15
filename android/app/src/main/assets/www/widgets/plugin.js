import { D, I18n, PREVIEW, bridge, cfg, curPage, pages, api, h, t, store, gotoPageRef, resolvePage, noteFrameTouch, frameSwipe } from '../main.js';
import { W } from '../registry.js';

// ---------------------------------------------------------------- plugin widgets (#40, docs/PLUGINS-DESIGN.md 4, 5 and 7)
// A plugin brings the HTML, CSS and JavaScript of a widget, and reads only what its manifest declared. The panel fetches
// the plugin's bundle from the agent (GET /api/plugin) and puts the widget's document into a sandboxed frame that has no
// network, no storage and no way to navigate.
//
// The frame is a child of a small wrapper frame that the panel writes and that holds no plugin bytes. The wrapper's CSP has
// frame-src 'none', and a nested frame's navigations are checked against its parent's CSP: a plugin that sets
// location.href (or a meta refresh) to an address is refused before a request leaves, in Chromium also for an answer of
// 204. The plugin's own about:srcdoc document is not subject to that check. Where an engine does not refuse it, the
// start-up self-test fails and plugins are off on this device (D4).
//
// Everything between the panel and the plugin goes over a MessageChannel: the plugin's prelude sends one end up in a
// `hello` carrying a token only the prelude knows, the wrapper passes it on, and the panel never calls postMessage on a
// window of the plugin. A frame that navigates away has no port, so the page that replaced it receives nothing.
//
// The prelude and the wrapper are plain ES5 in template text: the page runs in old Android WebViews (Chromium 80 and up),
// and the syntax check does not look inside template text (tools/ui-tests/plugin-sandbox.spec.js does).

export const PLUGIN_API = [1];
export const PLUGIN_VOCABULARY = ['pc', 'audio', 'ping', 'media'];
const DATA_GAP = 1000;       // at most one data message a second per kind, the newest
const MAX_CHUNK = 256 * 1024; // one data message
const MAX_IN = 4096;         // a message from the plugin over this is ignored
const MAX_RATE = 20;         // messages a second from the plugin; more and it is not listened to for MUTE_MS
const MUTE_MS = 5000;
const GOTO_GAP = 3000;
const GESTURE_GAP = 3000;    // a touch or a swipe a plugin reports counts at most this often, and only after the user touched the screen
const HELLO_WAIT = 8000;
const RETRY_MS = 30_000;
const THEMES = ['default', 'amoled', 'midnight', 'warm', 'graphite', 'white', 'instrument', 'terminal', 'neumorphism', 'depth'];

// The same policy for the wrapper and the plugin's document (the plugin's inherits the wrapper's anyway). No 'unsafe-eval':
// pushed text is never turned into code by eval. frame-ancestors does nothing in a meta CSP and is not relied on.
export const PLUGIN_CSP = "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data:; font-src data:; media-src data:; connect-src 'none'; frame-src 'none'; child-src 'none'; worker-src 'none'; form-action 'none'; base-uri 'none'; manifest-src 'none'";

// What runs in the plugin's frame before any plugin byte: it hides WebRTC from the plugin's own window (connect-src does not
// cover WebRTC), defines window.phonebox, sends the port to the panel, and removes its own <script>. The WebRTC step is a
// courtesy, NOT a control: a plugin can make a child frame (about:srcdoc children are not subject to frame-src) whose window
// has the real RTCPeerConnection. WebRTC stays a residual channel (docs/PLUGINS-DESIGN.md section 7, PRIVACY.md).
export const PLUGIN_PRELUDE = `(function(){
var T='__PB_TOKEN__',FEATURES=['push','state','options','theme','lang','strings','goto','attention'],ch=new MessageChannel(),port=ch.port1,subs={},data={},pend={},fields=[],asking=false;
['RTCPeerConnection','webkitRTCPeerConnection','mozRTCPeerConnection','RTCDataChannel','RTCSessionDescription','RTCIceCandidate'].forEach(function(n){try{Object.defineProperty(window,n,{value:undefined,configurable:false,writable:false})}catch(e){}});
function fill(to,from){for(var k in to)delete to[k];if(from&&typeof from==='object')for(var j in from)if(Object.prototype.hasOwnProperty.call(from,j))Object.defineProperty(to,j,{value:from[j],enumerable:true,writable:true,configurable:true})}
function fire(kind){var l=(subs[kind]||[]).slice();for(var i=0;i<l.length;i++){try{l[i](data[kind])}catch(e){console.error(e)}}}
var api=window.phonebox={api:1,lang:'en',dir:'ltr',theme:'default',options:{},strings:{},data:data,
on:function(k,f){k=String(k);if(typeof f!=='function')return;(subs[k]=subs[k]||[]).push(f);if(data[k]!==undefined){try{f(data[k])}catch(e){console.error(e)}}},
t:function(key){var k=String(key),v=api.strings[k];if(v===undefined)v=api.strings['ui.'+k];return v===undefined?k:String(v)},
has:function(n){n=String(n);return FEATURES.indexOf(n)>=0||fields.indexOf(n)>=0},
goto:function(p){if(typeof p==='number'||typeof p==='string')port.postMessage({k:'goto',page:p})},
attention:function(on){asking=on===true;port.postMessage({k:'attention',on:asking})}};
function look(m){api.theme=String(m.theme||'default');document.documentElement.setAttribute('data-theme',api.theme);data.theme=api.theme}
port.onmessage=function(e){var m=e.data;if(!m||typeof m!=='object')return;
if(m.k==='init'){api.lang=String(m.lang||'en');api.dir=m.dir==='rtl'?'rtl':'ltr';data.lang=api.lang;document.documentElement.lang=api.lang;document.documentElement.dir=api.dir;
look(m);fill(api.options,m.options);fill(api.strings,m.strings);data.options=api.options;fields=Array.isArray(m.fields)?m.fields.map(String):[];fire('options');fire('theme');fire('lang')}
else if(m.k==='options'){fill(api.options,m.options);data.options=api.options;fire('options')}
else if(m.k==='theme'){look(m);fire('theme')}
else if(m.k==='data'&&(m.kind==='push'||m.kind==='state')&&m.value&&typeof m.value==='object'){var p=pend[m.kind]||(pend[m.kind]={});
for(var k in m.value)if(Object.prototype.hasOwnProperty.call(m.value,k))Object.defineProperty(p,k,{value:m.value[k],enumerable:true,writable:true,configurable:true});
if(m.more)return;pend[m.kind]=null;data[m.kind]=p;fire(m.kind)}};
var touched=-1e9,tt=0,touch=function(){var now=performance.now();if(now-touched<1000)return;touched=now;clearTimeout(tt);tt=setTimeout(function(){port.postMessage({k:'touch'})},60)};
addEventListener('pointerup',touch,{capture:true,passive:true});addEventListener('touchend',touch,{capture:true,passive:true});
var sw=null,keeps=function(n){for(;n&&n.nodeType===1;n=n.parentElement){if(n.matches('input,textarea,select,[contenteditable]'))return true;var cs=getComputedStyle(n),ta=cs.touchAction;
if(ta!=='auto'&&ta!=='manipulation'&&!/pan-(x|left|right)/.test(ta))return true;if(/auto|scroll/.test(cs.overflowX)&&n.scrollWidth>n.clientWidth)return true}return false},
after=function(e,f){setTimeout(function(){f(e.defaultPrevented)},0)};
addEventListener('touchstart',function(e){var s=sw=e.touches.length===1&&!keeps(e.target)?{x:e.touches[0].screenX,y:e.touches[0].screenY,t:Date.now()}:null;
after(e,function(no){if(no&&s)s.no=1})},{capture:true,passive:true});
addEventListener('touchmove',function(e){var s=sw;if(e.touches.length!==1)sw=null;after(e,function(no){if(no&&s)s.no=1})},{capture:true,passive:true});
addEventListener('touchcancel',function(){sw=null},{capture:true,passive:true});
addEventListener('touchend',function(e){var s=sw,t=Date.now();sw=null;if(!s||e.changedTouches.length!==1)return;var dx=e.changedTouches[0].screenX-s.x,dy=e.changedTouches[0].screenY-s.y;
after(e,function(no){if(!no&&!s.no&&t-s.t<700&&Math.abs(dx)>=40&&Math.abs(dx)>Math.abs(dy)*1.3){clearTimeout(tt);port.postMessage({k:'swipe',dir:dx<0?1:-1})}})},{capture:true,passive:true});
addEventListener('pagehide',function(){if(asking){asking=false;port.postMessage({k:'attention',on:false})}});
parent.postMessage({pbp:'hello',t:T},'*',[ch.port2]);
var me=document.currentScript;if(me&&me.parentNode)me.parentNode.removeChild(me);
})();`;

// The panel-written frame around the plugin's. It holds no plugin bytes: it makes the inner frame when the panel sends the
// document over its own port, forwards the inner frame's hello (the port) once, and reports a second load of the inner
// frame (it was navigated or replaced) and a CSP violation of frame-src or child-src.
export const PLUGIN_WRAPPER = `<!doctype html><meta charset="utf-8"><meta http-equiv="Content-Security-Policy" content="__CSP__"><style>html,body{margin:0;height:100%;overflow:hidden;background:transparent}iframe{display:block;width:100%;height:100%;border:0;background:transparent}</style><body><script>(function(){
var T='__PB_TOKEN__',ch=new MessageChannel(),p=ch.port1,inner=null,loads=0,relayed=false;
document.addEventListener('securitypolicyviolation',function(e){var d=String(e.effectiveDirective||e.violatedDirective||'').split(' ')[0];if(d==='frame-src'||d==='child-src')p.postMessage({k:'violation',d:d})});
p.onmessage=function(e){var m=e.data;if(!m||m.k!=='doc'||inner||typeof m.doc!=='string')return;
inner=document.createElement('iframe');inner.setAttribute('sandbox','allow-scripts');inner.setAttribute('referrerpolicy','no-referrer');
inner.addEventListener('load',function(){loads++;if(loads>1)p.postMessage({k:'moved'})});
inner.srcdoc=m.doc;document.body.appendChild(inner)};
addEventListener('message',function(e){var m=e.data;if(!inner||e.source!==inner.contentWindow||!m||m.pbp!=='hello')return;
if(relayed||e.ports.length!==1){p.postMessage({k:'moved'});return}relayed=true;p.postMessage({k:'inner',t:m.t},[e.ports[0]])});
parent.postMessage({pbw:'hello',t:T},'*',[ch.port2]);
})();<\/script>`;

const rand = () => Array.from(crypto.getRandomValues(new Uint8Array(16)), (b) => b.toString(16).padStart(2, '0')).join('');

/** The document the plugin's frame loads: the policy, the prelude (with this frame's token), then the widget's own markup. The
 *  values written into the <html> tag are checked against closed lists, so no text of a plugin or a setting reaches it. */
export function pluginDocument(body, token, lang, dir, theme) {
  const safeLang = /^[A-Za-z-]{2,10}$/.test(lang) ? lang : 'en';
  const safeTheme = THEMES.includes(theme) ? theme : 'default';
  return '<!doctype html><html lang="' + safeLang + '" dir="' + (dir === 'rtl' ? 'rtl' : 'ltr') + '" data-theme="' + safeTheme + '">'
    + '<meta charset="utf-8"><meta http-equiv="Content-Security-Policy" content="' + PLUGIN_CSP + '">'
    + '<meta name="viewport" content="width=device-width,initial-scale=1"><meta name="color-scheme" content="dark light">'
    + '<style>:root{color-scheme:dark}html[data-theme=white]{color-scheme:light}html,body{margin:0;height:100%;background:transparent;color:#eef2f6;'
    + 'font-family:Roboto,"Segoe UI",system-ui,sans-serif;overflow:hidden}html[data-theme=white]{color:#1b2733}</style>'
    + '<script>' + PLUGIN_PRELUDE.replace('__PB_TOKEN__', token) + '<\/script>' + body;
}

// ---------------------------------------------------------------- the sandbox: wrapper frame, ports, limits
/**
 * Puts the wrapper frame into `parent` and, once the wrapper has said hello, sends it `innerDoc`. `on` gets:
 *  ready()      the plugin's prelude said hello with the right token: the port to it is open
 *  message(m)   a message from the plugin (size and rate limited)
 *  moved()      the plugin's document was replaced or said hello twice
 *  violation(d) the wrapper saw a frame-src or child-src violation (a navigation was refused)
 * Returns { frame, ready, send(m), close() }.
 */
function openSandbox(parent, innerDoc, innerToken, on) {
  const wrapToken = rand();
  const frame = h('iframe', 'html-frame plugin-frame');
  frame.setAttribute('sandbox', 'allow-scripts');
  frame.setAttribute('referrerpolicy', 'no-referrer');
  frame.srcdoc = PLUGIN_WRAPPER.replace('__CSP__', PLUGIN_CSP).replace('__PB_TOKEN__', wrapToken);
  let wport = null, iport = null, dead = false, muted = 0, stamp = 0, count = 0;
  const box = {
    frame,
    get ready() { return !!iport && !dead; },
    send(m) { if (iport && !dead) try { iport.postMessage(m); } catch (_) {} },
    close() {
      dead = true;
      window.removeEventListener('message', onWindow);
      for (const p of [wport, iport]) { try { if (p) { p.onmessage = null; p.close(); } } catch (_) {} }
      wport = iport = null;
      frame.remove();
    },
  };
  // Only the wrapper window, only once, only with its token (a plugin can post to the panel's window too, but cannot be the
  // wrapper and does not know the token). A second hello means the wrapper's document was replaced.
  function onWindow(e) {
    if (dead || e.source !== frame.contentWindow) return;
    const m = e.data;
    if (!m || m.pbw !== 'hello' || m.t !== wrapToken) return;
    if (wport || e.ports.length !== 1) { on.moved(); return; }
    wport = e.ports[0];
    wport.onmessage = onWrapper;
    wport.postMessage({ k: 'doc', doc: innerDoc });
  }
  function onWrapper(e) {
    const m = e.data;
    if (dead || !m || typeof m !== 'object') return;
    if (m.k === 'inner') {
      // the first hello of the plugin's own document, with the token only its prelude had
      if (!iport && m.t === innerToken && e.ports.length === 1) { iport = e.ports[0]; iport.onmessage = onPlugin; on.ready(); }
      else on.moved();
    } else if (m.k === 'moved') on.moved();
    else if (m.k === 'violation') on.violation(m.d);
  }
  function onPlugin(e) {
    if (dead) return;
    const now = performance.now();
    if (now < muted) return;
    if (now - stamp > 1000) { stamp = now; count = 0; }
    if (++count > MAX_RATE) { muted = now + MUTE_MS; return; }
    const m = e.data;
    if (!m || typeof m !== 'object' || typeof m.k !== 'string') return;
    let size;
    try { size = JSON.stringify(m).length; } catch (_) { return; }
    if (size > MAX_IN) return;
    on.message(m);
  }
  window.addEventListener('message', onWindow);
  parent.append(frame);
  return box;
}

// ---------------------------------------------------------------- the start-up self-test (D4)
// A plugin frame that is made to navigate must be refused by the wrapper's CSP. The test frame sets its location to a data:
// address (nothing leaves this phone whatever happens) and the engine must report a frame-src or child-src violation.
// Without one, plugins are off on this device for the session. Two tries, so a slow start does not switch them off.
let selfTestRun = null;
export function pluginsAllowed() {
  if (!selfTestRun) selfTestRun = (async () => (await selfTestOnce(5000)) || (await selfTestOnce(10000)))();
  return selfTestRun;
}
export function resetSelfTest() { selfTestRun = null; }

function selfTestOnce(wait) {
  return new Promise((resolve) => {
    const holder = h('div', 'plugin-selftest');
    holder.setAttribute('aria-hidden', 'true');
    document.body.append(holder);
    const token = rand();
    let done = false, timer = 0, sb = null, hello = false, early = false;
    const finish = (ok) => {
      if (done) return;
      done = true;
      clearTimeout(timer);
      sb?.close();
      holder.remove();
      resolve(ok);
    };
    const body = '<script>setTimeout(function(){location.href="data:text/html,x"},0)<\/script>';
    sb = openSandbox(holder, pluginDocument(body, token, 'en', 'ltr', 'default'), token, {
      // the violation counts only once the plugin's own frame has loaded and said hello (whichever of the two messages the panel
      // sees first): a wrapper whose policy stops its inner frame from being made at all reports a violation too, and
      // proves nothing about navigation
      ready() { hello = true; if (early) finish(true); }, message() {}, moved() {},
      violation(d) { if (d === 'frame-src' || d === 'child-src') { if (hello) finish(true); else early = true; } },
    });
    timer = setTimeout(() => finish(false), wait);
  });
}

// ---------------------------------------------------------------- recovery from a hang or a crash (per plugin, per device)
// While a plugin's frame exists the panel keeps `running <id>@<rev>` in its own storage; a clean end (the layout is rebuilt,
// the panel goes to the background or closes) clears it. A marker still set at start means the last run ended some other way
// (a hang reload, a crashed renderer, a kill) and counts once for that plugin; two in a row suspend the plugin on this phone
// until its revision changes or it is switched off and on in Settings. A third start in a row with a marker set starts the
// panel in safe mode: every plugin off for that session, so one bad plugin cannot keep it in a reload loop.
const RUN = 'pb-plugin-run', UNCLEAN = 'pb-plugin-unclean', HELD = 'pb-plugin-suspended', STARTS = 'pb-plugin-starts';
const CLEAN_AFTER = 60_000; // a run counts as clean only when its frame lived this long: a plugin that hangs a minute after
                            // the layout was rebuilt must still be caught on the second reload
const running = new Map(); // "id@rev" -> { n: frames now alive, since }
const live = new Set();    // the instances of this session
let safeMode = false, recovered = false;

// Plugin ids are keys of these stored objects, and "constructor" is a valid id: read them as dictionaries without a
// prototype, so no id can find something that is not its own. (The settings preview shares this storage with the panel it
// frames and must not count its own frames as a hang, so it keeps none of this.)
const dict = (v) => {
  const d = Object.create(null);
  if (v && typeof v === 'object' && !Array.isArray(v)) for (const k of Object.keys(v)) d[k] = v[k];
  return d;
};
const load = (key) => dict(store.get(key, {}));
const uncleanStarts = () => load(UNCLEAN);

function recover() {
  if (recovered) return;
  recovered = true;
  if (PREVIEW) return;
  const markers = Object.keys(load(RUN));
  const unclean = uncleanStarts();
  const held = load(HELD);
  // consecutive: a plugin whose marker is not set at this start ended its last run cleanly (or did not run), which breaks its run
  const marked = new Set(markers.map((key) => key.slice(0, key.lastIndexOf('@'))));
  for (const id of Object.keys(unclean)) if (!marked.has(id)) delete unclean[id];
  for (const key of markers) {
    const at = key.lastIndexOf('@');
    const id = key.slice(0, at), rev = key.slice(at + 1);
    unclean[id] = (unclean[id] || 0) + 1;
    if (unclean[id] >= 2) held[id] = { rev, why: 'hang' };
  }
  const starts = markers.length ? (Number(store.get(STARTS, 0)) || 0) + 1 : 0;
  safeMode = starts >= 3;
  store.set(UNCLEAN, unclean);
  store.set(HELD, held);
  store.set(STARTS, starts);
  store.set(RUN, {});
  // a panel in the background is not hung: its markers are cleared while hidden and set again when it is shown
  document.addEventListener('visibilitychange', () => { if (document.hidden) store.set(RUN, {}); else writeMarkers(); });
  addEventListener('pagehide', () => store.set(RUN, {}));
}
function writeMarkers() {
  if (PREVIEW) return;
  // a hidden panel is not a hang: a frame that starts while it is hidden (a bundle that arrived late) leaves no marker until it is shown
  if (document.hidden) { store.set(RUN, {}); return; }
  const m = {};
  for (const key of running.keys()) m[key] = running.get(key).since;
  store.set(RUN, m);
}
function mark(id, rev) {
  const key = id + '@' + rev;
  const r = running.get(key);
  if (r) r.n++; else running.set(key, { n: 1, since: Date.now() });
  writeMarkers();
}
function unmark(id, rev) {
  const key = id + '@' + rev;
  const r = running.get(key);
  if (!r) return;
  const lived = Date.now() - r.since;
  if (--r.n <= 0) running.delete(key);
  writeMarkers();
  // a clean end of a run that lasted: the plugin's run of unclean starts is over
  if (lived >= CLEAN_AFTER && !PREVIEW) {
    const unclean = uncleanStarts();
    if (unclean[id]) { delete unclean[id]; store.set(UNCLEAN, unclean); }
    store.set(STARTS, 0);
  }
}
/** Why the plugin is suspended on this phone ('hang' or 'navigated'), or '' when it is not (a new revision lifts it). */
function suspension(id, rev) {
  if (PREVIEW) return '';
  const held = load(HELD);
  const s = held[id];
  if (!s) return '';
  if (s.rev === rev) return s.why;
  delete held[id];
  store.set(HELD, held);
  return '';
}
function suspend(id, rev, why) {
  if (PREVIEW) return;
  const held = load(HELD);
  held[id] = { rev, why };
  store.set(HELD, held);
}
function forget(id) {
  if (PREVIEW) return;
  const held = load(HELD);
  const unclean = uncleanStarts();
  if (held[id] || unclean[id]) { delete held[id]; delete unclean[id]; store.set(HELD, held); store.set(UNCLEAN, unclean); }
}

/**
 * Whether this client can get itself out of a plugin that freezes the page. A busy loop in a plugin freezes the panel's own
 * code too, so the way out is the client's own. The Android app (10 and later) ends a renderer that stops answering and the
 * panel loads again with the plugin's marker set (Bridge.pluginRecovery says so); an Android app without that, an older
 * Android and the iOS app cannot, so no plugin runs there and nothing is fetched. A browser panel, the settings preview and
 * the web demo have no app around them: the person at the screen closes or reloads the tab.
 */
export function pluginRecoveryAvailable(env = { bridge, ios: window.__phoneboxIOS === true }) {
  if (env.bridge) {
    try { return typeof env.bridge.pluginRecovery === 'function' && env.bridge.pluginRecovery() === true; } catch (_) { return false; }
  }
  return env.ios !== true;
}

// ---------------------------------------------------------------- the bundle
const bundles = new Map(); // "id@rev@lang" -> Promise<bundle>
function loadBundle(entry, lang) {
  const key = entry.id + '@' + entry.rev + '@' + lang;
  let p = bundles.get(key);
  if (!p) {
    for (const k of [...bundles.keys()]) if (k.startsWith(entry.id + '@') && !k.startsWith(entry.id + '@' + entry.rev + '@')) bundles.delete(k);
    p = api('/plugin?id=' + encodeURIComponent(entry.id) + '&v=' + encodeURIComponent(entry.rev) + '&lang=' + encodeURIComponent(lang), 'GET', 15000);
    bundles.set(key, p);
    p.catch(() => { if (bundles.get(key) === p) bundles.delete(key); });
  }
  return p;
}

const TYPE = /^plugin:([a-z0-9][a-z0-9-]{1,39}):([a-z0-9][a-z0-9-]{0,23})$/;
const own = (o, k) => !!o && Object.prototype.hasOwnProperty.call(o, k);

/** The options the widget was saved with, checked against what the plugin declared: only declared keys, each of its type,
 *  anything else replaced by the default. */
export function pluginOptions(schema, saved) {
  const out = {};
  for (const s of Array.isArray(schema) ? schema : []) {
    if (!s || typeof s.key !== 'string') continue;
    Object.defineProperty(out, s.key, { value: fitOption(s, own(saved, s.key) ? saved[s.key] : undefined), enumerable: true, writable: true, configurable: true });
  }
  return out;
}
function fitOption(s, v) {
  const choices = Array.isArray(s.choices) ? s.choices : [];
  switch (s.type) {
    case 'bool': return typeof v === 'boolean' ? v : s.default;
    case 'number': {
      const n = typeof v === 'number' ? v : typeof v === 'string' && v.trim() !== '' ? Number(v) : NaN;
      if (!Number.isFinite(n)) return s.default;
      let r = n;
      if (typeof s.min === 'number') r = Math.max(r, s.min);
      if (typeof s.max === 'number') r = Math.min(r, s.max);
      return r;
    }
    case 'select': return typeof v === 'string' && choices.includes(v) ? v : s.default;
    case 'multi': return Array.isArray(v) && v.every((x) => choices.includes(x)) ? [...new Set(v)] : s.default;
    case 'color': return typeof v === 'string' && /^#([0-9a-f]{3}|[0-9a-f]{6})$/i.test(v) ? v : s.default;
    // as long as the manifest lets a default be: a plugin's own long text must come through whole
    case 'text': case 'textarea': return typeof v === 'string' ? v.slice(0, 16000) : s.default;
    case 'lines': return typeof v === 'string' ? v.slice(0, 16000) : Array.isArray(v) && v.every((x) => typeof x === 'string') ? v.slice(0, 100).map((x) => x.slice(0, 200)) : s.default;
    default: return s.default;
  }
}

// ---------------------------------------------------------------- the data a plugin may read
const matches = (patterns, key) => patterns.some((p) => (p.endsWith('*') ? key.startsWith(p.slice(0, -1)) : key === p));
const cleanReads = (reads) => ({
  push: (Array.isArray(reads?.push) ? reads.push : []).filter((p) => typeof p === 'string' && p.length <= 65),
  // never a field outside the vocabulary, whatever the bundle says
  state: (Array.isArray(reads?.state) ? reads.state : []).filter((f) => PLUGIN_VOCABULARY.includes(f)),
});

/** The pushed values whose key a pattern allows: { key: { data, at } }, never anything else of the item. */
export function pluginPush(patterns, items = D.push) {
  const out = {};
  if (!patterns.length || !items) return out;
  for (const key of Object.keys(items)) {
    const it = items[key];
    if (!matches(patterns, key) || !it || typeof it !== 'object') continue;
    // an own entry even for "__proto__", which a plain assignment would turn into the object's prototype
    Object.defineProperty(out, key, { value: { data: it.data, at: it.at }, enumerable: true, writable: true, configurable: true });
  }
  return out;
}
/** The declared fields of the live state (the agent's own media reading), and no other. */
export function pluginState(fields, state = D.state) {
  const out = {};
  if (state) for (const f of fields) if (state[f] !== undefined) out[f] = state[f];
  return out;
}
/** A value split into messages of about `limit` bytes; one value over it alone is replaced by { truncated: true }. */
export function chunked(value, limit = MAX_CHUNK) {
  const parts = [];
  let part = {}, size = 0, any = false;
  for (const key of Object.keys(value)) {
    let item = value[key], n = 0;
    try { n = JSON.stringify(item).length + key.length; } catch (_) { item = { truncated: true }; }
    if (n > limit) { item = { truncated: true }; n = 32; }
    if (any && size + n > limit) { parts.push(part); part = {}; size = 0; any = false; }
    Object.defineProperty(part, key, { value: item, enumerable: true, writable: true, configurable: true });
    size += n;
    any = true;
  }
  parts.push(part);
  return parts;
}

const currentTheme = () => (THEMES.includes(document.body.dataset.theme) ? document.body.dataset.theme : 'default');
const noop = { needs: ['state', 'push'], update() {}, destroy() {} };

W['plugin:*'] = {
  needs: ['state', 'push'],
  create(box, { o, page, w, attention }) {
    recover();
    box.classList.add('w-plugin');
    const say = (key, vars) => box.replaceChildren(h('div', 'empty plugin-note', t(key, vars)));
    const spec = TYPE.exec(w.type);
    if (!spec) { say('panel.plugin.off', { id: String(w.type).slice(0, 80) }); return noop; }
    const [, id, widget] = spec;
    const entry = (Array.isArray(cfg.plugins) ? cfg.plugins : []).find((p) => p && p.id === id);
    // a plugin that is off, changed, not approved, removed, or not used by this phone's pages is not announced at all: the
    // phone cannot tell those apart, and a new switch-on starts clean
    if (!entry || typeof entry.rev !== 'string' || !Array.isArray(entry.widgets) || !entry.widgets.includes(widget)) {
      // only the plugin's absence lifts a suspension: a stale placement of a widget id it no longer has must not
      if (!entry) forget(id);
      say('panel.plugin.off', { id });
      return noop;
    }
    if (!pluginRecoveryAvailable()) { say('panel.plugin.recovery'); return noop; }
    if (safeMode) { say('panel.plugin.safe'); return noop; }
    if (!PLUGIN_API.includes(entry.api)) { say('panel.plugin.update'); return noop; }
    const held = suspension(id, entry.rev);
    if (held) { say(held === 'navigated' ? 'panel.plugin.left' : 'panel.plugin.paused'); return noop; }

    let sb = null, gone = false, marked = false, reads = null, timers = new Set(), lastGoto = -1e9, lastGesture = -1e9;
    const sent = { state: '', push: '' }, last = { state: -1e9, push: -1e9 }, due = { state: 0, push: 0 };
    const later = (f, ms) => { const id2 = setTimeout(() => { timers.delete(id2); f(); }, ms); timers.add(id2); return id2; };
    const stop = () => {
      for (const x of timers) clearTimeout(x);
      timers.clear();
      sb?.close();
      sb = null;
      if (marked) { marked = false; unmark(id, entry.rev); }
    };
    const halt = (why) => {
      gone = true; // a bundle still on its way, or a retry, must not mount a frame of a plugin that is off now
      stop();
      attention?.(false); // a card that asked to be shown must not keep a Smart Stack on a frame that is gone
      say(why === 'navigated' ? 'panel.plugin.left' : 'panel.plugin.paused');
    };
    const inst = {
      needs: ['state', 'push'],
      id, rev: entry.rev, halt,
      update(kind) { if (kind === 'state' || kind === 'push') queue(kind); },
      theme() { sb?.send({ k: 'theme', theme: currentTheme() }); },
      destroy() { gone = true; live.delete(inst); stop(); },
    };
    live.add(inst);

    // one data message a second per kind, the newest; nothing sent when it would be the same as the last one
    function queue(kind) {
      if (!sb?.ready || gone) return;
      const wait = last[kind] + DATA_GAP - performance.now();
      if (wait <= 0) push(kind);
      else if (!due[kind]) due[kind] = later(() => { due[kind] = 0; push(kind); }, wait);
    }
    function push(kind) {
      if (!sb?.ready || !reads) return;
      const value = kind === 'push' ? pluginPush(reads.push) : pluginState(reads.state);
      const key = JSON.stringify(value);
      if (key === sent[kind]) return;
      sent[kind] = key;
      last[kind] = performance.now();
      const parts = chunked(value);
      parts.forEach((part, i) => sb.send({ k: 'data', kind, value: part, more: i < parts.length - 1 }));
    }

    function mount(bundle, lang) {
      const bw = bundle && bundle.id === id && bundle.rev === entry.rev && PLUGIN_API.includes(bundle.api) && own(bundle.widgets, widget) ? bundle.widgets[widget] : null;
      if (!bw || typeof bw.doc !== 'string') { fail(); return; }
      reads = cleanReads(bundle.reads);
      const dir = lang === 'ar' || lang === 'fa' ? 'rtl' : 'ltr';
      const theme = currentTheme();
      const base = lang.includes('-') ? lang.slice(0, lang.indexOf('-')) : lang;
      const strings = {};
      for (const code of ['en', base, lang]) {
        const set = own(bundle.strings, code) ? bundle.strings[code] : null;
        if (set && typeof set === 'object') for (const k of Object.keys(set)) if (typeof set[k] === 'string') Object.defineProperty(strings, k, { value: set[k], enumerable: true, writable: true, configurable: true });
      }
      const options = pluginOptions(bw.options, o);
      const token = rand();
      let early = false; // a refusal the panel heard before the frame's hello: a navigation if the frame then says hello
      box.replaceChildren();
      mark(id, entry.rev);
      marked = true;
      sb = openSandbox(box, pluginDocument(bw.doc, token, lang, dir, theme), token, {
        ready() {
          clearTimeout(hello);
          if (early) { trip(); return; }
          sb.send({ k: 'init', api: 1, lang, dir, theme: currentTheme(), options, strings, fields: reads.state.map((f) => 'state.' + f) });
          push('state');
          push('push');
        },
        message,
        moved() { trip(); },
        // a refused navigation of a frame that was running (or that says hello after it); a frame that could not be made at all
        // never says hello and is "not available"
        violation(d) { if (d === 'frame-src' || d === 'child-src') { if (sb?.ready) trip(); else early = true; } },
      });
      const hello = later(() => { if (sb && !sb.ready) { stop(); fail(); } }, HELLO_WAIT);
    }

    // the plugin's document was replaced or tried to navigate: every frame of this plugin goes, and it stays off on this phone
    function trip() {
      suspend(id, entry.rev, 'navigated');
      for (const other of [...live]) if (other.id === id) other.halt('navigated');
    }
    const onScreen = () => !gone && pages[curPage] === page && !box.closest('.stack-item:not(.active)');
    // The user's own touch, which a plugin cannot fake: the browser's user activation reaches this window (and every window
    // above the one that was touched) only from a real tap or key, never from script, and lasts a few seconds. A page without
    // the API counts nothing. Messages from the plugin are otherwise untrusted: it can take hold of its own port.
    const userActive = () => navigator.userActivation?.isActive === true;
    function message(m) {
      if (gone) return;
      if (m.k === 'goto') {
        // only from the page on screen, one every 3 seconds, only a page that exists (an id or a number), and only a page
        // other than this one: going to the page already shown would restart the idle timer for nothing
        const ref = m.page;
        if (!onScreen() || performance.now() - lastGoto < GOTO_GAP) return;
        if (!((typeof ref === 'number' && Number.isInteger(ref)) || (typeof ref === 'string' && ref.length <= 64))) return;
        const n = resolvePage(ref);
        if (n < 0 || n === curPage) return;
        lastGoto = performance.now();
        gotoPageRef(ref);
      } else if (m.k === 'attention') {
        // in a Smart Stack: show this card while it asks (#1491); anywhere else the call does nothing
        attention?.(m.on === true);
      } else if (m.k === 'touch' || m.k === 'swipe') {
        // a plugin that reported touches forever would hold off the idle return, the dim and the rules (and burn an OLED in):
        // only while the user really touched the screen, from the page on screen, one every three seconds
        if (pages[curPage] !== page || !userActive() || performance.now() - lastGesture < GESTURE_GAP) return;
        // one report per finished gesture: a swipe is sent instead of the touch it ends with; with the page swipe off it is a touch
        if (m.k === 'touch') { lastGesture = performance.now(); noteFrameTouch(); }
        else if (m.dir === 1 || m.dir === -1) { lastGesture = performance.now(); if (o.swipe === true) frameSwipe(m.dir); else noteFrameTouch(); }
      }
    }

    // not available now (bundle not fetched, not understood): shown, and asked for again while the widget stays
    function fail() {
      // asked for again next time, not answered from the cache with what was not right
      for (const k of [...bundles.keys()]) if (k.startsWith(id + '@')) bundles.delete(k);
      say('panel.plugin.unavailable');
      if (!gone) later(start, RETRY_MS);
    }
    async function start() {
      if (gone) return;
      const lang = I18n ? I18n.getLang() : 'en';
      let ok = false, bundle = null;
      try {
        ok = await pluginsAllowed();
        if (ok && !gone) bundle = await loadBundle(entry, lang);
      } catch (_) { bundle = null; }
      if (gone) return;
      if (!ok) { say('panel.plugin.engine'); return; }
      if (!bundle) { fail(); return; }
      mount(bundle, lang);
    }
    say('panel.plugin.loading');
    start();
    return inst;
  },
};
