const { test, expect } = require('@playwright/test');

// Resizing cards on the phone (#1831): off unless Settings › Display has the switch on; a long press starts the
// edit mode, a drag on a card's corner resizes it (the body does not move it), and each drop is one write to the agent (here the web
// demo, which keeps the agent's rules: grid, minimum size, no overlap, version).
const WIDGETS = [
  { id: 'cl', type: 'checklist', x: 0, y: 0, w: 4, h: 3, options: { title: 'Shopping', items: ['Milk', 'Eggs'], daily: false } },
  { id: 'nt', type: 'note', x: 6, y: 0, w: 4, h: 3, options: { text: 'Hello' } },
  { id: 'nt2', type: 'note', x: 0, y: 4, w: 3, h: 2, options: { text: 'Low' } },
];

async function setup(page, { on = true, widgets = WIDGETS, display = {} } = {}) {
  // midday: before the agent's settings arrive the panel follows its built-in night schedule, and a night screen would catch the press
  await page.clock.install({ time: new Date('2026-06-15T12:00:00') });
  await page.goto('/panel/style.css');
  await page.evaluate(({ on, widgets, display }) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-version', '1');
    localStorage.setItem('pb-demo-config', JSON.stringify({
      night: { enabled: false }, rules: [], shortcuts: [],
      display: { language: 'en', idleReturnSec: 0, phoneCardEdit: on, ...display },
      pages: [{ id: 'one', title: 'One', enabled: true, widgets }],
    }));
  }, { on, widgets, display });
  await page.goto('/panel/');
  await expect(page.locator('.w[data-wid="nt"]')).toBeVisible();
  // the demo's settings carry each widget's minimum size once its catalog has loaded (the agent's always do)
  await page.evaluate(async () => { await fetch('/agent/api/catalog'); await (await import('/panel/main.js')).loadConfig(); });
  await page.waitForFunction(async () => (await import('/panel/main.js')).cfg.pages[0].widgets.every((w) => w.minW >= 1));
}

const saved = (page, id) => page.evaluate((id) =>
  JSON.parse(localStorage.getItem('pb-demo-config')).pages[0].widgets.find((w) => w.id === id), id);
const place = async (page, id) => { const w = await saved(page, id); return [w.x, w.y, w.w, w.h]; };

/** One cell plus its gap, as the panel measures it. */
async function cell(page) {
  return page.evaluate(() => {
    const g = document.querySelector('.grid'), r = g.getBoundingClientRect(), cs = getComputedStyle(g);
    return { x: (r.width + parseFloat(cs.columnGap)) / 12, y: (r.height + parseFloat(cs.rowGap)) / 6 };
  });
}

async function longPress(page, selector) {
  const box = await page.locator(selector).boundingBox();
  // the note's text, not a control: a press on a button keeps its own long press
  await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
  await page.mouse.down();
  await page.waitForTimeout(750);
  await page.mouse.up();
}

async function drag(page, from, dx, dy) {
  await page.mouse.move(from.x, from.y);
  await page.mouse.down();
  await page.mouse.move(from.x + dx / 2, from.y + dy / 2, { steps: 3 });
  await page.mouse.move(from.x + dx, from.y + dy, { steps: 3 });
  await page.mouse.up();
}

async function corner(page, id) {
  const b = await page.locator(`.w[data-wid="${id}"] .ce-handle`).boundingBox();
  return { x: b.x + b.width - 10, y: b.y + b.height - 10 };
}

test('a long press does nothing while the switch is off', async ({ page }) => {
  await setup(page, { on: false });
  await longPress(page, '.w[data-wid="nt"]');
  await expect(page.locator('#cardEditBar')).toHaveCount(0);
  await expect(page.locator('.ce-cover')).toHaveCount(0);
});

test('a quick tap does not start the edit mode', async ({ page }) => {
  await setup(page);
  await page.locator('.w[data-wid="nt"]').click();
  await page.waitForTimeout(800);
  await expect(page.locator('#cardEditBar')).toHaveCount(0);
});

test('a long press starts the edit mode and Done ends it', async ({ page }) => {
  const errors = []; page.on('pageerror', (e) => errors.push(String(e)));
  await setup(page);
  await longPress(page, '.w[data-wid="nt"]');
  await expect(page.locator('#cardEditBar')).toBeVisible();
  await expect(page.locator('.ce-cover')).toHaveCount(WIDGETS.length);
  await page.getByRole('button', { name: 'Done' }).click();
  await expect(page.locator('#cardEditBar')).toHaveCount(0);
  await expect(page.locator('.ce-cover')).toHaveCount(0);
  await expect(page.locator('body')).not.toHaveClass(/card-edit/);

  await longPress(page, '.w[data-wid="nt"]');
  await expect(page.locator('#cardEditBar')).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(page.locator('#cardEditBar')).toHaveCount(0);
  await expect(page.locator('#overview')).toBeHidden(); // Escape ends the edit mode first, it does not open the overview too
  expect(errors).toEqual([]);
});

test('the corner resizes a card on the grid and the agent keeps the new size', async ({ page }) => {
  await setup(page);
  const c = await cell(page);
  await longPress(page, '.w[data-wid="nt"]');
  await drag(page, await corner(page, 'nt'), c.x * 2 + 4, c.y * 1 + 3);
  await expect.poll(() => place(page, 'nt')).toEqual([6, 0, 6, 4]);
  // the panel shows the saved place, and the edit mode is still on
  await expect(page.locator('.w[data-wid="nt"]')).toHaveCSS('grid-column-end', 'span 6');
  await expect(page.locator('#cardEditBar')).toBeVisible();
  await expect(page.locator('.w[data-wid="nt"] .ce-cover')).toHaveCount(1);
  // nothing else changed
  expect(await place(page, 'cl')).toEqual([0, 0, 4, 3]);
  expect((await saved(page, 'nt')).options.text).toBe('Hello');
});

test('dragging the body of a card does not move it', async ({ page }) => {
  await setup(page);
  const c = await cell(page);
  await longPress(page, '.w[data-wid="nt"]');
  const b = await page.locator('.w[data-wid="nt"]').boundingBox();
  await drag(page, { x: b.x + 20, y: b.y + 60 }, -c.x * 1 - 2, c.y * 3 + 2);
  await expect(page.locator('.ce-ghost')).toHaveCount(0);
  await page.waitForTimeout(300);
  expect(await place(page, 'nt')).toEqual([6, 0, 4, 3]);
  await expect(page.locator('#cardEditBar')).toBeVisible();
});

test('a card cannot grow past the edge of the grid', async ({ page }) => {
  await setup(page);
  const c = await cell(page);
  await longPress(page, '.w[data-wid="nt"]');
  await drag(page, await corner(page, 'nt'), c.x * 5, 0);
  await expect.poll(() => place(page, 'nt')).toEqual([6, 0, 6, 3]);
});

test('a card stops at its minimum size', async ({ page }) => {
  await setup(page);
  const c = await cell(page);
  await longPress(page, '.w[data-wid="nt2"]');
  // a Note's minimum is 2 × 1
  await drag(page, await corner(page, 'nt2'), -c.x * 5, -c.y * 5);
  await expect.poll(() => place(page, 'nt2')).toEqual([0, 4, 2, 1]);
});

test('a size that reaches another card is refused and nothing is saved', async ({ page }) => {
  await setup(page);
  const c = await cell(page);
  await longPress(page, '.w[data-wid="nt"]'); // the Checklist's middle is a button, which keeps its own long press
  await drag(page, await corner(page, 'cl'), c.x * 3, 0); // 7 wide reaches the note at column 6
  await expect(page.locator('#toast')).toContainText('does not fit');
  expect(await place(page, 'cl')).toEqual([0, 0, 4, 3]);
  expect(await place(page, 'nt')).toEqual([6, 0, 4, 3]);
});

test('the agent refuses a write while the switch is off', async ({ page }) => {
  await setup(page, { on: false });
  const status = await page.evaluate(async () => {
    const r = await fetch('/agent/api/widget/one/nt/place?x=0&y=0&w=2&h=2&bx=6&by=0&bw=4&bh=3&version=1', { method: 'POST' });
    return r.status;
  });
  expect(status).toBe(403);
  expect(await place(page, 'nt')).toEqual([6, 0, 4, 3]);
});

test('the agent refuses a size off the grid, below the minimum, over another card, or with the card moved', async ({ page }) => {
  await setup(page);
  const send = (q) => page.evaluate(async (q) => (await fetch('/agent/api/widget/one/cl/place?' + q + '&bx=0&by=0&bw=4&bh=3&version=1', { method: 'POST' })).status, q);
  expect(await send('x=0&y=0&w=1&h=3')).toBe(400);   // narrower than 2
  expect(await send('x=0&y=0&w=13&h=3')).toBe(400);  // wider than the grid
  expect(await send('x=10&y=0&w=4&h=3')).toBe(400);  // past the right edge
  expect(await send('x=0&y=0&w=7&h=3')).toBe(400);   // over the note
  expect(await send('x=0&y=0&w=4&h=7')).toBe(400);   // below row 6, which no phone shows
  expect(await send('x=1&y=0&w=4&h=3')).toBe(400);   // a move, not a resize
  expect(await send('x=0&y=1&w=3&h=3')).toBe(400);   // a move with a resize
  expect(await send('x=-1&y=0&w=3&h=3')).toBe(400);  // not a whole number
  expect(await place(page, 'cl')).toEqual([0, 0, 4, 3]);
  expect(await send('x=0&y=0&w=5&h=3')).toBe(200);
  expect(await place(page, 'cl')).toEqual([0, 0, 5, 3]);
});

test('an upright panel keeps its automatic layout', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 780 });
  await setup(page);
  await longPress(page, '.w[data-wid="nt"]');
  await expect(page.locator('#cardEditBar')).toHaveCount(0);
});

test('a tap on a card in the edit mode does not reach the card itself', async ({ page }) => {
  await setup(page);
  await longPress(page, '.w[data-wid="nt"]');
  await page.waitForTimeout(600); // past the window that swallows the press's own release
  const b = await page.locator('.w[data-wid="nt"]').boundingBox();
  await page.mouse.click(b.x + 20, b.y + 60);
  await page.waitForTimeout(300);
  await expect(page.locator('.note-edit')).toHaveCount(0);
});

test('a widget that redraws its box does not take the resize handle away, and a lost drag does not block the next', async ({ page }) => {
  await setup(page);
  const c = await cell(page);
  await longPress(page, '.w[data-wid="nt"]');
  await page.evaluate(() => document.querySelector('.w[data-wid="nt"]').replaceChildren(document.createTextNode('redrawn')));
  await expect(page.locator('.w[data-wid="nt"] .ce-handle')).toHaveCount(1);
  // a gesture whose end never comes: the cover is replaced under the finger
  const f = await corner(page, 'nt');
  await page.mouse.move(f.x, f.y);
  await page.mouse.down();
  await page.mouse.move(f.x + c.x, f.y, { steps: 2 });
  await page.evaluate(() => { const cv = document.querySelector('.w[data-wid="nt"] .ce-cover'); cv.remove(); });
  await page.mouse.up();
  await drag(page, await corner(page, 'nt'), c.x * 1 + 2, 0);
  await expect.poll(() => place(page, 'nt')).toEqual([6, 0, 5, 3]);
});

test('a card clipped by a shorter screen keeps its saved height when only the width changes', async ({ page }) => {
  // saved 10 rows tall (More rows on a tablet), shown here with the phone's 6
  await setup(page, { display: { tabletRows: true }, widgets: [
    { id: 'nt', type: 'note', x: 6, y: 0, w: 4, h: 10, options: { text: 'Hello' } },
  ] });
  const c = await cell(page);
  await longPress(page, '.w[data-wid="nt"]');
  await drag(page, await corner(page, 'nt'), c.x * 1 + 2, 0);
  await expect.poll(() => place(page, 'nt')).toEqual([6, 0, 5, 10]);
});

test('the Back key of the app ends the edit mode before anything else', async ({ page }) => {
  await setup(page);
  await longPress(page, '.w[data-wid="nt"]');
  await expect(page.locator('#cardEditBar')).toBeVisible();
  await page.evaluate(() => window.onAndroidBack());
  await expect(page.locator('#cardEditBar')).toHaveCount(0);
  await expect(page.locator('#overview')).toBeHidden();
});

test('a card another editor already resized is not overwritten, and the panel shows the agent\'s layout after the conflict', async ({ page }) => {
  await setup(page);
  const c = await cell(page);
  await longPress(page, '.w[data-wid="nt"]');
  // another editor shrinks the card and the panel's version number moves on without its layout (a recovered Note save does this)
  await page.evaluate(async () => {
    const c = JSON.parse(localStorage.getItem('pb-demo-config'));
    Object.assign(c.pages[0].widgets.find((w) => w.id === 'nt'), { w: 3, h: 2 });
    localStorage.setItem('pb-demo-config', JSON.stringify(c));
    localStorage.setItem('pb-demo-version', '2');
    (await import('/panel/main.js')).setCfgVersion(2);
  });
  await drag(page, await corner(page, 'nt'), c.x * 2 + 2, 0); // drawn 4 wide: this asks for 6 wide, 3 tall
  await expect(page.locator('#toast')).toContainText('changed elsewhere');
  expect(await place(page, 'nt')).toEqual([6, 0, 3, 2]); // the other editor's size, not the panel's drawing
  // the panel took the agent's layout over: the card is drawn 3 wide now
  await expect(page.locator('.w[data-wid="nt"]')).toHaveCSS('grid-column-end', 'span 3');
});

test('turning the switch off on the computer ends the edit mode on the phone', async ({ page }) => {
  await setup(page);
  await longPress(page, '.w[data-wid="nt"]');
  await expect(page.locator('#cardEditBar')).toBeVisible();
  await page.evaluate(async () => {
    const c = JSON.parse(localStorage.getItem('pb-demo-config'));
    c.display.phoneCardEdit = false;
    localStorage.setItem('pb-demo-config', JSON.stringify(c));
    localStorage.setItem('pb-demo-version', '2');
    await (await import('/panel/main.js')).loadConfig();
  });
  await expect(page.locator('#cardEditBar')).toHaveCount(0);
  await expect(page.locator('.ce-cover')).toHaveCount(0);
});

test('the first resize respects the catalog minimum', async ({ page }) => {
  await page.clock.install({ time: new Date('2026-06-15T12:00:00') });
  await page.goto('/panel/style.css');
  await page.evaluate(() => {
    localStorage.clear();
    localStorage.setItem('pb-demo-version', '1');
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, rules: [], shortcuts: [],
      display: { language: 'en', idleReturnSec: 0, phoneCardEdit: true },
      pages: [{ id: 'one', title: 'One', enabled: true, widgets: [{ id: 'nt', type: 'note', x: 0, y: 0, w: 4, h: 3, options: { text: 'Hi' } }] }] }));
  });
  await page.goto('/panel/');
  await expect(page.locator('.w[data-wid="nt"]')).toBeVisible();
  await page.waitForFunction(async () => (await import('/panel/main.js')).cfg.pages[0].widgets[0].minW === 2);
  const c = await cell(page);
  await longPress(page, '.w[data-wid="nt"]');
  await drag(page, await corner(page, 'nt'), -c.x * 5, 0); // a Note is at least 2 wide
  await expect.poll(() => place(page, 'nt')).toEqual([0, 0, 2, 3]);
});

test('a rebuild in edit mode with a Home Assistant card on a WebView that moves frames does not freeze the panel', async ({ page, baseURL }) => {
  const server = new URL(baseURL).origin;
  const widgets = [
    { id: 'dash', type: 'hadash', x: 0, y: 0, w: 6, h: 4, options: { dashboard: 'desk-panel/home' } },
    { id: 'nt', type: 'note', x: 6, y: 0, w: 4, h: 3, options: { text: 'Hello' } },
  ];
  await setup(page, { widgets, display: {} });
  await page.evaluate((url) => {
    const c = JSON.parse(localStorage.getItem('pb-demo-config'));
    c.homeAssistant = { url, token: null };
    localStorage.setItem('pb-demo-config', JSON.stringify(c));
  }, server);
  await page.reload();
  await expect(page.locator('.w-hadash iframe')).toHaveCount(1);
  const moves = await page.evaluate(() => typeof Element.prototype.moveBefore === 'function');
  test.info().annotations.push({ type: 'moveBefore', description: String(moves) });
  await longPress(page, '.w[data-wid="nt"]');
  await expect(page.locator('#cardEditBar')).toBeVisible();
  // a layout rebuild: the dashboard card is destroyed (its frame is parked) and built again while the edit mode is on
  for (const h of [3, 5]) {
    await page.evaluate(async (h) => {
      const c = JSON.parse(localStorage.getItem('pb-demo-config'));
      c.pages[0].widgets[0].h = h;
      localStorage.setItem('pb-demo-config', JSON.stringify(c));
      localStorage.setItem('pb-demo-version', String(10 + h));
      await (await import('/panel/main.js')).loadConfig();
    }, h);
    // the page answers, and the frame is still there on the rebuilt card
    expect(await Promise.race([page.evaluate(() => 1), new Promise((r) => setTimeout(() => r('frozen'), 5000))])).toBe(1);
    await expect(page.locator('.w-hadash iframe')).toHaveCount(1);
  }
  // covers sit only on connected cards, one each
  const covers = await page.evaluate(() => [...document.querySelectorAll('.ce-cover')].map((c) => c.isConnected && c.parentElement.matches('.grid > .w')));
  expect(covers).toEqual([true, true]);
  await page.locator('.ce-done').click();
  await expect(page.locator('#cardEditBar')).toHaveCount(0);
  expect(await Promise.race([page.evaluate(() => 1), new Promise((r) => setTimeout(() => r('frozen'), 5000))])).toBe(1);
});

test('a card that left the page does not keep its cover alive in a loop when it changes', async ({ page }) => {
  await setup(page);
  await longPress(page, '.w[data-wid="nt"]');
  await expect(page.locator('#cardEditBar')).toBeVisible();
  // the cards are replaced by a rebuild, then a widget still touching its old box (a frame it moves out on cleanup)
  const outcome = await page.evaluate(async () => {
    const old = document.querySelector('.grid > .w[data-wid="nt"]');
    const c = JSON.parse(localStorage.getItem('pb-demo-config'));
    c.pages[0].widgets[1].w = 3;
    localStorage.setItem('pb-demo-config', JSON.stringify(c));
    localStorage.setItem('pb-demo-version', '9');
    await (await import('/panel/main.js')).loadConfig();
    if (old.isConnected) return 'not rebuilt';
    old.append(document.createElement('div'));
    old.querySelector('div').remove();
    return 'ok';
  });
  expect(outcome).toBe('ok');
  expect(await Promise.race([page.evaluate(() => 1), new Promise((r) => setTimeout(() => r('frozen'), 5000))])).toBe(1);
  await expect(page.locator('#cardEditBar')).toBeVisible();
});

// A widget that hides itself gives its cells to a neighbour; while the cards are resized the saved layout is drawn (#1877).
const HIDDEN = [
  { id: 'bar', type: 'inbox', x: 0, y: 0, w: 12, h: 3, options: { autoHide: true } },
  { id: 'nt', type: 'note', x: 0, y: 3, w: 12, h: 3, options: { text: 'Hello' } },
];
const drawn = (page, id) => page.locator(`.w[data-wid="${id}"]`).evaluate((el) => el.style.gridArea.replace(/\s/g, ''));

test('edit mode draws the saved layout while a widget is hidden, and the reflowed one comes back after', async ({ page }) => {
  await setup(page, { widgets: HIDDEN });
  await expect(page.locator('.w[data-wid="bar"]')).toBeHidden();
  expect(await drawn(page, 'nt')).toBe('1/1/span6/span12'); // reflowed: rows 1-6
  await longPress(page, '.w[data-wid="nt"]');
  await expect(page.locator('#cardEditBar')).toBeVisible();
  expect(await drawn(page, 'nt')).toBe('4/1/span3/span12'); // saved: rows 4-6
  await expect(page.locator('.w[data-wid="bar"]')).toBeHidden();
  // the ghost starts where the card is drawn
  const c = await cell(page);
  const grid = await page.locator('.grid').boundingBox();
  const noteTop = (await page.locator('.w[data-wid="nt"]').boundingBox()).y;
  expect(Math.abs(noteTop - (grid.y + 3 * c.y))).toBeLessThan(3);
  await page.locator('.ce-done').click();
  await expect(page.locator('#cardEditBar')).toHaveCount(0);
  expect(await drawn(page, 'nt')).toBe('1/1/span6/span12');
});

test('Escape and the Back key also bring the reflowed layout back', async ({ page }) => {
  await setup(page, { widgets: HIDDEN });
  for (const leave of [() => page.keyboard.press('Escape'), () => page.evaluate(() => window.onAndroidBack())]) {
    await longPress(page, '.w[data-wid="nt"]');
    await expect(page.locator('#cardEditBar')).toBeVisible();
    expect(await drawn(page, 'nt')).toBe('4/1/span3/span12');
    await leave();
    await expect(page.locator('#cardEditBar')).toHaveCount(0);
    expect(await drawn(page, 'nt')).toBe('1/1/span6/span12');
  }
});

test('turning the switch off on the computer brings the reflowed layout back', async ({ page }) => {
  await setup(page, { widgets: HIDDEN });
  await longPress(page, '.w[data-wid="nt"]');
  expect(await drawn(page, 'nt')).toBe('4/1/span3/span12');
  await page.evaluate(async () => {
    const c = JSON.parse(localStorage.getItem('pb-demo-config'));
    c.display.phoneCardEdit = false;
    localStorage.setItem('pb-demo-config', JSON.stringify(c));
    localStorage.setItem('pb-demo-version', '2');
    await (await import('/panel/main.js')).loadConfig();
  });
  await expect(page.locator('#cardEditBar')).toHaveCount(0);
  expect(await drawn(page, 'nt')).toBe('1/1/span6/span12');
});
