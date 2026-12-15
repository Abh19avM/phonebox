// Settings › Plugins (#40, docs/PLUGINS-DESIGN.md, PR 2): the list, installing a .zip or a folder after a review dialog that
// lists what the plugin reads, switching it on and off, approving what was copied in by hand, and removing it. The agent
// is played by a small fake in the page (the web demo has no plugin store), so the requests the page sends are what is
// checked here; the agent's own behaviour has its tests in PluginApiTests.
const { test, expect } = require('@playwright/test');
const fs = require('fs');
const os = require('os');
const path = require('path');

const SHA = 'a'.repeat(64);
const summary = (over = {}) => ({
  id: 'weather-station', name: 'Weather station', description: 'Readings from a home weather station.', version: '1.2.0',
  author: 'Jane Example', license: 'MIT', homepage: 'https://example.com/ws', sha256: SHA, rev: SHA.slice(0, 16), api: 1, icon: null,
  reads: { push: ['weather-station.*', 'weather-station.garden'], state: ['pc', 'media'], personal: ['media'] },
  locales: ['en', 'tr'], files: 9, bytes: 4096,
  widgets: [{ id: 'outdoor', type: 'plugin:weather-station:outdoor', name: 'Outdoor reading', desc: '', w: 3, h: 2, minW: 2, minH: 1, options: [] }],
  ...over,
});
const entry = (status, plugin, over = {}) => ({ id: plugin?.id || 'broken', status, problem: null, plugin, approved: null, ...over });

// The page's side of the agent: GET/POST/DELETE /api/plugins*. Everything it is asked is kept in __agent.calls.
function installFakeAgent() {
  const real = window.fetch;
  const agent = window.__agent = { plugins: [], calls: [], uploads: [], staged: {}, next: null, fail: null, network: false, version: 500, beforeOverride: null };
  const entry = (status, plugin, over = {}) => ({ id: plugin?.id || 'broken', status, problem: null, plugin, approved: null, ...over });
  const json = (body, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } });
  const bump = () => { const before = agent.beforeOverride ?? (typeof cfgVersion === 'undefined' ? null : cfgVersion); agent.version++; return { ok: true, version: String(agent.version), before }; };
  const list = () => ({ plugins: agent.plugins, limits: { maxPlugins: 30, maxZipBytes: 4 * 1024 * 1024 }, version: String(agent.version), before: null });
  window.fetch = async (input, init = {}) => {
    const url = new URL(String(input), location.href);
    if (url.pathname === '/api/catalog') {
      // the agent adds the widgets of the plugins that are on to its catalog (PluginCatalog.cs)
      const catalog = await (await real(input, init)).json();
      for (const p of agent.plugins.filter((x) => x.status === 'on'))
        for (const w of p.plugin.widgets) catalog.widgets.push({ type: w.type, category: 'Plugins', name: w.name, icon: '🧩', desc: w.desc,
          w: w.w, h: w.h, minW: w.minW, minH: w.minH, options: w.options, plugin: { id: p.id, name: p.plugin.name } });
      return json(catalog);
    }
    if (!url.pathname.startsWith('/api/plugins')) return real(input, init);
    const method = (init.method || 'GET').toUpperCase();
    const route = url.pathname.slice('/api/plugins'.length);
    agent.calls.push({ method, route, sha: url.searchParams.get('sha256') });
    if (agent.network) throw new TypeError('network');
    if (agent.fail && !(method === 'GET' && route === '')) { const f = agent.fail; agent.fail = null; return json({ error: f.code, detail: f.detail }, f.status || 400); }
    if (method === 'GET' && route === '') return json(list());
    if (route === '/rescan') return json({ ...list(), before: String(agent.version), saveFailed: !!agent.rescanFails });
    if (method === 'POST' && route === '/install') {
      const body = init.body;
      agent.uploads.push({
        type: init.headers?.['Content-Type'] || 'multipart/form-data',
        size: body instanceof Blob ? body.size : null,
        names: body instanceof FormData ? body.getAll('files').map((f) => f.name) : null,
      });
      if (!agent.next) return json({ error: 'package.badUpload' }, 415);
      const token = 'tok' + agent.uploads.length;
      agent.staged[token] = agent.next.plugin;
      return json({ token, plugin: agent.next.plugin, update: agent.next.update || null });
    }
    let m = route.match(/^\/install\/([^/]+)$/);
    if (m && method === 'DELETE') { delete agent.staged[m[1]]; return json({ ok: true }); }
    if (m && method === 'POST') {
      const plugin = agent.staged[m[1]];
      if (!plugin) return json({ error: 'install.expired' }, 404);
      if (url.searchParams.get('sha256') !== plugin.sha256) return json({ error: 'install.hashMismatch' }, 400);
      delete agent.staged[m[1]];
      agent.plugins = agent.plugins.filter((p) => p.id !== plugin.id).concat(entry('off', plugin, { approved: { enabled: false, version: plugin.version, sha256: plugin.sha256, reads: { push: plugin.reads.push, state: plugin.reads.state } } }));
      return json(bump());
    }
    m = route.match(/^\/([^/]+)\/(enable|disable|approve)$/);
    if (m && method === 'POST') {
      const p = agent.plugins.find((x) => x.id === m[1]);
      if (!p) return json({ error: 'plugin.notFound' }, 404);
      if (m[2] !== 'disable' && url.searchParams.get('sha256') !== p.plugin.sha256) return json({ error: 'install.hashMismatch' }, 400);
      p.status = m[2] === 'enable' ? 'on' : 'off';
      if (m[2] === 'approve') p.approved = { enabled: false, version: p.plugin.version, sha256: p.plugin.sha256, reads: { push: p.plugin.reads.push, state: p.plugin.reads.state } };
      return json(bump());
    }
    m = route.match(/^\/([^/]+)$/);
    if (m && method === 'DELETE') {
      if (!agent.plugins.some((x) => x.id === m[1])) return json({ error: 'plugin.notFound' }, 404);
      agent.plugins = agent.plugins.filter((x) => x.id !== m[1]);
      return json(bump());
    }
    return json({ error: 'nope' }, 404);
  };
}

async function open(page, { language = 'en', pages = [], plugins = [] } = {}) {
  await page.goto('/panel/style.css');
  await page.evaluate(({ language, pages }) => localStorage.setItem('pb-demo-config',
    JSON.stringify({ display: { language, theme: 'default' }, pages })), { language, pages });
  await page.goto('/settings/#s/system/plugins');
  await page.evaluate(installFakeAgent);
  await page.evaluate((plugins) => { window.__agent.plugins = plugins; }, plugins);
  await page.click('#pluginRescan');
  if (language === 'en') await expect(page.locator('#pluginStatus')).toHaveText(/rescanned/i);
  else await expect(page.locator('#pluginStatus')).not.toHaveText(''); // the same words, in that language
}
const agentState = (page) => page.evaluate(() => ({ calls: window.__agent.calls, uploads: window.__agent.uploads, plugins: window.__agent.plugins }));
const zip = (page, name = 'weather-station.zip') => page.setInputFiles('#pluginZipFile', { name, mimeType: '', buffer: Buffer.from('PK-not-really-a-zip') });
const stage = (page, plugin, update = null) => page.evaluate(({ plugin, update }) => { window.__agent.next = { plugin, update }; }, { plugin, update });

test('the Plugins card has its place in the settings index and starts empty', async ({ page }) => {
  await page.goto('/panel/style.css');
  await page.evaluate(() => localStorage.setItem('pb-demo-config', JSON.stringify({ display: { language: 'en', theme: 'default' }, pages: [] })));
  await page.goto('/settings/#s/system/plugins');
  await expect(page.locator('#pluginsCard h3')).toHaveText('Plugins');
  await expect(page.locator('#pluginsCard')).toBeVisible();
  await expect(page.locator('#nav a[data-slug="plugins"]')).toHaveCount(1);
  await expect(page.locator('#pluginList')).toContainText('No plugin is installed.');
  await expect(page.locator('#pluginList')).toHaveAttribute('aria-busy', 'false');
  await expect(page.locator('#pluginStatus')).toHaveAttribute('role', 'status');
});

test('a zip goes to the agent as it is, and Cancel forgets it without installing', async ({ page }) => {
  await open(page);
  await stage(page, summary());
  await zip(page);
  const dialog = page.getByRole('dialog', { name: 'Install plugin' });
  await expect(dialog).toBeVisible();
  const { uploads } = await agentState(page);
  expect(uploads).toEqual([{ type: 'application/zip', size: 'PK-not-really-a-zip'.length, names: null }]);
  // what the plugin is, in words, and what it reads
  await expect(dialog).toContainText('Weather station');
  await expect(dialog).toContainText('Jane Example');
  await expect(dialog).toContainText('MIT');
  await expect(dialog).toContainText('4 KB in 9 files');
  await expect(dialog).toContainText('Outdoor reading');
  await expect(dialog).toContainText('https://example.com/ws');
  await expect(dialog.locator('a')).toHaveCount(0); // the address is text with a copy button, never a link
  const reads = dialog.locator('.plug-reads li');
  await expect(reads).toHaveText([
    'Pushed values whose key starts with weather-station.',
    'The pushed value weather-station.garden',
    'CPU, GPU, memory, disk and network readings',
    'The playing app, title, artist and position (personal data)', // marked in words, not by colour alone
  ]);
  await expect(dialog).toContainText('MQTT');
  await expect(dialog).toContainText("A plugin you don't trust could send what it reads, its settings, and what you type into it, to someone else.");
  // focus moves into the dialog, and Cancel gives it back
  await expect(page.locator('#pluginDlgTitle')).toBeFocused();
  await page.click('#modalClose');
  await expect(dialog).toHaveCount(0);
  await expect(page.locator('#pluginZipBtn')).toBeFocused();
  await expect(page.locator('#pluginList')).toContainText('No plugin is installed.');
  const after = await agentState(page);
  expect(after.calls.filter((c) => c.method === 'DELETE' && c.route.startsWith('/install/'))).toHaveLength(1);
  expect(after.calls.some((c) => c.method === 'POST' && c.route.startsWith('/install/'))).toBe(false);
});

test('Install sends the hash that was shown, installs it switched off and the switch turns it on', async ({ page }) => {
  await open(page);
  await stage(page, summary());
  await zip(page);
  await page.getByRole('button', { name: 'Install', exact: true }).click();
  await expect(page.locator('#pluginStatus')).toHaveText(/Plugin installed\. It is switched off/);
  const block = page.locator('#plugin-box-weather-station');
  await expect(block).toContainText('Weather station');
  await expect(block).toContainText('Version 1.2.0 · Jane Example · MIT');
  await expect(block.locator('.pill')).toHaveText('Off');
  const confirmed = (await agentState(page)).calls.filter((c) => c.method === 'POST' && c.route.startsWith('/install/'));
  expect(confirmed).toEqual([{ method: 'POST', route: '/install/tok1', sha: SHA }]);
  // a confirmed install is not discarded afterwards
  expect((await agentState(page)).calls.some((c) => c.method === 'DELETE')).toBe(false);

  const sw = page.getByRole('checkbox', { name: 'Use Weather station' });
  await expect(sw).not.toBeChecked();
  await block.locator('label.switch').click();
  await expect(block.locator('.pill')).toHaveText('On');
  await expect(sw).toBeChecked();
  await expect(sw).toBeFocused();
  expect((await agentState(page)).calls.at(-2)).toEqual({ method: 'POST', route: '/weather-station/enable', sha: SHA });
  await block.locator('label.switch').click();
  await expect(block.locator('.pill')).toHaveText('Off');
  expect((await agentState(page)).calls.some((c) => c.route === '/weather-station/disable')).toBe(true);
});

test('a switch that the agent refuses goes back and says why in plain words', async ({ page }) => {
  await open(page, { plugins: [entry('off', summary())] });
  await page.evaluate(() => { window.__agent.fail = { code: 'plugin.changed' }; });
  const sw = page.getByRole('checkbox', { name: 'Use Weather station' });
  await page.locator('#plugin-box-weather-station label.switch').click();
  await expect(page.locator('#pluginStatus')).toHaveText('Its files changed since you approved them. Review it again.');
  await expect(sw).not.toBeChecked();
  await expect(sw).toBeEnabled();
});

test('a change made here keeps the settings version in step, one made elsewhere does not', async ({ page }) => {
  await open(page, { plugins: [entry('off', summary())] });
  const before = await page.evaluate(() => cfgVersion);
  expect(before).toBeTruthy();
  await page.locator('#plugin-box-weather-station label.switch').click();
  await expect(page.locator('#plugin-box-weather-station .pill')).toHaveText('On');
  // the page took the version the change moved the file to, so a Save afterwards is not refused as a conflict
  expect(await page.evaluate(() => cfgVersion)).toBe(String(await page.evaluate(() => window.__agent.version)));
  // the settings changed elsewhere meanwhile: the agent's "before" is not what this page loaded
  await page.evaluate(() => { window.__agent.beforeOverride = '1'; });
  const kept = await page.evaluate(() => cfgVersion);
  await page.locator('#plugin-box-weather-station label.switch').click();
  await expect(page.locator('#plugin-box-weather-station .pill')).toHaveText('Off');
  expect(await page.evaluate(() => cfgVersion)).toBe(kept);
});

test('a folder goes up with its relative paths', async ({ page }) => {
  await open(page);
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'pb-plugin-'));
  const folder = path.join(dir, 'weather-station');
  fs.mkdirSync(path.join(folder, 'img'), { recursive: true });
  fs.writeFileSync(path.join(folder, 'plugin.json'), '{}');
  fs.writeFileSync(path.join(folder, 'img', 'arrow.svg'), '<svg xmlns="http://www.w3.org/2000/svg"/>');
  try {
    await stage(page, summary());
    await page.setInputFiles('#pluginFolderFile', folder);
    await expect(page.getByRole('dialog', { name: 'Install plugin' })).toBeVisible();
    const { uploads } = await agentState(page);
    expect(uploads).toHaveLength(1);
    expect(uploads[0].type).toBe('multipart/form-data');
    expect([...uploads[0].names].sort()).toEqual(['weather-station/img/arrow.svg', 'weather-station/plugin.json']);
    await page.keyboard.press('Escape');
    await expect(page.locator('#pluginFolderBtn')).toBeFocused();
  } finally { fs.rmSync(dir, { recursive: true, force: true }); }
});

test('an update shows the old and new version, a changed author, a downgrade and the reads it adds', async ({ page }) => {
  await open(page, { plugins: [entry('on', summary({ version: '1.2.0' }))] });
  await stage(page, summary({ version: '1.1.0', author: 'Someone Else', reads: { push: ['weather-station.*'], state: ['pc', 'media'], personal: ['media'] } }), {
    installed: { version: '1.2.0', author: 'Jane Example', reads: { push: ['weather-station.*'], state: ['pc'] } },
    approved: { version: '1.2.0', reads: { push: ['weather-station.*'], state: ['pc'] } },
    authorChanged: true, downgrade: true, readsAdded: { push: [], state: ['media'] },
    filesAdded: 1, filesChanged: 2, filesRemoved: 3,
  });
  await zip(page);
  const dialog = page.getByRole('dialog', { name: 'Update plugin' });
  await expect(dialog).toContainText('Updating from version 1.2.0 to version 1.1.0.');
  await expect(dialog.locator('b', { hasText: 'This is an older version than the one installed.' })).toBeVisible();
  await expect(dialog.locator('b', { hasText: 'The author changed from Jane Example to Someone Else.' })).toBeVisible();
  await expect(dialog).toContainText('2 files changed, 1 added, 3 removed.');
  await expect(dialog.locator('b', { hasText: 'It reads more than you approved before:' })).toBeVisible();
  await expect(dialog.locator('.plug-reads').first()).toContainText('The playing app, title, artist and position (personal data)');
  await expect(page.getByRole('button', { name: 'Update', exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Update', exact: true }).click();
  await expect(page.locator('#pluginStatus')).toHaveText(/Plugin updated\. It is switched off/);
  // an update leaves the plugin off until it is switched on again
  await expect(page.locator('#plugin-box-weather-station .pill')).toHaveText('Off');
});

test('names, authors and descriptions from a plugin are text, never markup', async ({ page }) => {
  await open(page);
  const hostile = '<img src=x onerror="window.__pwned=1">';
  await stage(page, summary({ name: hostile, author: hostile, description: hostile, license: hostile,
    widgets: [{ id: 'w', type: 'plugin:weather-station:w', name: hostile, desc: '', w: 1, h: 1, minW: 1, minH: 1, options: [] }] }));
  await zip(page);
  const dialog = page.getByRole('dialog');
  await expect(dialog).toContainText(hostile);
  await expect(dialog.locator('img')).toHaveCount(0);
  await dialog.getByRole('button', { name: 'Install', exact: true }).click();
  const block = page.locator('#plugin-box-weather-station');
  await expect(block).toContainText(hostile);
  await expect(block.locator('img')).toHaveCount(0);
  await expect(page.getByRole('checkbox', { name: `Use ${hostile}` })).toHaveCount(1);
  expect(await page.evaluate(() => window.__pwned)).toBeUndefined();
});

test('what went wrong is said in plain words, with the plugin\'s own name for the thing', async ({ page }) => {
  await open(page);
  const cases = [
    [{ code: 'manifest.laterStage', detail: 'exec' }, 'This plugin asks for something that needs a later PhoneBox, such as running programs. (exec)'],
    [{ code: 'package.zipTooLarge', status: 413 }, 'The plugin is too big. A plugin can hold up to 2 MB in 100 files.'],
    [{ code: 'package.noManifest' }, 'This is not a plugin. Choose a .zip file or a folder with a plugin.json file in it.'],
    [{ code: 'lint.refused', detail: 'outdoor.html: <iframe' }, 'The plugin\'s HTML, CSS or script contains something PhoneBox does not allow. (outdoor.html: <iframe)'],
    [{ code: 'something.new' }, 'Something went wrong with the plugin.'],
  ];
  for (const [fail, text] of cases) {
    await page.evaluate((fail) => { window.__agent.fail = fail; }, fail);
    await zip(page);
    await expect(page.locator('#pluginStatus')).toHaveText(text);
    await expect(page.getByRole('dialog')).toHaveCount(0);
  }
  // the agent could not be reached
  await page.evaluate(() => { window.__agent.network = true; });
  await zip(page);
  await expect(page.locator('#pluginStatus')).toHaveText('PhoneBox could not reach the agent. Try again.');
});

test('a confirmation the agent refuses keeps the dialog open with the reason', async ({ page }) => {
  await open(page);
  await stage(page, summary());
  await zip(page);
  await page.evaluate(() => { window.__agent.fail = { code: 'install.writeFailed' }; });
  await page.getByRole('button', { name: 'Install', exact: true }).click();
  const alert = page.getByRole('alert');
  await expect(alert).toContainText('PhoneBox could not save the change.');
  await expect(page.getByRole('button', { name: 'Install', exact: true })).toBeEnabled();
  await page.getByRole('button', { name: 'Install', exact: true }).click(); // the second try goes through
  await expect(page.locator('#plugin-box-weather-station')).toBeVisible();
});

test('a plugin copied in by hand, or changed since, is reviewed before it can be switched on', async ({ page }) => {
  const kept = summary({ id: 'kept', name: 'Kept', reads: { push: [], state: [], personal: [] } });
  const grown = summary({ id: 'grown', name: 'Grown', reads: { push: ['grown.*'], state: ['media'], personal: ['media'] } });
  await open(page, { plugins: [
    entry('notApproved', kept),
    entry('changed', grown, { approved: { enabled: false, version: '1.0.0', sha256: 'b'.repeat(64), reads: { push: [], state: [] } } }),
    entry('invalid', null, { id: 'broken', problem: { code: 'manifest.unknownField', detail: 'wibble' } }),
  ] });
  await expect(page.locator('#plugin-box-kept .pill')).toHaveText('Not reviewed yet');
  await expect(page.locator('#plugin-box-kept')).toContainText('Reads nothing from PhoneBox.');
  await expect(page.locator('#plugin-box-kept input[type=checkbox]')).toHaveCount(0); // no switch before it is approved
  await expect(page.locator('#plugin-box-grown .pill')).toHaveText('Changed since you approved it');
  await expect(page.locator('#plugin-box-broken')).toContainText('plugin.json has a mistake in it. (wibble)');
  await expect(page.locator('#plugin-box-broken input[type=checkbox]')).toHaveCount(0);
  await expect(page.locator('#plugin-box-broken .pill')).toHaveText('Cannot be used');

  await page.locator('#plugin-box-grown').getByRole('button', { name: 'Review…' }).click();
  const dialog = page.getByRole('dialog', { name: 'Approve plugin' });
  await expect(dialog).toContainText('Its files changed since you approved them.');
  await expect(dialog.locator('b', { hasText: 'It reads more than you approved before:' })).toBeVisible();
  await dialog.getByRole('button', { name: 'Approve', exact: true }).click();
  await expect(page.locator('#pluginStatus')).toHaveText('Plugin approved. Switch it on to use it.');
  expect((await agentState(page)).calls.filter((c) => c.route === '/grown/approve')).toEqual([{ method: 'POST', route: '/grown/approve', sha: SHA }]);
  await expect(page.locator('#plugin-box-grown .pill')).toHaveText('Off');
  await expect(page.getByRole('checkbox', { name: 'Use Grown' })).toBeEnabled();
});

const PLACED = [
  { id: 'p1', title: 'One', widgets: [
    { id: 'a', type: 'plugin:weather-station:outdoor', x: 0, y: 0, w: 3, h: 2, options: {} },
    { id: 'b', type: 'clock', x: 3, y: 0, w: 3, h: 2, options: {} },
    { id: 'c', type: 'stack', x: 6, y: 0, w: 3, h: 2, options: { widgets: [
      { id: 'card-1', type: 'plugin:weather-station:outdoor', enabled: true, options: {} },
      { id: 'card-2', type: 'clock', enabled: true, options: {} },
    ] } },
  ] },
];

test('Remove names how many placed widgets use the plugin and leaves them alone unless asked', async ({ page }) => {
  await open(page, { pages: PLACED, plugins: [entry('off', summary())] });
  await page.getByRole('button', { name: 'Remove Weather station' }).click();
  const dialog = page.getByRole('dialog', { name: 'Remove Weather station?' });
  await expect(dialog).toContainText('Widgets on your pages that use it: 2.');
  await expect(dialog).toContainText('Otherwise they stay saved on your pages, but plugin widgets are not drawn on the panel yet.');
  await expect(dialog).not.toContainText('placeholder');
  const also = dialog.getByRole('checkbox', { name: 'Also remove its widgets from my pages' });
  await expect(also).not.toBeChecked(); // off by default
  await dialog.getByRole('button', { name: 'Remove', exact: true }).click();
  await expect(page.locator('#pluginStatus')).toHaveText('Plugin removed.');
  await expect(page.locator('#plugin-box-weather-station')).toHaveCount(0);
  await expect(page.locator('#pluginList')).toContainText('No plugin is installed.');
  expect((await agentState(page)).calls.some((c) => c.method === 'DELETE' && c.route === '/weather-station')).toBe(true);
  // the pages are untouched, so nothing is waiting to be saved
  await expect(page.locator('#save')).toBeDisabled();
  expect(await page.evaluate(() => JSON.stringify(cfg.pages))).toContain('plugin:weather-station:outdoor');
  await expect(page.locator('#pluginZipBtn')).toBeFocused();
});

test('Remove can also take its widgets, Smart Stack cards included, off the pages as an unsaved change', async ({ page }) => {
  await open(page, { pages: PLACED, plugins: [entry('off', summary())] });
  await page.getByRole('button', { name: 'Remove Weather station' }).click();
  await page.getByRole('checkbox', { name: 'Also remove its widgets from my pages' }).check();
  await page.getByRole('dialog').getByRole('button', { name: 'Remove', exact: true }).click();
  await expect(page.locator('#pluginStatus')).toHaveText('Plugin removed. Save to take its widgets off your pages.');
  const pages = await page.evaluate(() => cfg.pages);
  expect(pages[0].widgets.map((w) => w.type)).toEqual(['clock', 'stack']);
  expect(pages[0].widgets[1].options.widgets.map((w) => w.type)).toEqual(['clock']);
  await expect(page.locator('#save')).toBeEnabled();
});

test('removing a plugin nothing uses says so, and a refused removal keeps the dialog', async ({ page }) => {
  await open(page, { plugins: [entry('on', summary())] });
  await page.getByRole('button', { name: 'Remove Weather station' }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toContainText('No widget on your pages uses it.');
  await expect(dialog.getByRole('checkbox')).toHaveCount(0);
  await page.evaluate(() => { window.__agent.fail = { code: 'plugin.removeFailed' }; });
  await dialog.getByRole('button', { name: 'Remove', exact: true }).click();
  await expect(page.getByRole('alert')).toContainText('PhoneBox could not save the change.');
  await expect(page.locator('#plugin-box-weather-station')).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Remove Weather station' })).toBeFocused();
});

test('an enabled plugin\'s widgets are in the catalog under Plugins with a mark, as text, and place with their own options', async ({ page }) => {
  await page.goto('/panel/style.css');
  await page.evaluate(() => localStorage.setItem('pb-demo-config', JSON.stringify({ display: { language: 'tr', theme: 'default' },
    pages: [{ id: 'p1', title: 'One', widgets: [] }] })));
  await page.goto('/settings/#pages');
  await expect(page.locator('#palette .pal').first()).toBeVisible();
  // a built-in widget name that the Turkish dictionary translates: a plugin that uses the same words must keep them
  const shared = await page.evaluate(() => catalogRaw.widgets.map((w) => w.name).find((n) => tc(n) !== n));
  expect(shared).toBeTruthy();
  await page.evaluate((name) => {
    catalogRaw.widgets.push({ type: 'plugin:weather-station:outdoor', category: 'Plugins', name, icon: '🧩', desc: '<b>bold</b> reading',
      w: 3, h: 2, minW: 2, minH: 1, options: [{ key: 'station', label: 'Station key', type: 'text', default: 'weather-station.garden' }],
      plugin: { id: 'weather-station', name: 'Weather <i>station</i>' } });
    localizeCatalog();
    renderPalette();
  }, shared);
  const entry = page.locator('#palette .pal', { hasText: 'bold' });
  await expect(entry.locator('b')).toHaveText(shared);
  await expect(entry).toContainText('Eklenti: Weather <i>station</i>'); // the mark, in the panel language, with the plugin\'s name as text
  await expect(entry.locator('i')).toHaveCount(0);
  await expect(page.locator('#palette .pal-cat', { hasText: 'Eklentiler' })).toHaveCount(1);
  await entry.click();
  const placed = await page.evaluate(() => cfg.pages[0].widgets.map((w) => ({ type: w.type, options: w.options })));
  expect(placed).toEqual([{ type: 'plugin:weather-station:outdoor', options: { station: 'weather-station.garden' } }]);
  // its option editor is the one every widget has, and the mark names the plugin
  await expect(page.locator('#inspector')).toContainText('Station key');
  await expect(page.locator('#inspector')).toContainText('Eklenti: Weather <i>station</i>');
  // a plugin widget whose plugin is off or gone keeps its place and is named for its plugin
  await page.evaluate(() => { catalogRaw.widgets.pop(); localizeCatalog(); renderCanvas(); renderInspector(); });
  await expect(page.locator('#inspector')).toContainText('Eklenti: weather-station');
});

test('switching a plugin on offers its widgets in the layout editor, and switching it off takes them away', async ({ page }) => {
  const widget = { id: 'outdoor', type: 'plugin:weather-station:outdoor', name: 'Outdoor reading', desc: 'Temperature and wind.', w: 3, h: 2, minW: 2, minH: 1,
    options: [{ key: 'station', label: 'Station key', type: 'text', default: 'weather-station.garden' }, { key: 'showWind', label: 'Show wind', type: 'bool', default: true }] };
  await page.goto('/panel/style.css');
  await page.evaluate(() => localStorage.setItem('pb-demo-config', JSON.stringify({ display: { language: 'en', theme: 'default' }, pages: [{ id: 'p1', title: 'One', widgets: [] }] })));
  await page.goto('/settings/#pages');
  await expect(page.locator('#palette .pal').first()).toBeVisible();
  await page.evaluate(installFakeAgent);
  await page.evaluate((p) => { window.__agent.plugins = [{ id: p.id, status: 'off', problem: null, plugin: p, approved: null }]; }, summary({ widgets: [widget] }));
  await page.goto('/settings/#s/system/plugins'); // same page: only the hash changes
  await page.click('#pluginRescan');
  await expect(page.locator('#pluginStatus')).toHaveText(/rescanned/i);
  await expect(page.locator('#palette .pal-cat', { hasText: 'Plugins' })).toHaveCount(0);

  await page.locator('#plugin-box-weather-station label.switch').click();
  await expect(page.locator('#plugin-box-weather-station .pill')).toHaveText('On');
  // the catalog is read again, so the widget can be placed without reloading Settings
  const entry = page.locator('#palette .pal', { hasText: 'Outdoor reading' });
  await expect(page.locator('#palette .pal-cat', { hasText: 'Plugins' })).toHaveCount(1);
  await expect(entry).toContainText('Plugin: Weather station');
  await entry.evaluate((el) => el.click());
  expect(await page.evaluate(() => cfg.pages[0].widgets.map((w) => w.type))).toEqual(['plugin:weather-station:outdoor']);
  await expect(page.locator('#inspector')).toContainText('Station key');
  await expect(page.locator('#inspector')).toContainText('Show wind');

  await page.locator('#plugin-box-weather-station label.switch').click();
  await expect(page.locator('#plugin-box-weather-station .pill')).toHaveText('Off');
  await expect(page.locator('#palette .pal', { hasText: 'Outdoor reading' })).toHaveCount(0);
  await expect(page.locator('#palette .pal-cat', { hasText: 'Plugins' })).toHaveCount(0);
  // the widget that was placed keeps its place, named for its plugin
  expect(await page.evaluate(() => cfg.pages[0].widgets.map((w) => w.type))).toEqual(['plugin:weather-station:outdoor']);
  await expect(page.locator('#inspector')).toContainText('Plugin: weather-station');
});

test('DOM ids stay apart for plugin ids that look alike, and a folder name with a space still labels its block', async ({ page }) => {
  const named = summary({ id: 'name-x', name: 'Named' });
  const other = summary({ id: 'x', name: 'Other' });
  await open(page, { plugins: [entry('off', named), entry('off', other), entry('invalid', null, { id: 'bad folder', problem: { code: 'plugin.badFolderName' } })] });
  await expect(page.getByRole('group', { name: 'Named' })).toHaveCount(1);
  await expect(page.getByRole('group', { name: 'Other' })).toHaveCount(1);
  await expect(page.getByRole('group', { name: 'bad folder' })).toHaveCount(1);
  const ids = await page.evaluate(() => [...document.querySelectorAll('#pluginList [id]')].map((e) => e.id));
  expect(ids.length).toBeGreaterThanOrEqual(6);
  expect(new Set(ids).size).toBe(ids.length);
  await expect(page.locator('#plugin-box-x2 .plug-problem')).toContainText('not allowed'); // no Remove: a name the agent cannot be given
  await expect(page.getByRole('button', { name: /^Remove bad folder/ })).toHaveCount(0);
});

test('a placed plugin widget whose plugin is not announced to the phone says so, with no error and no "Unknown widget"', async ({ page }) => {
  const errors = [];
  page.on('pageerror', (e) => errors.push(String(e)));
  page.on('console', (m) => {
    if (m.type() !== 'error') return;
    // The panel's default demo also asks public APIs (the weather one, for example); a shared CI runner can get a 429 there.
    // That is outside this test, so do not fail it on that one external response (as pet-widget.spec.js does).
    const externalRateLimit = /429 \(Too Many Requests\)/.test(m.text()) && !/^https?:\/\/(127\.0\.0\.1|localhost)[:/]/.test(m.location().url); // any outside host, not the demo site itself
    if (!externalRateLimit) errors.push(m.text());
  });
  await page.goto('/panel/');
  await page.evaluate(() => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, rules: [], shortcuts: [], display: { language: 'en' },
      pages: [{ id: 'one', title: 'One', widgets: [
        { id: 'a', type: 'plugin:weather-station:outdoor', x: 0, y: 0, w: 3, h: 2, options: {} },
        { id: 'b', type: 'clock', x: 3, y: 0, w: 3, h: 2, options: {} },
        { id: 's', type: 'stack', x: 6, y: 0, w: 4, h: 2, options: { widgets: [{ id: 'c1', type: 'plugin:weather-station:outdoor', enabled: true, options: {} }] } },
      ] }] }));
  });
  await page.reload();
  await expect(page.locator('.w-clock')).toBeVisible();
  // both the widget on the page and the Smart Stack's card say the plugin is off or not installed (the class has no colons)
  await expect(page.locator('.w-plugin-weather-station-outdoor')).toHaveCount(2);
  await expect(page.locator('.w-plugin-weather-station-outdoor').first()).toContainText('Plugin weather-station is off or not installed');
  await expect(page.locator('.w-stack .w-plugin-weather-station-outdoor')).toContainText('Plugin weather-station is off or not installed');
  await expect(page.locator('body')).not.toContainText('Unknown widget');
  expect(errors).toEqual([]);
});

test('Tab stays inside the plugin dialog, wrapping at both ends, and focus goes back to the opener', async ({ page }) => {
  await open(page, { plugins: [entry('off', summary())] });
  await stage(page, summary({ id: 'other', name: 'Other' }));
  await zip(page);
  await expect(page.getByRole('dialog', { name: 'Install plugin' })).toBeVisible();
  const inside = () => page.evaluate(() => !!document.activeElement?.closest('.modal-box'));
  await expect(page.locator('#pluginDlgTitle')).toBeFocused();
  for (let i = 0; i < 7; i++) { await page.keyboard.press('Tab'); expect(await inside()).toBe(true); }
  await page.keyboard.press('Shift+Tab');
  await page.keyboard.press('Shift+Tab');
  for (let i = 0; i < 7; i++) { await page.keyboard.press('Shift+Tab'); expect(await inside()).toBe(true); }
  // focus pushed outside (a click on the page behind lands on the overlay, a script, an assistive tool) is pulled back
  await page.evaluate(() => document.getElementById('pluginRescan').focus());
  expect(await inside()).toBe(true);
  await page.keyboard.press('Escape');
  await expect(page.locator('#pluginZipBtn')).toBeFocused();
  // and the trap is gone with the dialog
  await page.focus('#pluginRescan');
  await expect(page.locator('#pluginRescan')).toBeFocused();
});

test('after the files are installed but the approval could not be saved, Install is not offered again', async ({ page }) => {
  await open(page);
  await stage(page, summary());
  await zip(page);
  await page.evaluate(() => { window.__agent.fail = { code: 'plugin.saveFailed' }; });
  await page.getByRole('button', { name: 'Install', exact: true }).click();
  await expect(page.getByRole('alert')).toContainText('PhoneBox could not save the change.');
  await expect(page.getByRole('button', { name: 'Install', exact: true })).toHaveCount(0);
  await expect(page.locator('#modalClose')).toBeFocused();
  const before = (await agentState(page)).calls.filter((c) => c.method === 'GET').length;
  expect(before).toBe(1); // the list was read again (Settings opened on a Rescan, which is a POST)
  await page.keyboard.press('Escape');
  // the spent token is not discarded again
  expect((await agentState(page)).calls.some((c) => c.method === 'DELETE')).toBe(false);
});

test('a rescan that cannot save its automatic switch-off says so instead of "rescanned"', async ({ page }) => {
  await open(page, { plugins: [entry('changed', summary())] });
  await page.evaluate(() => { window.__agent.rescanFails = true; });
  await page.click('#pluginRescan');
  await expect(page.locator('#pluginStatus')).toHaveText('PhoneBox could not save the change. Check that the disk has room and that no program is using the files, then try again.');
  await expect(page.locator('#plugin-box-weather-station .pill')).toHaveText('Changed since you approved it');
  await page.evaluate(() => { window.__agent.rescanFails = false; });
  await page.click('#pluginRescan');
  await expect(page.locator('#pluginStatus')).toHaveText('Plugins rescanned.');
});

test('a plugin option named widgets stays editable on a plugin card inside a Smart Stack', async ({ page }) => {
  await page.goto('/panel/style.css');
  await page.evaluate(() => localStorage.setItem('pb-demo-config', JSON.stringify({ display: { language: 'en', theme: 'default' },
    pages: [{ id: 'p1', title: 'One', widgets: [{ id: 's', type: 'stack', x: 0, y: 0, w: 6, h: 3, options: { widgets: [
      { id: 'c1', type: 'plugin:weather-station:outdoor', enabled: true, options: {} },
      { id: 'c2', type: 'clock', enabled: true, options: {} },
    ] } }] }] })));
  await page.goto('/settings/#pages');
  await expect(page.locator('#palette .pal').first()).toBeVisible();
  await page.evaluate(() => {
    catalogRaw.widgets.push({ type: 'plugin:weather-station:outdoor', category: 'Plugins', name: 'Outdoor reading', icon: '🧩', desc: 'x', w: 3, h: 2, minW: 2, minH: 1,
      options: [{ key: 'widgets', label: 'Sensor names', type: 'text', default: '' }, { key: 'units', label: 'Units label', type: 'text', default: 'C' }],
      plugin: { id: 'weather-station', name: 'Weather station' } });
    localizeCatalog();
    selWidget = 0;
    renderCanvas(); renderInspector();
  });
  await page.locator('.stack-row-name', { hasText: 'Outdoor reading' }).click();
  await expect(page.locator('.stack-sub-config')).toContainText('Units label');
  await expect(page.locator('.stack-sub-config')).toContainText('Sensor names');
  // the card of a built-in type still does not offer the stack's own list
  await page.locator('.stack-row-name', { hasText: 'Clock' }).click();
  await expect(page.locator('.stack-sub-config')).not.toContainText('Sensor names');
});

test('the live preview is told which plugins are on, the way the agent tells a phone', async ({ page }) => {
  await open(page, { pages: [{ id: 'p1', title: 'One', widgets: [] }], plugins: [entry('on', summary()), entry('off', summary({ id: 'other-one', name: 'Other' }))] });
  const sent = await page.evaluate(() => previewPlugins());
  expect(sent).toEqual([{ id: 'weather-station', rev: SHA.slice(0, 16), api: 1, widgets: ['outdoor'] }]);
  expect(Object.keys(sent[0]).sort()).toEqual(['api', 'id', 'rev', 'widgets']);
});

test('the live preview draws the widget of a plugin that is on, and says so for one that is off', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 860 });
  const bundle = { id: 'weather-station', version: '1.2.0', rev: SHA.slice(0, 16), api: 1, icon: 'data:image/png;base64,AAAA', reads: { push: [], state: [] },
    widgets: { outdoor: { doc: '<div id="t">preview-ready</div>', options: [] } }, strings: { en: {} } };
  await page.route('**/api/plugin?*', (route) => route.fulfill({ json: bundle }));
  const placed = { id: 'w1', type: 'plugin:weather-station:outdoor', x: 0, y: 0, w: 6, h: 4, options: {} };
  await open(page, { pages: [{ id: 'p1', title: 'One', widgets: [placed] }], plugins: [entry('on', summary())] });
  await page.evaluate(() => { location.hash = '#pages'; });
  await page.locator('#stageSeg button', { hasText: 'Live preview' }).click();
  const preview = page.frameLocator('#previewBox iframe');
  const inner = preview.locator('.w-plugin iframe.plugin-frame').first().contentFrame().locator('iframe').contentFrame();
  await expect(inner.locator('#t')).toHaveText('preview-ready', { timeout: 20000 });
  // switched off here: the preview is told so and the widget says it
  await page.evaluate(() => { window.__agent.plugins[0].status = 'off'; });
  await page.evaluate(() => loadPlugins());
  await expect(preview.locator('.w-plugin .plugin-note')).toHaveText('Plugin weather-station is off or not installed', { timeout: 10000 });
  // the preview shares this storage with the panel it frames: it keeps no hang markers or suspensions of its own
  expect(await page.evaluate(() => ['pb-plugin-run', 'pb-plugin-unclean', 'pb-plugin-suspended', 'pb-plugin-starts'].map((k) => localStorage.getItem(k)))).toEqual([null, null, null, null]);
});

test('every problem code the agent can send has a plain-words message, and every string exists in every language', async ({ page }) => {
  // the codes are the string literals the agent passes to PluginProblem/PluginException
  const agentDir = path.join(__dirname, '..', '..', 'agent', 'PhoneBox.Agent');
  const codes = new Set();
  for (const f of fs.readdirSync(agentDir).filter((n) => /^Plugin.*\.cs$/.test(n))) {
    const src = fs.readFileSync(path.join(agentDir, f), 'utf8');
    for (const m of src.matchAll(/(?:new PluginProblem|new PluginException|Problem)\(\s*"([a-z]+\.[A-Za-z]+)"/g)) codes.add(m[1]);
  }
  expect(codes.size).toBeGreaterThan(40);
  const html = fs.readFileSync(path.join(agentDir, 'settings.html'), 'utf8');
  const table = html.slice(html.indexOf('const PLUGIN_ERRORS = {'), html.indexOf('function pluginMessage'));
  const unmapped = [...codes].filter((c) => !table.includes(`'${c}'`));
  expect(unmapped, `problem codes without a message in settings.html:\n${unmapped.join('\n')}`).toEqual([]);

  await page.goto('/settings/#s/system/plugins');
  const out = await page.evaluate(() => {
    const I18n = window.PhoneBoxI18n;
    const tokens = (s) => (s.match(/\{[A-Za-z]+\}/g) || []).sort().join();
    I18n.setLang('en');
    const keys = [...new Set([...document.documentElement.innerHTML.matchAll(/s\.plugins\.[A-Za-z.]+[A-Za-z]/g)].map((m) => m[0]))]
      .concat(['s.plugins.err.tooBig']);
    const groups = [...document.querySelectorAll('script')].map((s) => s.textContent).join('\n');
    const errorGroups = [...groups.matchAll(/^ {2}([a-zA-Z]+): \[/gm)].map((m) => m[1]);
    const wanted = [...new Set(keys.concat(errorGroups.map((g) => 's.plugins.err.' + g)).concat(['s.plugins.err.generic', 's.plugins.err.detail']))]
      .filter((k) => I18n.t(k) !== k);
    const english = Object.fromEntries(wanted.map((k) => [k, I18n.t(k)]));
    const problems = [];
    for (const { code } of I18n.LANGUAGES) {
      if (code === 'en') continue;
      I18n.setLang(code);
      for (const k of wanted) {
        const v = I18n.t(k);
        if (v === k || !v.trim()) problems.push(`${code}: ${k} missing`);
        else if (tokens(v) !== tokens(english[k])) problems.push(`${code}: ${k} placeholders ${tokens(v)} vs ${tokens(english[k])}`);
      }
    }
    const own = (code) => Object.prototype.hasOwnProperty.call(I18n.CATALOG[code] || {}, 'Plugins');
    return { count: wanted.length, problems, catalog: I18n.LANGUAGES.filter(({ code }) => code !== 'en' && !own(code)).map((l) => l.code) };
  });
  expect(out.count).toBeGreaterThan(70);
  expect(out.problems).toEqual([]);
  expect(out.catalog).toEqual([]); // the catalog's Plugins category is translated too
});

test('the plugin dialog and its list can be used with the keyboard', async ({ page }) => {
  await open(page, { plugins: [entry('off', summary())] });
  // the install buttons are real buttons in reading order, the hidden file inputs are out of it
  await page.focus('#pluginZipBtn');
  await page.keyboard.press('Tab');
  await expect(page.locator('#pluginFolderBtn')).toBeFocused();
  await page.keyboard.press('Tab');
  await expect(page.locator('#pluginRescan')).toBeFocused();
  await page.keyboard.press('Tab');
  await expect(page.getByRole('checkbox', { name: 'Use Weather station' })).toBeFocused();
  await page.keyboard.press('Tab');
  await expect(page.getByRole('button', { name: 'Remove Weather station' })).toBeFocused();
  // the list is a labelled group per plugin
  await expect(page.getByRole('group', { name: 'Weather station' })).toBeVisible();
  // Enter on the focused Remove button opens a dialog whose title has the focus; Tab reaches Remove then Cancel
  await page.keyboard.press('Enter');
  await expect(page.getByRole('dialog', { name: 'Remove Weather station?' })).toBeVisible();
  await expect(page.locator('#pluginDlgTitle')).toBeFocused();
  await page.keyboard.press('Tab');
  await expect(page.locator('#pluginConfirm')).toBeFocused();
  await page.keyboard.press('Tab');
  await expect(page.locator('#modalClose')).toBeFocused();
  await page.keyboard.press('Escape');
  await expect(page.getByRole('dialog')).toHaveCount(0);
  // the dialog role is only there while a plugin dialog is open
  await expect(page.locator('.modal-box')).not.toHaveAttribute('role', 'dialog');
});
