const { test, expect } = require('@playwright/test');

// The Games widget (native since this spec): it draws only what the companion collector pushes
// (/api/push/game every second while playing, /api/push/gamestats for the play-time board) plus the
// computer's own hardware numbers from the agent state. The demo server stores pushed values like the agent.
async function show(page, options = {}) {
  await page.goto('/panel/style.css');
  await page.evaluate((options) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({
      night: { enabled: false }, rules: [], shortcuts: [],
      pages: [{ id: 'games-page', title: 'Games', widgets: [{ id: 'games', type: 'games', x: 0, y: 0, w: 12, h: 6, options }] }],
    }));
  }, options);
  await page.goto('/panel/');
  await expect(page.locator('[data-id="games-page"] .w-games')).toBeVisible();
}

const push = (page, key, data) => page.evaluate(async ([key, data]) => {
  await fetch('/api/push/' + key, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(data) });
}, [key, data]);

const playing = (over = {}) => ({
  on: true, t: Date.now(),
  g: { id: 730, n: 'Counter-Strike 2', exe: 'cs2', store: 'Steam', appid: 730, img: '', icon: '', start: Date.now() - 95000, steamMin: 1200 },
  front: true, fps: 144, ft: 6.9, low1: 120, low01: 100, avg: 140, max: 180, min: 90, api: 'DXGI',
  hist: Array.from({ length: 120 }, (_, i) => 130 + (i % 20)),
  cpu: 12, ram: 3.2, gpu: 55, sec: 95, today: 600,
  week: [{ n: 'Counter-Strike 2', sec: 3600 }], recent: [], background: [],
  ...over,
});

test('without the collector the widget says so instead of staying empty', async ({ page }) => {
  await show(page);
  await expect(page.locator('[data-id="games-page"] .gm-note')).toBeVisible();
});

test('a playing game shows its name, FPS, lows and session time', async ({ page }) => {
  await show(page);
  await push(page, 'game', playing());
  const w = page.locator('[data-id="games-page"] .w-games');
  await expect(w.locator('.gm-name')).toHaveText('Counter-Strike 2');
  await expect(w.locator('.gm-fps')).toHaveText('144');
  await expect(w.locator('.gm-fps')).toHaveClass(/good/);
  await expect(w.locator('.gm-kpi-value').first()).toHaveText('120');
  await expect(w.locator('.gm-timer')).toContainText('1:35');
  await expect(w.locator('.gm-chart canvas')).toBeVisible();
  // painted pixels, not just a sized canvas: a throwing gradient leaves the width set and the chart blank
  await expect.poll(() => w.locator('.gm-canvas').evaluate((cv) => {
    const ctx = cv.getContext('2d');
    if (!ctx || !cv.width) return 0;
    const data = ctx.getImageData(0, 0, cv.width, cv.height).data;
    let painted = 0;
    for (let i = 3; i < data.length; i += 4) if (data[i] > 0) painted++;
    return painted;
  })).toBeGreaterThan(100);
});

test('a narrow widget switches sections with tabs', async ({ page }) => {
  await page.goto('/panel/style.css');
  await page.evaluate(() => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({
      night: { enabled: false }, rules: [], shortcuts: [],
      pages: [{ id: 'games-page', title: 'Games', widgets: [{ id: 'games', type: 'games', x: 0, y: 0, w: 4, h: 6, options: {} }] }],
    }));
  });
  await page.goto('/panel/');
  await push(page, 'game', playing());
  const w = page.locator('[data-id="games-page"] .w-games');
  await expect(w.locator('.gm-name')).toBeVisible();
  await w.locator('.gm-tab', { hasText: 'Play time' }).click();
  await expect(w.locator('.gm-totals')).toBeVisible();
  await w.locator('.gm-tab', { hasText: 'PC' }).click();
  await expect(w.locator('.gm-sys')).toBeVisible();
});

test('the picker opens a background game, and the totals board lists sessions', async ({ page }) => {
  await page.setViewportSize({ width: 1600, height: 900 });
  await show(page);
  await push(page, 'game', playing({
    background: [{
      g: { id: 413150, n: 'Stardew Valley', exe: 'Stardew Valley', store: 'Steam', appid: 413150, img: '', icon: '', start: Date.now() - 60000, steamMin: null },
      live: { fps: 60, ft: 16.7, low1: 55, low01: 50, avg: 59, max: 61, api: 'DXGI', hist: [60, 60], cpu: 3, ram: 0.8, gpu: 8 },
    }],
  }));
  const w = page.locator('[data-id="games-page"] .w-games');
  await w.locator('.gm-game-chip', { hasText: 'Stardew Valley' }).click();
  await expect(w.locator('.gm-name')).toHaveText('Stardew Valley');
  await expect(w.locator('.gm-fps')).toHaveText('60');

  await push(page, 'gamestats', {
    week: {
      sec: 5400, since: Date.now() - 86400000,
      games: [{ n: 'Counter-Strike 2', sec: 3600, avg: 140, last: Date.now(), img: '', icon: '', ss: [[Date.now() - 3600000, 600, 139]], ssMore: 2 }],
      others: { count: 2, sec: 1800 },
    },
    total: { sec: 5400, since: null, games: [], others: { count: 0, sec: 0 } },
    cur: null,
  });
  await w.locator('.gm-trow', { hasText: 'Counter-Strike 2' }).click();
  await expect(w.locator('.gm-session-row')).toHaveCount(1);
  await expect(w.locator('.gm-sessions')).toContainText('10 min');
});

test('a pushed cover from an unknown host is never loaded, an approved one is', async ({ page }) => {
  await page.setViewportSize({ width: 1600, height: 900 });
  // the approved cover comes from a fixture, never the real Steam servers: the test must not depend on them
  const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8Xw8AAwMCAO+ip1sAAAAASUVORK5CYII=', 'base64');
  await page.route('https://shared.akamai.steamstatic.com/**', (route) => route.fulfill({ contentType: 'image/png', body: png }));
  const requested = [];
  page.on('request', (req) => requested.push(req.url()));
  await show(page, { covers: true });
  const w = page.locator('[data-id="games-page"] .w-games');
  await push(page, 'game', playing({
    g: { id: 730, n: 'Counter-Strike 2', exe: 'cs2', store: 'Steam', appid: 730, img: 'https://unrelated.example/730.jpg', icon: '', start: Date.now() - 95000, steamMin: null },
  }));
  await expect(w.locator('.gm-name')).toHaveText('Counter-Strike 2');
  await page.waitForTimeout(400);
  expect(requested.filter((u) => u.includes('unrelated.example'))).toEqual([]);
  await expect(w.locator('.gm-cover .gm-art')).toHaveCount(0);
  await push(page, 'game', playing({
    g: { id: 730, n: 'Counter-Strike 2', exe: 'cs2', store: 'Steam', appid: 730, img: 'https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/730/header.jpg', icon: '', start: Date.now() - 95000, steamMin: null },
  }));
  await expect(w.locator('.gm-cover .gm-art')).toHaveAttribute('src', 'https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/730/header.jpg');
  await expect(w.locator('.gm-cover')).toHaveClass(/has-art/);
  expect(requested.filter((u) => u.includes('shared.akamai.steamstatic.com'))).not.toHaveLength(0);
});

test('a non-Steam game shows the collector total and a tidy name', async ({ page }) => {
  await show(page);
  await push(page, 'game', playing({
    g: { id: '11111111-1111-1111-1111-111111111111', n: 'FortniteClient-Win64-Shipping', exe: 'FortniteClient-Win64-Shipping', store: 'Epic', appid: null, img: '', icon: '', start: Date.now() - 60000, steamMin: null },
  }));
  await push(page, 'gamestats', {
    week: { sec: 45000, since: null, games: [], others: { count: 0, sec: 0 } },
    total: { sec: 45000, since: null, games: [{ n: 'FortniteClient', sec: 45000, avg: 90, last: Date.now(), img: '', icon: '', ss: [], ssMore: 0 }], others: { count: 0, sec: 0 } },
    cur: null,
  });
  const w = page.locator('[data-id="games-page"] .w-games');
  await expect(w.locator('.gm-name')).toHaveText('FortniteClient');
  await expect(w.locator('.gm-id .gm-sub', { hasText: 'Total' })).toContainText('12 h');
});

test('idle shows the last session, and hardware/covers options hide their sections', async ({ page }) => {
  await show(page, { hardware: false, covers: false });
  const start = Date.now() - 1800000;
  await push(page, 'game', {
    on: false, t: Date.now(), err: '', today: 3600,
    week: [{ n: 'Stardew Valley', sec: 1800 }],
    recent: [{ n: 'Stardew Valley', start, sec: 1800, avg: 59, low1: 40, img: '', icon: '' }],
    last: { n: 'Stardew Valley', exe: 'Stardew Valley', appid: 413150, store: 'Steam', start, end: start + 1800000, sec: 1800, avg: 59, low1: 40, img: '' },
    lastIcon: '',
  });
  const w = page.locator('[data-id="games-page"] .w-games');
  await expect(w.locator('.gm-name')).toHaveText('Stardew Valley');
  await expect(w.locator('.gm-today')).toContainText('1 h');
  await expect(w.locator('.gm-sys')).toHaveCount(0);
  await expect(w.locator('.gm-cover')).toBeVisible();
});
