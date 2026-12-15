const { test, expect } = require('@playwright/test');

// #1044: fade/zoom animate programmatic page changes, near (a neighbouring dot) or far; slide keeps the smooth scroll.
// The animation must land on the page and finish back at full opacity / no transform.
async function show(page, pageAnimation, extra = {}) {
  await page.goto('/panel/style.css');
  await page.evaluate(({ pageAnimation, extra }) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({
      night: { enabled: false }, rules: [], shortcuts: [],
      display: { idleReturnSec: 0, minDwellSec: 0, switchCountdownSec: 0, pageAnimation, ...extra },
      pages: [1, 2, 3].map((n) => ({ id: 'p' + n, title: 'Page ' + n, widgets: [{ id: 'n' + n, type: 'note', x: 0, y: 0, w: 12, h: 6, options: { text: 'Page ' + n } }] })),
    }));
  }, { pageAnimation, extra });
  await page.goto('/panel/');
  await expect(page.locator('#dots .dot')).toHaveCount(3);
  await expect(page.locator('body')).not.toHaveClass(/night/);
}

const activeDot = (page) => page.locator('#dots i').evaluateAll((d) => d.findIndex((x) => x.classList.contains('on')));
const pagerStyle = (page) => page.locator('#pager').evaluate((e) => ({ opacity: getComputedStyle(e).opacity, transform: getComputedStyle(e).transform }));

for (const mode of ['fade', 'zoom']) {
  test(`a far dot jump fades/zooms to the page and settles (${mode})`, async ({ page }) => {
    await show(page, mode);
    await page.locator('#dots .dot').nth(2).click();
    await expect.poll(() => activeDot(page)).toBe(2);
    await expect.poll(async () => (await pagerStyle(page)).opacity).toBe('1');
    if (mode === 'zoom') await expect.poll(async () => (await pagerStyle(page)).transform).toBe('none');
  });
}

test('a newer jump during the fade-out wins, and relative keys count from the pending page', async ({ page }) => {
  await show(page, 'fade');
  // one JS task: start the jump to page 2, then ArrowRight before its 120 ms fade-out can land.
  // Relative navigation counts from page 2 (the pending destination), so Next wraps to page 0 —
  // and that landing must not be overwritten when the first jump's swap would have fired.
  await page.evaluate(() => {
    document.querySelectorAll('#dots .dot')[2].click();
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
  });
  await expect.poll(() => activeDot(page)).toBe(0);
  await page.waitForTimeout(600);   // well past the original fade-out: no stale landing
  expect(await activeDot(page)).toBe(0);
});

test('a swipe starting during the fade-out cancels the pending landing', async ({ page }) => {
  await show(page, 'fade');
  await page.evaluate(() => {
    document.querySelectorAll('#dots .dot')[2].click();   // starts the jump to page 2
    const sec = document.querySelector('section[data-id="p1"]');
    const touch = new Touch({ identifier: 1, target: sec, clientX: 400, clientY: 100 });
    sec.dispatchEvent(new TouchEvent('touchstart', { touches: [touch], bubbles: true, cancelable: true }));
  });
  await page.waitForTimeout(600);   // past the fade-out: the stale landing must not fire
  expect(await activeDot(page)).toBe(0);
});

test('a neighbouring dot tap fades too, not only far jumps', async ({ page }) => {
  await show(page, 'fade');
  // one JS task: tap the adjacent dot and read the pager animations before the 120 ms fade-out ends
  const fading = await page.evaluate(() => {
    document.querySelectorAll('#dots .dot')[1].click();
    return document.getElementById('pager').getAnimations()
      .some((a) => a.effect?.getKeyframes?.().some((k) => k.opacity === '0'));
  });
  expect(fading).toBe(true);
  await expect.poll(() => activeDot(page)).toBe(1);
  await expect.poll(async () => (await pagerStyle(page)).opacity).toBe('1');
});

test('fade with pages in a ring lands in the ring slot and wraps', async ({ page }) => {
  await show(page, 'fade', { ringPages: true });
  await page.locator('#dots .dot').nth(2).click();
  await expect.poll(() => activeDot(page)).toBe(2);
  await expect.poll(async () => (await pagerStyle(page)).opacity).toBe('1');
  await page.waitForTimeout(500);   // past the fade and the ring settle: still on page 3, settled in its ring slot
  expect(await activeDot(page)).toBe(2);
  const settled = await page.evaluate(async () => {
    const m = await import('/panel/main.js');
    const pager = document.getElementById('pager');
    const at = pager.scrollLeft / pager.clientWidth;
    return { page: m.curPage, slot: m.slotOf(m.curPage), aligned: Math.abs(at - Math.round(at)) < 0.02 && Math.round(at) === m.slotOf(m.curPage) };
  });
  expect(settled).toEqual({ page: 2, slot: settled.slot, aligned: true });
  expect(settled.slot).toBeGreaterThan(0);
  expect(settled.slot).toBeLessThan(2);   // a neighbour on both sides: the ring centred it after the fade landed
  // past the last page: the key wraps to the first, through the same fade
  await page.evaluate(() => document.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true })));
  await expect.poll(() => activeDot(page)).toBe(0);
  await expect.poll(async () => (await pagerStyle(page)).opacity).toBe('1');
});

test('a second dot tap during the fade-out retargets the animation', async ({ page }) => {
  await show(page, 'fade');
  await page.evaluate(() => {
    const dots = document.querySelectorAll('#dots .dot');
    dots[2].click();   // starts fading to page 3
    dots[1].click();   // retargets to page 2 before the first fade-out lands
  });
  await expect.poll(() => activeDot(page)).toBe(1);
  await page.waitForTimeout(600);
  expect(await activeDot(page)).toBe(1);
  await expect.poll(async () => (await pagerStyle(page)).opacity).toBe('1');
});

test('a frame swipe still slides with fade selected', async ({ page }) => {
  await show(page, 'fade');
  const fading = await page.evaluate(async () => {
    const m = await import('/panel/main.js');
    m.frameSwipe(1);
    return document.getElementById('pager').getAnimations()
      .some((a) => a.effect?.getKeyframes?.().some((k) => k.opacity === '0'));
  });
  expect(fading).toBe(false);
  await expect.poll(() => activeDot(page)).toBe(1);
});

test('pausing during an automatic fade drops the switch and keeps the pause', async ({ page }) => {
  await show(page, 'fade');
  // one JS task: an automatic move starts, then Page pause comes on inside its fade-out window
  await page.evaluate(async () => {
    const m = await import('/panel/main.js');
    m.goPage(2, true, false, true);
    m.setPagePaused(true);
  });
  await page.waitForTimeout(600);
  expect(await activeDot(page)).toBe(0);
  expect(await page.evaluate(async () => (await import('/panel/main.js')).pagePaused)).toBe(true);
  await expect.poll(async () => (await pagerStyle(page)).opacity).toBe('1');
  // explicit manual navigation while paused still works (and lifts the pause, as before)
  await page.locator('#dots .dot').nth(1).click();
  await expect.poll(() => activeDot(page)).toBe(1);
});

test('the default slide still lands on the jumped-to page', async ({ page }) => {
  await show(page, 'slide');
  await page.locator('#dots .dot').nth(2).click();
  await expect.poll(() => activeDot(page)).toBe(2);
});
