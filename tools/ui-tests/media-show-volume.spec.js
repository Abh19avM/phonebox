// The Now playing widget's Show volume option: on by default; switched off, the volume row and its mute button are
// gone and the play buttons keep working. Separate from the Volume row option, which only picks whose volume the row
// sets (the playing app's own or the computer's).
const { test, expect } = require('@playwright/test');

async function open(page, options) {
  await page.setViewportSize({ width: 900, height: 420 });
  await page.goto('/panel/');
  await page.evaluate((options) => {
    const cfg = JSON.parse(localStorage.getItem('pb-demo-config') || 'null') || {};
    localStorage.setItem('pb-demo-config', JSON.stringify({ ...cfg, rules: [], shortcuts: cfg.shortcuts || [], pages: [
      { id: 'home', title: 'Home', icon: '', enabled: true, widgets: [{ id: 'media', type: 'media', x: 0, y: 0, w: 12, h: 6, options }] }] }));
  }, options);
  await page.reload();
  await expect(page.locator('.w-media .m-controls')).toBeVisible();
}

test('the volume row shows by default', async ({ page }) => {
  await open(page, {});
  await expect(page.locator('.w-media .volr')).toBeVisible();
  await expect(page.locator('.w-media .mute')).toBeVisible();
});

test('Show volume off hides the volume row and its mute button', async ({ page }) => {
  await open(page, { showVolume: false });
  await expect(page.locator('.w-media')).toHaveClass(/media-no-volume/);
  await expect(page.locator('.w-media .vol')).toBeHidden();
  await expect(page.locator('.w-media [data-media="playpause"]')).toBeVisible();
});

test('the app volume option alone does not hide the row', async ({ page }) => {
  await open(page, { volume: false });
  await expect(page.locator('.w-media .volr')).toBeVisible();
});

test('without the volume row the play buttons sit in the middle of the card', async ({ page }) => {
  await open(page, { showVolume: false });
  const off = await page.locator('.w-media').evaluate((w) => {
    const r = [...w.querySelector('.m-controls').children].map((e) => e.getBoundingClientRect()).filter((x) => x.width > 0);
    const card = w.getBoundingClientRect();
    return Math.abs((Math.min(...r.map((x) => x.left)) + Math.max(...r.map((x) => x.right))) / 2 - (card.left + card.right) / 2);
  });
  expect(off).toBeLessThanOrEqual(2);
});
