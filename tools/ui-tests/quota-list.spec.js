// The List layout of AI quotas and CodexBar: every card in one list that scrolls, instead of the grid of rotating
// cards. A card keeps its own height, so its footer (errors, balances, reset times) stays visible.
const { test, expect } = require('@playwright/test');

const NOW = Date.now();
const limit = (percent) => [{ label: '5-hour', percent, resetsAt: NOW + 3600_000, windowSec: 18000 }];
const QUOTAS = {
  providers: [
    { id: 'zai', name: 'Z.ai', plan: 'pro', updatedAt: NOW, limits: [{ label: '5-hour', percent: 42.5, resetsAt: NOW + 3600_000 }] },
    { id: 'zai@work', name: 'Z.ai · work', plan: 'pro', updatedAt: NOW, limits: [{ label: '5-hour', percent: 12, resetsAt: NOW + 3600_000 }] },
    { id: 'zai@home', name: 'Z.ai · home', plan: 'pro', updatedAt: NOW, limits: [{ label: '5-hour', percent: 77, resetsAt: NOW + 3600_000 }] },
    { id: 'codex', name: 'Codex', plan: 'Pro', updatedAt: NOW, limits: [{ label: 'Weekly', percent: 27, resetsAt: NOW + 3600_000 }] },
  ],
};

/** Keeps the panel from receiving quota data on its own: the demo answers the API in the browser, so its fetch is wrapped. */
async function blockQuotas(page) {
  await page.addInitScript(() => {
    const orig = window.fetch.bind(window);
    const isQuotas = (u) => String(u && u.url ? u.url : u).includes('/quotas');
    let wrapped = (u, o) => (isQuotas(u) ? Promise.reject(new Error('offline')) : orig(u, o));
    Object.defineProperty(window, 'fetch', {
      configurable: true,
      get: () => wrapped,
      set: (fn) => { wrapped = (u, o) => (isQuotas(u) ? Promise.reject(new Error('offline')) : fn(u, o)); },
    });
  });
}

/** A panel with one quotas or codexbar widget, the given options and quota data. */
async function panel(page, type, options, quotas = QUOTAS) {
  await blockQuotas(page);
  await page.goto('/panel/style.css');
  await page.evaluate(({ type, options }) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, rules: [], shortcuts: [], display: { idleReturnSec: 0 },
      pages: [{ id: 'p', title: 'P', widgets: [{ id: 'w', x: 0, y: 0, w: 12, h: 6, type, options }] }] }));
  }, { type, options });
  await page.goto('/panel/');
  await expect(page.locator(`.w-${type}`)).toHaveCount(1);
  await page.evaluate(async (q) => {
    const { D, emit } = await import('/panel/main.js');
    D.quotas = q;
    emit('quotas');
  }, quotas === null ? undefined : quotas);
}

const cards = (page) => page.locator('.q-list .q-card:not(.q-overview-card)');

test('the list layout shows every card without rotating or paging', async ({ page }) => {
  await page.setViewportSize({ width: 780, height: 360 });
  await panel(page, 'quotas', { layout: 'list', providers: ['zai'], rotate: true, pageSize: 1 });
  await expect(page.locator('.w-quotas .q-list')).toHaveCount(1);
  await expect(cards(page)).toHaveCount(3);
  await expect(cards(page).locator('.q-name')).toHaveText(['Z.ai', 'Z.ai · work', 'Z.ai · home']);
  await expect(page.locator('.w-quotas .q-dots')).toHaveCount(0);
});

test('a list card is tall enough for its footer and an error stays visible', async ({ page }) => {
  await page.setViewportSize({ width: 780, height: 360 });
  const quotas = { providers: [
    { id: 'zai', name: 'Z.ai', plan: 'pro', updatedAt: NOW, error: 'Could not fetch quota (HTTP 500)', limits: limit(42) },
    { id: 'zai@four', name: 'Z.ai · four', plan: 'pro', updatedAt: NOW, limits: [1, 2, 3, 4].map((n) => ({ label: 'W' + n, percent: 20 * n, resetsAt: NOW + 3600_000 })) },
  ] };
  await panel(page, 'quotas', { layout: 'list', providers: ['zai'] }, quotas);
  await expect(cards(page)).toHaveCount(2);
  const heights = await cards(page).evaluateAll((els) => els.map((e) => e.getBoundingClientRect().height));
  expect(heights[0]).toBeGreaterThanOrEqual(200);
  expect(heights[1]).toBeGreaterThanOrEqual(262);
  await expect(cards(page).first().locator('.q-err')).toBeVisible();
  await expect(cards(page).first().locator('.q-err')).toHaveText('Could not fetch quota (HTTP 500)');
});

test('the scroll position survives a redraw of the list', async ({ page }) => {
  await page.setViewportSize({ width: 780, height: 360 });
  const quotas = { providers: Array.from({ length: 6 }, (_, i) => ({
    id: i === 0 ? 'zai' : `zai@a${i}`, name: i === 0 ? 'Z.ai' : `Z.ai · a${i}`, plan: 'pro', updatedAt: NOW, limits: limit(10 + i),
  })) };
  await panel(page, 'quotas', { layout: 'list', providers: ['zai'] }, quotas);
  await expect(cards(page)).toHaveCount(6);
  const list = page.locator('.w-quotas .q-list');
  await list.evaluate((el) => { el.scrollTop = 60; });
  expect(await list.evaluate((el) => el.scrollTop)).toBeGreaterThan(0);
  await page.evaluate(async (q) => {
    const { D, emit } = await import('/panel/main.js');
    D.quotas = q;
    emit('quotas');
  }, quotas);
  await expect(cards(page)).toHaveCount(6);
  expect(await list.evaluate((el) => el.scrollTop)).toBeGreaterThan(0);
});

test('the cards layout stays the default', async ({ page }) => {
  await page.setViewportSize({ width: 780, height: 360 });
  await panel(page, 'quotas', { providers: ['zai'] });
  await expect(page.locator('.w-quotas .q-grid')).toHaveCount(1);
  await expect(page.locator('.w-quotas .q-list')).toHaveCount(0);
});

test('CodexBar has the same list layout', async ({ page }) => {
  await page.setViewportSize({ width: 780, height: 360 });
  await panel(page, 'codexbar', { layout: 'list', providers: ['zai'] });
  await expect(page.locator('.w-codexbar .q-list')).toHaveCount(1);
  await expect(cards(page)).toHaveCount(3);
});
