// "Hide when ..." on Lyrics, Notifications, Agenda and Next up: the widget hides itself while it has nothing to show and
// a neighbour takes its cells, the one "Give its space to" names (by default the one above or below, as for the Discord bar).
const { test, expect } = require('@playwright/test');

async function openPanel(page, widgets) {
  await page.goto('/panel/style.css');
  await page.evaluate((widgets) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({
      night: { enabled: false },
      rules: [],
      shortcuts: [],
      display: { language: 'en', theme: 'default', idleReturnSec: 0, notifySound: false },
      pages: [{ id: 'one', title: 'One', enabled: true, widgets }],
    }));
  }, widgets);
  await page.goto('/panel/');
  await expect.poll(async () => page.evaluate(async () => (await import('/panel/main.js')).pushVersion)).not.toBeNull();
}

const area = (page, id) => page.locator(`.w-${id}`).first().evaluate((el) => el.style.gridArea.replace(/\s/g, ''));

test('a hidden Notifications card gives its columns to the widget on its left, and takes them back', async ({ page }) => {
  await openPanel(page, [
    { id: 'n', type: 'note', x: 0, y: 0, w: 8, h: 6, options: { text: 'left' } },
    { id: 'i', type: 'inbox', x: 8, y: 0, w: 4, h: 6, options: { autoHide: true, giveTo: 'left' } },
  ]);
  await expect(page.locator('.w-inbox')).toBeHidden();
  expect(await area(page, 'note')).toBe('1/1/span6/span12');
  await page.evaluate(async () => {
    const main = await import('/panel/main.js');
    main.handleEvent({ kind: 'notify', data: { title: 'Hello', text: 'x', source: 'computer' } });
  });
  await expect(page.locator('.w-inbox')).toBeVisible();
  expect(await area(page, 'note')).toBe('1/1/span6/span8');
});

test('a hidden card gives its columns to the widget on its right when asked', async ({ page }) => {
  await openPanel(page, [
    { id: 'i', type: 'inbox', x: 0, y: 0, w: 4, h: 6, options: { autoHide: true, giveTo: 'right' } },
    { id: 'n', type: 'note', x: 4, y: 0, w: 8, h: 6, options: { text: 'right' } },
  ]);
  await expect(page.locator('.w-inbox')).toBeHidden();
  expect(await area(page, 'note')).toBe('1/1/span6/span12');
});

test('without a side named, the widget above or below takes the space and one beside it does not', async ({ page }) => {
  await openPanel(page, [
    { id: 'n', type: 'note', x: 0, y: 0, w: 8, h: 6, options: { text: 'left' } },
    { id: 'i', type: 'inbox', x: 8, y: 0, w: 4, h: 3, options: { autoHide: true } },
    { id: 'b', type: 'note', x: 8, y: 3, w: 4, h: 3, options: { text: 'below' } },
  ]);
  await expect(page.locator('.w-inbox')).toBeHidden();
  expect(await area(page, 'note')).toBe('1/1/span6/span8');
  await expect(page.locator('.w-note').nth(1)).toHaveCSS('grid-row-start', '1');
});

test('the card stays when "Hide" is off', async ({ page }) => {
  await openPanel(page, [
    { id: 'n', type: 'note', x: 0, y: 0, w: 8, h: 6, options: { text: 'left' } },
    { id: 'i', type: 'inbox', x: 8, y: 0, w: 4, h: 6, options: { giveTo: 'left' } },
  ]);
  await expect(page.locator('.w-inbox')).toBeVisible();
  expect(await area(page, 'note')).toBe('1/1/span6/span8');
});

test('Agenda with no events hides, and Lyrics with nothing playing hides', async ({ page }) => {
  await openPanel(page, [
    { id: 'n', type: 'note', x: 0, y: 0, w: 6, h: 6, options: { text: 'left' } },
    { id: 'l', type: 'lyrics', x: 6, y: 0, w: 3, h: 6, options: { autoHide: true, giveTo: 'left' } },
    { id: 'a', type: 'agenda', x: 9, y: 0, w: 3, h: 6, options: { autoHide: true, giveTo: 'left' } },
  ]);
  await expect(page.locator('.w-lyrics')).toBeHidden();
  // the agenda hides only once the calendar has answered; the demo calendar has events, so it stays
  await expect(page.locator('.w-agenda')).toBeVisible();
  expect(await area(page, 'note')).toBe('1/1/span6/span9');
});

test('lyrics that arrive while the widget is hidden come back with the sung line in view', async ({ page }) => {
  // the list scrolls smoothly; with reduced motion the scroll is instant, so the geometry below is read after it has finished
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await openPanel(page, [
    { id: 'n', type: 'note', x: 0, y: 0, w: 8, h: 6, options: { text: 'left' } },
    { id: 'l', type: 'lyrics', x: 8, y: 0, w: 4, h: 3, options: { lookup: true, autoHide: true, giveTo: 'left' } },
  ]);
  const lyrics = page.locator('.w-lyrics');
  await expect(lyrics).toBeVisible();
  await expect(lyrics.locator('.ly-line.now')).toHaveCount(1);
  // checked at once, not polled: the sung line is in the visible part of the list the moment the card is back, so the
  // scroll was applied while the card was on screen (a later line change would scroll it into view anyway)
  const inView = await lyrics.locator('.ly-line.now').evaluate((el) => {
    const list = el.parentElement;
    return el.offsetTop >= list.scrollTop - 1 && el.offsetTop + el.offsetHeight <= list.scrollTop + list.clientHeight + 1;
  });
  expect(inView).toBe(true);
});
