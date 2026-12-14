// The layout editor's widget list (docs/SETTINGS-REDESIGN.md, stage 1): word search in any order, category chips,
// the recently used widgets, the size and page marks, and dropping an entry on the canvas where it should land.
const { test, expect } = require('@playwright/test');

const PAGE = { id: 'p1', title: 'One', widgets: [] };

async function open(page, { pages = [PAGE], language = 'en', screen = 'phone', recent = null, display = {} } = {}) {
  // tall enough for the list and the canvas to be on screen together: a drag cannot scroll between them
  await page.setViewportSize({ width: 1300, height: screen === 'upright' ? 3200 : 2000 });
  await page.goto('/panel/style.css');
  await page.evaluate(({ pages, language, screen, recent, display }) => {
    localStorage.clear();
    localStorage.setItem('pb-editor-screen', screen);
    if (recent) localStorage.setItem('pb-recent-widgets', JSON.stringify(recent));
    localStorage.setItem('pb-demo-config', JSON.stringify({ display: { language, theme: 'default', idleReturnSec: 0, ...display }, pages }));
  }, { pages, language, screen, recent, display });
  await page.goto('/settings/#pages');
  await expect(page.locator('#palette .pal').first()).toBeVisible();
}

const names = (page) => page.locator('#palette .pal b').allTextContents();
const search = async (page, text) => { await page.locator('#palSearch').fill(text); };
const chip = (page, name) => page.locator('#palChips .pal-chip', { hasText: name });
const placed = (page) => page.evaluate(() => cfg.pages[0].widgets.map((w) => ({ type: w.type, x: w.x, y: w.y, w: w.w, h: w.h, upright: w.upright })));
const def = (page, type) => page.evaluate((type) => { const d = catalog.widgets.find((w) => w.type === type); return { w: d.w, h: d.h, minW: d.minW, minH: d.minH }; }, type);
// Drags an entry of the list onto the middle of a cell of the canvas, whether or not a widget covers it.
async function dropOn(page, entry, x, y, cols = 12) {
  const at = await page.evaluate(({ x, y, cols }) => {
    const canvas = document.getElementById('canvas'), r = canvas.getBoundingClientRect(), c = canvas.children[y * cols + x].getBoundingClientRect();
    // a cell under a widget has no height, which puts its middle on the canvas's lower edge: stay 2 px inside the canvas
    return { x: Math.min(c.left + c.width / 2 - r.left, r.width - 2), y: Math.min(c.top + c.height / 2 - r.top, r.height - 2) };
  }, { x, y, cols });
  await entry.dragTo(page.locator('#canvas'), { targetPosition: at });
}

test('every word typed has to match, in any order, and the count says how many widgets are left', async ({ page }) => {
  await open(page);
  await search(page, 'weather forecast');
  expect(await names(page)).toEqual(['Forecast']);
  await expect(page.locator('#palCount')).toHaveText(/^1 of \d+ widgets$/);
  await expect(page.locator('#palCount')).toHaveAttribute('role', 'status');
  await search(page, 'forecast weather');
  expect(await names(page)).toEqual(['Forecast']);
  // words may sit in different fields: the name and the category
  await search(page, 'gpu computer');
  expect(await names(page)).toContain('GPU details');
  // a word nothing has
  await search(page, 'zzzqqq');
  await expect(page.locator('#palette .pal')).toHaveCount(0);
  await expect(page.locator('#palette')).toContainText('No widget matches');
  await expect(page.locator('#palCount')).toHaveText(/^0 of \d+ widgets$/);
  await search(page, '');
  await expect(page.locator('#palCount')).toHaveText('');
});

test('when no widget has all the words, the ones that have some come, and it is said', async ({ page }) => {
  await open(page);
  await search(page, 'cpu gpu');
  await expect(page.locator('#palCount')).toContainText('No widget has all of these words');
  const found = await names(page);
  expect(found).toContain('GPU details');
  expect(found).toContain('Docker');
});

test('a widget is found by its English name and without accents in another panel language', async ({ page }) => {
  await open(page, { language: 'tr' });
  const sample = await page.evaluate(() => {
    const raw = new Map(catalogRaw.widgets.map((w) => [w.type, w.name]));
    const d = catalog.widgets.find((w) => !w.plugin && foldText(w.name) !== w.name.toLowerCase() && raw.get(w.type) !== w.name);
    return { type: d.type, name: d.name, english: raw.get(d.type), folded: foldText(d.name) };
  });
  expect(sample.english).toBeTruthy();
  for (const word of [sample.english, sample.folded, sample.name.toUpperCase()]) {
    await search(page, word);
    await expect(page.locator(`#palette .pal[data-type="${sample.type}"]`), word).toHaveCount(1);
  }
});

test('the best match comes first: an exact name, then the start of a name, then the rest', async ({ page }) => {
  await open(page);
  await search(page, 'clock');
  const found = await names(page);
  expect(found[0]).toBe('Clock');
  expect(found.length).toBeGreaterThan(1);
  await search(page, 'note');
  expect((await names(page))[0]).toBe('Note');
});

test('category chips narrow the list, count what the words found and are buttons that say whether they are on', async ({ page }) => {
  await open(page);
  const chips = page.locator('#palChips .pal-chip');
  expect(await chips.count()).toBeGreaterThan(9); // All, On this page, and the categories
  await expect(page.locator('#palChips')).toHaveAttribute('role', 'group');
  await expect(chip(page, 'All')).toHaveAttribute('aria-pressed', 'true');
  const total = await page.evaluate(() => catalog.widgets.length);
  await expect(chip(page, 'All').locator('.pal-chip-n')).toHaveText(String(total));

  await chip(page, 'Time').click();
  await expect(chip(page, 'Time')).toHaveAttribute('aria-pressed', 'true');
  await expect(chip(page, 'All')).toHaveAttribute('aria-pressed', 'false');
  await expect(chip(page, 'Time')).toBeFocused(); // the list is drawn again, the focus stays on the chip
  const inTime = Number(await chip(page, 'Time').locator('.pal-chip-n').textContent());
  await expect(page.locator('#palette .pal')).toHaveCount(inTime);
  await expect(page.locator('#palette .pal-cat')).toHaveText(['Time']);
  await expect(page.locator('#palCount')).toHaveText(`${inTime} of ${total} widgets`);

  // the words typed narrow it further, and the numbers on the chips follow them
  await search(page, 'clock');
  const shown = await page.locator('#palette .pal').count();
  expect(shown).toBeGreaterThan(0);
  expect(shown).toBeLessThan(inTime);
  expect(Number(await chip(page, 'Time').locator('.pal-chip-n').textContent())).toBe(shown);
  const all = Number(await chip(page, 'All').locator('.pal-chip-n').textContent());
  expect(all).toBeGreaterThan(shown);
  // a category with nothing left for these words cannot be chosen
  await expect(chip(page, 'Layout')).toBeDisabled();

  // pressing the chip that is on turns it off
  await chip(page, 'Time').press('Enter');
  await expect(chip(page, 'Time')).toHaveAttribute('aria-pressed', 'false');
  await expect(chip(page, 'All')).toHaveAttribute('aria-pressed', 'true');
});

test('On this page lists the widgets the page has, and the rows say how big they are and on how many pages', async ({ page }) => {
  await open(page, { pages: [PAGE, { id: 'p2', title: 'Two', widgets: [{ id: 'n', type: 'note', x: 0, y: 0, w: 4, h: 2, options: {} }] }] });
  await expect(chip(page, 'On this page').locator('.pal-chip-n')).toHaveText('0');
  await expect(chip(page, 'On this page')).toBeDisabled();
  await search(page, 'note');
  const note = page.locator('#palette .pal[data-type="note"]');
  const d = await def(page, 'note');
  await expect(note.locator('.pal-meta')).toContainText(`${d.w} × ${d.h}, min ${d.minW} × ${d.minH}`);
  await expect(note.locator('.pal-meta')).toContainText('On pages: 1');
  await note.click();
  await expect(note.locator('.pal-meta')).toContainText('On pages: 2');
  await search(page, '');
  await expect(chip(page, 'On this page').locator('.pal-chip-n')).toHaveText('1');
  await chip(page, 'On this page').click();
  await expect(page.locator('#palette .pal')).toHaveCount(1);
  await expect(page.locator('#palette .pal b')).toHaveText('Note');
  // a second page: its own widgets
  await page.locator('#pageTabs .ptab').nth(1).click();
  await expect(chip(page, 'On this page').locator('.pal-chip-n')).toHaveText('1');
});

test('recently used widgets lead the list, newest first, are kept in this browser and stop at eight', async ({ page }) => {
  await open(page);
  expect(await page.locator('#palette .pal-cat').first().textContent()).not.toBe('Recently used');
  for (const type of ['note', 'clock', 'forecast']) {
    await search(page, type);
    await page.locator(`#palette .pal[data-type="${type}"]`).first().click();
  }
  await search(page, '');
  await expect(page.locator('#palette .pal-cat').first()).toHaveText('Recently used');
  expect(await page.locator('#palette .pal[data-sect="recent"]').evaluateAll((rows) => rows.map((r) => r.dataset.type))).toEqual(['forecast', 'clock', 'note']);
  // adding one again moves it to the front instead of listing it twice
  await page.locator('#palette .pal[data-sect="recent"][data-type="note"]').click();
  expect(await page.evaluate(() => JSON.parse(localStorage.getItem('pb-recent-widgets')))).toEqual(['note', 'forecast', 'clock']);
  // it survives a reload
  await page.reload();
  await expect(page.locator('#palette .pal[data-sect="recent"]')).toHaveCount(3);
  await expect(page.locator('#palette .pal-cat').first()).toHaveText('Recently used');
  // not while looking for something or inside a category
  await search(page, 'clock');
  await expect(page.locator('#palette .pal[data-sect="recent"]')).toHaveCount(0);
  await search(page, '');
  await chip(page, 'Time').click();
  await expect(page.locator('#palette .pal[data-sect="recent"]')).toHaveCount(0);
  // eight at most, and a type the catalog no longer has is left out
  const kept = await page.evaluate(() => {
    for (const w of catalog.widgets.slice(0, 12)) rememberWidget(w.type);
    rememberWidget('gone');
    return recentWidgetTypes();
  });
  expect(kept).toHaveLength(8);
  expect(kept[0]).toBe('gone');
  await chip(page, 'Time').click();
  await expect(page.locator('#palette .pal[data-sect="recent"]')).toHaveCount(7);
});

test('the list works from the keyboard: / focuses the search, arrows move over the entries, Enter adds', async ({ page }) => {
  await open(page);
  await page.evaluate(() => document.activeElement?.blur());
  await page.keyboard.press('/');
  await expect(page.locator('#palSearch')).toBeFocused();
  await page.keyboard.type('clock');
  await page.keyboard.press('ArrowDown');
  await expect(page.locator('#palette .pal').first()).toBeFocused();
  await page.keyboard.press('ArrowDown');
  await expect(page.locator('#palette .pal').nth(1)).toBeFocused();
  await page.keyboard.press('ArrowUp');
  await page.keyboard.press('ArrowUp');
  await expect(page.locator('#palSearch')).toBeFocused();
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('Enter');
  expect((await placed(page)).map((w) => w.type)).toEqual(['clock']);
  // the focus stays on the entry that was added, so the next Enter adds another
  await expect(page.locator('#palette .pal[data-type="clock"]').first()).toBeFocused();
  // a slash typed into a field stays a slash
  await page.locator('#palSearch').focus();
  await page.keyboard.type('/');
  await expect(page.locator('#palSearch')).toHaveValue('clock/');
});

test('dropping an entry on a free cell places the widget there, and it counts as recently used', async ({ page }) => {
  await open(page);
  await search(page, 'note');
  const d = await def(page, 'note');
  await dropOn(page, page.locator('#palette .pal[data-type="note"]'), 3, 2);
  expect(await placed(page)).toEqual([{ type: 'note', x: 3, y: 2, w: d.w, h: d.h, upright: undefined }]);
  await expect(page.locator('#canvas .wb')).toHaveCount(1);
  await expect(page.locator('#canvas .wb').first()).toHaveClass(/\bsel\b/);
  expect(await page.evaluate(() => recentWidgetTypes())).toEqual(['note']);
  await expect(page.locator('#canvas .cell.drop-ok, #canvas .cell.drop-no')).toHaveCount(0);
});

test('a drop near the right or bottom edge moves the widget in, and a drop on a taken cell places nothing', async ({ page }) => {
  await open(page);
  await search(page, 'note');
  const d = await def(page, 'note');
  const entry = page.locator('#palette .pal[data-type="note"]');
  await dropOn(page, entry, 11, 5);
  expect(await placed(page)).toEqual([{ type: 'note', x: 12 - d.w, y: 6 - d.h, w: d.w, h: d.h, upright: undefined }]);
  // on the widget just placed
  await dropOn(page, entry, 11, 5);
  await expect(page.locator('#toast')).toContainText('does not fit');
  expect(await placed(page)).toHaveLength(1);
  // another free cell still works
  await dropOn(page, entry, 0, 0);
  expect(await placed(page)).toHaveLength(2);
  expect((await placed(page))[1]).toMatchObject({ x: 0, y: 0 });
});

test('a widget that does not fit whole is dropped smaller, down to its minimum, and refused below that', async ({ page }) => {
  const d = await open(page).then(() => def(page, 'note'));
  expect(d.minW).toBeLessThan(d.w); // the sample needs room to shrink
  // a wall that leaves a pocket narrower than the default width but as wide as the minimum
  const wall = { id: 'wall', type: 'clock', x: d.minW, y: 0, w: 12 - d.minW, h: 6, options: {} };
  await open(page, { pages: [{ ...PAGE, widgets: [wall] }] });
  await search(page, 'note');
  await dropOn(page, page.locator('#palette .pal[data-type="note"]'), 0, 4);
  const note = (await placed(page)).find((w) => w.type === 'note');
  expect(note.x).toBe(0);
  expect(note.w).toBe(d.minW);
  expect(note.y + note.h).toBeLessThanOrEqual(6);
});

test('on a tablet view, a drop on a row below the phone\'s six lands there, and without tablet rows there are only six', async ({ page }) => {
  await open(page, { screen: 'tablet', display: { tabletRows: true } });
  await expect(page.locator('#canvas')).toHaveAttribute('data-rows', '10');
  await search(page, 'note');
  const d = await def(page, 'note');
  await dropOn(page, page.locator('#palette .pal[data-type="note"]'), 2, 9);
  expect(await placed(page)).toEqual([{ type: 'note', x: 2, y: 10 - d.h, w: d.w, h: d.h, upright: undefined }]);
  await open(page, { screen: 'tablet' }); // the setting is off: every screen shows the phone's page
  await expect(page.locator('#canvas')).toHaveAttribute('data-rows', '6');
});

test('dropping on a Smart Stack tile still adds to the stack and not to the page', async ({ page }) => {
  await open(page, { pages: [{ ...PAGE, widgets: [{ id: 's', type: 'stack', x: 0, y: 0, w: 4, h: 3, options: {} }] }] });
  await search(page, 'note');
  await page.locator('#palette .pal[data-type="note"]').dragTo(page.locator('#canvas .wb').first());
  const state = await page.evaluate(() => ({ widgets: cfg.pages[0].widgets.map((w) => w.type), stack: JSON.stringify(cfg.pages[0].widgets[0].options) }));
  expect(state.widgets).toEqual(['stack']);
  expect(state.stack).toContain('"note"');
});

test('upright, with a layout of its own, a drop lands on the cell on the upright layout', async ({ page }) => {
  const own = { id: 'games', title: 'Games', upright: true, widgets: [
    { id: 'a', type: 'note', x: 0, y: 0, w: 5, h: 2, options: {} },
    { id: 'b', type: 'note', x: 0, y: 2, w: 12, h: 4, upright: { x: 0, y: 6, w: 6, h: 6 }, options: {} },
  ] };
  await open(page, { pages: [own], screen: 'upright' });
  await page.locator('#screenSeg [data-screen="upright"]').click();
  await expect(page.locator('#canvas')).toHaveAttribute('data-cols', '6');
  await search(page, 'clock');
  await dropOn(page, page.locator('#palette .pal[data-type="clock"]'), 1, 2, 6);
  const added = await page.evaluate(() => cfg.pages[0].widgets.at(-1));
  expect(added.type).toBe('clock');
  // the clock is as wide as the upright screen, so it moves in from column 1 to 0 and still covers the cell it was dropped on
  expect(added.upright).toMatchObject({ x: 0, y: 2 });
  expect(added.upright.x + added.upright.w).toBeLessThanOrEqual(6);
  expect(added.upright.x).toBeLessThanOrEqual(1);
  expect(added.upright.x + added.upright.w).toBeGreaterThan(1);
  expect(added.x + added.w).toBeLessThanOrEqual(12);
  // the occupied lower half refuses
  await dropOn(page, page.locator('#palette .pal[data-type="clock"]'), 2, 8, 6);
  expect(await page.evaluate(() => cfg.pages[0].widgets.length)).toBe(3);
});

test('upright, without a layout of its own, a drop adds the widget where a click would', async ({ page }) => {
  const auto = { id: 'games', title: 'Games', widgets: [{ id: 'a', type: 'note', x: 0, y: 0, w: 5, h: 2, options: {} }] };
  await open(page, { pages: [auto], screen: 'upright' });
  await page.locator('#screenSeg [data-screen="upright"]').click();
  await expect(page.locator('#canvas')).toHaveClass(/\bauto\b/);
  await search(page, 'clock');
  await dropOn(page, page.locator('#palette .pal[data-type="clock"]'), 5, 0, 6);
  const after = await page.evaluate(() => cfg.pages[0].widgets.map((w) => w.type));
  expect(after).toEqual(['note', 'clock']);
  expect(await page.evaluate(() => cfg.pages[0].upright)).toBeUndefined(); // still the panel's automatic layout
});

test('plugin widgets stay in the list under Plugins, can be found by their plugin and dropped', async ({ page }) => {
  await open(page);
  await page.evaluate(() => {
    catalogRaw.widgets.push({ type: 'plugin:weather-station:outdoor', category: 'Plugins', name: 'Outdoor reading', icon: '🧩', desc: 'Temperature and wind.',
      w: 3, h: 2, minW: 2, minH: 1, options: [], plugin: { id: 'weather-station', name: 'Weather station' } });
    localizeCatalog();
    renderPalette();
  });
  await expect(chip(page, 'Plugins')).toBeVisible();
  await search(page, 'weather station');
  const entry = page.locator('#palette .pal[data-type="plugin:weather-station:outdoor"]');
  await expect(entry).toContainText('Plugin: Weather station');
  await expect(entry.locator('.pal-meta')).toContainText('3 × 2, min 2 × 1');
  await dropOn(page, entry, 4, 1);
  expect(await placed(page)).toEqual([{ type: 'plugin:weather-station:outdoor', x: 4, y: 1, w: 3, h: 2, upright: undefined }]);
  // the category chip goes when the plugin does, even while it is the one that is on
  await search(page, '');
  await chip(page, 'Plugins').click();
  await expect(page.locator('#palette .pal')).toHaveCount(1);
  await page.evaluate(() => { catalogRaw.widgets.pop(); localizeCatalog(); renderPalette(); });
  await expect(chip(page, 'Plugins')).toHaveCount(0);
  await expect(chip(page, 'All')).toHaveAttribute('aria-pressed', 'true');
  expect(await page.locator('#palette .pal').count()).toBeGreaterThan(100);
});
