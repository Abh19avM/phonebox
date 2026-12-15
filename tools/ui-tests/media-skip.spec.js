const { test, expect } = require('@playwright/test');

// #945: optional −30s/−10s/+10s/+30s buttons under the position bar, seeking relative to where the song is now
// (the same seek the bar's arrow keys make), clamped to the track and disabled when seeking is not possible.
const track = (posMs, extra = {}) => ({ app: 'Spotify', title: 'T', artist: 'A', album: '', playing: true, posMs, durMs: 200000, canSeek: true, ageMs: 0, ...extra });

test.beforeEach(async ({ page }) => {
  await page.addInitScript(() => {
    const config = JSON.stringify({
      night: { enabled: false }, rules: [], shortcuts: [],
      pages: [{ id: 'media-test', title: 'Media', widgets: [{ id: 'media', type: 'media', x: 0, y: 0, w: 12, h: 6, options: { skipButtons: true } }] }],
    });
    localStorage.setItem('cfg', config);
    localStorage.setItem('pb-demo-config', config);
  });
  await page.goto('/panel/');
  await expect(page.locator('[data-id="media-test"] .w-media')).toBeVisible();
  await page.evaluate(() => {
    window.onAppPause(true); // the demo's own state would replace the media
    window.__seeks = [];
    const original = window.fetch;
    window.fetch = (url, opts = {}) => {
      if (String(url).includes('/media/seek')) {
        window.__seeks.push(String(url));
        return Promise.resolve(new Response('{"ok":true}', { headers: { 'Content-Type': 'application/json' } }));
      }
      return original(url, opts);
    };
  });
});

const apply = (page, media) => page.evaluate(async (m) => {
  const main = await import('/panel/main.js');
  main.applyState({ ts: 9e12 + (window.__n = (window.__n || 0) + 1), evSeq: 0, media: m });
}, media);
const seeks = (page) => page.evaluate(() => window.__seeks.map((u) => Number(new URL(u, location.href).searchParams.get('ms'))));
const skip = (page, label) => page.locator('[data-id="media-test"] .m-skip', { hasText: label });

test('the four skip buttons seek relative to the current position', async ({ page }) => {
  await apply(page, track(30000, { playing: false }));   // paused: the position cannot drift between steps
  await expect(skip(page, '+10s')).toBeVisible();
  await skip(page, '+10s').click();
  await expect.poll(() => seeks(page)).toHaveLength(1);
  expect((await seeks(page))[0]).toBe(40000);
  await skip(page, '−30s').click();
  await expect.poll(() => seeks(page)).toHaveLength(2);
  expect((await seeks(page))[1]).toBe(10000);
});

test('a skip cancels a pending arrow-key seek instead of stacking on it', async ({ page }) => {
  await apply(page, track(30000, { playing: false }));   // paused: the position cannot drift between steps
  // ArrowRight and the skip click in one JS task: the 350 ms seek timer cannot fire between them,
  // however long the runner pauses between Playwright commands
  await page.evaluate(() => {
    const root = document.querySelector('[data-id="media-test"]');
    const bar = root.querySelector('.bar');
    bar.focus();
    bar.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));   // queues a seek to 35s
    [...root.querySelectorAll('.m-skip')].find((b) => b.textContent === '+30s').click();
  });
  await page.waitForTimeout(600);
  expect(await seeks(page)).toEqual([60000]);   // only the skip lands, exactly once
});

test('a skip before the start clamps to zero, and unseekable tracks disable the buttons', async ({ page }) => {
  await apply(page, track(5000));
  await skip(page, '−30s').click();
  await expect.poll(() => seeks(page)).toEqual([0]);
  await apply(page, track(5000, { canSeek: false, playing: false }));
  await expect(skip(page, '+30s')).toBeDisabled();
  await expect(skip(page, '−10s')).toBeDisabled();
});
