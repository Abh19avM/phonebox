// What a plugin's frame cannot do (#40, docs/PLUGINS-DESIGN.md sections 5 and 7): navigate (the wrapper frame's frame-src
// refuses it before a request leaves, also for an address that answers 204), make requests of its own, reach the panel,
// forge the messages the panel trusts, or keep a document that was replaced. And that the panel's new code stays inside what
// Chromium 80 parses: the prelude and the wrapper are template text, which syntax-level.spec.js does not look into.
const { test, expect } = require('@playwright/test');

const REV = '0123456789abcdef';
const PROBE = 'http://plugin-probe.invalid';
const bundleOf = (doc) => ({
  id: 'weather-station', version: '1.0.0', rev: REV, api: 1, icon: 'data:image/png;base64,AAAA',
  reads: { push: ['weather-station.*'], state: [] }, widgets: { outdoor: { doc, options: [] } }, strings: { en: {} },
});
const widget = { id: 'w', type: 'plugin:weather-station:outdoor', x: 0, y: 0, w: 6, h: 5 };

/** Opens the panel with one plugin widget whose document is `doc`, and counts every request to the probe address. */
async function open(page, doc, { storage = {}, before } = {}) {
  const probes = [];
  await page.route(`${PROBE}/**`, async (route) => {
    probes.push(route.request().url());
    const status = route.request().url().includes('hit204') ? 204 : 200;
    await route.fulfill({ status, contentType: 'text/html', body: status === 204 ? '' : '<script>parent.postMessage("escaped","*")</script>' });
  });
  await page.route('**/api/plugin?*', (route) => route.fulfill({ json: bundleOf(doc) }));
  await page.addInitScript(({ storage }) => {
    if (window !== top) return;
    if (sessionStorage.getItem('seeded')) return;
    sessionStorage.setItem('seeded', '1');
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, rules: [], shortcuts: [],
      plugins: [{ id: 'weather-station', rev: '0123456789abcdef', api: 1, widgets: ['outdoor'] }],
      pages: [{ id: 'one', title: 'One', enabled: true, widgets: [{ id: 'w', type: 'plugin:weather-station:outdoor', x: 0, y: 0, w: 6, h: 5 }] },
        { id: 'two', title: 'Two', enabled: true, widgets: [{ id: 'c', type: 'clock', x: 0, y: 0, w: 6, h: 4 }] }] }));
    for (const [k, v] of Object.entries(storage)) localStorage.setItem(k, JSON.stringify(v));
  }, { storage });
  if (before) await before(page);
  await page.goto('/panel/');
  return probes;
}
/** The plugin's own document, inside the wrapper frame of the widget (the start-up self-test has a frame pair of its own). */
async function pluginFrame(page) {
  const outer = page.locator('.w-plugin iframe.plugin-frame').first();
  await expect(outer).toBeAttached({ timeout: 15000 });
  const wrapper = await (await outer.elementHandle()).contentFrame();
  await expect.poll(() => wrapper.childFrames().length, { timeout: 15000 }).toBe(1);
  return wrapper.childFrames()[0];
}
const note = (page) => page.locator('.w-plugin .plugin-note').first();
const LEFT = 'This plugin tried to leave its sandbox';
const current = (page) => page.evaluate(async () => (await import('/panel/main.js')).curPage);

// the plugin does `what` a moment after it loads, so the prelude's hello has been seen first
const after = (what) => `<div id="t">x</div><script>setTimeout(function(){ ${what} }, 150);<\/script>`;

for (const [name, what] of [
  ['location.href to an address that answers 200', `location.href = '${PROBE}/hit200';`],
  ['location.href to an address that answers 204', `location.href = '${PROBE}/hit204';`],
  ['location.replace', `location.replace('${PROBE}/hit200');`],
  ['a meta refresh made by script', `var m = document.createElement('meta'); m.httpEquiv = 'refresh'; m.content = '0;url=${PROBE}/hit204'; document.head.appendChild(m);`],
  ['a link clicked by script', `var a = document.createElement('a'); a.href = '${PROBE}/hit200'; document.body.appendChild(a); a.click();`],
  ['a data: address', `location.href = 'data:text/html,<b>x</b>';`],
]) {
  test(`${name} sends no request, and the panel takes the plugin off`, async ({ page }) => {
    const probes = await open(page, after(what));
    await expect(note(page)).toHaveText(LEFT, { timeout: 15000 });
    await page.waitForTimeout(500);
    expect(probes).toEqual([]);
    await expect(page.locator('.w-plugin iframe')).toHaveCount(0); // the frame is removed, not left as an error page
    // it stays off on this phone: a reload shows the same words, and no frame is made
    await page.reload();
    await expect(note(page)).toHaveText(LEFT);
    await expect(page.locator('.w-plugin iframe')).toHaveCount(0);
  });
}

// The plugin's first script navigates at once, with no timer: before the panel has had a turn after the hello. The prelude says
// hello first, so the panel knows the frame; the refusal comes after it, and the panel takes the plugin off. Whatever the order,
// nothing is requested and no data reaches the frame.
for (const [name, what] of [
  ['location.href', `location.href = '${PROBE}/hit204';`],
  ['location.replace of a data: address', `location.replace('data:text/html,<b>x</b>');`],
  ['a blob: address', `location.href = URL.createObjectURL(new Blob(['<b>x</b>'], { type: 'text/html' }));`],
]) {
  test(`${name} set by the plugin's first script, with no timer, is stopped and nothing arrives`, async ({ page }) => {
    const probes = await open(page, `<div id="t">x</div><script>window.__heard = 0; phonebox.on('push', function () { window.__heard++; }); ${what}<\/script>`);
    await expect(note(page)).toHaveText(LEFT, { timeout: 15000 });
    await page.waitForTimeout(500);
    expect(probes).toEqual([]);
    await expect(page.locator('.w-plugin iframe')).toHaveCount(0);
  });
}

// about:blank is not an address that leaves the phone. Chromium refuses it when it is set while the document is still loading (the
// frame stays as it was, and no hello or load tells the panel) and lets it through a moment later (a second load: the plugin is
// taken off). Either way nothing is requested, and no data reaches a document that replaced the plugin.
test('about:blank set by the plugin\'s first script leaves nothing and the panel stays whole', async ({ page }) => {
  const probes = await open(page, `<div id="t">x</div><script>window.__heard = 0; phonebox.on('push', function () { window.__heard++; }); location.href = 'about:blank';<\/script>`);
  await expect(page.locator('.w-plugin')).toBeAttached();
  await page.waitForTimeout(2500);
  expect(probes).toEqual([]);
  expect(await current(page)).toBe(0);
  const text = await page.locator('.w-plugin').first().textContent();
  expect(['', LEFT]).toContain(text);
  if (text === '') await expect(page.locator('.w-plugin iframe.plugin-frame')).toHaveCount(1);
});

test('a navigation to an address on the probe never reaches the network even when repeated', async ({ page }) => {
  const probes = await open(page, after(`for (var i = 0; i < 20; i++) { location.href = '${PROBE}/hit204?' + i; }`));
  await expect(note(page)).toHaveText(LEFT, { timeout: 15000 });
  await page.waitForTimeout(500);
  expect(probes).toEqual([]);
});

test('fetch, XHR, images, WebSocket, WebRTC and sending a form leave nothing', async ({ page }) => {
  const doc = `<div id="t">x</div><script>
window.__out = {};
function done(k, v) { window.__out[k] = v; }
setTimeout(function () {
  fetch('${PROBE}/fetch').then(function () { done('fetch', 'ok'); }, function () { done('fetch', 'blocked'); });
  try { var x = new XMLHttpRequest(); x.open('GET', '${PROBE}/xhr'); x.onerror = function () { done('xhr', 'blocked'); }; x.onload = function () { done('xhr', 'ok'); }; x.send(); } catch (e) { done('xhr', 'threw'); }
  var img = new Image(); img.onerror = function () { done('img', 'blocked'); }; img.onload = function () { done('img', 'ok'); }; img.src = '${PROBE}/img.png';
  try { var ws = new WebSocket('ws://plugin-probe.invalid/ws'); ws.onerror = function () { done('ws', 'blocked'); }; ws.onopen = function () { done('ws', 'ok'); }; } catch (e) { done('ws', 'threw'); }
  done('rtc', typeof RTCPeerConnection + '/' + typeof webkitRTCPeerConnection);
  try { var f = document.createElement('form'); f.action = '${PROBE}/form'; f.method = 'post'; document.body.appendChild(f); f.submit(); done('form', 'submitted'); } catch (e) { done('form', 'threw'); }
  try { var w = window.open('${PROBE}/popup'); done('popup', w ? 'opened' : 'null'); } catch (e) { done('popup', 'threw'); }
  var s = document.createElement('script'); s.src = '${PROBE}/s.js'; s.onerror = function () { done('script', 'blocked'); }; document.head.appendChild(s);
  var l = document.createElement('link'); l.rel = 'stylesheet'; l.href = '${PROBE}/s.css'; l.onerror = function () { done('css', 'blocked'); }; document.head.appendChild(l);
  try { done('eval', String(eval('1+1'))); } catch (e) { done('eval', 'blocked'); }
  try { done('fn', String(new Function('return 1')())); } catch (e) { done('fn', 'blocked'); }
}, 150);
<\/script>`;
  const probes = await open(page, doc);
  const frame = await pluginFrame(page);
  await expect.poll(() => frame.evaluate(() => Object.keys(window.__out || {}).length), { timeout: 10000 }).toBeGreaterThanOrEqual(9);
  const out = await frame.evaluate(() => window.__out);
  expect(out).toMatchObject({ fetch: 'blocked', xhr: 'blocked', img: 'blocked', ws: 'blocked', script: 'blocked', css: 'blocked', eval: 'blocked', fn: 'blocked', popup: 'null' });
  expect(out.rtc).toBe('undefined/undefined');
  await page.waitForTimeout(500);
  expect(probes).toEqual([]);
});

test('a plugin cannot reach the panel: no parent, top or storage, and forged messages change nothing', async ({ page }) => {
  const doc = `<div id="t">x</div><script>
window.__out = {};
function tryit(k, f) { try { window.__out[k] = String(f()); } catch (e) { window.__out[k] = 'threw ' + e.name; } }
setTimeout(function () {
  tryit('parentDoc', function () { return parent.document.title; });
  tryit('topDoc', function () { return top.document.title; });
  tryit('topLocation', function () { return top.location.href; });
  tryit('topNav', function () { top.location = '${PROBE}/top'; return 'no error'; });
  tryit('parentNav', function () { parent.location = '${PROBE}/parent'; return 'no error'; });
  tryit('storage', function () { return localStorage.getItem('pb-demo-config'); });
  tryit('cookie', function () { return document.cookie; });
  tryit('indexedDB', function () { return indexedDB.open('x') ? 'opened' : 'none'; });
  // messages the panel listens for, from the plugin's window to the top window
  top.postMessage({ type: 'phonebox-preview', config: { pages: [] } }, '*');
  top.postMessage({ phonebox: 'goto', page: 'two' }, '*');
  top.postMessage({ phonebox: 'run', id: 'x', frame: 'guess' }, '*');
  top.postMessage({ pbw: 'hello', t: 'guess' }, '*');
  top.postMessage({ pbp: 'hello', t: 'guess' }, '*', [new MessageChannel().port2]);
  tryit('globals', function () { return typeof window.Android + typeof window.__phoneboxIOS; });
}, 150);
<\/script>`;
  const probes = await open(page, doc);
  const frame = await pluginFrame(page);
  await expect.poll(() => frame.evaluate(() => (window.__out || {}).globals), { timeout: 10000 }).toBeTruthy();
  const out = await frame.evaluate(() => window.__out);
  for (const k of ['parentDoc', 'topDoc', 'topLocation', 'storage', 'cookie', 'indexedDB']) expect(out[k]).toMatch(/^threw (SecurityError|DOMException)/);
  await page.waitForTimeout(800);
  expect(probes).toEqual([]);
  // the panel did not move, reload, or take the forged messages
  expect(await current(page)).toBe(0);
  expect(new URL(page.url()).pathname).toBe('/panel/');
  await expect(page.locator('.w-plugin iframe.plugin-frame')).toHaveCount(1);
  await expect(page.locator('.w-plugin .plugin-note')).toHaveCount(0);
});

test('a second hello from the plugin (a forged port) means its document is not the one approved: it is taken off', async ({ page }) => {
  const probes = await open(page, after(`var c = new MessageChannel(); parent.postMessage({ pbp: 'hello', t: 'guess' }, '*', [c.port2]);`));
  await expect(note(page)).toHaveText(LEFT, { timeout: 15000 });
  expect(probes).toEqual([]);
});

test('the panel sends data over the port only: the plugin gets the update, and hears no window message', async ({ page }) => {
  // the data goes over the port the prelude made; a plugin that listens for window messages hears none, so a document that
  // replaced the plugin (it has no port) would receive nothing either
  const doc = `<div id="t">x</div><script>window.__heard = 0; window.__got = null; addEventListener('message', function () { window.__heard++; });
    phonebox.on('push', function (i) { window.__got = i; });<\/script>`;
  await open(page, doc);
  const frame = await pluginFrame(page);
  await expect.poll(() => frame.evaluate(() => typeof phonebox)).toBe('object');
  await page.evaluate(() => fetch('/api/push/weather-station.garden', { method: 'POST', body: '1' }));
  // the update arrived, over the port (its declared key is in what phonebox.on('push') got) ...
  await expect.poll(() => frame.evaluate(() => Object.keys(window.__got || {}))).toContain('weather-station.garden');
  await page.waitForTimeout(500);
  // ... and no window message was heard
  expect(await frame.evaluate(() => window.__heard)).toBe(0);
});

test('where the wrapper does not refuse a navigation, plugins are off with a reason and nothing is fetched', async ({ page }) => {
  test.setTimeout(90000);
  // an engine that does not enforce the wrapper's frame-src: the self-test sees no violation (here: the policy lets a data:
  // address through, so the test frame's navigation commits)
  const requests = [];
  page.on('request', (r) => { if (r.url().includes('/api/plugin?')) requests.push(r.url()); });
  await open(page, after(''), { before: (p) => p.addInitScript(() => {
    const d = Object.getOwnPropertyDescriptor(HTMLIFrameElement.prototype, 'srcdoc');
    Object.defineProperty(HTMLIFrameElement.prototype, 'srcdoc', { ...d, set(v) { d.set.call(this, String(v).replace("frame-src 'none'; child-src 'none';", 'frame-src about: data:; child-src about: data:;')); } });
  }) });
  await expect(note(page)).toHaveText('Plugins are off on this device: it cannot keep a plugin inside its frame', { timeout: 45000 });
  expect(requests).toEqual([]);
  await expect(page.locator('.w-plugin iframe')).toHaveCount(0);
  await expect(page.locator('.plugin-selftest')).toHaveCount(0);
});

test('the self-test passes where the engine refuses the navigation, and leaves nothing behind', async ({ page }) => {
  await open(page, after(''));
  await expect(page.locator('.w-plugin iframe.plugin-frame')).toHaveCount(1, { timeout: 15000 });
  await expect(page.locator('.plugin-selftest')).toHaveCount(0);
  expect(await page.evaluate(async () => (await (await import('/panel/widgets/plugin.js')).pluginsAllowed()))).toBe(true);
});

// ---------------------------------------------------------------- what the document is made of
test('the built document has its policy and the prelude before any plugin byte, and no way to eval', async ({ page }) => {
  await page.goto('/panel/');
  const out = await page.evaluate(async () => {
    const m = await import('/panel/widgets/plugin.js');
    const doc = m.pluginDocument('<p id="mark">MARK</p><script>MARKSCRIPT<\/script>', 'tok123', 'pt-BR', 'ltr', 'white');
    const wrapper = m.PLUGIN_WRAPPER.replace('__CSP__', m.PLUGIN_CSP).replace('__PB_TOKEN__', 'w1');
    return {
      doc, wrapper, csp: m.PLUGIN_CSP,
      parsed: (() => { const d = new DOMParser().parseFromString(doc, 'text/html'); return { lang: d.documentElement.lang, theme: d.documentElement.dataset.theme, metas: [...d.querySelectorAll('meta[http-equiv]')].map((x) => x.content) }; })(),
      forged: m.pluginDocument('x', 'tok', 'en" onload="alert(1)', 'ltr', 'x"><script>'),
    };
  });
  expect(out.doc.indexOf('Content-Security-Policy')).toBeLessThan(out.doc.indexOf('<script>'));
  expect(out.doc.indexOf('<script>')).toBeLessThan(out.doc.indexOf('MARK'));
  expect(out.doc).toContain("T='tok123'");
  expect(out.csp).not.toContain('unsafe-eval');
  for (const d of ["default-src 'none'", "connect-src 'none'", "frame-src 'none'", "child-src 'none'", "form-action 'none'", "base-uri 'none'", "worker-src 'none'", "img-src data:"])
    expect(out.csp).toContain(d);
  expect(out.parsed).toEqual({ lang: 'pt-BR', theme: 'white', metas: [out.csp] });
  // the wrapper has no plugin bytes, the same policy, and the token the panel gave it
  expect(out.wrapper).toContain(out.csp);
  expect(out.wrapper).toContain("T='w1'");
  expect(out.wrapper).not.toContain('MARK');
  // a language or theme that is not on the closed lists never reaches the markup
  expect(out.forged).toContain('lang="en"');
  expect(out.forged).toContain('data-theme="default"');
  expect(out.forged).not.toContain('onload');
});

// Chromium 80 is the oldest engine the panel runs on. The prelude and the wrapper are text in a template, which the lexer in
// syntax-level.spec.js blanks out, so what they contain is checked here: plain ES5 (no arrow functions, let, const, template
// text or optional chaining), and none of the newer calls the panel's other code is kept from.
const NEWER = [
  [/(\|\||&&|\?\?)=/, 'logical assignment'], [/\?\?/, 'nullish coalescing'], [/\?\./, 'optional chaining'], [/=>/, 'arrow function'],
  [/\b(let|const|class)\s/, 'ES2015 declaration'], [/`/, 'template text'], [/structuredClone/, 'structuredClone'], [/\.at\(/, '.at()'],
  [/replaceAll|Object\.hasOwn|\.flat\(|\.flatMap\(|Array\.prototype\.at/, 'newer built-in'], [/:has\(/, ':has()'], [/\binset\s*:/, 'inset'],
  [/^\s*await\b/m, 'top-level await'], [/#[A-Za-z_]\w*\s*\(/, 'private method'],
];
test('the prelude and the wrapper stay inside what Chromium 80 reads', async ({ page }) => {
  await page.goto('/panel/');
  const src = await page.evaluate(async () => {
    const m = await import('/panel/widgets/plugin.js');
    return { prelude: m.PLUGIN_PRELUDE, wrapper: m.PLUGIN_WRAPPER };
  });
  for (const [name, text] of Object.entries(src))
    for (const [re, what] of NEWER) expect(re.test(text), `${name} uses ${what}`).toBe(false);
  // and both parse as scripts (new Function only compiles the panel's own constants here; nothing from a request or a plugin)
  const parses = await page.evaluate((s) => [s.prelude, s.wrapper.slice(s.wrapper.indexOf('<script>') + 8, s.wrapper.lastIndexOf('</script>'))].map((code) => { try { new Function(code); return true; } catch (e) { return String(e); } }), src);
  expect(parses).toEqual([true, true]);
});

test('the panel files that draw plugins use no syntax or call newer than Chromium 80', async ({ page, request }) => {
  const files = ['widgets/plugin.js', 'registry.js'];
  for (const f of files) {
    const text = await (await request.get('/panel/' + f)).text();
    // comments and strings are kept in this scan: a stray mention fails it, which is the point
    for (const [re, what] of NEWER.filter(([, w]) => !['template text', 'arrow function', 'ES2015 declaration', 'optional chaining', 'nullish coalescing'].includes(w)))
      expect(re.test(text.replace(/\/\/.*$/gm, '').replace(/\/\*[\s\S]*?\*\//g, '')), `${f} uses ${what}`).toBe(false);
  }
  const css = await (await request.get('/panel/style.css')).text();
  const plugin = css.split('\n').filter((l) => /plugin/.test(l)).join('\n');
  expect(plugin).toContain('.plugin-selftest');
  expect(/\binset\s*:|:has\(/.test(plugin)).toBe(false);
});

// ---------------------------------------------------------------- what the CSP does not cover (found by trying)
// A plugin can make a child frame: an about:srcdoc child is not subject to frame-src, so the wrapper cannot refuse it. The plugin's
// window cannot script into it (a sandboxed child gets an origin of its own), but a script the plugin writes into its srcdoc runs
// there, with the real RTCPeerConnection that the prelude hid from the plugin's own window, and reports back with postMessage.
// WebRTC is a residual channel that PhoneBox does not close (docs/PLUGINS-DESIGN.md section 7). This spec keeps that finding true
// to the code: if the child is ever refused, or its realm patched, it fails and the wording in PRIVACY.md and the design can be
// tightened.
test('known residual channel: a script in a child frame has its own, unpatched RTCPeerConnection', async ({ page }) => {
  const doc = after(`
    window.__out = { own: typeof RTCPeerConnection };
    addEventListener('message', function (e) { if (e.data && e.data.rtc) window.__out.child = e.data.rtc; });
    var g = document.createElement('iframe');
    g.srcdoc = '<script>var r = typeof RTCPeerConnection; try { var pc = new RTCPeerConnection(); pc.createDataChannel("x"); r += " created"; pc.close(); } catch (e) { r += " threw " + e.name; } parent.postMessage({ rtc: r }, "*");<\\/script>';
    document.body.appendChild(g);
    try { g.contentWindow.RTCPeerConnection; window.__out.direct = 'reached'; } catch (e) { window.__out.direct = 'threw ' + e.name; }
  `);
  await open(page, doc);
  const frame = await pluginFrame(page);
  await expect.poll(() => frame.evaluate(() => (window.__out || {}).child), { timeout: 10000 }).toBeTruthy();
  const out = await frame.evaluate(() => window.__out);
  expect(out.own).toBe('undefined');                 // the plugin's own window: hidden (a courtesy)
  expect(out.child).toBe('function created');        // a script in a child: the real one, and it works
  expect(out.direct).toMatch(/^threw SecurityError/); // the plugin's own script cannot reach into the child
});

// What the probe server sees when a plugin tries the hints and side requests the CSP names or leaves out. Each is tried on its own;
// what is found is what is asserted, so a change in an engine shows here. In Chromium 158 none of them reaches the probe server (a
// connection, not only a request, would show), the hints included. That is weak evidence for preconnect and dns-prefetch: the
// browser used here does not preconnect even for a page without the policy (the note below), and a DNS lookup cannot be seen by
// a local server. The CSP specification does not govern those two hints, so they are documented as open, not as closed.
const VECTORS = {
  prefetch: `var l = document.createElement('link'); l.rel = 'prefetch'; l.href = URL + '/prefetch'; document.head.appendChild(l);`,
  preload: `var l = document.createElement('link'); l.rel = 'preload'; l.as = 'fetch'; l.href = URL + '/preload'; l.crossOrigin = ''; document.head.appendChild(l);`,
  prerender: `var l = document.createElement('link'); l.rel = 'prerender'; l.href = URL + '/prerender'; document.head.appendChild(l);`,
  preconnect: `var l = document.createElement('link'); l.rel = 'preconnect'; l.href = URL; document.head.appendChild(l);`,
  dnsPrefetch: `var l = document.createElement('link'); l.rel = 'dns-prefetch'; l.href = URL; document.head.appendChild(l);`,
  beacon: `navigator.sendBeacon(URL + '/beacon', 'x');`,
  eventSource: `try { new EventSource(URL + '/sse'); } catch (e) {}`,
  audio: `var a = new Audio(); a.src = URL + '/a.mp3'; try { a.load(); } catch (e) {}`,
  video: `var v = document.createElement('video'); v.src = URL + '/v.mp4'; document.body.appendChild(v); try { v.load(); } catch (e) {}`,
  dynamicImport: `try { import(URL + '/m.js').catch(function () {}); } catch (e) {}`,
  objectData: `var o = document.createElement('object'); o.data = URL + '/o'; document.body.appendChild(o);`,
  embed: `var e = document.createElement('embed'); e.src = URL + '/e'; document.body.appendChild(e);`,
  worker: `try { new Worker(URL + '/w.js'); } catch (e) {}`,
  styleImport: `var s = document.createElement('style'); s.textContent = '@import url(' + URL + '/i.css); body { background: url(' + URL + '/bg.png); } @font-face { font-family: x; src: url(' + URL + '/f.woff2); }'; document.head.appendChild(s); document.body.style.fontFamily = 'x';`,
  anchorPing: `var a = document.createElement('a'); a.href = '#x'; a.ping = URL + '/ping'; document.body.appendChild(a); a.click();`,
};

for (const [name, code] of Object.entries(VECTORS)) {
  test(`probe: ${name} reaches the probe server only if listed as open`, async ({ page }, info) => {
    const http = require('http');
    const net = require('net');
    const seen = [];
    const server = http.createServer((req, res) => { seen.push('http ' + req.url); res.writeHead(404); res.end(); });
    server.on('connection', () => seen.push('tcp'));
    await new Promise((done) => server.listen(0, '127.0.0.1', done));
    const URL_ = `http://127.0.0.1:${server.address().port}`;
    try {
      await open(page, after(`var URL = '${URL_}'; ${code}`));
      await pluginFrame(page).catch(() => null);
      await page.waitForTimeout(2500);
    } finally { await new Promise((done) => server.close(done)); }
    info.annotations.push({ type: 'probe', description: `${name}: ${seen.length ? seen.join(', ') : 'nothing'}` });
    expect(seen, `${name} reached the probe`).toEqual([]);
  });
}

test('note: this browser does not preconnect for a page without the policy either, so the preconnect probe above proves little', async ({ page }) => {
  const http = require('http');
  const seen = [];
  const server = http.createServer((req, res) => { res.writeHead(404); res.end(); });
  server.on('connection', () => seen.push('tcp'));
  await new Promise((done) => server.listen(0, '127.0.0.1', done));
  try {
    await page.goto('/panel/');
    await page.evaluate((url) => { const l = document.createElement('link'); l.rel = 'preconnect'; l.href = url; document.head.appendChild(l); }, `http://127.0.0.1:${server.address().port}`);
    await page.waitForTimeout(2500);
  } finally { await new Promise((done) => server.close(done)); }
  test.info().annotations.push({ type: 'note', description: seen.length ? 'preconnect connects here: the probe above is meaningful' : 'no preconnect connection, even without the policy' });
});
