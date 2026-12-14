// index.html's boot watchdog reported "the panel did not finish booting in 8s" on slow phones that finished a little
// later (#1652: 8.7 MB of script, 70 locale scripts, no code cache). A page that is still loading has not failed yet:
// the check waits (every 2 s, 40 s at most) and reports at once only when the page is complete and the panel is not up.
const { test, expect } = require('@playwright/test');

const FAIL = /the panel did not finish booting/;

// the page's clock stands still until the test moves it, so the 8 s and 40 s do not depend on how fast the page loads
async function frozenClock(page) {
  await page.clock.install({ time: 0 });
  await page.clock.pauseAt(1000);
}
// the watchdog script sits right after the failure box: once the box is there the check has been scheduled
const started = (page) => page.waitForSelector('#jsfail', { state: 'attached' });

test('a panel still loading at 8 s shows no failure and starts normally once it arrives', async ({ page }) => {
  test.setTimeout(60_000);
  let release;
  const gate = new Promise((resolve) => { release = resolve; });
  // main.js is the panel's module: until it arrives the document is still loading and __pbUp is false
  await page.route('**/panel/main.js*', async (route) => { await gate; await route.continue(); });
  await frozenClock(page);
  const loading = page.goto('/panel/', { waitUntil: 'commit' });
  await started(page);
  await page.clock.runFor(8_500);
  expect(await page.evaluate(() => document.readyState)).not.toBe('complete');
  await expect(page.locator('#jsfail')).toBeHidden();
  // it keeps waiting while the page is still loading
  await page.clock.runFor(10_000);
  await expect(page.locator('#jsfail')).toBeHidden();
  await page.clock.resume();
  release();
  await loading;
  await page.waitForFunction(() => window.__pbUp === true);
  await expect(page.locator('#jsfail')).toBeHidden();
});

test('a page that stays unfinished is reported at the 40 s cap', async ({ page }) => {
  test.setTimeout(60_000);
  await page.route('**/panel/main.js*', () => new Promise(() => {})); // never answers
  await frozenClock(page);
  void page.goto('/panel/', { waitUntil: 'commit' }).catch(() => {});
  await started(page);
  await page.clock.runFor(30_000);
  await expect(page.locator('#jsfail')).toBeHidden();
  await page.clock.runFor(12_000);
  await expect(page.locator('#jsfail')).toContainText('the panel did not finish booting in 4');
});

test('a boot that failed on a finished page is reported at 8 s', async ({ page }) => {
  // main.js loads but throws before the end of its boot: the page completes, __pbUp stays false
  await page.route('**/panel/main.js*', (route) => route.fulfill({ contentType: 'text/javascript', body: 'throw new Error("boom on purpose");' }));
  await frozenClock(page);
  await page.goto('/panel/');
  await page.waitForFunction(() => document.readyState === 'complete');
  await page.clock.runFor(7_000);
  await expect(page.locator('#jsfail')).not.toContainText('did not finish booting');
  await page.clock.runFor(2_000);
  await expect(page.locator('#jsfail')).toContainText(FAIL);
  await expect(page.locator('#jsfail')).toContainText('in 8s');
  expect(await page.evaluate(() => window.__pbUp)).toBeFalsy();
});

// a page that is hidden (the screen off, another app in front) is not reported, and the time it was hidden does not
// count against the 40 s cap
const hideable = (page) => page.addInitScript(() => {
  window.__hidden = true;
  Object.defineProperty(Document.prototype, 'hidden', { configurable: true, get() { return window.__hidden; } });
});

test('a page that loads while hidden is not reported until it has been visible for 40 s', async ({ page }) => {
  test.setTimeout(60_000);
  await page.route('**/panel/main.js*', () => new Promise(() => {}));
  await hideable(page);
  await frozenClock(page);
  void page.goto('/panel/', { waitUntil: 'commit' }).catch(() => {});
  await started(page);
  await page.clock.runFor(60_000);
  await expect(page.locator('#jsfail')).toBeHidden();
  await page.evaluate(() => { window.__hidden = false; });
  await page.clock.runFor(30_000);
  await expect(page.locator('#jsfail')).toBeHidden();
  await page.clock.runFor(14_000);
  await expect(page.locator('#jsfail')).toContainText(FAIL);
});

test('a failed boot is reported when the hidden page comes back, not before', async ({ page }) => {
  await page.route('**/panel/main.js*', (route) => route.fulfill({ contentType: 'text/javascript', body: 'throw new Error("boom on purpose");' }));
  await hideable(page);
  await frozenClock(page);
  await page.goto('/panel/');
  await page.waitForFunction(() => document.readyState === 'complete');
  await page.clock.runFor(20_000);
  await expect(page.locator('#jsfail')).not.toContainText('did not finish booting');
  await page.evaluate(() => { window.__hidden = false; });
  await page.clock.runFor(2_000);
  await expect(page.locator('#jsfail')).toContainText(FAIL);
});
