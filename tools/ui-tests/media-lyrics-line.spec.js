const { test, expect } = require('@playwright/test');

// A media widget with its Synced lyrics option on shows the line being sung under the title, from the same
// agent LRCLIB lookup the Synced lyrics widget uses (asked for this widget, by name).
test.beforeEach(async ({ page }) => {
  await page.addInitScript(() => {
    const config = JSON.stringify({
      night: { enabled: false }, rules: [], shortcuts: [],
      pages: [{ id: 'media-test', title: 'Media', widgets: [{ id: 'media', type: 'media', x: 0, y: 0, w: 12, h: 6, options: { lyrics: true } }] }],
    });
    localStorage.setItem('cfg', config);
    localStorage.setItem('pb-demo-config', config);
  });
  await page.goto('/panel/');
  await expect(page.locator('[data-id="media-test"] .w-media')).toBeVisible();
  await page.evaluate(() => {
    window.onAppPause(true); // the demo's own state would replace the media
    window.__lyricAsks = [];
    const original = window.fetch;
    window.fetch = (url, opts = {}) => {
      if (String(url).includes('/lyrics?')) {
        window.__lyricAsks.push(String(url));
        return Promise.resolve(new Response(JSON.stringify({
          status: 'ok', synced: '[00:10.00] first line\n[00:20.00] second line\n[00:30.00] third line',
        }), { headers: { 'Content-Type': 'application/json' } }));
      }
      return original(url, opts);
    };
  });
});

const track = (posMs) => ({ app: 'Spotify', title: 'T', artist: 'A', album: '', playing: true, posMs, durMs: 200000, canSeek: true, ageMs: 0 });
const apply = (page, media) => page.evaluate(async (m) => {
  const main = await import('/panel/main.js');
  main.applyState({ ts: 9e12 + (window.__n = (window.__n || 0) + 1), evSeq: 0, media: m });
}, media);

test('the media widget shows the sung line and follows the position', async ({ page }) => {
  await apply(page, track(15000));
  const lyric = page.locator('[data-id="media-test"] .m-lyric');
  await expect(lyric).toHaveText('first line');
  await expect.poll(() => page.evaluate(() => window.__lyricAsks.map((u) => new URL(u, location.href).searchParams.get('widget')))).toContain('media-test/media');
  await apply(page, track(25000));
  await expect(lyric).toHaveText('second line');
});

test('a pending computer answer does not paint on a phone track', async ({ page }) => {
  await page.evaluate(() => {
    const inner = window.fetch;
    window.fetch = (input, init) => {
      if (String(input).includes('/lyrics?')) return new Promise((resolve) => { window.__resolveLyrics = resolve; });
      return inner(input, init);
    };
  });
  await apply(page, track(15000));   // starts a lyric request that stays pending
  await expect.poll(() => page.evaluate(() => typeof window.__resolveLyrics === 'function')).toBe(true);
  await apply(page, { phone: true, app: 'Phone', title: 'Phone song', artist: 'Someone', album: '', playing: true, posMs: 15000, durMs: 200000, canSeek: true, ageMs: 0 });
  await page.evaluate(() => window.__resolveLyrics(new Response(JSON.stringify({
    status: 'ok', synced: '[00:10.00] first line\n[00:20.00] second line',
  }), { headers: { 'Content-Type': 'application/json' } })));
  await page.waitForTimeout(600);
  await expect(page.locator('[data-id="media-test"] .m-lyric')).toBeHidden();
});
