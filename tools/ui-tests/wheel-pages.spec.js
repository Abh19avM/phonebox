const { test, expect } = require('@playwright/test');

// #966: the mouse wheel over the panel turns one page per gesture (about 300 ms of quiet before the next),
// and never over a widget that scrolls — not even at the end of its scroll.
const pages = [
  { id: 'p1', title: 'One', widgets: [{ id: 'n1', type: 'note', x: 0, y: 0, w: 12, h: 6, options: { text: 'Page one' } }] },
  { id: 'p2', title: 'Two', widgets: [{ id: 'cl', type: 'checklist', x: 0, y: 0, w: 12, h: 6,
    options: { items: Array.from({ length: 30 }, (_, i) => 'Item ' + (i + 1)) } }] },
  { id: 'p3', title: 'Three', widgets: [{ id: 'n3', type: 'note', x: 0, y: 0, w: 12, h: 6, options: { text: 'Page three' } }] },
];

async function show(page, showPages = pages) {
  await page.goto('/panel/style.css');
  await page.evaluate((pages) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({
      night: { enabled: false }, rules: [], shortcuts: [], pages,
      display: { idleReturnSec: 0, minDwellSec: 0, switchCountdownSec: 0 },
    }));
  }, showPages);
  await page.goto('/panel/');
  await expect(page.locator('#dots .dot')).toHaveCount(showPages.length);
  await expect(page.locator('body')).not.toHaveClass(/night/);
}

const activeDot = (page) => page.locator('#dots i').evaluateAll((d) => d.findIndex((x) => x.classList.contains('on')));
const centerOf = async (locator) => { const b = await locator.boundingBox(); return [b.x + b.width / 2, b.y + b.height / 2]; };

test('one wheel gesture turns one page, however many notches it sends', async ({ page }) => {
  await show(page);
  const [x, y] = await centerOf(page.locator('section[data-id="p1"]'));
  await page.mouse.move(x, y);
  for (let i = 0; i < 5; i++) await page.mouse.wheel(0, 120);
  await expect.poll(() => activeDot(page)).toBe(1);
  await page.waitForTimeout(600);
  expect(await activeDot(page)).toBe(1);
});

test('a tiny wheel delta does not turn the page', async ({ page }) => {
  await show(page);
  const [x, y] = await centerOf(page.locator('section[data-id="p1"]'));
  await page.mouse.move(x, y);
  await page.mouse.wheel(0, 1);
  await page.waitForTimeout(600);
  expect(await activeDot(page)).toBe(0);
  await page.mouse.wheel(0, 120);
  await expect.poll(() => activeDot(page)).toBe(1);
});

test('the wheel over a scrolling widget scrolls it instead of turning the page', async ({ page }) => {
  await show(page);
  await page.locator('#dots .dot').nth(1).click();
  await expect.poll(() => activeDot(page)).toBe(1);
  const list = page.locator('section[data-id="p2"] .cl-list');
  await expect(list).toBeVisible();
  const [x, y] = await centerOf(list);
  await page.mouse.move(x, y);
  await page.mouse.wheel(0, 600);
  await page.waitForTimeout(600);
  expect(await activeDot(page)).toBe(1);
  expect(await list.evaluate((el) => el.scrollTop)).toBeGreaterThan(0);

  // still on the checklist page, but over the widget header (not the list): the wheel turns the page again
  const box = await page.locator('section[data-id="p2"]').boundingBox();
  await page.mouse.move(box.x + box.width / 2, box.y + 6);
  await page.mouse.wheel(0, 120);
  await expect.poll(() => activeDot(page)).toBe(2);
});

test('the wheel does not turn the page while an editor is focused, wherever the pointer is', async ({ page }) => {
  await show(page, [
    { id: 'p1', title: 'One', widgets: [{ id: 'dt', type: 'dictate', x: 0, y: 0, w: 12, h: 6, options: { keys: true } }] },
    { id: 'p2', title: 'Two', widgets: [{ id: 'n2', type: 'note', x: 0, y: 0, w: 12, h: 6, options: { text: 'Page two' } }] },
  ]);
  await page.locator('.dt-field').click();
  await expect.poll(() => page.evaluate(() => document.activeElement?.classList.contains('dt-field'))).toBe(true);
  const box = await page.locator('section[data-id="p1"]').boundingBox();
  await page.mouse.move(box.x + box.width / 2, box.y + 6);   // over the page edge, away from the focused field
  await page.mouse.wheel(0, 120);
  await page.waitForTimeout(600);
  expect(await activeDot(page)).toBe(0);
  await page.evaluate(() => document.activeElement.blur());
  await page.mouse.wheel(0, 120);
  await expect.poll(() => activeDot(page)).toBe(1);
});
