// Pages in a ring (#1666): with display.ringPages on, the swipe past the last page brings in the first one as an
// ordinary page turn (the pager scrolls under the finger, no wrap animation), and the other way round. The pages are
// put in their places with CSS `order`, never copied or moved in the DOM, so everything outside the pager (the dots,
// /api/goto, rules, the idle return) keeps the pages' own indexes, and Custom HTML frames are not reloaded.
const { test, expect } = require('@playwright/test');

test.use({ hasTouch: true });

const note = (id) => ({ id: 'n-' + id, type: 'note', x: 0, y: 0, w: 12, h: 6, options: { text: id } });
const html = (id) => ({ id: 'h-' + id, type: 'html', x: 0, y: 0, w: 12, h: 6, options: { html: '<p>Custom ' + id + '</p>' } });
const IDS = ['one', 'two', 'three', 'four'];
const PAGES = IDS.map((id) => ({ id, title: id, widgets: [id === 'two' ? html(id) : note(id)] }));

async function open(page, { pages = PAGES, display = {} } = {}) {
  await page.addInitScript(() => {
    // every wrap animation the pager runs: an ordinary page turn in the ring runs none
    window.__slides = 0;
    const animate = Element.prototype.animate;
    Element.prototype.animate = function (...a) { if (this.id === 'pager') window.__slides++; return animate.apply(this, a); };
  });
  await page.goto('/panel/style.css');
  await page.evaluate(({ pages, display }) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({
      night: { enabled: false }, rules: [], shortcuts: [], pages,
      display: { idleReturnSec: 0, ringPages: true, ...display },
    }));
  }, { pages, display });
  await page.goto('/panel/');
  await expect(page.locator('#dots i')).toHaveCount(pages.filter((p) => !p.subPage).length);
  await expect(page.locator('body')).not.toHaveClass(/night/);
}

const activeDot = (page) => page.locator('#dots i').evaluateAll((d) => d.findIndex((x) => x.classList.contains('on')));
// the page really on screen: the one under the middle of the pager
const shown = (page) => page.evaluate(() => {
  const r = document.getElementById('pager').getBoundingClientRect();
  return document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2)?.closest('.page')?.dataset.id;
});
// the panel's own state, through its module
const panel = (page, fn, arg) => page.evaluate(async ({ fn, arg }) => {
  const m = await import('/panel/main.js');
  return new Function('m', 'arg', `return (${fn})(m, arg);`)(m, arg);
}, { fn: fn.toString(), arg });

/** Waits until the page with this id is the current one, on screen and in the dots, and the pager has settled (the ring
 *  has turned, if it had to, so the page has a neighbour on both sides). */
async function landed(page, id) {
  const i = IDS.indexOf(id);
  await expect.poll(() => activeDot(page)).toBe(i);
  await expect.poll(() => shown(page)).toBe(id);
  await expect.poll(() => panel(page, (m) => {
    const p = document.getElementById('pager'), at = p.scrollLeft / p.clientWidth, n = m.mainCount;
    const slot = m.slotOf(m.curPage);
    return Math.abs(at - Math.round(at)) < 0.02 && (!m.ringOn() || (slot > 0 && slot < n - 1));
  })).toBe(true);
}

/** A touch swipe (dir -1: towards the next page, 1: towards the previous one) across 60% of the screen, sent as touch
 *  points the way media-swipe-hold.spec.js does: Chromium turns them into touch events and a native scroll with its
 *  snap, as for a finger. Past half a page the snap turns the page with or without a fling. */
async function swipe(page, dir) {
  const cdp = await page.context().newCDPSession(page);
  const vp = page.viewportSize();
  const y = Math.round(vp.height / 2), from = vp.width * (dir < 0 ? 0.8 : 0.2), to = from + dir * vp.width * 0.6;
  const at = (x) => [{ x: Math.round(x), y, id: 1 }];
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: at(from) });
  for (let i = 1; i <= 8; i++) {
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: at(from + (to - from) * i / 8) });
    await page.waitForTimeout(16);
  }
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  await cdp.detach();
}

test('the swipe past the last page brings in the first as an ordinary page turn, and back', async ({ page }) => {
  await open(page);
  await landed(page, 'one');
  await page.evaluate(() => window.onAndroidKey('prev')); // the volume key: One → Four
  await landed(page, 'four');
  const before = await page.evaluate(() => window.__slides);

  await swipe(page, -1);
  await landed(page, 'one');
  await swipe(page, 1);
  await landed(page, 'four');
  expect(await page.evaluate(() => window.__slides)).toBe(before); // no fade-and-slide wrap: the pager scrolled
});

test('all the way round, both ways, every page lands where its dot says', async ({ page }) => {
  await open(page);
  await landed(page, 'one');
  for (const id of ['two', 'three', 'four', 'one', 'two']) { await swipe(page, -1); await landed(page, id); }
  for (const id of ['one', 'four', 'three', 'two', 'one', 'four']) { await swipe(page, 1); await landed(page, id); }
  expect(await page.evaluate(() => window.__slides)).toBe(0);
});

test('the pages exist once, in their own DOM order, and a Custom HTML frame is not reloaded by the ring', async ({ page }) => {
  await open(page);
  await landed(page, 'one');
  const frame = page.frameLocator('[data-id="two"] iframe.html-frame');
  await expect(frame.locator('p')).toHaveText('Custom two');
  await page.evaluate(() => {
    const f = document.querySelector('[data-id="two"] iframe.html-frame');
    f.__mark = true;
    window.__loads = 0;
    f.addEventListener('load', () => window.__loads++);
  });
  for (const id of ['four', 'three', 'two', 'one', 'four']) { await swipe(page, 1); await landed(page, id); }
  // the ring has turned at least once by now: the pages carry an order of their own
  expect(await page.locator('#pager > .page').evaluateAll((ps) => ps.some((p) => p.style.order !== ''))).toBe(true);
  expect(await page.locator('#pager > .page').evaluateAll((ps) => ps.map((p) => p.dataset.id))).toEqual(IDS);
  expect(await page.evaluate(() => [window.__loads, document.querySelector('[data-id="two"] iframe.html-frame').__mark])).toEqual([0, true]);
});

test('the dots, /api/goto, a rule and its way back use the pages\' own indexes after the ring has turned', async ({ page }) => {
  // no grace after a touch and no countdown: the automatic switches happen at once
  await open(page, { display: { minDwellSec: 0, touchGraceSec: 0, switchCountdownSec: 0 } });
  await landed(page, 'one');
  await swipe(page, 1); // One → Four over the ring: Four is now in the middle of the row, not at its end
  await landed(page, 'four');
  expect(await panel(page, (m) => m.slotOf(3))).not.toBe(3);

  // the dots: the second dot is Two
  await page.locator('#dots .dot').nth(1).click();
  await landed(page, 'two');
  // /api/goto/three and /api/goto/next (the agent's goto and step messages)
  await panel(page, (m) => m.requestPage({ page: 'three', countdown: 0 }));
  await landed(page, 'three');
  await panel(page, (m) => m.stepPage('next'));
  await landed(page, 'four');
  // a rule that holds One, then lets go: back to the page it came from
  await panel(page, (m) => m.requestPage({ page: 'one', rule: 'r1', hold: true, countdown: 0 }));
  await landed(page, 'one');
  await panel(page, (m) => m.requestBack('r1'));
  await landed(page, 'four');
  // and a page number from the computer counts from the first page, whatever the ring did
  await panel(page, (m) => m.gotoPageRef(2));
  await landed(page, 'two');
});

test('the idle return goes to the home page, wherever the ring has put it', async ({ page }) => {
  await open(page, { display: { idleReturnSec: 2, minDwellSec: 0, touchGraceSec: 0, switchCountdownSec: 0 } });
  await landed(page, 'one');
  await swipe(page, 1);
  await landed(page, 'four');
  await expect.poll(() => shown(page), { timeout: 15_000 }).toBe('one');
  await landed(page, 'one');
});

test('the first and last pages are neighbours: both are kept up to date', async ({ page }) => {
  await open(page);
  await landed(page, 'one');
  expect(await panel(page, (m) => [...m.activeSet()].sort())).toEqual([0, 1, 3]);
  await page.evaluate(() => window.onAndroidKey('prev'));
  await landed(page, 'four');
  expect(await panel(page, (m) => [...m.activeSet()].sort())).toEqual([0, 2, 3]);
});

test('off by default: the ends keep the wrap jump and the pages keep their places', async ({ page }) => {
  await open(page, { display: { ringPages: false } });
  await page.evaluate(() => window.onAndroidKey('prev'));
  await expect.poll(() => activeDot(page)).toBe(3);
  await swipe(page, -1);
  await expect.poll(() => activeDot(page)).toBe(0);
  await expect.poll(() => shown(page)).toBe('one');
  expect(await page.evaluate(() => window.__slides)).toBe(2); // the fade-and-slide wrap (#956), out and in
  expect(await page.locator('#pager > .page').evaluateAll((ps) => ps.every((p) => p.style.order === ''))).toBe(true);
});

test('with reduced motion, or fewer than three pages, the ring stays off', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await open(page);
  await page.evaluate(() => window.onAndroidKey('prev'));
  await expect.poll(() => activeDot(page)).toBe(3);
  expect(await panel(page, (m) => m.ringOn())).toBe(false);
  await swipe(page, -1);
  await expect.poll(() => activeDot(page)).toBe(0);
  expect(await page.locator('#pager > .page').evaluateAll((ps) => ps.every((p) => p.style.order === ''))).toBe(true);

  await page.emulateMedia({ reducedMotion: 'no-preference' });
  await open(page, { pages: PAGES.slice(0, 2) });
  expect(await panel(page, (m) => m.ringOn())).toBe(false);
});

test('the ring turns through the ordinary pages only: a sub page is never swiped into, and opens and closes over it', async ({ page }) => {
  await open(page, { pages: [...PAGES, { id: 'sub', title: 'Sub', subPage: true, widgets: [note('sub')] }] });
  await landed(page, 'one');
  await page.evaluate(() => window.onAndroidKey('prev'));
  await landed(page, 'four');
  await panel(page, (m) => m.frameSwipe(1)); // past the last ordinary page: the first one, not the sub page behind it
  await landed(page, 'one');
  await panel(page, (m) => m.frameSwipe(-1));
  await landed(page, 'four');
  await panel(page, (m) => m.openSubPage('sub'));
  await expect.poll(() => shown(page)).toBe('sub');
  await page.waitForTimeout(400); // longer than the ring's settle: it must not turn under the open sub page
  expect(await shown(page)).toBe('sub');
  expect(await panel(page, (m) => m.pages[m.curPage].id)).toBe('sub');
  await panel(page, (m) => m.leaveSubPage());
  await landed(page, 'four');
  await panel(page, (m) => m.frameSwipe(1));
  await landed(page, 'one');
  expect(await page.evaluate(() => window.__slides)).toBe(0); // every turn was an ordinary one, no wrap jump
});
