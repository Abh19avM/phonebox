// Safe graphics: on phones whose GPU driver crashes the WebView, the app (SafeGraphics.kt) puts html.safe-gfx on the page and
// draws it in software. The page overview's Graphics button (Automatic / Hardware / Safe) is the owner's switch; it exists only
// inside the Android app of a version that has the bridge calls.
const { test, expect } = require('@playwright/test');

/** The panel with a one-note page and a stub app; [app] is its graphics state {mode, safe, tripped}, or null for no graphics calls. */
async function openPanel(page, { app = { mode: 'auto', safe: false, tripped: false }, noApp = false } = {}) {
  if (!noApp) {
    await page.addInitScript((state) => {
      window.__calls = [];
      window.__state = state;
      window.Android = {};
      if (state) {
        window.Android.graphics = () => JSON.stringify(window.__state);
        window.Android.setGraphics = (key, mode) => {
          window.__calls.push(mode);
          // what the app answers: safe for Safe; nothing is tripped after a choice, so Automatic is hardware again
          window.__state = { mode, safe: mode === 'safe', tripped: false };
          return JSON.stringify(window.__state);
        };
      }
    }, app);
  }
  await page.goto('/panel/style.css');
  await page.evaluate(() => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({
      night: { enabled: false }, rules: [], shortcuts: [], display: { language: 'en' },
      pages: [{ id: 'one', title: 'One', enabled: true, widgets: [
        { id: 'n1', type: 'note', x: 0, y: 0, w: 6, h: 3, options: { text: 'loaded', color: '#fbbf24' } },
      ] }],
    }));
  });
  await page.goto('/panel/');
  await expect(page.locator('.note-t')).toHaveText('loaded');
  await page.waitForFunction(() => typeof window.openOverview === 'function');
  await page.evaluate(() => window.openOverview());
  await expect(page.locator('#overview')).toBeVisible();
}

const html = (page) => page.locator('html');
const SAFE = /(^|\s)safe-gfx(\s|$)/;

test('Graphics opens its three choices, and Safe is reached directly, without passing through Hardware', async ({ page }) => {
  await openPanel(page);
  const button = page.locator('#ovGfx');
  const menu = page.locator('#ovGfxMenu');
  await expect(button).toBeVisible();
  await expect(button).toHaveText('Graphics: Automatic');
  await expect(menu).toBeHidden();
  await expect(html(page)).not.toHaveClass(SAFE);

  await button.click();
  await expect(menu).toBeVisible();
  await expect(menu.locator('button')).toHaveText(['Automatic', 'Hardware', 'Safe']);
  await expect(menu.locator('button.on')).toHaveText('Automatic');
  expect(await page.evaluate(() => window.__calls)).toEqual([]); // opening the choices changes nothing

  await menu.getByRole('button', { name: 'Safe' }).click();
  await expect(button).toHaveText('Graphics: Safe');
  await expect(button).toHaveClass(/(^|\s)on(\s|$)/);
  await expect(menu.locator('button.on')).toHaveText('Safe');
  await expect(html(page)).toHaveClass(SAFE);
  expect(await page.evaluate(() => window.__calls)).toEqual(['safe']); // never 'hardware' on the way
  await expect(menu).toBeVisible(); // a choice does not close the overview or the choices
  await expect(page.locator('#overview')).toBeVisible();

  await menu.getByRole('button', { name: 'Hardware' }).click();
  await expect(button).toHaveText('Graphics: Hardware');
  await expect(html(page)).not.toHaveClass(SAFE);

  await menu.getByRole('button', { name: 'Automatic' }).click();
  await expect(button).toHaveText('Graphics: Automatic');
  expect(await page.evaluate(() => window.__calls)).toEqual(['safe', 'hardware', 'auto']);

  await button.click();
  await expect(menu).toBeHidden();
});

test('after Automatic switched by itself the button says so, and the page starts safe', async ({ page }) => {
  await openPanel(page, { app: { mode: 'auto', safe: true, tripped: true } });
  await expect(page.locator('#ovGfx')).toHaveText('Graphics: Automatic (safe now)');
  await expect(html(page)).toHaveClass(SAFE);
  await expect(page.locator('#ovGfx')).toHaveAttribute('title', /two crashes within 15 minutes/);
});

test('without the app, or in an app without the graphics calls, there is no Graphics button', async ({ page }) => {
  await openPanel(page, { noApp: true });
  await expect(page.locator('#ovGfx')).toBeHidden();
});

test('an app from before safe graphics has no Graphics button', async ({ page }) => {
  await openPanel(page, { app: null });
  await expect(page.locator('#ovGfx')).toBeHidden();
  await expect(html(page)).not.toHaveClass(SAFE);
});

test('safe graphics turn off filters, backdrop filters, blend modes, will-change and fade of large layers', async ({ page }) => {
  await openPanel(page, { noApp: true });
  const styles = () => page.evaluate(() => {
    const probe = document.createElement('div');
    probe.id = 'gfxProbe';
    probe.style.cssText = 'filter: blur(4px); backdrop-filter: blur(6px); mix-blend-mode: multiply; will-change: transform;';
    document.body.append(probe);
    const pager = document.getElementById('pager');
    pager.classList.add('fade');
    const p = getComputedStyle(pager), q = getComputedStyle(probe);
    const out = { pagerFilter: p.filter, pagerTransition: p.transitionProperty,
      filter: q.filter, backdrop: q.backdropFilter || q.webkitBackdropFilter, blend: q.mixBlendMode, willChange: q.willChange };
    pager.classList.remove('fade');
    probe.remove();
    return out;
  });
  const normal = await styles();
  expect(normal.pagerFilter).toContain('blur'); // the page fade blurs, unless safe graphics are on
  expect(normal.filter).toContain('blur');
  expect(normal.blend).toBe('multiply');

  await page.evaluate(() => document.documentElement.classList.add('safe-gfx'));
  const safe = await styles();
  expect(safe.pagerFilter).toBe('none');
  expect(safe.pagerTransition).toContain('opacity'); // the fade stays, as opacity only
  expect(safe.pagerTransition).not.toContain('filter');
  expect(safe.filter).toBe('none');
  expect(['none', '']).toContain(safe.backdrop);
  expect(safe.blend).toBe('normal');
  expect(safe.willChange).toBe('auto');
});
