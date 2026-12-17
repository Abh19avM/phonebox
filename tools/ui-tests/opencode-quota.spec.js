const { test, expect } = require('@playwright/test');

// OpenCode's quota comes through CodexBar (codexbar usage --provider opencode). The shared list in Settings › AI quotas
// can now hold it, and a quotas widget that follows that list shows its card (#1295).
test('Settings: ticking OpenCode adds it to the shared list', async ({ page }) => {
  await page.goto('/settings/');
  await page.waitForFunction(() => typeof cfg === 'object' && cfg && typeof bindCodexBar === 'function');
  await page.evaluate(() => { cfg.codexBar = { providers: ['claude'], rotate: true, pageSize: 2, rotateInterval: 8 }; bindCodexBar(); });
  const box = page.locator('#cb_opencode');
  await expect(box).not.toBeChecked();
  await box.evaluate((el) => { el.checked = true; el.dispatchEvent(new Event('change')); });
  expect(await page.evaluate(() => cfg.codexBar.providers)).toEqual(['claude', 'opencode']);
});

// The widget's own Providers list (widgets.json) offers OpenCode as well, so a widget that does not follow the shared
// list can pick it, and the Quota ring can be set to it.
test('the widget Providers lists offer OpenCode', async ({ page }) => {
  await page.goto('/settings/#pages');
  await page.waitForFunction(() => typeof cfg === 'object' && cfg && typeof optionField === 'function' && typeof widgetDef === 'function' && widgetDef('quotas'));
  const draw = (type, key) => page.evaluate(({ type, key }) => {
    document.getElementById('probe')?.remove();
    const box = document.createElement('div');
    box.id = 'probe';
    box.append(optionField({ type, options: {} }, widgetDef(type).options.find((o) => o.key === key)));
    document.body.prepend(box);
  }, { type, key });
  for (const type of ['clock', 'quotas', 'codexbar']) {
    await draw(type, 'providers');
    await expect(page.locator('#probe').getByRole('checkbox', { name: 'OpenCode', exact: true })).toBeVisible();
  }
  await page.evaluate(() => { cfg.codexBar = { ...(cfg.codexBar || {}), providers: ['opencode'] }; });
  await draw('quotaring', 'provider');
  await expect(page.locator('#probe').getByRole('option', { name: 'OpenCode', exact: true })).toHaveCount(1);
});

test('a quotas widget that follows the shared list shows the OpenCode card', async ({ page }) => {
  await page.setViewportSize({ width: 780, height: 360 });
  await page.goto('/panel/style.css');
  await page.evaluate(() => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, shortcuts: [], display: { idleReturnSec: 0 },
      codexBar: { providers: ['opencode'], rotate: false, pageSize: 0, rotateInterval: 8 },
      pages: [{ id: 'q', title: 'Quotas', widgets: [{ id: 'q1', type: 'quotas', x: 0, y: 0, w: 12, h: 6, options: {} }] }] }));
  });
  await page.goto('/panel/');
  await expect(page.locator('.w-quotas')).toHaveCount(1);
  await page.evaluate(async () => {
    const { D, emit } = await import('/panel/main.js');
    const now = Date.now();
    D.quotas = { providers: [{ id: 'opencode', name: 'OpenCode', plan: '', updatedAt: now, extra: '', error: null, source: 'codexbar',
      limits: [{ label: '5-hour', percent: 40, resetsAt: now + 3600_000 }, { label: 'Weekly', percent: 10, resetsAt: now + 5 * 86400_000 }] }] };
    emit('quotas');
  });
  await expect(page.locator('.w-quotas .q-card').filter({ hasText: 'OpenCode' })).toHaveCount(1);
  await expect(page.locator('.w-quotas')).not.toContainText('No quota providers enabled');
});
