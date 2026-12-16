// Sub pages: a page that only opens from a key (an app's key shows that app's controls), with a way back. A tap runs the
// key and opens the page, a long press only opens it.
const { test, expect } = require('@playwright/test');

const note = (id, text) => ({ id, type: 'note', x: 6, y: 0, w: 6, h: 6, options: { text } });
const button = (id, x = 0) => ({ id: 'b-' + id, type: 'button', x, y: 0, w: 3, h: 6, options: { id } });
// the sub page stands in the middle on purpose: the phone still counts it after the ordinary pages
const PAGES = [
  { id: 'one', title: 'One', widgets: [button('chat'), button('held', 3), note('n1', 'Page one')] },
  { id: 'chat-sub', title: 'Chat controls', subPage: true, widgets: [button('deeper'), note('n2', 'Chat controls here')] },
  { id: 'two', title: 'Two', widgets: [note('n3', 'Page two')] },
  { id: '2', title: 'Deeper', subPage: true, widgets: [note('n4', 'Deeper controls')] },
];
const key = (id, more) => ({ id, label: id, icon: '💬', color: '#5865f2', cmd: id + '.exe', ...more });
const SHORTCUTS = [key('chat', { subPage: 'chat-sub' }), key('held', { subPage: 'chat-sub', subPageHold: true }), key('deeper', { subPage: '2' })];

async function open(page, { display = {}, pages = PAGES } = {}) {
  await page.addInitScript((config) => { if (!localStorage.getItem('pb-demo-config')) localStorage.setItem('pb-demo-config', config); },
    JSON.stringify({ night: { enabled: false }, rules: [], shortcuts: SHORTCUTS, pages, display: { idleReturnSec: 0, ...display } }));
  await page.goto('/panel/');
  await expect(page.locator('[data-id="one"] .key').first()).toBeVisible();
  await expect(page.locator('body')).not.toHaveClass(/night/);
  await page.evaluate(() => {
    const original = window.fetch; window.__runs = [];
    window.fetch = (input, init) => { const u = new URL(String(input.url || input), location.href); if (u.pathname.includes('/api/run/')) window.__runs.push(u.pathname.split('/').pop() + u.search); return original(input, init); };
  });
}
const runs = (page) => page.evaluate(() => window.__runs);
const keyOn = (page, id) => page.locator(`.key[data-id="${id}"]`);
const back = (page) => page.locator('.sub-back');
const shows = async (page, text) => {
  await expect(page.locator('.w-note', { hasText: text })).toBeVisible();
  await expect(page.locator('.w-note', { hasText: text })).toBeInViewport({ ratio: 0.9 });
  // what is on top there is that page, not one lying under or over it
  expect(await page.locator('.w-note', { hasText: text }).evaluate((el) => { const r = el.getBoundingClientRect(); return el.contains(document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2)); })).toBe(true);
};
async function hold(page, locator) {
  const box = await locator.boundingBox();
  await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
  await page.mouse.down();
  await page.waitForTimeout(700);
  await page.mouse.up();
}

test('a tap runs the key and opens its sub page, and Back returns', async ({ page }) => {
  await open(page);
  await expect(back(page)).toBeHidden();
  await keyOn(page, 'chat').click();
  await shows(page, 'Chat controls here');
  expect(await runs(page)).toEqual(['chat']);
  await back(page).click();
  await shows(page, 'Page one');
  await expect(back(page)).toBeHidden();
});

test('a long press opens the sub page without running the key, and the next tap works', async ({ page }) => {
  await open(page);
  await hold(page, keyOn(page, 'chat'));
  await shows(page, 'Chat controls here');
  expect(await runs(page)).toEqual([]);
  await page.evaluate(() => window.onAndroidBack());
  await shows(page, 'Page one');
  await keyOn(page, 'chat').click();
  await shows(page, 'Chat controls here');
  expect(await runs(page)).toEqual(['chat']);
});

test('a key set to long press only just runs on a tap', async ({ page }) => {
  await open(page);
  await keyOn(page, 'held').click();
  await expect.poll(() => runs(page)).toEqual(['held']);
  await shows(page, 'Page one');
  await hold(page, keyOn(page, 'held'));
  await shows(page, 'Chat controls here');
  expect(await runs(page)).toEqual(['held']);
});

test('a sub page is left out of the dots, the overview and the volume keys', async ({ page }) => {
  await open(page);
  await expect(page.locator('#dots .dot')).toHaveCount(2);
  await page.evaluate(() => window.onAndroidKey('next'));
  await shows(page, 'Page two');
  await page.evaluate(() => window.onAndroidKey('next')); // past the last ordinary page: the first one again
  await shows(page, 'Page one');
  await page.evaluate(() => window.openOverview());
  await expect(page.locator('#ovGrid .ov-tile')).toHaveCount(2);
});

test('a sub page opened from a sub page goes back one step at a time', async ({ page }) => {
  await open(page);
  await keyOn(page, 'chat').click();
  await keyOn(page, 'deeper').click();
  await shows(page, 'Deeper controls'); // its id is "2": an id, not the second page
  await back(page).click();
  await shows(page, 'Chat controls here');
  await back(page).click();
  await shows(page, 'Page one');
});

test('it stays open when the screen or the settings change, and Back still works', async ({ page }) => {
  await open(page);
  await page.evaluate(() => window.onAndroidKey('next'));
  await page.evaluate(() => window.onAndroidKey('prev'));
  await keyOn(page, 'chat').click();
  await page.setViewportSize({ width: 1180, height: 820 });
  await shows(page, 'Chat controls here');
  await page.setViewportSize({ width: 360, height: 780 });
  await shows(page, 'Chat controls here');
  await back(page).click();
  await shows(page, 'Page one');
});

test('a swipe on a sub page goes nowhere', async ({ browser }) => {
  const context = await browser.newContext({ baseURL: 'http://127.0.0.1:8781/', viewport: { width: 780, height: 360 }, hasTouch: true });
  const page = await context.newPage();
  await open(page);
  await keyOn(page, 'chat').tap();
  await shows(page, 'Chat controls here');
  const cdp = await context.newCDPSession(page);
  for (const [from, to] of [[700, 100], [100, 700]]) {
    await cdp.send('Input.synthesizeScrollGesture', { x: from, y: 180, xDistance: to - from, yDistance: 0, speed: 3000, gestureSourceType: 'touch' });
    await page.waitForTimeout(300);
    await shows(page, 'Chat controls here');
  }
  await back(page).tap();
  await shows(page, 'Page one');
  await context.close();
});

for (const [name, display] of [['hidden dots', { pageBar: 'hidden' }], ['a page bar that is always shown', { pageBar: 'bar' }],
  ['controls on the left', { controlsSide: 'left' }], ['controls at the top', { controlsTop: true }]]) {
  test(`the way back shows with ${name}, clear of the widgets`, async ({ page }) => {
    await open(page, { display });
    await keyOn(page, 'chat').click();
    await shows(page, 'Chat controls here');
    await page.waitForTimeout(1200); // the display settings apply on the next tick
    const b = await back(page).boundingBox(), w = await page.locator('[data-id="chat-sub"] .grid').boundingBox();
    expect(b.x >= w.x + w.width - 1 || b.x + b.width <= w.x + 1 || b.y >= w.y + w.height - 1 || b.y + b.height <= w.y + 1).toBe(true);
    await back(page).click();
    await shows(page, 'Page one');
  });
}

test('a key whose sub page is hidden is an ordinary key', async ({ page }) => {
  await open(page, { pages: PAGES.map((p) => (p.id === 'chat-sub' ? { ...p, enabled: false } : p)) });
  await keyOn(page, 'chat').click();
  await expect.poll(() => runs(page)).toEqual(['chat']);
  await shows(page, 'Page one');
});

test('the settings make a page a sub page and give it to a key', async ({ page }) => {
  const pages = PAGES.map(({ subPage, ...p }) => p).slice(0, 2);
  await page.addInitScript((config) => { if (!localStorage.getItem('pb-demo-config')) localStorage.setItem('pb-demo-config', config); },
    JSON.stringify({ rules: [], pages, shortcuts: [{ ...key('chat'), longPress: 'held' }, key('held')], display: { homePage: 'chat-sub' } }));
  await page.goto('/settings/#pages');
  await page.locator('.ptab').nth(1).click();
  await page.locator('#pageSettingsBtn').click(); // the switch is under Page settings, which stays open from page to page
  const sub = page.getByRole('checkbox', { name: 'Sub page' });
  await sub.evaluate((el) => el.click());
  await expect(page.locator('.ptab .pt-num').nth(1)).toHaveText('↳');
  await page.locator('.ptab').nth(0).click();
  await sub.evaluate((el) => el.click()); // the only ordinary page left stays one
  await expect(sub).not.toBeChecked();

  await page.goto('/settings/#shortcuts').catch(() => {});
  const config = await page.evaluate(() => JSON.parse(JSON.stringify(cfg)));
  expect(config.pages.map((p) => !!p.subPage)).toEqual([false, true]);
  expect(config.display.homePage).toBe(null);
  await page.locator('#deck .key').first().click();
  await page.locator('#keySubPage').selectOption('chat-sub');
  const saved = await page.evaluate(() => cfg.shortcuts[0]);
  expect(saved.subPage).toBe('chat-sub');
  expect(saved.longPress).toBe(null);
});

// a key keeps a page it can open: deleting the page it alone opens is refused, and a page gone otherwise shows as missing
async function settingsWith(page, shortcuts) {
  await page.addInitScript((config) => { if (!localStorage.getItem('pb-demo-config')) localStorage.setItem('pb-demo-config', config); },
    JSON.stringify({ rules: [], pages: PAGES.slice(0, 3), shortcuts, display: {} }));
}

test('a page a key with no command opens is not deleted, and a key with a command lets it go', async ({ page }) => {
  await settingsWith(page, [key('chat', { cmd: '', subPage: 'chat-sub' }), key('held', { subPage: 'chat-sub', subPageHold: true }), key('blank', { cmd: '  ', subPage: 'chat-sub' })]);
  page.on('dialog', (d) => d.accept());
  await page.goto('/settings/#pages');
  await page.locator('.ptab.sub').click();
  await page.locator('#pageSettingsBtn').click();
  await page.locator('#pageSettings .btn.danger').click();
  await expect(page.locator('.toast')).toContainText('chat, blank'); // only spaces is no command either, as the agent sees it
  expect(await page.evaluate(() => cfg.pages.map((p) => p.id))).toEqual(['one', 'chat-sub', 'two']);

  await page.evaluate(() => { cfg.shortcuts[0].cmd = 'chat.exe'; cfg.shortcuts[2].cmd = 'blank.exe'; });
  await page.locator('#pageSettings .btn.danger').click();
  expect(await page.evaluate(() => cfg.pages.map((p) => p.id))).toEqual(['one', 'two']);
  expect(await page.evaluate(() => cfg.shortcuts.map((s) => [s.subPage ?? null, !!s.subPageHold]))).toEqual([[null, false], [null, false], [null, false]]);
});

test('a key whose page is gone shows it as missing, and None clears it', async ({ page }) => {
  await settingsWith(page, [key('chat', { subPage: 'gone', subPageHold: true })]);
  await page.goto('/settings/#shortcuts');
  await page.locator('#deck .key').first().click();
  await expect(page.locator('#keySubPage')).toHaveValue('gone');
  await expect(page.getByText('Only when held')).toBeVisible();
  await page.locator('#keySubPage').selectOption('');
  expect(await page.evaluate(() => [cfg.shortcuts[0].subPage, cfg.shortcuts[0].subPageHold])).toEqual([null, false]);
  await expect(page.getByText('Only when held')).toHaveCount(0);
  await expect(page.locator('#keySubPage')).toHaveValue('');
});

// the widgets of a sub page leave room for Back wherever it stands
const clearOfBack = (page) => page.evaluate(() => {
  const b = document.querySelector('.sub-back').getBoundingClientRect();
  return b.width > 0 && [...document.querySelectorAll('.page.sub-on .w')].every((w) => {
    const r = w.getBoundingClientRect();
    return r.right <= b.left || r.left >= b.right || r.bottom <= b.top || r.top >= b.bottom;
  });
});

for (const [name, display] of Object.entries({
  bottom: {}, 'bottom with the dots turned off': { pageBar: 'hidden' }, top: { controlsTop: true }, left: { controlsSide: 'left' }, right: { controlsSide: 'right' },
})) test(`Back covers no widget with a page padding of 0 (${name})`, async ({ page }) => {
  await open(page, { display: { ...display, appearance: { pagePadding: 0 } } });
  await keyOn(page, 'chat').click();
  await shows(page, 'Chat controls here');
  expect(await clearOfBack(page)).toBe(true);
});

test('an open automatic page bar gives way to Back on a sub page', async ({ page }) => {
  await open(page, { display: { pageBar: 'auto', pageBarSide: 'left' } });
  await page.locator('#dots').dispatchEvent('pointerdown', { pointerId: 1, isPrimary: true, bubbles: true });
  await expect(page.locator('#dots')).toHaveClass(/pb-vertical/);
  await page.evaluate(async () => (await import('/panel/main.js')).openSubPage('chat-sub'));
  await expect(back(page)).toBeVisible();
  await expect(page.locator('#dots')).not.toHaveClass(/pagebar/);
  expect(await clearOfBack(page)).toBe(true);
});

test('a rule opens the page with its id, while a page number stays a number', async ({ page }) => {
  await open(page, { display: { touchGraceSec: 0, minDwellSec: 0, switchCountdownSec: 0 } });
  const ask = (d) => page.evaluate(async (req) => (await import('/panel/main.js')).requestPage(req), { countdown: 0, ...d });
  await ask({ page: '2' }); // a webhook or the Stream Deck: the second page
  await shows(page, 'Page two');
  await ask({ page: '2', rule: 'r1' });
  await shows(page, 'Deeper controls');
  await ask({ page: '1', rule: 'r2' }); // no page has this id
  await shows(page, 'Page one');
});

test('many sub pages start folded in the page list, and the choice is remembered', async ({ page }) => {
  const sub = (n) => ({ id: `sub-${n}`, title: `Sub ${n}`, subPage: true, widgets: [] });
  await page.addInitScript((config) => { if (!localStorage.getItem('pb-demo-config')) localStorage.setItem('pb-demo-config', config); },
    JSON.stringify({ rules: [], pages: [PAGES[0], sub(1), sub(2), sub(3), sub(4)], shortcuts: [key('chat', { subPage: 'sub-1' })], display: {} }));
  await page.goto('/settings/#pages');
  const rows = page.locator('#pageTabs .ptab'), fold = page.locator('#pageTabs .pt-fold');
  await expect(rows).toHaveCount(1); // four sub pages are folded away
  await expect(fold.locator('.pt-n')).toHaveText('4');
  await expect(fold).toHaveAttribute('aria-expanded', 'false');
  await expect(fold).toHaveAttribute('aria-controls', 'subPageRows');

  await fold.press('Enter');
  await expect(rows).toHaveCount(5);
  await page.reload();
  await expect(rows).toHaveCount(5); // left open
  const by = page.locator('#pageTabs .pt-by');
  await expect(by.first()).toContainText('chat'); // the key that opens it
  await expect(by.nth(1)).toHaveClass(/warn/); // none opens this one

  await rows.last().click(); // edit a sub page: folding keeps it in sight
  await fold.press('Space');
  await expect(rows).toHaveCount(2);
  await rows.first().click();
  await expect(rows).toHaveCount(1);
  await page.reload();
  await expect(rows).toHaveCount(1); // left folded
});

test('a few sub pages start open', async ({ page }) => {
  await settingsWith(page, []);
  await page.goto('/settings/#pages');
  await expect(page.locator('#pageTabs .pt-fold')).toHaveAttribute('aria-expanded', 'true');
  await expect(page.locator('#pageTabs .ptab')).toHaveCount(3);
});

test('renaming a page changes its own row, though sub pages are listed apart', async ({ page }) => {
  await settingsWith(page, []);
  await page.goto('/settings/#pages');
  await page.locator('#pageTabs .ptab').nth(1).click(); // "Two": listed before the sub page that comes before it
  await page.locator('#pageEditor input[type="text"]:not(.icon-input)').first().fill('Renamed');
  await expect(page.locator('#pageTabs .ptab .pt-name')).toHaveText(['One', 'Renamed', 'Chat controls']);
});

test('adding a widget counts on its own page, not on the Sub pages group', async ({ page }) => {
  await settingsWith(page, []);
  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto('/settings/#pages');
  const two = page.locator('#pageTabs .ptab').nth(1); // "Two" comes after the sub page in the list of pages
  await two.click();
  await expect(two.locator('.pt-n')).toHaveText('1');
  await page.locator('#palette .pal', { hasText: 'Note' }).first().click();
  await expect(two.locator('.pt-n')).toHaveText('2');
  await expect(page.locator('#pageTabs .pt-fold .pt-n')).toHaveText('1'); // the group still counts its sub pages
});

test('the Sub pages group still opens and folds when the browser blocks storage', async ({ page }) => {
  const sub = (n) => ({ id: `sub-${n}`, title: `Sub ${n}`, subPage: true, widgets: [] });
  await page.addInitScript((config) => {
    if (!localStorage.getItem('pb-demo-config')) localStorage.setItem('pb-demo-config', config);
    // storage blocked for the fold choice only: the page can still read its demo configuration
    const get = Storage.prototype.getItem, set = Storage.prototype.setItem;
    Storage.prototype.getItem = function (k) { if (k === 'pb-subpages') throw new Error('blocked'); return get.call(this, k); };
    Storage.prototype.setItem = function (k, v) { if (k === 'pb-subpages') throw new Error('blocked'); return set.call(this, k, v); };
  }, JSON.stringify({ rules: [], pages: [PAGES[0], sub(1), sub(2), sub(3), sub(4)], shortcuts: [], display: {} }));
  await page.goto('/settings/#pages');
  const rows = page.locator('#pageTabs .ptab'), fold = page.locator('#pageTabs .pt-fold');
  await expect(fold).toHaveAttribute('aria-expanded', 'false');
  await fold.click();
  await expect(fold).toHaveAttribute('aria-expanded', 'true');
  await fold.click();
  await expect(fold).toHaveAttribute('aria-expanded', 'false');
  await expect(rows).toHaveCount(1);
});

test('a choice made on this page wins over a stored one when the browser cannot save it', async ({ page }) => {
  const sub = (n) => ({ id: `sub-${n}`, title: `Sub ${n}`, subPage: true, widgets: [] });
  await page.addInitScript((config) => {
    if (!localStorage.getItem('pb-demo-config')) localStorage.setItem('pb-demo-config', config);
    if (!localStorage.getItem('pb-subpages')) localStorage.setItem('pb-subpages', 'closed'); // an earlier visit folded it
    const set = Storage.prototype.setItem;
    Storage.prototype.setItem = function (k, v) { if (k === 'pb-subpages') throw new Error('blocked'); return set.call(this, k, v); };
  }, JSON.stringify({ rules: [], pages: [PAGES[0], sub(1), sub(2), sub(3), sub(4)], shortcuts: [], display: {} }));
  await page.goto('/settings/#pages');
  const fold = page.locator('#pageTabs .pt-fold');
  await expect(fold).toHaveAttribute('aria-expanded', 'false');
  await fold.click(); // storage says closed, saving fails: the click must still open it
  await expect(fold).toHaveAttribute('aria-expanded', 'true');
  await fold.click();
  await expect(fold).toHaveAttribute('aria-expanded', 'false');
});
