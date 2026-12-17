// OpenCode Go quotas are off by default: the shared list leaves OpenCode Go out until it is ticked, and a widget
// shows the OpenCode Go card only when OpenCode Go is among its providers.
const { test, expect } = require('@playwright/test');

const NOW = Date.now();
const QUOTAS = {
  providers: [
    { id: 'claude', name: 'Claude', plan: 'Max', updatedAt: NOW, limits: [{ label: '5 hour', percent: 40, resetsAt: NOW + 3600_000 }] },
    { id: 'opencodego', name: 'OpenCode Go', plan: 'Go', updatedAt: NOW, extra: null,
      limits: [{ label: '5-hour', percent: 5, resetsAt: NOW + 3600_000, windowSec: 18000 },
               { label: 'Weekly', percent: 7, resetsAt: NOW + 4 * 86400_000, windowSec: 604800 }] },
  ],
};

/** A panel with one AI quotas widget and the given shared list (`undefined` = no codexBar key at all). */
async function panel(page, options, shared) {
  await page.goto('/panel/style.css');
  await page.evaluate(({ options, shared }) => {
    localStorage.clear();
    const cfg = { night: { enabled: false }, rules: [], shortcuts: [], display: { idleReturnSec: 0 },
      pages: [{ id: 'p', title: 'P', widgets: [{ id: 'w', x: 0, y: 0, w: 12, h: 6, type: 'quotas', options: { rotate: false, pageSize: 0, ...options } }] }] };
    if (shared !== undefined) cfg.codexBar = { providers: shared, rotate: false, pageSize: 0, rotateInterval: 8 };
    localStorage.setItem('pb-demo-config', JSON.stringify(cfg));
  }, { options, shared });
  await page.goto('/panel/');
  await expect(page.locator('.w-quotas')).toHaveCount(1);
  await page.evaluate(async (q) => {
    const { D, emit } = await import('/panel/main.js');
    D.quotas = q;
    emit('quotas');
  }, QUOTAS);
}

const cards = (page) => page.locator('.w-quotas .q-card:not(.q-overview-card) .q-name');

test('with the default shared list the OpenCode Go card stays hidden', async ({ page }) => {
  await panel(page, {}, undefined);
  await expect(cards(page)).toHaveText(['Claude']);
});

test('a widget that picks OpenCode Go shows its card', async ({ page }) => {
  await panel(page, { providers: ['opencodego'] }, ['claude']);
  await expect(cards(page)).toHaveText(['OpenCode Go']);
});

test('the shared list can pick OpenCode Go too', async ({ page }) => {
  await panel(page, {}, ['claude', 'opencodego']);
  await expect(cards(page)).toHaveText(['Claude', 'OpenCode Go']);
});
