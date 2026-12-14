// The layout editor's layout (docs/SETTINGS-REDESIGN.md, stage 3): the canvas first, then the inspector and the widget list
// side by side, the page head folded into one row plus a Page settings panel, the page tabs scrolling in their own box.
const { test, expect } = require('@playwright/test');

const clock = (i, x, y) => ({ id: 'w' + i, type: 'clock', x, y, w: 3, h: 2, options: {} });
const pages = (n, widgets = []) => Array.from({ length: n }, (_, i) => ({ id: 'p' + i, title: 'Page ' + (i + 1), icon: '📄', widgets: i === 0 ? widgets : [] }));

async function open(page, { n = 3, widgets = [clock(0, 0, 0)], width = 1366, height = 768, language = 'en' } = {}) {
  await page.setViewportSize({ width, height });
  await page.goto('/panel/style.css');
  await page.evaluate(({ pages, language }) => {
    localStorage.clear();
    localStorage.setItem('pb-editor-screen', 'phone');
    localStorage.setItem('pb-demo-config', JSON.stringify({ display: { language, theme: 'default', idleReturnSec: 0 }, pages }));
  }, { pages: pages(n, widgets), language });
  await page.goto('/settings/#pages');
  await expect(page.locator('#canvas .wb').first()).toBeVisible();
  await expect(page.locator('#palette .pal, #palette .pal-cat').first()).toBeVisible();
  await page.evaluate(() => window.scrollTo(0, 0));
}

const box = (page, selector) => page.evaluate((selector) => {
  const r = document.querySelector(selector).getBoundingClientRect();
  return { top: r.top, bottom: r.bottom, left: r.left, right: r.right, width: r.width, height: r.height };
}, selector);

test('at 1366 x 768 the canvas and the widget search are both on the first screen', async ({ page }) => {
  await open(page);
  const canvas = await box(page, '#canvas'), search = await box(page, '#palSearch'), head = await box(page, '#peHead');
  expect(canvas.bottom).toBeLessThanOrEqual(768);
  expect(search.bottom).toBeLessThanOrEqual(768);
  // the head is one row, not the 250 px card with 40 controls it was
  expect(head.height).toBeLessThan(100);
});

test('the canvas comes first, then the inspector and the widget list side by side', async ({ page }) => {
  await open(page);
  const [canvas, inspector, list] = [await box(page, '#canvas'), await box(page, '#inspector'), await box(page, '#palCard')];
  expect(inspector.top).toBeGreaterThanOrEqual(canvas.bottom);
  expect(list.top).toBeGreaterThanOrEqual(canvas.bottom);
  expect(Math.abs(inspector.top - list.top)).toBeLessThan(4); // side by side
  expect(inspector.right).toBeLessThanOrEqual(list.left + 1);
  // the page tabs and the stage bar are where they were: tabs to the left of the editor, the bar above the canvas
  const tabs = await box(page, '#pageTabs'), bar = await box(page, '.stage-bar');
  expect(tabs.right).toBeLessThanOrEqual(canvas.left);
  expect(bar.bottom).toBeLessThanOrEqual(canvas.top);
  await expect(page.locator('#stageSeg button')).toHaveCount(2);
  await expect(page.locator('#screenSeg button')).toHaveCount(4);
});

test('the page head keeps the icon, the name, Shown and the home page in view, and folds the rest into Page settings', async ({ page }) => {
  await open(page);
  const head = page.locator('#peHead');
  await expect(head.locator('input.icon-input')).toBeVisible();
  await expect(head.locator('input[placeholder="Page name"]')).toHaveValue('Page 1');
  await expect(head.getByText('Shown', { exact: true })).toBeVisible();
  await expect(head.getByRole('button', { name: 'Home page' })).toBeVisible();
  const toggle = page.locator('#pageSettingsBtn');
  await expect(toggle).toHaveText('Page settings');
  await expect(toggle).toHaveAttribute('aria-expanded', 'false');
  await expect(toggle).toHaveAttribute('aria-controls', 'pageSettings');
  // folded: no photo background, appearance, back-home time or housekeeping button on screen
  await expect(page.locator('#pageSettings')).toBeHidden();
  for (const name of ['Replace with template…', 'Duplicate page', 'Export page', 'Clear', 'Delete page']) await expect(head.getByRole('button', { name })).toBeHidden();
  await expect(head.getByLabel('Photo background')).toBeHidden();

  await toggle.click();
  await expect(toggle).toHaveAttribute('aria-expanded', 'true');
  await expect(page.locator('#pageSettings')).toBeVisible();
  for (const name of ['Replace with template…', 'Duplicate page', 'Export page', 'Clear', 'Delete page']) await expect(head.getByRole('button', { name })).toBeVisible();
  await expect(head.getByLabel('Photo background')).toBeAttached();
  await expect(head.getByText('Back home after')).toBeVisible();
  await expect(head.locator('details[aria-label="Page appearance"]')).toBeVisible();
  await toggle.click();
  await expect(page.locator('#pageSettings')).toBeHidden();
});

test('Page settings stays open while the head is drawn again and when another page is picked', async ({ page }) => {
  await open(page);
  await page.locator('#pageSettingsBtn').click();
  // the photo background switch draws the head again
  await page.locator('#peHead label.check', { hasText: 'Photo background' }).click();
  await expect(page.locator('#peHead select[aria-label="Picture"]')).toBeVisible();
  await expect(page.locator('#pageSettingsBtn')).toHaveAttribute('aria-expanded', 'true');
  // so does the home page button (the first page is the home page already, so pick the second)
  await page.locator('#pageTabs .ptab').nth(1).click();
  await expect(page.locator('#peHead input[placeholder="Page name"]')).toHaveValue('Page 2');
  await expect(page.locator('#pageSettings')).toBeVisible();
  await page.locator('#peHead').getByRole('button', { name: 'Make home' }).click();
  await expect(page.locator('#peHead').getByRole('button', { name: 'Home page' })).toBeVisible();
  await expect(page.locator('#pageSettings')).toBeVisible();
  // and the folded controls still work
  await page.locator('#peHead').getByRole('button', { name: 'Duplicate page' }).click();
  await expect(page.locator('#pageTabs .ptab')).toHaveCount(4);
  await expect(page.locator('#peHead input[placeholder="Page name"]')).toHaveValue(/^Page 2/);
  await expect(page.locator('#pageSettings')).toBeVisible();
});

test('the title and Shown in the compact row still edit the page', async ({ page }) => {
  await open(page);
  await page.locator('#peHead input[placeholder="Page name"]').fill('Desk');
  await expect(page.locator('#pageTabs .ptab').first().locator('.pt-name')).toHaveText('Desk');
  await page.locator('#peHead label.check', { hasText: 'Shown' }).click();
  await expect(page.locator('#pageTabs .ptab').first()).toHaveClass(/\boff\b/);
  expect(await page.evaluate(() => [cfg.pages[0].title, cfg.pages[0].enabled])).toEqual(['Desk', false]);
});

test('thirty-three page tabs scroll in their own box, New page, Export and Import stay below it, and the page does not jump', async ({ page }) => {
  await open(page, { n: 33 });
  const list = page.locator('#pageTabs .ptab-list');
  const m = await list.evaluate((e) => ({ client: e.clientHeight, scroll: e.scrollHeight, top: e.scrollTop }));
  expect(m.scroll).toBeGreaterThan(m.client + 200);
  expect(m.client).toBeLessThanOrEqual(768 - 200);
  await expect(page.locator('#pageTabs > button', { hasText: 'New page' })).toBeAttached();
  const listBox = await box(page, '#pageTabs .ptab-list'), newBox = await box(page, '#pageTabs > button');
  expect(newBox.top).toBeGreaterThanOrEqual(listBox.bottom);
  // a tab far down is picked: the box scrolls to it, the window does not move, and the list keeps its place after the redraw
  await list.evaluate((e) => { e.scrollTop = e.scrollHeight; });
  const y = await page.evaluate(() => scrollY);
  await page.locator('#pageTabs .ptab').nth(28).click();
  await expect(page.locator('#peHead input[placeholder="Page name"]')).toHaveValue('Page 29');
  expect(await page.evaluate(() => scrollY)).toBe(y);
  const after = await page.evaluate(() => { const l = document.querySelector('.ptab-list').getBoundingClientRect(), t = document.querySelector('.ptab.on').getBoundingClientRect(); return { top: t.top - l.top, bottom: l.bottom - t.bottom, scroll: document.querySelector('.ptab-list').scrollTop }; });
  expect(after.top).toBeGreaterThanOrEqual(-1);
  expect(after.bottom).toBeGreaterThanOrEqual(-1);
  expect(after.scroll).toBeGreaterThan(100);
  // dragging a tab onto another still reorders
  await page.locator('#pageTabs .ptab').nth(1).dragTo(page.locator('#pageTabs .ptab').nth(3));
  expect(await page.evaluate(() => cfg.pages.slice(0, 4).map((p) => p.title))).toEqual(['Page 1', 'Page 3', 'Page 4', 'Page 2']);
});

test('the widget list stays beside a long inspector and scrolls inside its own box', async ({ page }) => {
  await open(page, { widgets: [{ id: 'pet', type: 'pet', x: 0, y: 0, w: 4, h: 3, options: {} }] });
  await page.locator('#canvas .wb').first().click();
  await expect(page.locator('#inspector')).toContainText('Pet');
  const inspector = await box(page, '#inspector');
  expect(inspector.height).toBeGreaterThan(700); // a widget with many options: taller than the list needs to be
  // scroll until the inspector's top is above the window, so the list has to stick
  await page.evaluate(() => window.scrollTo(0, document.getElementById('inspector').getBoundingClientRect().top + scrollY + 300));
  const list = await box(page, '#palCard');
  expect(list.top).toBeGreaterThanOrEqual(0);
  expect(list.top).toBeLessThan(120); // stuck below the header while the inspector goes by
  expect(list.bottom).toBeLessThanOrEqual(768);
  const scrolls = await page.locator('#palette').evaluate((e) => e.scrollHeight > e.clientHeight + 100);
  expect(scrolls).toBe(true);
  await page.locator('#palSearch').fill('clock');
  await expect(page.locator('#palette .pal').first()).toBeVisible();
});

test('the list, a drop on the canvas and the inspector work in the new layout', async ({ page }) => {
  await open(page, { height: 1500 });
  await page.locator('#palSearch').fill('note');
  await page.locator('#palette .pal[data-type="note"]').click();
  expect(await page.evaluate(() => cfg.pages[0].widgets.map((w) => w.type))).toEqual(['clock', 'note']);
  // a drop onto a free cell of the canvas
  const at = await page.evaluate(() => {
    const canvas = document.getElementById('canvas'), r = canvas.getBoundingClientRect(), c = canvas.children[4 * 12 + 8].getBoundingClientRect();
    return { x: c.left + c.width / 2 - r.left, y: c.top + c.height / 2 - r.top };
  });
  await page.locator('#palSearch').fill('forecast');
  await page.locator('#palette .pal[data-type="forecast"]').dragTo(page.locator('#canvas'), { targetPosition: at });
  expect(await page.evaluate(() => cfg.pages[0].widgets.length)).toBe(3);
  // selecting a tile fills the inspector next to the list
  await page.locator('#canvas .wb').first().click();
  await expect(page.locator('#canvas .wb.sel')).toHaveCount(1);
  await expect(page.locator('#inspector')).toContainText('Clock');
  const inspector = await box(page, '#inspector'), list = await box(page, '#palCard');
  expect(inspector.right).toBeLessThanOrEqual(list.left + 1);
});

test('in a narrow window the editor is one column in the order canvas, inspector, list, with no sideways scroll', async ({ page }) => {
  await open(page, { n: 12, width: 800, height: 900 });
  const [canvas, inspector, list, head] = [await box(page, '#canvas'), await box(page, '#inspector'), await box(page, '#palCard'), await box(page, '#peHead')];
  expect(inspector.top).toBeGreaterThanOrEqual(canvas.bottom);
  expect(list.top).toBeGreaterThanOrEqual(inspector.bottom);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  expect(head.right).toBeLessThanOrEqual(800);
  // the list is not sticky in one column, and the tab box is limited so the editor is not pushed down by the tabs
  expect(await page.locator('#palCard').evaluate((e) => getComputedStyle(e).position)).toBe('static');
  expect(await page.locator('#pageTabs .ptab-list').evaluate((e) => e.clientHeight)).toBeLessThanOrEqual(0.4 * 900 + 1);
  // the compact row wraps instead of overflowing, and Page settings still opens
  await page.locator('#pageSettingsBtn').click();
  await expect(page.locator('#peHead').getByRole('button', { name: 'Clear' })).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});

test('the new strings are translated and the page tabs box has a name', async ({ page }) => {
  await open(page, { language: 'tr' });
  await expect(page.locator('#pageSettingsBtn')).toHaveText('Sayfa ayarları');
  await expect(page.locator('#pageTabs .ptab-list')).toHaveAttribute('aria-label', /\S/);
  await open(page, { language: 'ar' });
  await expect(page.locator('#pageSettingsBtn')).toHaveText('إعدادات الصفحة');
  await expect(page.locator('#pageSettingsBtn')).toHaveAttribute('title', /\S/);
});
