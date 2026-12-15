// A key's picture follows the settings while the panel stays open (#1346): a picture uploaded, replaced or removed on
// the computer reaches the key at the next settings read. The browser keeps every image it decoded by its address for
// as long as the page lives, whatever the agent answers, so the same address would keep showing the old picture.
const { test, expect } = require('@playwright/test');

const svg = (size, fill) => `<svg xmlns="http://www.w3.org/2000/svg" width="${size}" height="${size}" viewBox="0 0 10 10"><rect width="10" height="10" fill="${fill}"/></svg>`;
// what the agent serves for the key: the upload first, the program's own icon once the upload is removed
const UPLOAD = svg(256, '#e11d48'), PROGRAM = svg(32, '#2563eb');

async function open(page, shortcut, widget = {}, picture = UPLOAD) {
  const served = { picture, requests: [] };
  await page.route((url) => url.pathname.endsWith('/agent/api/shortcuts/icon'), (route) => {
    const q = new URL(route.request().url()).searchParams;
    served.requests.push(q.get('upload'));
    if (q.get('upload') === 'true' && served.picture !== UPLOAD) return route.fulfill({ status: 404, body: '' });
    route.fulfill({ contentType: 'image/svg+xml', body: served.picture });
  });
  await page.addInitScript((config) => localStorage.setItem('pb-demo-config', config), JSON.stringify({
    night: { enabled: false }, rules: [], shortcuts: [shortcut],
    pages: [{ id: 'icon-test', title: 'Keys', widgets: [{ id: 'b0', type: 'button', x: 0, y: 0, w: 4, h: 6, options: { id: shortcut.id, ...widget } }] }],
  }));
  await page.goto('/panel/');
  return served;
}

/** Changes the shortcut the way the agent's config does after an upload changed, as the settings page's save would. */
const settingsChanged = (page, change) => page.evaluate((c) => {
  const cfg = JSON.parse(localStorage.getItem('pb-demo-config'));
  Object.assign(cfg.shortcuts[0], c);
  localStorage.setItem('pb-demo-config', JSON.stringify(cfg));
  localStorage.setItem('pb-demo-version', JSON.stringify(JSON.parse(localStorage.getItem('pb-demo-version') || '1') + 1));
}, change);

const naturalWidth = (img) => img.evaluate((el) => el.complete ? el.naturalWidth : 0);

test('a removed upload makes way for the program\'s own icon without reloading the panel', async ({ page }) => {
  const served = await open(page, { id: 'prog', label: 'Program', icon: '🖥️', color: '#6b7280', iconRev: 11, iconUpload: true });
  const img = page.locator('[data-id="icon-test"] .key .k-icon img');
  await expect.poll(() => naturalWidth(img)).toBe(256);
  served.picture = PROGRAM;
  // the agent's answer after the upload was removed: the program's own icon, with that icon's revision
  await settingsChanged(page, { iconRev: 22, iconUpload: false });
  await expect.poll(() => naturalWidth(img), { timeout: 10_000 }).toBe(32);
  await expect(page.locator('[data-id="icon-test"] .key .k-icon')).not.toHaveClass(/k-icon-up/);
});

test('a replaced upload shows the new picture without reloading the panel', async ({ page }) => {
  const served = await open(page, { id: 'art', label: 'Artwork', icon: '🎨', color: '#6b7280', iconRev: 11, iconUpload: true });
  const img = page.locator('[data-id="icon-test"] .key .k-icon img');
  await expect.poll(() => naturalWidth(img)).toBe(256);
  served.picture = svg(128, '#16a34a');
  await settingsChanged(page, { iconRev: 33, iconUpload: true });
  await expect.poll(() => naturalWidth(img), { timeout: 10_000 }).toBe(128);
});

test('a filled Big button whose upload was removed shows the program\'s own icon, not the old picture', async ({ page }) => {
  const served = await open(page, { id: 'prog', label: 'Program', icon: '🖥️', color: '#6b7280', iconRev: 11, iconUpload: true }, { cover: true });
  const key = page.locator('[data-id="icon-test"] .key');
  await expect(key).toHaveClass(/k-cover/);
  served.picture = PROGRAM;
  await settingsChanged(page, { iconRev: 22, iconUpload: false });
  await expect(key).not.toHaveClass(/k-cover/, { timeout: 10_000 });
  await expect.poll(() => naturalWidth(key.locator('.k-icon img')), { timeout: 10_000 }).toBe(32);
});

test('a cover key whose upload is gone stays on the program icon without re-requesting the upload on later config reads', async ({ page }) => {
  const served = await open(page, { id: 'prog', label: 'Program', icon: '🖥️', color: '#6b7280', iconRev: 11, iconUpload: true }, { cover: true }, PROGRAM);
  const key = page.locator('[data-id="icon-test"] .key');
  await expect.poll(() => naturalWidth(key.locator('.k-icon img'))).toBe(32);
  await expect(key).not.toHaveClass(/k-cover/);
  await expect(key.locator('.k-icon')).not.toHaveClass(/k-icon-up/);
  expect(served.requests).toEqual(['true', null]);

  await page.evaluate(async () => (await import('/panel/main.js')).loadConfig());
  await page.waitForTimeout(100);
  expect(served.requests).toEqual(['true', null]);
});

async function watchIconFailure(page) {
  await page.addInitScript(() => {
    window.iconFailed = new Promise((resolve) => {
      window.Image = class extends Image {
        constructor() {
          super();
          this.addEventListener('error', () => {
            if (this.src.includes('/shortcuts/icon?')) resolve();
          });
        }
      };
    });
  });
}

test('a failed online icon is not requested again by later config reads', async ({ page }) => {
  let releaseIcon;
  const heldIcon = new Promise((resolve) => { releaseIcon = resolve; });
  const requests = [];
  await watchIconFailure(page);
  await page.route('**/agent/api/shortcuts/icon?*', async (route) => {
    requests.push(route.request().url());
    await heldIcon;
    await route.fulfill({ status: 404, headers: { 'Cache-Control': 'no-store' } });
  });
  await page.addInitScript((config) => localStorage.setItem('pb-demo-config', config), JSON.stringify({
    night: { enabled: false }, rules: [],
    shortcuts: [{ id: 'prog', label: 'Program', icon: '🎨', color: '#6b7280', iconRev: 11 }],
    pages: [{ id: 'icon-test', title: 'Keys', widgets: [{ id: 'b0', type: 'button', x: 0, y: 0, w: 4, h: 6, options: { id: 'prog' } }] }],
  }));
  await page.goto('/panel/', { waitUntil: 'domcontentloaded' });
  await expect.poll(() => page.evaluate(async () => (await import('/panel/main.js')).online)).toBe(true);
  releaseIcon();
  await page.evaluate(() => window.iconFailed);
  const key = page.locator('[data-id="icon-test"] .key');
  await expect(key.locator('.k-icon svg')).toBeVisible();

  for (let i = 0; i < 2; i++) {
    await page.evaluate(async () => (await import('/panel/main.js')).loadConfig());
  }
  await expect(key.locator('.k-icon svg')).toBeVisible();
  expect(requests).toHaveLength(1);
});

for (const { cover, lateFailure, fallbackTiming, changeIdleTimeout, lateOfflineState } of [
  { cover: false },
  { cover: true },
  { cover: false, lateFailure: true },
  { cover: true, lateFailure: true },
  { cover: true, fallbackTiming: 'after-config' },
  { cover: true, fallbackTiming: 'before-config' },
  { cover: true, changeIdleTimeout: true },
  { cover: true, lateOfflineState: true },
  { cover: false, lateOfflineState: true },
]) {
  const picture = cover ? 'cover' : 'icon';
  const settings = changeIdleTimeout ? 'a changed idle timeout' : 'unchanged settings';
  const timing = lateOfflineState ? (cover ? ' (fallback completes before the first state response)'
    : ' (icon error before the first failed state response)')
    : fallbackTiming === 'before-config' ? ' (fallback arrives before reconnect config)'
    : fallbackTiming ? ' (fallback arrives after reconnect config)' : lateFailure ? ' (image error after reconnect)' : '';
  test(`an uploaded ${picture} recovers after an offline start with ${settings}${timing}`, async ({ page }) => {
    const shortcut = { id: 'art', label: 'Artwork', icon: '🎨', color: '#6b7280', iconRev: 11, iconUpload: true };
    const config = {
      night: { enabled: false }, rules: [], shortcuts: [shortcut],
      display: { idleReturnSec: 90 },
      pages: [{ id: 'icon-test', title: 'Keys', widgets: [{ id: 'b0', type: 'button', x: 0, y: 0, w: 4, h: 6, options: { id: shortcut.id, cover } }] }],
    };
    const reconnectConfig = changeIdleTimeout ? { ...config, display: { idleReturnSec: 120 } } : config;
    let reachable = false;
    const imageRequests = [];
    let releaseImage;
    const heldResponse = new Promise((resolve) => { releaseImage = resolve; });
    let releaseConfig;
    const heldConfig = new Promise((resolve) => { releaseConfig = resolve; });
    let releaseState;
    const heldState = new Promise((resolve) => { releaseState = resolve; });
    if (lateOfflineState && !cover) await watchIconFailure(page);
    await page.route('**/demo.js', (route) => route.fulfill({ contentType: 'text/javascript', body: '' }));
    await page.addInitScript((cfg) => {
      localStorage.setItem('cfg', JSON.stringify(cfg));
      window.Android = { transport: () => 'wifi' };
    }, config);
    await page.route('**/agent/api/**', async (route) => {
      const url = new URL(route.request().url());
      const { pathname } = url;
      if (pathname.endsWith('/shortcuts/icon')) {
        const upload = url.searchParams.get('upload');
        const holdFallback = fallbackTiming && !reachable && upload === null;
        const earlyFallback = cover && lateOfflineState && upload === null;
        const status = reachable || holdFallback || earlyFallback ? 200 : 502;
        imageRequests.push({ upload, status });
        if (holdFallback || (lateFailure && status === 502)) await heldResponse;
        return route.fulfill({ status, headers: { 'Cache-Control': 'no-store' }, contentType: 'image/svg+xml', body: status === 200 ? (earlyFallback ? PROGRAM : UPLOAD) : '' });
      }
      if (!reachable) {
        if (lateOfflineState && pathname.endsWith('/state')) await heldState;
        return route.fulfill({ status: 502 });
      }
      if (pathname.endsWith('/state')) return route.fulfill({ json: { host: 'PC', cfgVersion: '1' } });
      if (pathname.endsWith('/config')) {
        if (fallbackTiming === 'before-config') await heldConfig;
        return route.fulfill({ json: { version: '1', config: reconnectConfig } });
      }
      return route.fulfill({ status: 404 });
    });
    await page.goto('/panel/', { waitUntil: 'domcontentloaded' });
    const key = page.locator('[data-id="icon-test"] .key');
    if (lateOfflineState) {
      if (cover) await expect.poll(() => naturalWidth(key.locator('.k-icon img'))).toBe(32);
      else {
        await page.evaluate(() => window.iconFailed);
        await expect(key.locator('.k-icon svg')).toBeVisible();
      }
      expect(await page.evaluate(async () => (await import('/panel/main.js')).online)).toBe(null);
      releaseState();
    } else {
      await expect(key.locator('.k-icon svg')).toBeVisible();
    }
    await expect(page.locator('body')).toHaveClass(/\boffline\b/);
    const expectedBeforeReconnect = cover && !lateFailure
      ? [{ upload: 'true', status: 502 }, { upload: null, status: fallbackTiming || lateOfflineState ? 200 : 502 }]
      : [{ upload: cover ? 'true' : null, status: 502 }];
    await expect.poll(() => imageRequests.length).toBe(expectedBeforeReconnect.length);
    expect(imageRequests).toEqual(expectedBeforeReconnect);

    const originalKey = await key.elementHandle();
    reachable = true;
    await expect(page.locator('body')).not.toHaveClass(/\boffline\b/);
    if (fallbackTiming === 'before-config') {
      releaseImage();
      await expect.poll(() => naturalWidth(key.locator('.k-icon img'))).toBe(256);
      releaseConfig();
    }
    await expect.poll(() => page.evaluate(async () => (await import('/panel/main.js')).cfgVersion)).toBe('1');
    releaseImage();
    await expect.poll(() => key.locator(cover ? '.k-bg' : '.k-icon img').evaluateAll(
      (images) => images[0]?.naturalWidth || 0,
    )).toBe(256);
    expect(await originalKey.evaluate((el) => el.isConnected)).toBe(true);
    expect(imageRequests).toEqual([...expectedBeforeReconnect, { upload: cover ? 'true' : null, status: 200 }]);
  });
}

test('an output picture recovers after a disconnect without rebuilding the chooser', async ({ page }) => {
  let release;
  const held = new Promise(resolve => { release = resolve; });
  let requests = 0;
  await page.route('**/agent/api/shortcuts/icon?*', async route => {
    if (++requests === 1) {
      await held;
      return route.fulfill({ status: 502, headers: { 'Cache-Control': 'no-store' } });
    }
    return route.fulfill({ contentType: 'image/svg+xml', body: UPLOAD });
  });
  await page.addInitScript(config => localStorage.setItem('pb-demo-config', JSON.stringify(config)), {
    night: { enabled: false }, shortcuts: [],
    pages: [{ id: 'outputs', title: 'Outputs', widgets: [{ id: 'out', type: 'audio-outputs', x: 0, y: 0, w: 6, h: 4,
      options: { outputIcons: { speaker: 'b'.repeat(64) } } }] }],
  });
  await page.goto('/panel/', { waitUntil: 'domcontentloaded' });
  const speaker = page.getByRole('button', { name: 'Desk speakers', exact: true });
  await expect.poll(() => requests).toBe(1);
  await expect(speaker).toHaveText('Desk speakers');
  const original = await speaker.elementHandle();
  // The first request reports its error after the panel has already reconnected and read unchanged settings.
  await page.evaluate(async () => {
    const panel = await import('/panel/main.js');
    panel.setOnline(false);
    panel.setOnline(true);
    await panel.loadConfig();
  });
  release();
  await expect(speaker.locator('img')).toBeVisible();
  expect(await original.evaluate(el => el.isConnected)).toBe(true);
  expect(requests).toBe(2);
});
