const { test, expect } = require('@playwright/test');

// The wallpaper and a page's own picture are saved as soon as they are chosen, so Revert has to send the old one back.
// The demo stores no pictures: the agent's addresses are answered here from a map, '' being the wallpaper.
async function open(page, hash, pictures) {
  await page.goto('/panel/style.css');
  await page.evaluate(() => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, rules: [], shortcuts: [], display: { idleReturnSec: 0 },
      pages: [{ id: 'bg', title: 'Background', enabled: true, photoBg: { enabled: true, dim: 45, blur: 0, source: 'image', cropX: 20, cropY: 50, cropZoom: 200 },
        widgets: [{ id: 'note', type: 'note', x: 0, y: 0, w: 6, h: 6, options: { text: 'Sample' } }] }] }));
  });
  await page.goto('/settings/' + hash);
  await expect(page.locator('#save')).toBeVisible();
  await expect.poll(() => page.evaluate(() => !!saved)).toBe(true);
  await page.evaluate(async (pictures) => {
    window.pictures = pictures;
    window.failNext = false;
    const demoFetch = window.fetch;
    window.fetch = async (url, options = {}) => {
      const u = new URL(String(url), location.origin), id = u.searchParams.get('page') || '';
      if (u.pathname === '/api/wallpaper' && window.unreadable) return new Response(null, { status: 503 });
      if (u.pathname === '/api/wallpaper')
        return pictures[id] ? new Response(new Blob([pictures[id]], { type: 'image/png' })) : new Response(null, { status: 404 });
      if (u.pathname !== '/api/settings/wallpaper') return demoFetch(url, options);
      if (window.hold) await window.hold;
      if (window.failNext) { window.failNext = false; return Response.json({ error: 'Picture in use' }, { status: 400 }); }
      if (options.method === 'DELETE') delete pictures[id]; else pictures[id] = await new Response(options.body).text();
      return Response.json({});
    };
    forgetPagePics(); renderPageEditor();
    await refreshWallpaper();
  }, pictures);
  if (hash === '#pages') await page.locator('#pageSettingsBtn').click(); // a page's photo background lives under Page settings
}
const file = (text) => ({ name: text + '.png', mimeType: 'image/png', buffer: Buffer.from(text) });
const stored = (page, id) => page.evaluate((id) => window.pictures[id] ?? null, id);
const zoom = (page) => page.evaluate(() => cfg.pages[0].photoBg.cropZoom);

test('Revert brings back a page\'s own picture with its crop, also after several changes', async ({ page }) => {
  await open(page, '#pages', { bg: 'old' });
  const input = page.locator('#pagePicRow input[type="file"]');
  await expect(page.locator('#pagePicCrop')).toBeVisible();
  await input.setInputFiles(file('new'));
  await expect.poll(() => stored(page, 'bg')).toBe('new');
  await expect.poll(() => zoom(page)).toBe(100);
  await input.setInputFiles(file('newer'));
  await expect.poll(() => stored(page, 'bg')).toBe('newer');
  await page.locator('#revert').click();
  await expect.poll(() => stored(page, 'bg')).toBe('old');
  expect(await zoom(page)).toBe(200);
  await expect(page.locator('#revert')).toBeDisabled();
});

test('Revert brings back a removed wallpaper, and removes one where there was none', async ({ page }) => {
  await open(page, '#general', { '': 'old' });
  await page.locator('#wallpaperRemove').click();
  await expect.poll(() => stored(page, '')).toBe(null);
  await expect(page.locator('#save')).toBeDisabled(); // the picture is saved already
  await page.locator('#revert').click();
  await expect.poll(() => stored(page, '')).toBe('old');
  await expect(page.locator('#wallpaperRemove')).toBeVisible();

  await open(page, '#general', {});
  await page.locator('#wallpaperFile').setInputFiles(file('new'));
  await expect.poll(() => stored(page, '')).toBe('new');
  await page.locator('#revert').click();
  await expect.poll(() => stored(page, '')).toBe(null);
  await expect(page.locator('#revert')).toBeDisabled();
});

test('Revert brings back a replaced wallpaper with its crop', async ({ page }) => {
  await open(page, '#general', { '': 'old' });
  const wallpaperZoom = () => page.evaluate(() => cfg.display.wallpaper.cropZoom);
  await page.evaluate(() => { Object.assign(cfg.display.wallpaper, { cropX: 20, cropY: 50, cropZoom: 200 }); changed(); });
  await page.locator('#save').click();
  await expect(page.locator('#revert')).toBeDisabled();
  await page.locator('#wallpaperFile').setInputFiles(file('new'));
  await expect.poll(wallpaperZoom).toBe(100);
  expect(await stored(page, '')).toBe('new');
  await page.locator('#revert').click();
  await expect.poll(() => stored(page, '')).toBe('old');
  expect(await wallpaperZoom()).toBe(200);
  await expect(page.locator('#revert')).toBeDisabled();
});

test('a picture that could not be brought back can be reverted again', async ({ page }) => {
  await open(page, '#general', { '': 'old' });
  await page.locator('#wallpaperFile').setInputFiles(file('new'));
  await expect(page.locator('#revert')).toBeEnabled();
  await page.evaluate(() => { window.failNext = true; });
  await page.locator('#revert').click();
  await expect.poll(() => page.evaluate(() => window.failNext)).toBe(false);
  expect(await stored(page, '')).toBe('new');
  await expect(page.locator('#revert')).toBeEnabled();
  await page.locator('#revert').click();
  await expect.poll(() => stored(page, '')).toBe('old');
});

test('Revert pressed during an upload waits for it; after a save the new picture stays', async ({ page }) => {
  await open(page, '#pages', { bg: 'old' });
  const input = page.locator('#pagePicRow input[type="file"]');
  const dim = (value) => page.evaluate((value) => { cfg.pages[0].photoBg.dim = value; changed(); }, value);
  await dim(60); // Revert is enabled before the upload ends
  await page.evaluate(() => { window.hold = new Promise((go) => { window.release = go; }); });
  await input.setInputFiles(file('new'));
  await page.locator('#revert').click();
  await page.evaluate(() => { window.release(); window.hold = null; });
  await expect(page.locator('#revert')).toBeDisabled();
  expect(await stored(page, 'bg')).toBe('old');
  expect(await zoom(page)).toBe(200);

  await input.setInputFiles(file('new'));
  await expect.poll(() => zoom(page)).toBe(100);
  await page.locator('#save').click();
  await expect(page.locator('#revert')).toBeDisabled();
  await dim(70);
  await page.locator('#revert').click();
  await expect(page.locator('#revert')).toBeDisabled();
  expect(await stored(page, 'bg')).toBe('new');
});

test('a picture chosen while Revert waits for an upload comes after the whole Revert', async ({ page }) => {
  await open(page, '#pages', { bg: 'old' });
  const input = page.locator('#pagePicRow input[type="file"]');
  await page.evaluate(() => { cfg.pages[0].photoBg.dim = 60; changed(); window.hold = new Promise((go) => { window.release = go; }); });
  await input.setInputFiles(file('new'));
  await page.locator('#revert').click();
  await input.setInputFiles(file('newer'));
  await page.evaluate(() => { window.release(); window.hold = null; return picBusy; });
  expect(await stored(page, 'bg')).toBe('newer');
  expect(await zoom(page)).toBe(100);
  await page.locator('#revert').click();
  await expect(page.locator('#revert')).toBeDisabled();
  expect(await stored(page, 'bg')).toBe('old');
  expect(await zoom(page)).toBe(200);
});

test('an unreadable picture is not removed, as Revert could not bring it back', async ({ page }) => {
  await open(page, '#general', { '': 'old' });
  await page.evaluate(() => { window.unreadable = true; document.getElementById('wallpaperRemove').click(); return picBusy; });
  expect(await stored(page, '')).toBe('old');
  await expect(page.locator('#revert')).toBeDisabled();
});

test('Revert pressed while a save reads the settings again leaves the saved picture and crop together', async ({ page }) => {
  await open(page, '#pages', { bg: 'old' });
  await page.locator('#pagePicRow input[type="file"]').setInputFiles(file('new'));
  await expect.poll(() => zoom(page)).toBe(100);
  await page.evaluate(() => {
    const go = new Promise((r) => { window.release = r; }), before = window.fetch;
    window.fetch = async (url, options) => {
      const res = await before(url, options);
      if (String(url) === '/api/settings' && !options?.method) { window.reading = true; await go; }
      return res;
    };
  });
  await page.locator('#save').click();
  await expect.poll(() => page.evaluate(() => !!window.reading)).toBe(true);
  await page.locator('#revert').click();
  await page.evaluate(async () => { await new Promise((r) => setTimeout(r, 100)); window.release(); await saving; await picBusy; });
  expect(await stored(page, 'bg')).toBe('new');
  expect(await zoom(page)).toBe(100);
  await expect(page.locator('#revert')).toBeDisabled();
});

test('Set up of the phone mic reads the settings again, and Revert still brings the old wallpaper back', async ({ page }) => {
  await open(page, '#general', { '': 'old' });
  await page.locator('#wallpaperFile').setInputFiles(file('new'));
  await expect(page.locator('#revert')).toBeEnabled();
  const reads = await page.evaluate(async () => {
    const before = window.fetch, setup = document.getElementById('phoneMicSetup');
    let reads = 0;
    window.fetch = async (url, options) => {
      if (String(url) === setup.dataset.setup) return Response.json({ ok: true, message: 'Ready' });
      if (String(url) === '/api/settings' && !options?.method) reads++;
      return before(url, options);
    };
    await setup.onclick();
    return reads;
  });
  expect(reads).toBe(1);
  await expect(page.locator('#revert')).toBeEnabled();
  await page.locator('#revert').click();
  await expect.poll(() => stored(page, '')).toBe('old');
  await expect(page.locator('#revert')).toBeDisabled();
});
