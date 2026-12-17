// The album art tint levels (#1802): display.artTint off / subtle (true, the old switch) / vivid / immersive, and a page's
// own appearance.artTint. Subtle must stay today's glow; Vivid and Immersive draw the cover's main colours under the
// theme's contrast bound and crossfade, except with Reduce motion; on e-ink they show as Subtle.
const { test, expect } = require('@playwright/test');

async function show(page, config = {}) {
  await page.goto('/panel/style.css');
  await page.evaluate((config) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, shortcuts: [], display: { idleReturnSec: 0 },
      pages: [{ id: 'one', title: 'One', widgets: [{ id: 'note', type: 'note', x: 0, y: 0, w: 6, h: 6, options: { text: 'Tint sample' } }] }],
      ...config }));
  }, config);
  await page.goto('/panel/');
  await expect(page.locator('.w-note').first()).toBeVisible();
  // Until the config is applied the panel runs on its defaults, whose night screen is on from 00:30 to 07:30, and a
  // key pressed then only wakes it (the CI runs in UTC, so this is a real time of day there): wait until it is off.
  await expect(page.locator('body')).not.toHaveClass(/(^|\s)night(\s|$)/);
}

// a cover in two colours, pink and yellow, handed to the panel as the playing song's artwork
const playCover = (page) => page.evaluate(async () => {
  const c = document.createElement('canvas');
  c.width = c.height = 40;
  const g = c.getContext('2d');
  g.fillStyle = '#ff4fa3'; g.fillRect(0, 0, 20, 40);
  g.fillStyle = '#ffd60a'; g.fillRect(20, 0, 20, 40);
  const img = new Image();
  img.src = c.toDataURL();
  await img.decode();
  const { setArtColor, averageColor } = await import('/panel/main.js');
  setArtColor(averageColor(img), img);
  return averageColor(img);
});

const shownLayer = '.album-tint .at-layer.on';
const ambient = (page) => page.evaluate(() => getComputedStyle(document.documentElement).getPropertyValue('--ambient').trim());
// the colours the shown layer paints, as [r, g, b, a] (none without a shown layer)
const stops = (page) => page.evaluate((sel) => {
  const layer = document.querySelector(sel);
  if (!layer) return [];
  const s = getComputedStyle(layer);
  return ((s.backgroundImage + ' ' + s.backgroundColor).match(/rgba?\([^)]+\)/g) || [])
    .map((c) => { const v = c.match(/[\d.]+/g).map(Number); return v.length === 4 ? v : [...v, 1]; });
}, shownLayer);
const lin = (c) => { c /= 255; return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4; };
const lum = ([r, g, b]) => 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b);
const hue = ([r, g, b]) => {
  const mx = Math.max(r, g, b), mn = Math.min(r, g, b);
  if (mx === mn) return 0;
  const h = mx === r ? (g - b) / (mx - mn) : mx === g ? 2 + (b - r) / (mx - mn) : 4 + (r - g) / (mx - mn);
  return (h * 60 + 360) % 360;
};
const magenta = (c) => hue(c) >= 290 || hue(c) < 15, amber = (c) => hue(c) >= 25 && hue(c) <= 80;
// The demo starts on the panel's fallback layout, whose media widget shows the demo's own song: its colours can be on
// screen when the test's cover is handed over, and the new ones show two frames later. Wait for this cover's pink and
// yellow.
const showsCover = (page) => expect.poll(async () => {
  const opaque = (await stops(page)).filter((c) => c[3] >= 0.5);
  return opaque.some(magenta) && opaque.some(amber);
}).toBe(true);

test('Subtle (the old switch on) keeps today\'s glow and draws no colours layer', async ({ page }) => {
  await show(page, { display: { idleReturnSec: 0, artTint: true } });
  const average = await playCover(page);
  await expect(page.locator('body')).not.toHaveClass(/album-tint-on/);
  await expect(page.locator(shownLayer)).toHaveCount(0);
  expect(await page.evaluate(() => getComputedStyle(document.documentElement).getPropertyValue('--ambient').trim())).toBe(average);
});

test('Immersive paints the cover\'s colours, not their average, inside the contrast bound', async ({ page }) => {
  await show(page, { display: { idleReturnSec: 0, artTint: 'immersive' } });
  const average = await playCover(page);
  await expect(page.locator('body')).toHaveClass(/album-tint-on/);
  // pink and yellow both, darkened: a magenta and an amber, where the average would be one orange
  await showsCover(page);
  const colours = await stops(page);
  // the default theme's --muted (#8a94a3) keeps 4.5:1 on every colour, bare and through a card (white at 4.5 %)
  const max = (lum([138, 148, 163]) + 0.05) / 4.5 - 0.05;
  for (const c of colours) {
    const card = c.slice(0, 3).map((v) => v * (1 - 0.045) + 255 * 0.045);
    expect(Math.max(lum(c), lum(card))).toBeLessThanOrEqual(max + 0.002);
  }
  // the accent-coloured text (the source label) takes a light shade of the main colour, not the average
  const accent = await page.evaluate(() => getComputedStyle(document.documentElement).getPropertyValue('--ambient').trim());
  expect(accent).not.toBe(average);
  expect(lum(accent.split(',').map(Number))).toBeGreaterThan(0.35);
});

test('between two songs the colours wait for the next cover instead of falling back to the theme', async ({ page }) => {
  await show(page, { display: { idleReturnSec: 0, artTint: 'immersive' } });
  await playCover(page);
  await showsCover(page);
  const accent = () => page.evaluate(() => getComputedStyle(document.documentElement).getPropertyValue('--ambient').trim());
  const before = { accent: await accent(), colours: JSON.stringify(await stops(page)) };
  // the next song's title arrives first: the media widget clears the cover
  await page.evaluate(async () => (await import('/panel/main.js')).setArtColor(null));
  await page.waitForTimeout(800);
  await expect(page.locator('body')).toHaveClass(/album-tint-on/);
  expect(await accent()).toBe(before.accent);
  // then its cover: straight to its colours
  await page.evaluate(async () => {
    const c = document.createElement('canvas'); c.width = c.height = 40;
    const g = c.getContext('2d'); g.fillStyle = '#1f6feb'; g.fillRect(0, 0, 40, 40);
    const img = new Image(); img.src = c.toDataURL(); await img.decode();
    const { setArtColor, averageColor } = await import('/panel/main.js');
    setArtColor(averageColor(img), img);
  });
  await expect.poll(async () => JSON.stringify(await stops(page))).not.toBe(before.colours);
  await expect(page.locator('body')).toHaveClass(/album-tint-on/);
  // no cover at all for longer (the music stopped): back to the theme
  await page.evaluate(async () => (await import('/panel/main.js')).setArtColor(null));
  await expect(page.locator('body')).not.toHaveClass(/album-tint-on/, { timeout: 6000 });
});

test('a page change just before a new cover fades in still shows it', async ({ page }) => {
  await show(page, { display: { idleReturnSec: 0, artTint: 'immersive' } });
  await page.evaluate(async () => {
    const c = document.createElement('canvas'); c.width = c.height = 40;
    const g = c.getContext('2d');
    g.fillStyle = '#ff4fa3'; g.fillRect(0, 0, 20, 40); g.fillStyle = '#ffd60a'; g.fillRect(20, 0, 20, 40);
    const img = new Image(); img.src = c.toDataURL(); await img.decode();
    const { setArtColor, averageColor, syncArtTint } = await import('/panel/main.js');
    setArtColor(averageColor(img), img);
    await new Promise((r) => setTimeout(r, 0)); // the colours are set in a task, and fade in two frames later
    syncArtTint(); // a page change in between: same level, same cover
  });
  await showsCover(page);
});

test('page changes while the colours wait for the next cover do not make the wait longer', async ({ page }) => {
  await show(page, { display: { idleReturnSec: 0, artTint: 'immersive' } });
  await playCover(page);
  await showsCover(page);
  await page.evaluate(async () => {
    const { setArtColor, syncArtTint } = await import('/panel/main.js');
    setArtColor(null);
    for (let i = 0; i < 5; i++) { await new Promise((r) => setTimeout(r, 700)); syncArtTint(); } // 3.5 s of page changes
  });
  await expect(page.locator('body')).not.toHaveClass(/album-tint-on/, { timeout: 1000 });
});

test('a cover that fails to load takes the previous song\'s colours away', async ({ page }) => {
  await show(page, { display: { idleReturnSec: 0, artTint: 'immersive' }, pages: [{ id: 'm', title: 'M', widgets: [
    { id: 'note', type: 'note', x: 0, y: 0, w: 6, h: 2, options: { text: 'Music' } },
    { id: 'media', type: 'media', x: 0, y: 2, w: 6, h: 4, options: {} },
  ] }] });
  await expect(page.locator('body')).toHaveClass(/album-tint-on/); // the demo song's cover
  await page.locator('.w-media img.art').dispatchEvent('error'); // the next song's cover cannot be read
  await expect(page.locator('body')).not.toHaveClass(/album-tint-on/, { timeout: 6000 });
});

test('a media widget taken away does not colour the page with a cover that loads afterwards', async ({ page }) => {
  await show(page, { display: { idleReturnSec: 0, artTint: true }, pages: [{ id: 'm', title: 'M', widgets: [
    { id: 'note', type: 'note', x: 0, y: 0, w: 6, h: 2, options: { text: 'Music' } },
    { id: 'media', type: 'media', x: 0, y: 2, w: 6, h: 4, options: {} },
  ] }] });
  await expect(page.locator('.w-media img.art.on')).toHaveCount(1);
  const art = await page.locator('.w-media img.art').elementHandle();
  await page.evaluate(async () => {
    const demo = JSON.parse(localStorage.getItem('pb-demo-config'));
    demo.pages[0].widgets = demo.pages[0].widgets.filter((w) => w.type !== 'media');
    localStorage.setItem('pb-demo-config', JSON.stringify(demo));
    const { loadConfig, setArtColor } = await import('/panel/main.js');
    await loadConfig();
    setArtColor(null);
  });
  await expect(page.locator('.w-media')).toHaveCount(0);
  const before = await ambient(page);
  await art.evaluate((img) => img.dispatchEvent(new Event('load')));
  expect(await ambient(page)).toBe(before);
});

test('Follow system works the colours out again for the new theme', async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'dark' });
  await show(page, { display: { idleReturnSec: 0, theme: 'system', artTint: 'immersive' } });
  await playCover(page);
  await showsCover(page);
  const max = (lum([138, 148, 163]) + 0.05) / 4.5 - 0.05;
  for (const c of await stops(page)) expect(lum(c)).toBeLessThanOrEqual(max + 0.002);
  await page.emulateMedia({ colorScheme: 'light' });
  await expect(page.locator('body')).toHaveAttribute('data-theme', 'white');
  const min = (lum([64, 64, 64]) + 0.05) * 4.7 - 0.05;
  await expect.poll(async () => {
    const opaque = (await stops(page)).filter((c) => c[3] >= 0.5);
    return opaque.length > 0 && opaque.every((c) => lum(c) >= min - 0.002);
  }).toBe(true);
});

test('a wallpaper stays on top of the colours, also when it is set after them', async ({ page }) => {
  await show(page, { display: { idleReturnSec: 0, artTint: 'immersive' } });
  await playCover(page);
  await showsCover(page);
  await page.evaluate(async () => {
    const demo = JSON.parse(localStorage.getItem('pb-demo-config'));
    demo.wallpaperRev = '1';
    localStorage.setItem('pb-demo-config', JSON.stringify(demo));
    await (await import('/panel/main.js')).loadConfig();
  });
  await expect(page.locator('#wallpaper')).toHaveCount(1);
  // both are fixed at z-index 0, so the one later in the document is drawn on top
  expect(await page.evaluate(() => {
    const kids = [...document.body.children];
    return kids.indexOf(document.querySelector('.album-tint')) < kids.indexOf(document.getElementById('wallpaper'));
  })).toBe(true);
});

test('a page change while the next cover is still loading keeps the colours on screen', async ({ page }) => {
  // the media widget loads the next cover into the same <img>: read before it has loaded, it would come out black
  await page.route('**/slow-cover.png', async (route) => {
    await new Promise((r) => setTimeout(r, 2000));
    await route.fulfill({ status: 200, contentType: 'image/png', body: Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==', 'base64') });
  });
  await show(page, { display: { idleReturnSec: 0, artTint: 'immersive' } });
  await page.evaluate(async () => {
    const c = document.createElement('canvas'); c.width = c.height = 40;
    const g = c.getContext('2d');
    g.fillStyle = '#ff4fa3'; g.fillRect(0, 0, 20, 40); g.fillStyle = '#ffd60a'; g.fillRect(20, 0, 20, 40);
    const img = new Image(); img.id = 'tint-cover'; img.src = c.toDataURL(); await img.decode();
    window.tintCover = img;
    const { setArtColor, averageColor } = await import('/panel/main.js');
    setArtColor(averageColor(img), img);
  });
  await showsCover(page);
  await page.evaluate(async () => {
    window.tintCover.src = '/slow-cover.png';
    (await import('/panel/main.js')).syncArtTint(); // a page change while it loads
    await new Promise((r) => setTimeout(r, 500));
  });
  const opaque = (await stops(page)).filter((c) => c[3] >= 0.5);
  expect(opaque.some(magenta) && opaque.some(amber)).toBe(true);
});

test('a level that drops below Vivid while the next cover is still loading clears the colours at once', async ({ page }) => {
  await page.route('**/slow-cover.png', async (route) => {
    await new Promise((r) => setTimeout(r, 4000));
    await route.fulfill({ status: 200, contentType: 'image/png', body: Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==', 'base64') });
  });
  await show(page, { display: { idleReturnSec: 0, artTint: true } });
  await page.evaluate(async () => {
    const c = document.createElement('canvas'); c.width = c.height = 40;
    const g = c.getContext('2d');
    g.fillStyle = '#ff4fa3'; g.fillRect(0, 0, 20, 40); g.fillStyle = '#ffd60a'; g.fillRect(20, 0, 20, 40);
    const img = new Image(); img.src = c.toDataURL(); await img.decode();
    window.tintCover = img;
    const m = await import('/panel/main.js');
    m.pages[m.curPage].appearance = { ...m.pages[m.curPage].appearance, artTint: 'immersive' };
    m.setArtColor(m.averageColor(img), img);
  });
  await showsCover(page);
  await page.evaluate(async () => {
    window.tintCover.src = '/slow-cover.png'; // the next cover is loading
    const m = await import('/panel/main.js');
    m.pages[m.curPage].appearance = { ...m.pages[m.curPage].appearance, artTint: 'subtle' };
    m.syncArtTint(); // a Subtle page meanwhile
  });
  await expect(page.locator('body')).not.toHaveClass(/album-tint-on/, { timeout: 1500 });
});

test('a level that drops before the first colours are drawn draws none', async ({ page }) => {
  await show(page, { display: { idleReturnSec: 0, artTint: true } });
  const result = await page.evaluate(async () => {
    const c = document.createElement('canvas'); c.width = c.height = 40;
    const g = c.getContext('2d');
    g.fillStyle = '#ff4fa3'; g.fillRect(0, 0, 20, 40); g.fillStyle = '#ffd60a'; g.fillRect(20, 0, 20, 40);
    const img = new Image(); img.src = c.toDataURL(); await img.decode();
    const m = await import('/panel/main.js');
    const layersBefore = document.querySelectorAll('.album-tint').length;
    m.pages[m.curPage].appearance = { ...m.pages[m.curPage].appearance, artTint: 'immersive' };
    m.setArtColor(m.averageColor(img), img); // its colours are worked out in a task
    m.pages[m.curPage].appearance = { ...m.pages[m.curPage].appearance, artTint: 'subtle' };
    m.syncArtTint(); // back to Subtle before that task ran
    await new Promise((r) => setTimeout(r, 500));
    return { layersBefore, layers: document.querySelectorAll('.album-tint').length, average: m.averageColor(img) };
  });
  expect(result.layersBefore).toBe(0);
  expect(result.layers).toBe(0);
  await expect(page.locator('body')).not.toHaveClass(/album-tint-on/);
  expect(await ambient(page)).toBe(result.average);
});

test('a removed media widget lets its colours go, a rebuilt one keeps them', async ({ page }) => {
  const layout = (widgets) => [{ id: 'm', title: 'M', widgets }];
  const note = { id: 'note', type: 'note', x: 0, y: 0, w: 6, h: 2, options: { text: 'Music' } };
  const media = { id: 'media', type: 'media', x: 0, y: 2, w: 6, h: 4, options: {} };
  await show(page, { display: { idleReturnSec: 0, artTint: 'immersive' }, pages: layout([note, media]) });
  await expect(page.locator('body')).toHaveClass(/album-tint-on/); // the demo song's cover
  const relayout = (pages) => page.evaluate(async (pages) => {
    const demo = JSON.parse(localStorage.getItem('pb-demo-config'));
    demo.pages = pages;
    localStorage.setItem('pb-demo-config', JSON.stringify(demo));
    await (await import('/panel/main.js')).loadConfig();
  }, pages);
  // the layout is rebuilt with the media widget still in it: its new widget brings the cover back within the wait
  await relayout(layout([{ ...note, options: { text: 'Music again' } }, media]));
  await page.waitForTimeout(3800);
  await expect(page.locator('body')).toHaveClass(/album-tint-on/);
  // the media widget is removed: its colours go after the wait
  await relayout(layout([note]));
  await expect(page.locator('.w-media')).toHaveCount(0);
  await expect(page.locator('body')).not.toHaveClass(/album-tint-on/, { timeout: 6000 });
});

test('a newer cover before the fade starts does not repaint the colours on screen', async ({ page }) => {
  await show(page, { display: { idleReturnSec: 0, artTint: 'immersive' } });
  await playCover(page);
  await showsCover(page);
  const unchanged = await page.evaluate(async () => {
    const cover = async (fill) => {
      const c = document.createElement('canvas'); c.width = c.height = 40;
      const g = c.getContext('2d'); g.fillStyle = fill; g.fillRect(0, 0, 40, 40);
      const img = new Image(); img.src = c.toDataURL(); await img.decode(); return img;
    };
    const covers = [await cover('#1f6feb'), await cover('#2ea043')];
    const { setArtColor, averageColor } = await import('/panel/main.js');
    // the layer on screen now: the newer covers are set on the other one, so its own colours never change (checked on the
    // layer itself, not on whichever is on screen at the end, so a fade that starts during the waits does not matter)
    const shown = document.querySelector('.album-tint .at-layer.on'), before = shown.style.background;
    for (const img of covers) { setArtColor(averageColor(img), img); await new Promise((r) => setTimeout(r, 0)); }
    await new Promise((r) => setTimeout(r, 300));
    return shown.style.background === before;
  });
  expect(unchanged).toBe(true);
});

test('a theme change while the colours wait for the next cover fits them to the new theme', async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'dark' });
  await show(page, { display: { idleReturnSec: 0, theme: 'system', artTint: 'immersive' } });
  await playCover(page);
  await showsCover(page);
  await page.evaluate(async () => (await import('/panel/main.js')).setArtColor(null)); // the next song, cover on its way
  await page.emulateMedia({ colorScheme: 'light' });
  await expect(page.locator('body')).toHaveAttribute('data-theme', 'white');
  const min = (lum([64, 64, 64]) + 0.05) * 4.7 - 0.05;
  // within the 3 s wait, not after it
  await expect.poll(async () => {
    const opaque = (await stops(page)).filter((c) => c[3] >= 0.5);
    return opaque.length > 0 && opaque.every((c) => lum(c) >= min - 0.002);
  }, { timeout: 2500 }).toBe(true);
});

test('a page\'s own level follows the page on screen', async ({ page }) => {
  await page.clock.install({ time: new Date('2026-06-15T12:00:00') });
  await show(page, { display: { idleReturnSec: 0, artTint: true }, pages: [
    { id: 'one', title: 'One', widgets: [{ id: 'n1', type: 'note', x: 0, y: 0, w: 6, h: 6, options: { text: 'One' } }] },
    { id: 'music', title: 'Music', appearance: { artTint: 'immersive' }, widgets: [{ id: 'n2', type: 'note', x: 0, y: 0, w: 6, h: 6, options: { text: 'Music' } }] },
  ] });
  const average = await playCover(page);
  await expect(page.locator(shownLayer)).toHaveCount(0);
  await expect.poll(() => ambient(page)).toBe(average);
  await page.evaluate(() => window.onAndroidKey('next'));
  await expect(page.locator(shownLayer)).toHaveCount(1);
  await expect(page.locator('body')).toHaveClass(/album-tint-on/);
  await showsCover(page);
  await expect.poll(() => ambient(page)).not.toBe(average); // the light shade of the main colour
  // back on the Subtle page the accent is the average again, without waiting for the next cover
  await page.evaluate(() => window.onAndroidKey('prev'));
  await expect(page.locator(shownLayer)).toHaveCount(0);
  await expect(page.locator('body')).not.toHaveClass(/album-tint-on/);
  await expect.poll(() => ambient(page)).toBe(average);
  // the same when Display goes from Vivid to Subtle
  await page.evaluate(async () => {
    const demo = JSON.parse(localStorage.getItem('pb-demo-config'));
    demo.display.artTint = 'vivid'; demo.pages[0].appearance = { artTint: null };
    localStorage.setItem('pb-demo-config', JSON.stringify(demo));
    await (await import('/panel/main.js')).loadConfig();
  });
  await expect(page.locator(shownLayer)).toHaveCount(1);
  await expect.poll(() => ambient(page)).not.toBe(average);
  await page.evaluate(async () => {
    const demo = JSON.parse(localStorage.getItem('pb-demo-config'));
    demo.display.artTint = true;
    localStorage.setItem('pb-demo-config', JSON.stringify(demo));
    await (await import('/panel/main.js')).loadConfig();
  });
  await expect(page.locator(shownLayer)).toHaveCount(0);
  await expect.poll(() => ambient(page)).toBe(average);
});

test('a new cover fades in, but not with Reduce motion; e-ink draws no colours', async ({ page }) => {
  await show(page, { display: { idleReturnSec: 0, artTint: 'vivid' } });
  await playCover(page);
  await expect(page.locator(shownLayer)).toHaveCSS('transition-duration', '1.2s');

  await page.emulateMedia({ reducedMotion: 'reduce' });
  await expect(page.locator(shownLayer)).toHaveCSS('transition-duration', '0s');
  await page.emulateMedia({ reducedMotion: 'no-preference' });

  // e-ink: gradients band there, so Vivid shows as Subtle (no layer, the average as the accent)
  await show(page, { display: { idleReturnSec: 0, artTint: 'vivid', eInk: true } });
  const average = await playCover(page);
  await expect.poll(() => ambient(page)).toBe(average);
  await expect(page.locator('.album-tint')).toHaveCount(0);
  await expect(page.locator('body')).not.toHaveClass(/album-tint-on/);
});

test('on the white theme the colours are light enough for its dark text', async ({ page }) => {
  await show(page, { display: { idleReturnSec: 0, theme: 'white', artTint: 'immersive' } });
  await playCover(page);
  await showsCover(page);
  const colours = (await stops(page)).filter((c) => c[3] >= 0.5);
  const min = (lum([64, 64, 64]) + 0.05) * 4.7 - 0.05; // the white theme's --muted is #404040; dark text keeps 4.7:1
  for (const c of colours) expect(lum(c)).toBeGreaterThanOrEqual(min - 0.002);
});

test('Settings: the level reads and writes the old switch, and a page can choose its own', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 1000 });
  await show(page, { display: { idleReturnSec: 0, artTint: false } });
  const stored = () => page.evaluate(() => JSON.parse(localStorage.getItem('pb-demo-config')));
  await page.goto('/settings/#general');
  const level = page.locator('[data-bind="display.artTint"]');
  await expect(level).toHaveValue('off');
  // the select is named by its label, for screen readers
  await expect(page.getByRole('combobox', { name: 'Tint the background with the album art' })).toHaveCount(1);
  for (const [choice, saved] of [['immersive', 'immersive'], ['subtle', true], ['off', false]]) {
    await level.selectOption(choice);
    await page.locator('#save').click();
    await expect(page.locator('#save')).toBeDisabled();
    expect((await stored()).display.artTint).toBe(saved);
  }
  // the global Appearance card has no tint of its own: Display holds the global level
  await expect(page.locator('#appearanceSettings').getByRole('combobox', { name: 'Album art tint on this page' })).toHaveCount(0);

  await page.goto('/settings/#pages');
  await page.locator('#pageSettingsBtn').click();
  const pageEditor = page.locator('details[aria-label="Page appearance"]');
  await pageEditor.locator('summary').click();
  await pageEditor.getByRole('combobox', { name: 'Album art tint on this page' }).selectOption('vivid');
  await page.locator('.wb').first().click();
  await page.locator('#widget-tab-appearance').click();
  await expect(page.locator('details[aria-label="Widget appearance"]').getByRole('combobox', { name: 'Album art tint on this page' })).toHaveCount(0);
  await page.locator('#save').click();
  await expect(page.locator('#save')).toBeDisabled();
  expect((await stored()).pages[0].appearance.artTint).toBe('vivid');
});
