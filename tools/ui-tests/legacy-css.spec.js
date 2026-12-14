// `inset` and `inset-inline-*` are Chromium 87+. An Android System WebView before that (83-86 is where phones such as a
// Redmi Note 7 are stuck) drops the whole declaration, and a layer that relies on it (the wallpaper, a page's photo
// background, the dim over them) collapses to nothing (#1689). The panel's styles use top/right/bottom/left instead;
// this keeps `inset` out of them and checks the layers still get their size when the engine does not know it.
const { test, expect } = require('@playwright/test');
const fs = require('fs');
const path = require('path');

const WWW = path.join(__dirname, '../../android/app/src/main/assets/www');
const PNG = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64');

// the property `inset`, `inset-inline`, `inset-block-start`, ...: not `--neu-inset: ...` (a custom property) and not
// the `inset` keyword of box-shadow (no colon after it)
const INSET = /(^|[\s;{'"`])inset(-inline|-block)?(-start|-end)?\s*:/;
const INSET_G = /(^|[\s;{'"`])inset(-inline|-block)?(-start|-end)?\s*:[^;}]*;?/g;

const sources = (dir, exts) => fs.readdirSync(dir, { withFileTypes: true }).flatMap((e) =>
  e.isDirectory() ? (e.name === 'fonts' ? [] : sources(path.join(dir, e.name), exts))
    : exts.some((x) => e.name.endsWith(x)) ? [path.join(dir, e.name)] : []);

const stripComments = (css) => css.replace(/\/\*[\s\S]*?\*\//g, (c) => c.replace(/[^\n]/g, ' '));

/** The panel's stylesheet as an engine without `inset` keeps it: every `inset` declaration dropped. */
function withoutInset(css) { return css.replace(INSET_G, '$1'); }

test('the matcher tells the inset property from the box-shadow keyword and custom properties', () => {
  expect(INSET.test('a{position:absolute;inset:0}')).toBe(true);
  expect(INSET.test('a { inset-inline-end: 4px }')).toBe(true);
  expect(INSET.test('a {\n  position: fixed;\n  inset: calc(-2 * var(--x));\n}')).toBe(true);
  expect(INSET.test('el.style.cssText = \'top:0;inset:0\'; x = `<i style="inset:0">`')).toBe(true);
  expect(INSET.test('a { box-shadow: inset 0 1px 0 red, 0 0 0 1px blue inset; }')).toBe(false);
  expect(INSET.test(':root { --neu-inset: inset 4px 4px 8px red; --x-inset: 1px }')).toBe(false);
  expect(withoutInset('a{position:absolute;inset:0;color:red}')).toBe('a{position:absolute;color:red}');
});

test('the panel styles use no inset or inset-inline (Chromium 87+)', () => {
  const found = [];
  for (const file of sources(WWW, ['.css', '.html', '.js'])) {
    if (/[\\/]locale-[^\\/]*\.js$/.test(file)) continue; // translations: text only
    const src = file.endsWith('.css') ? stripComments(fs.readFileSync(file, 'utf8')) : fs.readFileSync(file, 'utf8');
    src.split('\n').forEach((line, i) => {
      if (INSET.test(line) || /\.style\.inset\b|setProperty\(\s*['"]inset/.test(line)) {
        found.push(`${path.relative(WWW, file)}:${i + 1}: ${line.trim().slice(0, 120)}`);
      }
    });
  }
  expect(found).toEqual([]);
});

async function show(page, config) {
  await page.route('**/agent/api/wallpaper*', (route) => route.fulfill({ body: PNG, contentType: 'image/png' }));
  // only the <link> loads get the changed sheets, as an engine without `inset` keeps them
  await page.route('**/*.css', async (route) => {
    if (route.request().resourceType() !== 'stylesheet') return route.continue();
    const response = await route.fetch();
    await route.fulfill({ response, body: withoutInset(await response.text()) });
  });
  await page.goto('/panel/style.css');
  await page.evaluate((config) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, rules: [], shortcuts: [], ...config,
      display: { idleReturnSec: 0, ...(config.display || {}) } }));
  }, config);
  await page.goto('/panel/');
  await expect(page.locator('#pager .w').first()).toBeVisible();
}

const PAGES = (extra = {}) => [{ id: 'p', title: 'P', enabled: true, ...extra, widgets: [
  { id: 'note', type: 'note', x: 0, y: 0, w: 6, h: 6, options: { text: 'Legacy sample' } }] }];

test('the wallpaper and its dim keep their size on an engine without inset', async ({ page }) => {
  await show(page, { wallpaperRev: '1', display: { wallpaper: { dim: 60, blur: 4 } }, pages: PAGES() });
  const layer = page.locator('#wallpaper');
  await expect(layer).toHaveCount(1);
  const view = page.viewportSize();
  const box = await layer.boundingBox();
  // the layer reaches past the screen by twice the blur on every side
  expect(box.width).toBeGreaterThanOrEqual(view.width);
  expect(box.height).toBeGreaterThanOrEqual(view.height);
  const dim = await layer.evaluate((el) => { const r = getComputedStyle(el, '::after'); return [parseFloat(r.width), parseFloat(r.height)]; });
  expect(dim[0]).toBeGreaterThanOrEqual(view.width);
  expect(dim[1]).toBeGreaterThanOrEqual(view.height);
});

test("a page's photo background keeps its size on an engine without inset", async ({ page }) => {
  await show(page, { pages: PAGES({ pictureRev: '1', photoBg: { enabled: true, dim: 60, blur: 6, source: 'image' } }) });
  const bg = page.locator('.page-bg');
  await expect(bg).toHaveCount(1);
  const area = await bg.boundingBox();
  expect(area.width).toBeGreaterThan(100);
  expect(area.height).toBeGreaterThan(100);
  const img = await page.locator('.page-bg-img').first().boundingBox();
  expect(img.width).toBeGreaterThanOrEqual(area.width);
  expect(img.height).toBeGreaterThanOrEqual(area.height);
  const dim = await page.locator('.page-bg-dim').boundingBox();
  expect(dim.width).toBeGreaterThanOrEqual(area.width - 1);
  expect(dim.height).toBeGreaterThanOrEqual(area.height - 1);
});

test('the corner badges keep their mirrored place in a right-to-left language', async ({ page }) => {
  await show(page, { pages: [{ id: 'p', title: 'P', enabled: true, widgets: [{ id: 'm', type: 'media', x: 0, y: 0, w: 8, h: 6, options: {} }] }] });
  await page.evaluate(() => { document.documentElement.dir = 'rtl'; });
  const swap = page.locator('.m-swap').first();
  await swap.evaluate((el) => { el.hidden = false; });
  const side = async () => swap.evaluate((el) => {
    const w = el.closest('.w').getBoundingClientRect(), b = el.getBoundingClientRect();
    return { fromLeft: Math.round(b.left - w.left), fromRight: Math.round(w.right - b.right), direction: getComputedStyle(el).direction };
  });
  const rtl = await side();
  expect(rtl.direction).toBe('rtl');
  expect(rtl.fromLeft).toBeLessThan(rtl.fromRight);
  await page.evaluate(() => { document.documentElement.dir = 'ltr'; });
  const ltr = await side();
  expect(ltr.fromRight).toBeLessThan(ltr.fromLeft);
  // the dots of the Discord call buttons and bar are placed the same way
  const dots = await page.evaluate(() => {
    const out = {};
    for (const [name, html] of [['dcf', '<button class="dcf-call"><span class="dcf-dot"></span></button>'], ['dcb', '<span class="dcb-dot"></span>']]) {
      const host = document.querySelector('.w'); host.insertAdjacentHTML('beforeend', html);
      const el = host.lastElementChild.classList.contains('dcb-dot') ? host.lastElementChild : host.lastElementChild.firstElementChild;
      for (const dir of ['ltr', 'rtl']) { document.documentElement.dir = dir; const s = getComputedStyle(el); out[name + dir] = [s.left, s.right]; }
      host.lastElementChild.remove();
    }
    return out;
  });
  expect(dots.dcfltr[1]).toBe('4px'); expect(dots.dcfrtl[0]).toBe('4px');
  expect(dots.dcbltr[1]).toBe('2px'); expect(dots.dcbrtl[0]).toBe('2px');
});
