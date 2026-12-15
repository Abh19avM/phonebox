// A plugin's widget on the panel (#40, docs/PLUGINS-DESIGN.md, PR 3): the panel fetches the bundle the agent announced,
// puts the widget's document into a sandboxed frame, and hands it only the options, the pushed values and the state fields
// the plugin declared. The agent is played by the demo (its /api/config carries the announcement the test sets) and by a route
// for GET /api/plugin; the agent's own behaviour has its tests in PluginDeliveryTests.
const { test, expect } = require('@playwright/test');

const REV = '0123456789abcdef';
const OPTIONS = [
  { key: 'station', type: 'text', default: 'weather-station.garden' },
  { key: 'units', type: 'select', default: 'metric', choices: ['metric', 'imperial'] },
  { key: 'showWind', type: 'bool', default: true },
  { key: 'gust', type: 'number', default: 10, min: 0, max: 100 },
  { key: 'accent', type: 'color', default: '#2dd4bf' },
  { key: 'tags', type: 'multi', default: ['a'], choices: ['a', 'b', 'c'] },
];
const DOC = `<div id="t">plugin-ready</div><script>
window.__pushes = 0; window.__states = 0; window.__opts = null;
phonebox.on('push', function (i) { window.__push = i; window.__pushes++; });
phonebox.on('state', function (s) { window.__state = s; window.__states++; });
phonebox.on('options', function (o) { window.__opts = o; });
<\/script>`;
const bundle = (over = {}) => ({
  id: 'weather-station', version: '1.2.0', rev: REV, api: 1, icon: 'data:image/png;base64,AAAA',
  reads: { push: ['weather-station.*', 'exact.key'], state: ['pc'] },
  widgets: { outdoor: { doc: DOC, options: OPTIONS } },
  strings: { en: { 'ui.wind': 'Wind' }, tr: { 'ui.wind': 'Rüzgar' } },
  ...over,
});
const announce = (over = {}) => ({ id: 'weather-station', rev: REV, api: 1, widgets: ['outdoor'], ...over });
const widget = (over = {}) => ({ id: 'w', type: 'plugin:weather-station:outdoor', x: 0, y: 0, w: 6, h: 5, options: {}, ...over });

/** Opens the panel with this layout and plugin announcement; the bundle route answers with `bundleFor` (a function of the query). */
async function open(page, { widgets = [widget()], plugins = [announce()], bundleFor = () => bundle(), display = {}, pages, storage = {}, before } = {}) {
  const requests = [];
  await page.route('**/api/plugin?*', async (route) => {
    requests.push(new URL(route.request().url()).searchParams.toString());
    const body = bundleFor(new URL(route.request().url()).searchParams);
    if (body === 404) await route.fulfill({ status: 404, body: '' });
    else await route.fulfill({ json: body });
  });
  await page.addInitScript(({ config, storage }) => {
    // set once: a reload inside a test keeps what the test changed
    if (window !== top) return;
    if (sessionStorage.getItem('seeded')) return;
    sessionStorage.setItem('seeded', '1');
    localStorage.setItem('pb-demo-config', config);
    for (const [k, v] of Object.entries(storage)) localStorage.setItem(k, JSON.stringify(v));
  }, {
    config: JSON.stringify({ night: { enabled: false }, rules: [], shortcuts: [], plugins, display,
      pages: pages || [{ id: 'p', title: 'P', enabled: true, widgets }] }),
    storage,
  });
  if (before) await before(page);
  await page.goto('/panel/');
  return requests;
}

/** The plugin's own document: the frame inside the wrapper frame of the n-th plugin widget, once the prelude has defined
 *  window.phonebox. (The start-up self-test has a frame pair of its own, outside any widget: it is not this.) */
async function pluginFrame(page, n = 0) {
  const outer = page.locator('.w-plugin iframe.plugin-frame').nth(n);
  await expect(outer).toBeAttached({ timeout: 15000 });
  const wrapper = await (await outer.elementHandle()).contentFrame();
  await expect.poll(() => wrapper.childFrames().length, { timeout: 15000 }).toBe(1);
  const frame = wrapper.childFrames()[0];
  await expect.poll(() => frame.evaluate(() => typeof window.phonebox).catch(() => 'gone')).toBe('object');
  return frame;
}
const note = (page) => page.locator('.w-plugin .plugin-note').first();

test('the plugin renders in a sandboxed frame inside a wrapper frame, and its page is its own', async ({ page }) => {
  await open(page);
  const frame = await pluginFrame(page);
  await expect(frame.locator('#t')).toHaveText('plugin-ready');
  // both frames are sandboxed with scripts only: no same-origin, no forms, no popups, no top navigation
  const attrs = await page.evaluate(() => [...document.querySelectorAll('.w-plugin iframe.plugin-frame')].map((f) => f.getAttribute('sandbox')));
  expect(attrs).toEqual(['allow-scripts']);
  expect(await page.locator('.w-plugin iframe.plugin-frame').evaluate((outer) => outer.contentDocument)).toBeNull(); // opaque origin
  expect(await frame.evaluate(() => document.querySelector('meta[http-equiv="Content-Security-Policy"]').content)).toContain("connect-src 'none'");
  // the class has no colons in it
  await expect(page.locator('.w.w-plugin-weather-station-outdoor')).toHaveCount(1);
  expect(await frame.evaluate(() => [phonebox.api, typeof phonebox.on, typeof phonebox.goto, typeof phonebox.attention, typeof phonebox.t, typeof phonebox.has])).toEqual([1, 'function', 'function', 'function', 'function', 'function']);
  // nothing else of the panel's is in the frame
  expect(await frame.evaluate(() => Object.keys(phonebox).sort())).toEqual(['api', 'attention', 'data', 'dir', 'goto', 'has', 'lang', 'on', 'options', 'strings', 't', 'theme']);
  expect(await frame.evaluate(() => [typeof window.Android, typeof window.api, typeof window.cfg])).toEqual(['undefined', 'undefined', 'undefined']);
});

test('the widget gets its options checked against what the plugin declared', async ({ page }) => {
  await open(page, { widgets: [widget({ options: {
    station: 'weather-station.attic', units: 'kelvin', showWind: 'yes', gust: 500, accent: 'javascript:alert(1)', tags: ['b', 'zzz'], evil: 'x',
  } })] });
  const frame = await pluginFrame(page);
  await expect.poll(() => frame.evaluate(() => window.__opts)).not.toBeNull();
  expect(await frame.evaluate(() => JSON.parse(JSON.stringify(window.__opts)))).toEqual({
    station: 'weather-station.attic',   // kept: a text
    units: 'metric',                    // not one of the choices: the default
    showWind: true,                     // not a boolean: the default
    gust: 100,                          // clamped to the declared range
    accent: '#2dd4bf',                  // not a colour: the default
    tags: ['a'],                        // not every entry a choice: the default
  });
});

test('only the declared pushed values and state fields arrive, and a change follows within a second', async ({ page }) => {
  await open(page);
  const frame = await pluginFrame(page);
  await expect.poll(() => frame.evaluate(() => window.__states)).toBeGreaterThan(0);
  await page.evaluate(async () => {
    await fetch('/api/push/weather-station.garden', { method: 'POST', body: JSON.stringify({ temp: 21 }) });
    await fetch('/api/push/weather-station.attic', { method: 'POST', body: JSON.stringify({ temp: 30 }) });
    await fetch('/api/push/exact.key', { method: 'POST', body: '7' });
    await fetch('/api/push/exact.key2', { method: 'POST', body: '8' });
    await fetch('/api/push/secret.thing', { method: 'POST', body: '"x"' });
  });
  await expect.poll(() => frame.evaluate(() => Object.keys(window.__push || {}).sort())).toEqual(['exact.key', 'weather-station.attic', 'weather-station.garden']);
  expect(await frame.evaluate(() => window.__push['weather-station.garden'].data)).toEqual({ temp: 21 });
  expect(await frame.evaluate(() => Object.keys(window.__push['exact.key']).sort())).toEqual(['at', 'data']);
  // the state: the declared field only, never the host, the events, the rules or the other readings
  const state = await frame.evaluate(() => window.__state);
  expect(Object.keys(state)).toEqual(['pc']);
  expect(state.pc.cpu).toBeGreaterThan(0);
  // an update arrives, and a key that is removed goes away
  await page.evaluate(() => fetch('/api/push/weather-station.garden', { method: 'DELETE' }));
  await expect.poll(() => frame.evaluate(() => Object.keys(window.__push).includes('weather-station.garden')), { timeout: 4000 }).toBe(false);
});

test('a personal field comes only when the plugin declared it', async ({ page }) => {
  await open(page, { bundleFor: () => bundle({ reads: { push: [], state: ['media'] } }) });
  const frame = await pluginFrame(page);
  await expect.poll(() => frame.evaluate(() => window.__state)).toBeTruthy();
  expect(await frame.evaluate(() => Object.keys(window.__state))).toEqual(['media']);
  expect(await frame.evaluate(() => window.__state.media.title)).toBeTruthy();
});

test('a bundle that declares no reads gets empty data', async ({ page }) => {
  await open(page, { bundleFor: () => bundle({ reads: { push: [], state: [] } }) });
  const frame = await pluginFrame(page);
  await expect.poll(() => frame.evaluate(() => window.__state)).toEqual({});
  await page.evaluate(() => fetch('/api/push/weather-station.garden', { method: 'POST', body: '1' }));
  await page.waitForTimeout(1500);
  expect(await frame.evaluate(() => window.__push)).toEqual({});
});

test('data messages are at most one a second per kind, the newest', async ({ page }) => {
  await open(page);
  const frame = await pluginFrame(page);
  await expect.poll(() => frame.evaluate(() => window.__pushes)).toBeGreaterThan(0);
  const before = await frame.evaluate(() => window.__pushes);
  await page.evaluate(async () => { for (let i = 0; i < 12; i++) await fetch('/api/push/weather-station.garden', { method: 'POST', body: String(i) }); });
  await page.waitForTimeout(1600);
  expect(await frame.evaluate(() => window.__push['weather-station.garden'].data)).toBe(11);
  expect(await frame.evaluate(() => window.__pushes) - before).toBeLessThanOrEqual(2);
});

test('the language, direction, theme and the plugin\'s own strings reach the frame', async ({ page }) => {
  await open(page, { display: { language: 'tr', theme: 'white' } });
  const frame = await pluginFrame(page);
  expect(await frame.evaluate(() => [document.documentElement.lang, document.documentElement.dir, document.documentElement.dataset.theme])).toEqual(['tr', 'ltr', 'white']);
  await expect.poll(() => frame.evaluate(() => phonebox.t('wind'))).toBe('Rüzgar');
  expect(await frame.evaluate(() => [phonebox.t('ui.wind'), phonebox.t('missing'), phonebox.lang, phonebox.theme])).toEqual(['Rüzgar', 'missing', 'tr', 'white']);
});

test('an Arabic panel gives the frame a right-to-left direction', async ({ page }) => {
  await open(page, { display: { language: 'ar' } });
  const frame = await pluginFrame(page);
  expect(await frame.evaluate(() => [document.documentElement.lang, document.documentElement.dir])).toEqual(['ar', 'rtl']);
});

test('a change of the system theme reaches the frame over its port, in the same frame', async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'dark' });
  await open(page, { display: { theme: 'system' } });
  const frame = await pluginFrame(page);
  expect(await frame.evaluate(() => phonebox.theme)).toBe('default');
  await frame.evaluate(() => { window.__themes = []; phonebox.on('theme', (t) => window.__themes.push(t)); });
  await page.emulateMedia({ colorScheme: 'light' });
  await expect.poll(() => frame.evaluate(() => window.__themes)).toEqual(['default', 'white']);
  expect(await frame.evaluate(() => document.documentElement.dataset.theme)).toBe('white');
  expect(await page.locator('.w-plugin iframe.plugin-frame').count()).toBe(1);
});

test('the placeholder says the plugin is off or not installed, never "Unknown widget"', async ({ page }) => {
  await open(page, { plugins: [] });
  await expect(note(page)).toHaveText('Plugin weather-station is off or not installed');
  await expect(page.locator('body')).not.toContainText('Unknown widget');
  await expect(page.locator('.w-plugin iframe')).toHaveCount(0);
});

test('a plugin announced without this widget, or with another revision of its widgets, shows the same placeholder', async ({ page }) => {
  await open(page, { plugins: [announce({ widgets: ['indoor'] })] });
  await expect(note(page)).toHaveText('Plugin weather-station is off or not installed');
});

test('an off plugin in a Smart Stack says so on its card', async ({ page }) => {
  await open(page, { plugins: [], widgets: [{ id: 's', type: 'stack', x: 0, y: 0, w: 6, h: 4, options: { interval: 0, widgets: [{ id: 'c', type: 'plugin:weather-station:outdoor' }, { id: 'k', type: 'clock' }] } }] });
  await expect(page.locator('.stack-item.active .plugin-note')).toHaveText('Plugin weather-station is off or not installed');
  await expect(page.locator('body')).not.toContainText('Unknown widget');
});

test('a card in a Smart Stack renders the plugin and can ask to be shown', async ({ page }) => {
  await open(page, { widgets: [{ id: 's', type: 'stack', x: 0, y: 0, w: 6, h: 4, options: { interval: 0, widgets: [
    { id: 'k', type: 'clock' }, { id: 'c', type: 'plugin:weather-station:outdoor', attentionOnly: true }] } }] });
  await expect(page.locator('.stack-item.active .w-clock')).toHaveCount(1);
  const frame = await pluginFrame(page);
  await frame.evaluate(() => phonebox.attention(true));
  await expect(page.locator('.stack-item.active .w-plugin')).toHaveCount(1);
  await frame.evaluate(() => phonebox.attention(false));
  await expect(page.locator('.stack-item.active .w-clock')).toHaveCount(1);
});

test('a plugin the panel does not know the API of says to update the app', async ({ page }) => {
  const requests = await open(page, { plugins: [announce({ api: 2 })] });
  await expect(note(page)).toHaveText('Update the PhoneBox app to show this widget');
  expect(requests).toEqual([]);
});

test('a bundle that cannot be fetched, or is not the one announced, says "not available"', async ({ page }) => {
  await open(page, { bundleFor: () => 404 });
  await expect(note(page)).toHaveText('Plugin not available');
});

test('a bundle with another revision than the announced one is not mounted', async ({ page }) => {
  await open(page, { bundleFor: () => bundle({ rev: 'ffffffffffffffff' }) });
  await expect(note(page)).toHaveText('Plugin not available');
  await expect(page.locator('.w-plugin iframe')).toHaveCount(0);
});

test('the bundle is asked for by id, revision and language, once for many widgets', async ({ page }) => {
  const requests = await open(page, { display: { language: 'pt-BR' }, widgets: [widget({ id: 'a' }), widget({ id: 'b', x: 6, w: 6 })] });
  await pluginFrame(page, 1);
  expect(requests).toEqual([`id=weather-station&v=${REV}&lang=pt-BR`]);
});

test('a plugin that is switched off on the computer loses its frame when the settings change', async ({ page }) => {
  await open(page);
  await pluginFrame(page);
  await page.evaluate(async () => {
    const c = JSON.parse(localStorage.getItem('pb-demo-config'));
    c.plugins = [];
    localStorage.setItem('pb-demo-config', JSON.stringify(c));
    await (await import('/panel/main.js')).loadConfig();
  });
  await expect(note(page)).toHaveText('Plugin weather-station is off or not installed');
  await expect(page.locator('.w-plugin iframe')).toHaveCount(0);
});

test('goto works from the page on screen, at most once in three seconds, and only to a page that exists', async ({ page }) => {
  await page.clock.install();
  await open(page, { pages: [
    { id: 'one', title: 'One', enabled: true, widgets: [widget()] },
    { id: 'two', title: 'Two', enabled: true, widgets: [{ id: 'k', type: 'clock', x: 0, y: 0, w: 6, h: 4 }] },
    { id: 'three', title: 'Three', enabled: true, widgets: [{ id: 'k2', type: 'clock', x: 0, y: 0, w: 6, h: 4 }] }] });
  const frame = await pluginFrame(page);
  const current = () => page.evaluate(async () => (await import('/panel/main.js')).pages[(await import('/panel/main.js')).curPage].id);
  expect(await current()).toBe('one');
  await frame.evaluate(() => phonebox.goto('nope'));
  await page.clock.runFor(200);
  expect(await current()).toBe('one'); // no such page
  await frame.evaluate(() => phonebox.goto('three'));
  await expect.poll(current).toBe('three');
  // and not twice in a row
  await page.evaluate(async () => (await import('/panel/main.js')).gotoPageRef('one'));
  await frame.evaluate(() => phonebox.goto('two'));
  await page.clock.runFor(500);
  expect(await current()).toBe('one');
  await page.clock.runFor(3000);
  await frame.evaluate(() => phonebox.goto(2));
  await expect.poll(current).toBe('two');
});

test('goto from a page that is not on screen is ignored', async ({ page }) => {
  await open(page, { pages: [
    { id: 'one', title: 'One', enabled: true, widgets: [{ id: 'k', type: 'clock', x: 0, y: 0, w: 6, h: 4 }] },
    { id: 'two', title: 'Two', enabled: true, widgets: [widget()] },
    { id: 'three', title: 'Three', enabled: true, widgets: [{ id: 'k3', type: 'clock', x: 0, y: 0, w: 6, h: 4 }] }] });
  const frame = await pluginFrame(page);
  // the plugin sits on page two, the panel shows page one: a goto to page three (not the page shown, so only the off-screen rule can stop it)
  await frame.evaluate(() => phonebox.goto('three'));
  await frame.evaluate(() => phonebox.goto(3));
  await page.waitForTimeout(600);
  expect(await page.evaluate(async () => (await import('/panel/main.js')).curPage)).toBe(0);
});

test('a message over 4 KB is ignored, and a frame that sends too many is not listened to for a while', async ({ page }) => {
  await open(page, { pages: [
    { id: 'one', title: 'One', enabled: true, widgets: [widget()] },
    { id: 'two', title: 'Two', enabled: true, widgets: [{ id: 'k', type: 'clock', x: 0, y: 0, w: 6, h: 4 }] }] });
  const frame = await pluginFrame(page);
  const current = () => page.evaluate(async () => (await import('/panel/main.js')).curPage);
  // a goto with a page name over 64 characters, or a message over 4 KB, is not acted on
  await frame.evaluate(() => phonebox.goto('x'.repeat(5000)));
  await page.waitForTimeout(300);
  expect(await current()).toBe(0);
  // 30 messages in a burst mute the frame: the goto that follows is not heard
  await frame.evaluate(() => { for (let i = 0; i < 30; i++) phonebox.attention(false); phonebox.goto('two'); });
  await page.waitForTimeout(500);
  expect(await current()).toBe(0);
});

test('a plugin suspended after two unclean ends stays off until its revision changes', async ({ page }) => {
  // the markers of two runs that did not end cleanly (a hang reload, a crash): this start is the second
  await open(page, { bundleFor: (q) => bundle({ rev: q.get('v') }), storage: { 'pb-plugin-run': { [`weather-station@${REV}`]: 1 }, 'pb-plugin-unclean': { 'weather-station': 1 } } });
  await expect(note(page)).toHaveText('Paused after the panel stopped responding');
  await expect(page.locator('.w-plugin iframe')).toHaveCount(0);
  // a new revision lifts it
  await page.evaluate(async () => {
    const c = JSON.parse(localStorage.getItem('pb-demo-config'));
    c.plugins = c.plugins.map((p) => ({ ...p, rev: 'aaaaaaaaaaaaaaaa' }));
    localStorage.setItem('pb-demo-config', JSON.stringify(c));
    await (await import('/panel/main.js')).loadConfig();
  });
  // and the new revision mounts and renders (the bundle answers with the revision asked for)
  const frame = await pluginFrame(page);
  await expect(frame.locator('#t')).toHaveText('plugin-ready');
  await expect(page.locator('.w-plugin .plugin-note')).toHaveCount(0);
});

test('a stale placement of a widget id the plugin no longer has does not lift the plugin\'s suspension', async ({ page }) => {
  // the plugin is held at this revision; the announcement lists only "outdoor", and a page also places "indoor"
  await open(page, { plugins: [announce({ widgets: ['outdoor'] })], pages: [{ id: 'p', title: 'P', enabled: true, widgets: [
    widget({ id: 'stale', type: 'plugin:weather-station:indoor', x: 6, w: 6 }), widget({ id: 'good' })] }],
    storage: { 'pb-plugin-suspended': { 'weather-station': { rev: REV, why: 'navigated' } } } });
  await expect(page.locator('.w-plugin .plugin-note').first()).toBeVisible();
  const texts = await page.locator('.w-plugin .plugin-note').allTextContents();
  expect(texts.sort()).toEqual(['Plugin weather-station is off or not installed', 'This plugin tried to leave its sandbox']);
  expect(await page.evaluate(() => JSON.parse(localStorage.getItem('pb-plugin-suspended')))).toEqual({ 'weather-station': { rev: '0123456789abcdef', why: 'navigated' } });
});

test('options: a minimum without a maximum is honoured, and only three or six digit colours pass', async ({ page }) => {
  await page.goto('/panel/');
  const out = await page.evaluate(async () => {
    const m = await import('/panel/widgets/plugin.js');
    const long = 'y'.repeat(9000);
    return {
      min: m.pluginOptions([{ key: 'n', type: 'number', default: 10, min: 10 }], { n: 3 }),
      max: m.pluginOptions([{ key: 'n', type: 'number', default: 1, max: 5 }], { n: 9 }),
      colour: ['#12345', '#1234567', '#abc', '#AABBCC', '#12'].map((c) => m.pluginOptions([{ key: 'c', type: 'color', default: '#000' }], { c }).c),
      text: m.pluginOptions([{ key: 't', type: 'textarea', default: '' }, { key: 'l', type: 'lines', default: '' }], { t: long, l: long }),
    };
  });
  expect(out.min).toEqual({ n: 10 });
  expect(out.max).toEqual({ n: 5 });
  expect(out.colour).toEqual(['#000', '#000', '#abc', '#AABBCC', '#000']);
  expect(out.text.t.length).toBe(9000);
  expect(out.text.l.length).toBe(9000);
});

test('one unclean end alone does not suspend a plugin, and a clean start counts nothing', async ({ page }) => {
  await open(page, { storage: { 'pb-plugin-run': { [`weather-station@${REV}`]: 1 } } });
  await pluginFrame(page);
  expect(await page.evaluate(() => JSON.parse(localStorage.getItem('pb-plugin-unclean')))).toEqual({ 'weather-station': 1 });
  // while its frame lives the marker is set, and it is cleared when the page goes to the background
  expect(await page.evaluate(() => Object.keys(JSON.parse(localStorage.getItem('pb-plugin-run'))))).toEqual([`weather-station@${REV}`]);
  await page.evaluate(() => { Object.defineProperty(document, 'hidden', { value: true, configurable: true }); document.dispatchEvent(new Event('visibilitychange')); });
  expect(await page.evaluate(() => JSON.parse(localStorage.getItem('pb-plugin-run')))).toEqual({});
});

test('two unclean ends with a clean start between them are not consecutive: the plugin is not suspended', async ({ page }) => {
  // the first end was long ago and the start after it was clean (no marker), so its count is gone; this start is a new first
  const requests = await open(page, { storage: { 'pb-plugin-run': {}, 'pb-plugin-unclean': { 'weather-station': 1 } } });
  await pluginFrame(page);
  expect(await page.evaluate(() => JSON.parse(localStorage.getItem('pb-plugin-unclean')))).toEqual({});
  await expect(page.locator('.w-plugin .plugin-note')).toHaveCount(0);
  expect(requests.length).toBe(1);
});

test('only the plugins whose marker is set count: another plugin\'s clean start does not reset a plugin that hung twice running', async ({ page }) => {
  await open(page, { storage: { 'pb-plugin-run': { [`weather-station@${REV}`]: 1, [`other-plugin@${REV}`]: 1 }, 'pb-plugin-unclean': { 'weather-station': 1, 'gone-plugin': 1 } } });
  await expect(note(page)).toHaveText('Paused after the panel stopped responding');
  const unclean = await page.evaluate(() => JSON.parse(localStorage.getItem('pb-plugin-unclean')));
  expect(unclean).toEqual({ 'weather-station': 2, 'other-plugin': 1 }); // gone-plugin had no marker: its run was broken
});

test('a third start in a row with a marker set starts the panel in safe mode', async ({ page }) => {
  const requests = await open(page, { storage: { 'pb-plugin-run': { [`other-plugin@${REV}`]: 1 }, 'pb-plugin-starts': 2 } });
  await expect(note(page)).toHaveText('Plugins are paused for now: the panel kept stopping');
  await page.waitForTimeout(500);
  expect(requests).toEqual([]);
});

test('the pure helpers: options, filters and chunks', async ({ page }) => {
  await page.goto('/panel/');
  const out = await page.evaluate(async () => {
    const m = await import('/panel/widgets/plugin.js');
    const big = 'x'.repeat(200 * 1024);
    const chunks = m.chunked({ a: { data: big }, b: { data: big }, c: { data: 1 } }, 256 * 1024);
    const single = m.chunked({ a: { data: 'y'.repeat(300 * 1024) }, b: 1 }, 256 * 1024);
    const items = { 'p.a': { data: 1, at: 2, expiresAt: 9 }, 'p.b': { data: 3, at: 4 }, other: { data: 5, at: 6 } };
    const proto = Object.defineProperty({}, '__proto__', { value: { data: 1, at: 2 }, enumerable: true });
    return {
      chunks: chunks.map((c) => Object.keys(c)),
      single: single.map((c) => JSON.stringify(c).length < 1000),
      truncated: single[0].a,
      push: m.pluginPush(['p.*'], items),
      exact: Object.keys(m.pluginPush(['other'], items)),
      none: Object.keys(m.pluginPush([], items)),
      protoOwn: Object.keys(m.pluginPush(['__proto__'], proto)),
      protoPrototype: Object.getPrototypeOf(m.pluginPush(['__proto__'], proto)) === Object.prototype,
      state: m.pluginState(['pc', 'media'], { pc: 1, media: 2, host: 'x', audio: 3, events: [1] }),
      noState: m.pluginState([], { pc: 1 }),
      options: m.pluginOptions([{ key: 'n', type: 'number', default: 1, min: 0, max: 5 }, { key: 'l', type: 'lines', default: '' }], { n: '3', l: ['a', 5], z: 1 }),
    };
  });
  expect(out.chunks).toEqual([['a'], ['b', 'c']]); // 200 KB each: the second does not fit with the first
  expect(out.truncated).toEqual({ truncated: true });
  expect(out.push).toEqual({ 'p.a': { data: 1, at: 2 }, 'p.b': { data: 3, at: 4 } }); // nothing of the item but data and at
  expect(out.exact).toEqual(['other']);
  expect(out.none).toEqual([]);
  expect(out.protoOwn).toEqual(['__proto__']);
  expect(out.protoPrototype).toBe(true);
  expect(out.state).toEqual({ pc: 1, media: 2 });
  expect(out.noState).toEqual({});
  expect(out.options).toEqual({ n: 3, l: '' });
});

test('every message a plugin widget can show exists in every language, with the same placeholders', async ({ page }) => {
  await page.goto('/panel/');
  const out = await page.evaluate(() => {
    const I18n = window.PhoneBoxI18n;
    const keys = ['off', 'loading', 'unavailable', 'update', 'left', 'paused', 'safe', 'engine', 'recovery'].map((k) => 'panel.plugin.' + k);
    const tokens = (s) => (s.match(/\{[A-Za-z]+\}/g) || []).sort().join();
    I18n.setLang('en');
    const english = Object.fromEntries(keys.map((k) => [k, I18n.t(k)]));
    const problems = [];
    for (const { code } of I18n.LANGUAGES) {
      I18n.setLang(code);
      for (const k of keys) {
        const v = I18n.t(k);
        if (v === k || !v.trim()) problems.push(`${code}: ${k} missing`);
        else if (code !== 'en' && v === english[k]) problems.push(`${code}: ${k} not translated`);
        else if (tokens(v) !== tokens(english[k])) problems.push(`${code}: ${k} placeholders ${tokens(v)} vs ${tokens(english[k])}`);
      }
    }
    return { problems, languages: I18n.LANGUAGES.length, english };
  });
  expect(out.languages).toBe(25);
  expect(out.english['panel.plugin.off']).toContain('{id}');
  expect(out.problems).toEqual([]);
});

// ---------------------------------------------------------------- recovery, prototype-key ids, untrusted gestures
test('a plugin id that is also an Object property (constructor) is counted and paused like any other', async ({ page }) => {
  const doc = '<div id="t">x</div>';
  const mine = (over = {}) => ({ id: 'constructor', version: '1.0.0', rev: REV, api: 1, reads: { push: [], state: [] }, widgets: { outdoor: { doc, options: [] } }, strings: { en: {} }, ...over });
  const type = 'plugin:constructor:outdoor';
  // one unclean end counts as the number 1 (not "function Object()…1"), and the plugin still runs
  await open(page, { widgets: [widget({ type })], plugins: [announce({ id: 'constructor' })], bundleFor: () => mine(),
    storage: { 'pb-plugin-run': { [`constructor@${REV}`]: 1 } } });
  await pluginFrame(page);
  expect(await page.evaluate(() => JSON.parse(localStorage.getItem('pb-plugin-unclean')))).toEqual({ constructor: 1 });
});

test('the second unclean end of a plugin called constructor pauses it', async ({ page }) => {
  const type = 'plugin:constructor:outdoor';
  await open(page, { widgets: [widget({ type })], plugins: [announce({ id: 'constructor' })], bundleFor: () => 404,
    storage: { 'pb-plugin-run': { [`constructor@${REV}`]: 1 }, 'pb-plugin-unclean': { constructor: 1 } } });
  await expect(note(page)).toHaveText('Paused after the panel stopped responding');
  expect(await page.evaluate(() => JSON.parse(localStorage.getItem('pb-plugin-suspended')))).toEqual({ constructor: { rev: "0123456789abcdef", why: 'hang' } });
});

test('which clients can recover from a frozen plugin: the Android app 10 and later, browsers, the preview and the demo; not iOS or an older app', async ({ page }) => {
  await page.goto('/panel/');
  const out = await page.evaluate(async () => {
    const m = await import('/panel/widgets/plugin.js');
    const f = m.pluginRecoveryAvailable;
    return [
      f({ bridge: { pluginRecovery: () => true }, ios: false }),   // the Android app, 10 and later
      f({ bridge: { pluginRecovery: () => false }, ios: false }),  // an older Android
      f({ bridge: { battery: () => 1 }, ios: false }),             // an app that does not know the call
      f({ bridge: { pluginRecovery: () => { throw new Error('x'); } }, ios: false }),
      f({ bridge: null, ios: true }),                              // the iOS app
      f({ bridge: null, ios: false }),                             // a browser panel, the preview, the demo
    ];
  });
  expect(out).toEqual([true, false, false, false, false, true]);
});

test('a client that cannot recover shows no plugin and fetches nothing', async ({ page }) => {
  const requests = await open(page, { before: (p) => p.addInitScript(() => { window.__demoNoPluginRecovery = true; }) });
  await expect(note(page)).toHaveText('Plugins are off on this device: it cannot restart a panel that a plugin freezes');
  await page.waitForTimeout(500);
  expect(requests).toEqual([]);
  await expect(page.locator('.w-plugin iframe')).toHaveCount(0);
});

// A plugin can take hold of its own port (it can replace MessagePort.prototype.postMessage before the prelude's next call), so
// what the panel hears from the port is not what the prelude would send. These specs send what a hostile plugin would.
const STEAL = `<div id="t">x</div><script>var __ports = [], __orig = MessagePort.prototype.postMessage;
MessagePort.prototype.postMessage = function () { __ports.push(this); return __orig.apply(this, arguments); };
phonebox.attention(false);
window.__send = function (m, n) { for (var i = 0; i < (n || 1); i++) __orig.call(__ports[0], m); };<\/script>`;
const lastTouch = (page) => page.evaluate(async () => (await import('/panel/main.js')).lastTouch);
const curPageOf = (page) => page.evaluate(async () => (await import('/panel/main.js')).curPage);
const twoPages = [
  { id: 'one', title: 'One', enabled: true, widgets: [widget({ options: { swipe: true } })] },
  { id: 'two', title: 'Two', enabled: true, widgets: [{ id: 'k', type: 'clock', x: 0, y: 0, w: 6, h: 4 }] }];
const swipeBundle = () => bundle({ widgets: { outdoor: { doc: STEAL, options: [{ key: 'swipe', type: 'bool', default: false }] } } });

// Playwright's evaluate runs with a user gesture, which would hand the page a user activation of its own: the flood below is the
// plugin's own timer, set when it loads, and the test touches nothing in the page until it has gone off (activation lasts 5 s).
test('touches, swipes and a goto to the shown page that a plugin makes up change nothing when the user has not touched the screen', async ({ page }) => {
  const flood = `<script>setTimeout(function () { window.__send({ k: 'touch' }, 15); window.__send({ k: 'swipe', dir: 1 }, 10);
    window.__send({ k: 'goto', page: 'one' }); window.__send({ k: 'goto', page: 1 }); window.__flooded = true; }, 7500);<\/script>`;
  await open(page, { pages: twoPages, bundleFor: () => bundle({ widgets: { outdoor: { doc: STEAL + flood, options: [{ key: 'swipe', type: 'bool', default: false }] } } }) });
  const frame = await pluginFrame(page);
  await page.waitForTimeout(1500);
  const before = await lastTouch(page);
  await page.waitForTimeout(8000); // no evaluate in the page meanwhile: no gesture of ours
  expect(await frame.evaluate(() => window.__flooded)).toBe(true);
  await page.waitForTimeout(400);
  expect(await lastTouch(page)).toBe(before); // nothing touched the screen: no idle reset
  expect(await curPageOf(page)).toBe(0);      // and no page turned
});

test('a real tap resets the idle timer, once in three seconds; swipes after it are counted once in three seconds too', async ({ page }) => {
  await open(page, { pages: twoPages, bundleFor: swipeBundle });
  const frame = await pluginFrame(page);
  await expect.poll(() => frame.evaluate(() => typeof window.__send)).toBe('function');
  await page.waitForTimeout(1500);
  const before = await lastTouch(page);
  // a real tap inside the frame: the user's activation reaches the panel, and the prelude reports the tap when it ends
  const box = await page.locator('.w-plugin iframe.plugin-frame').first().boundingBox();
  await page.mouse.click(box.x + box.width / 2, box.y + box.height / 2);
  await expect.poll(() => lastTouch(page)).toBeGreaterThan(before);
  const first = await lastTouch(page);
  await page.waitForTimeout(100);
  await page.mouse.click(box.x + 10, box.y + 10);
  await page.waitForTimeout(400);
  expect(await lastTouch(page)).toBe(first); // a second tap inside the three seconds is not counted again
  // a swipe right after the tap is inside the three seconds too
  await frame.evaluate(() => window.__send({ k: 'swipe', dir: 1 }, 3));
  await page.waitForTimeout(300);
  expect(await curPageOf(page)).toBe(0);
  // after them, while the activation still lasts: one swipe, not a run of them
  await page.waitForTimeout(3000);
  await frame.evaluate(() => window.__send({ k: 'swipe', dir: 1 }, 5));
  await expect.poll(() => curPageOf(page)).toBe(1);
  await page.waitForTimeout(400);
  expect(await curPageOf(page)).toBe(1);
});

// The prelude reports a swipe only when the move is long, quick and mostly sideways: a tap and a vertical drag are not one.
test.describe('touch', () => {
test.use({ hasTouch: true });
test('a tap and a vertical drag inside a plugin frame with the swipe option on do not turn the page', async ({ page }) => {
  await open(page, { pages: twoPages, bundleFor: swipeBundle });
  const frame = await pluginFrame(page);
  await expect.poll(() => frame.evaluate(() => typeof window.__send)).toBe('function');
  await page.waitForTimeout(1500);
  const b = await page.locator('.w-plugin iframe.plugin-frame').first().boundingBox();
  const cdp = await page.context().newCDPSession(page);
  const at = (x, y) => [{ x: Math.round(x), y: Math.round(y), id: 1 }];
  const cx = b.x + b.width / 2, cy = b.y + b.height / 2;
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: at(cx, cy) });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  await page.waitForTimeout(400);
  expect(await curPageOf(page)).toBe(0); // a tap
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: at(cx, cy - 30) });
  for (let i = 1; i <= 6; i++) { await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: at(cx + 2, cy - 30 + i * 10) }); await page.waitForTimeout(16); }
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  await page.waitForTimeout(400);
  expect(await curPageOf(page)).toBe(0); // a vertical drag
  await cdp.detach();
});
});

test('a goto to another page is heard (to the page already shown it is not: see the test above)', async ({ page }) => {
  await open(page, { pages: twoPages, bundleFor: swipeBundle });
  const frame = await pluginFrame(page);
  await expect.poll(() => frame.evaluate(() => typeof window.__send)).toBe('function');
  await frame.evaluate(() => window.__send({ k: 'goto', page: 'two' }));
  await expect.poll(() => curPageOf(page)).toBe(1);
});

test('a plugin cannot inject data into a Custom HTML widget of the user by posting to it', async ({ page }) => {
  const doc = `<div id="t">x</div><script>
setTimeout(function () {
  for (var i = 0; i < top.frames.length; i++) {
    try { top.frames[i].postMessage({ phonebox: 'data', kind: 'state', value: { injected: true } }, '*'); } catch (e) {}
    try { top.frames[i].postMessage({ phonebox: 'data', kind: 'push', value: { evil: { data: 1 } } }, '*'); } catch (e) {}
  }
  window.__done = top.frames.length;
}, 300);<\/script>`;
  await open(page, { bundleFor: () => bundle({ widgets: { outdoor: { doc, options: [] } } }), pages: [{ id: 'one', title: 'One', enabled: true, widgets: [
    widget({ w: 6 }), { id: 'h', type: 'html', x: 6, y: 0, w: 6, h: 5, options: { html: '<p id="m">mine</p><script>window.__heard = []; phonebox.on("state", function (s) { window.__heard.push(Object.keys(s)); }); phonebox.on("push", function (s) { window.__heard.push(Object.keys(s)); });<\/script>' } }] }] });
  const frame = await pluginFrame(page);
  await expect.poll(() => frame.evaluate(() => window.__done)).toBeGreaterThan(1);
  const htmlFrame = await (await page.locator('.w-html iframe.html-frame').elementHandle()).contentFrame();
  await expect.poll(() => htmlFrame.evaluate(() => (window.__heard || []).length)).toBeGreaterThan(0); // the panel's own data arrives
  await page.waitForTimeout(500);
  const heard = await htmlFrame.evaluate(() => window.__heard.flat());
  expect(heard).not.toContain('injected');
  expect(heard).not.toContain('evil');
  expect(heard).toContain('pc');
});
