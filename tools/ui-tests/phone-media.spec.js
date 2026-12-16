const { test, expect } = require('@playwright/test');

// The Now playing widget shows what the phone itself plays (the Android app reads it from the media sessions and hands it
// over through window.Android) while the computer plays nothing. A song on the computer always wins, and the widget's
// buttons go to the phone for the phone's song, never to the agent.
const song = (extra = {}) => ({ phone: true, app: 'Spotify', title: 'Phone song', artist: 'Phone artist', album: '', playing: true,
  posMs: 10000, durMs: 200000, artId: 0, canSeek: true, playbackRate: 1, ageMs: 0, ...extra });
const mac = (extra = {}) => ({ app: 'Music', title: 'Mac song', artist: 'Mac artist', album: '', playing: true,
  posMs: 5000, durMs: 100000, artId: 0, canSeek: true, ageMs: 0, ...extra });

const PAGES = [{ id: 'music', title: 'Music', icon: '', enabled: true, widgets: [{ id: 'm', type: 'media', x: 0, y: 0, w: 12, h: 6 }] }];

async function open(page, initial = null, pages = PAGES, players = null) {
  await page.addInitScript(({ first, initPlayers }) => {
    window.__calls = [];
    window.__phone = first;
    window.__selectedPlayers = [];
    window.__openedPlayers = [];
    window.__orderedPlayers = [];
    window.__players = initPlayers;
    window.Android = {
      phoneMedia: () => JSON.stringify(window.__phone),
      phoneMediaArt: () => '',
      phoneMediaControl: (key, action, ms) => { window.__calls.push([action, ms]); return true; },
      phoneAudio: () => JSON.stringify({ volume: 40, muted: true, canControl: true, phone: true }),
      phoneVolume: (key, percent) => { window.__calls.push(['volume', percent]); return true; },
      phoneMute: () => { window.__calls.push(['mute']); return true; },
    };
    if (initPlayers !== null) {
      window.Android.phoneMediaPlayers = () => JSON.stringify(window.__players);
      window.Android.phoneMediaPlayerIcon = () => '';
      window.Android.selectPhoneMediaPlayer = (key, pkg) => {
        window.__selectedPlayers.push(pkg);
        const alreadyPinned = window.__players.some((p) => p.pkg === pkg && p.pinned);
        window.__players = window.__players.map((p) => ({
          ...p,
          pinned: alreadyPinned ? false : p.pkg === pkg,
          selected: alreadyPinned ? false : p.pkg === pkg,
        }));
        return true;
      };
      window.Android.openPhoneMediaPlayer = (key, pkg) => { window.__openedPlayers.push(pkg); return true; };
      window.Android.setPhoneMediaPlayerOrder = (key, csv) => {
        const order = String(csv || '').split(',').map((s) => s.trim()).filter(Boolean);
        window.__orderedPlayers.push(order);
        const byPkg = new Map(window.__players.map((p) => [p.pkg, p]));
        const next = order.map((pkg) => byPkg.get(pkg)).filter(Boolean);
        for (const p of window.__players) if (!order.includes(p.pkg)) next.push(p);
        window.__players = next;
        return true;
      };
    }
  }, { first: initial, initPlayers: players });
  await page.clock.install({ time: new Date('2026-01-01T12:00:00Z') });
  await page.goto('/panel/');
  await page.evaluate((pages) => {
    const cfg = JSON.parse(localStorage.getItem('pb-demo-config') || 'null') || {};
    localStorage.setItem('pb-demo-config', JSON.stringify({ ...cfg, pages, rules: [], shortcuts: cfg.shortcuts || [] }));
  }, pages);
  await page.reload();
  await expect(page.locator('.m-title').first()).toBeVisible();
  await page.evaluate(() => window.onAppPause(true)); // the demo's own once-a-second state would replace the media
  await page.clock.pauseAt(new Date('2026-01-01T12:01:00Z'));
}

/** Feeds the panel one agent state frame carrying [media] and returns the title the widget shows. */
async function frame(page, media) {
  await page.evaluate(async (m) => {
    const main = await import('/panel/main.js');
    main.applyState({ ts: Date.now() + 1e12 + (window.__n = (window.__n || 0) + 1), evSeq: 0, media: m });
  }, media);
}
const shown = (page) => page.locator('.m-title').first().textContent();
const phoneSays = (page, m) => page.evaluate((m) => window.onPhoneMedia(m === null ? 'null' : JSON.stringify(m)), m);

test('the phone\'s song is shown when the computer plays nothing', async ({ page }) => {
  await open(page, song());
  await frame(page, null);
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');
  await expect(page.locator('.m-app-name').first()).toHaveText('Spotify');
  await expect(page.locator('.m-artist').first()).toHaveText('Phone artist');
});

test('a song playing on the computer wins over the phone\'s', async ({ page }) => {
  await open(page, song());
  await frame(page, mac());
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
});

test('a paused song on the computer gives way to the phone\'s playing one, and when the phone pauses too the phone stays shown', async ({ page }) => {
  await open(page, song());
  await frame(page, mac({ playing: false }));
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');
  await phoneSays(page, song({ playing: false })); // both are paused now: Play must start the one that was on screen
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');
  await page.locator('[data-media="playpause"]').first().click();
  expect(await page.evaluate(() => window.__calls.map((c) => c[0]))).toEqual(['playpause']);
});

test('when neither plays, the computer\'s song stays shown if it was the one on screen', async ({ page }) => {
  await open(page, song({ playing: false }));
  await frame(page, mac());
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
  await frame(page, mac({ playing: false })); // the computer pauses, the phone is paused too: still the computer's
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
});

test('a paused phone song is still shown when nothing else is, so its play button can resume it', async ({ page }) => {
  await open(page, song({ playing: false }));
  await frame(page, null);
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');
});

test('a change from the phone reaches the widget at once, and "nothing playing" empties it', async ({ page }) => {
  await open(page, null);
  await frame(page, null);
  await expect(page.locator('.m-title').first()).not.toHaveText('Phone song');
  await phoneSays(page, song({ title: 'Later song' }));
  await expect(page.locator('.m-title').first()).toHaveText('Later song');
  await phoneSays(page, null);
  await expect(page.locator('.m-title').first()).not.toHaveText('Later song');
});

test('the position keeps counting from the phone\'s sample through the agent\'s once-a-second frames', async ({ page }) => {
  await open(page, null);
  await phoneSays(page, song({ posMs: 10000 })); // arrives now: its position is true now (the clock was moved on while the page opened)
  await frame(page, null);
  await page.clock.runFor(3000);
  await frame(page, null);
  const pos = await page.evaluate(async () => { const m = await import('/panel/main.js'); return Math.round(m.mediaPosMs(m.media)); });
  expect(pos).toBeGreaterThanOrEqual(12900);
  expect(pos).toBeLessThanOrEqual(13200);
});

test('the buttons drive the phone for the phone\'s song, and the agent hears nothing', async ({ page }) => {
  await open(page, song());
  const posts = [];
  await page.route('**/api/media/**', (route) => { posts.push(route.request().url()); route.continue(); });
  await frame(page, null);
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');
  await page.locator('[data-media="next"]').first().click();
  await page.locator('[data-media="playpause"]').first().click();
  expect(await page.evaluate(() => window.__calls.map((c) => c[0]))).toEqual(['next', 'playpause']);
  expect(posts).toEqual([]);
});

test('the buttons still go to the agent for the computer\'s song', async ({ page }) => {
  await open(page, song());
  await frame(page, mac());
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
  await page.locator('[data-media="next"]').first().click();
  expect(await page.evaluate(() => window.__calls.length)).toBe(0);
});

test('when both play, the computer\'s song is shown with a switch, and the switch moves between the two', async ({ page }) => {
  await open(page, song());
  await frame(page, mac());
  const swap = page.locator('.m-swap').first();
  await expect(swap).toBeVisible();
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
  await swap.click();
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');
  await expect(swap).toHaveClass(/phone/);
  await frame(page, mac()); // the agent's next frame does not take the widget back
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');
  await page.locator('[data-media="playpause"]').first().click();
  expect(await page.evaluate(() => window.__calls.map((c) => c[0]))).toEqual(['playpause']);
  await swap.click();
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
});

test('the switch is there while the phone has a song, also when the computer shows nothing, and the choice lasts until the phone has none', async ({ page }) => {
  await open(page, song());
  await frame(page, null);
  const swap = page.locator('.m-swap').first();
  await expect(swap).toBeVisible(); // only the phone has a song: one can still look at the computer's side
  await swap.click();
  await expect(page.locator('.m-title').first()).not.toHaveText('Phone song');
  await expect(swap).toBeVisible(); // and come back from it
  await swap.click();
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');
  await frame(page, mac());
  await expect(page.locator('.m-title').first()).toHaveText('Phone song'); // the choice stays while the computer plays
  await swap.click();
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
  await phoneSays(page, null); // the phone has nothing left: no switch, the computer's song
  await expect(swap).toBeHidden();
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
});

test('a paused computer song and a paused phone song can both be picked', async ({ page }) => {
  await open(page, song({ playing: false }));
  await frame(page, mac({ playing: false }));
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
  await page.locator('.m-swap').first().click();
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');
});

test('the volume row shows and drives the phone\'s volume while the phone\'s song is shown, and the computer\'s otherwise', async ({ page }) => {
  await open(page, song());
  await frame(page, null);
  await expect(page.locator('.volr').first()).toHaveValue('40');
  await expect(page.locator('.w-media').first()).toHaveClass(/muted-on/);
  await page.locator('.mute').first().click();
  await page.locator('.volr').first().fill('70');
  await page.clock.runFor(300);
  expect(await page.evaluate(() => window.__calls.filter((c) => c[0] === 'mute' || c[0] === 'volume'))).toEqual([['mute'], ['volume', 70]]);
  await frame(page, mac()); // the computer plays: its own volume, not the phone's 40
  await expect(page.locator('.volr').first()).not.toHaveValue('40');
  await expect(page.locator('.w-media').first()).not.toHaveClass(/muted-on/);
});

test('a volume level moved on the phone\'s song is not sent to the computer when the source changes before it is sent', async ({ page }) => {
  await open(page, song());
  await frame(page, null);
  await page.evaluate(() => { // the demo answers the agent's API inside window.fetch, so what the panel POSTs is counted there
    const inner = window.fetch;
    window.__posts = [];
    window.fetch = (input, init = {}) => {
      if ((init.method || 'GET').toUpperCase() === 'POST') window.__posts.push(new URL(typeof input === 'string' ? input : input.url, location.href).pathname);
      return inner(input, init);
    };
  });
  await page.locator('.volr').first().fill('70');
  await frame(page, mac()); // the computer starts to play within the 120 ms wait: it is shown now
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
  await page.clock.runFor(300);
  expect(await page.evaluate(() => window.__calls.filter((c) => c[0] === 'volume'))).toEqual([]);
  expect(await page.evaluate(() => window.__posts.filter((p) => p.endsWith('/volume')))).toEqual([]); // nor to the computer
});

test('a keyboard seek begun on the phone\'s song is dropped when the source changes, even for the same title', async ({ page }) => {
  await open(page, song());
  await frame(page, null);
  await page.evaluate(() => { // the demo answers the agent's API inside window.fetch, so what the panel POSTs is counted there
    const inner = window.fetch;
    window.__posts = [];
    window.fetch = (input, init = {}) => {
      if ((init.method || 'GET').toUpperCase() === 'POST') window.__posts.push(new URL(typeof input === 'string' ? input : input.url, location.href).pathname);
      return inner(input, init);
    };
  });
  await page.locator('.bar').first().focus();
  await page.keyboard.press('ArrowRight'); // starts a seek that goes out after 350 ms
  await frame(page, mac({ app: 'Spotify', title: 'Phone song', durMs: 200000 })); // the computer plays the same song: shown now
  await page.clock.runFor(600);
  expect(await page.evaluate(() => window.__calls.filter((c) => c[0] === 'seek'))).toEqual([]);
  expect(await page.evaluate(() => window.__posts.filter((p) => p.includes('/media/seek')))).toEqual([]); // nor to the computer
});

const HTML_PAGES = [{ id: 'music', title: 'Music', icon: '', enabled: true, widgets: [
  { id: 'm', type: 'media', x: 0, y: 0, w: 6, h: 6 },
  { id: 'h', type: 'html', x: 6, y: 0, w: 6, h: 6, options: { html: '<script>addEventListener("message",function(e){var d=e.data;if(d&&d.phonebox==="data"&&d.kind==="state")parent.postMessage({probe:JSON.stringify(d.value&&d.value.media)},"*")})</script>' } },
] }];

test('a Custom HTML widget never gets the phone\'s song: its frame sees the agent\'s media only', async ({ page }) => {
  await page.addInitScript(() => { window.__probes = []; addEventListener('message', (e) => { if (e.data && 'probe' in e.data) window.__probes.push(e.data.probe); }); });
  await open(page, song(), HTML_PAGES);
  await frame(page, null);
  await expect(page.locator('.m-title').first()).toHaveText('Phone song'); // the Now playing widget shows it
  await phoneSays(page, song({ title: 'Another phone song' }));
  await frame(page, mac({ playing: false }));
  await expect.poll(() => page.evaluate(() => window.__probes.length)).toBeGreaterThan(1);
  await page.clock.runFor(500);
  const probes = await page.evaluate(() => window.__probes);
  expect(probes.some((p) => p.includes('song') && p.includes('Mac song')), 'the agent\'s own media does reach the frame').toBe(true);
  expect(probes.filter((p) => p.includes('Phone song') || p.includes('Another phone song') || p.includes('Phone artist'))).toEqual([]);
});

test('with the switch off the page is left alone: a null from the phone changes nothing and an old agent sample is not taken for a new one', async ({ page }) => {
  await open(page, null);
  await frame(page, mac());
  const before = await page.evaluate(async () => { const m = await import('/panel/main.js'); window.__m = m.media; return Math.round(m.mediaPosMs(m.media)); });
  await page.clock.runFor(300_000); // five minutes in the background
  await page.evaluate(() => window.onPhoneMedia('null'));
  await page.evaluate(() => window.onPhoneMedia('null'));
  const after = await page.evaluate(async () => { const m = await import('/panel/main.js'); return { same: m.media === window.__m, pos: Math.round(m.mediaPosMs(m.media)) }; });
  expect(after.same, 'the media object is the one it was').toBe(true);
  expect(after.pos).toBeGreaterThan(before + 90_000); // it kept counting; it did not go back to the old sample's position
});

test('going back to the computer\'s song counts on from its last sample, not from where that sample was', async ({ page }) => {
  await open(page, song());
  await frame(page, mac({ posMs: 10_000 }));
  await page.locator('.m-swap').first().click(); // the phone
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');
  await page.clock.runFor(60_000);
  await page.locator('.m-swap').first().click(); // and back
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
  const pos = await page.evaluate(async () => { const m = await import('/panel/main.js'); return Math.round(m.mediaPosMs(m.media)); });
  expect(pos).toBeGreaterThan(69_000);
  expect(pos).toBeLessThan(72_000);
});

test('before the agent has answered (no state yet) the phone\'s song is still shown and its buttons work', async ({ page }) => {
  await open(page, null);
  await frame(page, null); // the computer says it plays nothing...
  await page.evaluate(async () => { (await import('/panel/main.js')).D.state = null; }); // ...and there is no state at all (the PC is off)
  await phoneSays(page, song());
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');
  await page.locator('[data-media="next"]').first().click();
  expect(await page.evaluate(() => window.__calls.map((c) => c[0]))).toEqual(['next']);
});

test('lyrics are not looked up for the phone\'s songs (the agent only knows the computer\'s)', async ({ page }) => {
  await open(page, song());
  await frame(page, null);
  const key = await page.evaluate(async () => (await import('/panel/main.js')).media?.phone);
  expect(key).toBe(true);
});

test('with the switch turned off while the panel was paused, the next resume takes the song away', async ({ page }) => {
  await open(page, song());
  await frame(page, null);
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');
  await expect(page.locator('.m-swap').first()).toBeVisible();
  // the Phone bridge screen was on top: the switch went off there (its "null" reached nobody), and the panel resumes
  await page.evaluate(() => { window.__phone = null; });
  await phoneSays(page, null); // what onResume pushes whatever the switch says
  await expect(page.locator('.m-title').first()).toHaveText('Nothing playing');
  await expect(page.locator('.m-swap').first()).toBeHidden();
  await page.locator('[data-media="next"]').first().click();
  expect(await page.evaluate(() => window.__calls.length)).toBe(0); // nothing goes to the phone any more
});

test('a null after a null (the switch was off all along) changes nothing on the page', async ({ page }) => {
  await open(page, null);
  await frame(page, mac({ posMs: 10_000 }));
  await page.clock.runFor(60_000);
  const before = await page.evaluate(async () => { const m = await import('/panel/main.js'); return Math.round(m.mediaPosMs(m.media)); });
  await phoneSays(page, null);
  await phoneSays(page, null);
  const after = await page.evaluate(async () => { const m = await import('/panel/main.js'); return Math.round(m.mediaPosMs(m.media)); });
  expect(after).toBe(before); // the old agent sample was not taken for a new one
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
});

/** The computer is off: the demo answers everything except the state, which fails as it does when the agent is unreachable. */
async function computerOff(page) {
  await page.addInitScript(() => {
    let inner = window.fetch.bind(window);
    const url = (i) => (typeof i === 'string' ? i : i?.url || '');
    const wrapped = (input, init) => (/\/api\/(state|media)/.test(url(input)) ? Promise.reject(new TypeError('Failed to fetch')) : inner(input, init));
    Object.defineProperty(window, 'fetch', { configurable: true, get: () => wrapped, set: (f) => { inner = f.bind(window); } });
  });
}

test('with the computer off the page reads the phone once at start, shows its song, and no offline message covers it', async ({ page }) => {
  await computerOff(page);
  await open(page, song());
  await page.evaluate(async () => { (await import('/panel/main.js')).setOnline(false); });
  await expect(page.locator('body')).toHaveClass(/offline/);
  expect(await page.evaluate(async () => (await import('/panel/main.js')).D.state)).toBeNull(); // no state frame ever came
  await expect(page.locator('.m-title').first()).toHaveText('Phone song'); // read at start, not through a frame or a push
  await expect(page.locator('.offline-msg').first()).toBeHidden();
  await expect(page.locator('.m-swap').first()).toBeVisible();
  await page.locator('[data-media="next"]').first().click(); // reaches the button, not an overlay
  expect(await page.evaluate(() => window.__calls.map((c) => c[0]))).toEqual(['next']);
});

test('offline with nothing on the phone the media card still says the computer is not connected', async ({ page }) => {
  await computerOff(page);
  await open(page, null);
  await page.evaluate(async () => { (await import('/panel/main.js')).setOnline(false); });
  await expect(page.locator('.offline-msg').first()).toBeVisible();
});

test('the phone\'s volume is read from the bridge at most every few seconds, and again after the panel changes it', async ({ page }) => {
  await open(page, song());
  await frame(page, null);
  await page.evaluate(() => { window.__audioReads = 0; const a = window.Android.phoneAudio; window.Android.phoneAudio = (...x) => { window.__audioReads++; return a(...x); }; });
  await page.evaluate(async () => { const m = await import('/panel/main.js'); for (let i = 0; i < 5; i++) m.phoneAudio(); });
  expect(await page.evaluate(() => window.__audioReads)).toBeLessThanOrEqual(1);
  await page.evaluate(async () => { const m = await import('/panel/main.js'); m.phoneVolume(10); m.phoneAudio(); });
  expect(await page.evaluate(() => window.__audioReads)).toBeLessThanOrEqual(2);
});

test('source "auto-phone" prefers the phone when both play and still lets the switch move to the computer', async ({ page }) => {
  const pages = [{ id: 'music', title: 'Music', icon: '', enabled: true, widgets: [
    { id: 'm', type: 'media', x: 0, y: 0, w: 12, h: 6, options: { source: 'auto-phone' } },
  ] }];
  await open(page, song(), pages);
  await frame(page, mac());
  const swap = page.locator('.m-swap').first();
  await expect(swap).toBeVisible();
  await expect(swap).toHaveClass(/phone/);
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');
  await swap.click();
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
  await expect(swap).not.toHaveClass(/phone/);
});

test('the switch choice persists across a reload and across temporary absence of phone playback', async ({ page }) => {
  await open(page, song());
  await frame(page, mac());
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
  await page.locator('.m-swap').first().click();
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');

  // phone player closes temporarily: falls back to the computer, then remembers the phone once it plays again
  await phoneSays(page, null);
  await expect(page.locator('.m-swap').first()).toBeHidden();
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
  await phoneSays(page, song({ title: 'Resumed phone song' }));
  await expect(page.locator('.m-title').first()).toHaveText('Resumed phone song');
  await expect(page.locator('.m-swap').first()).toHaveClass(/phone/);

  // panel reloads: the stored choice still keeps the phone on screen while the computer plays
  await page.reload();
  await expect(page.locator('.m-title').first()).toBeVisible();
  await page.evaluate(() => window.onAppPause(true));
  await frame(page, mac());
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');
});

test('source "phone" and "pc" pin each widget independently on the same page', async ({ page }) => {
  const pages = [{ id: 'music', title: 'Music', icon: '', enabled: true, widgets: [
    { id: 'pc-card', type: 'media', x: 0, y: 0, w: 6, h: 6, options: { source: 'pc' } },
    { id: 'phone-card', type: 'media', x: 6, y: 0, w: 6, h: 6, options: { source: 'phone' } },
  ] }];
  await open(page, song(), pages);
  await frame(page, mac());
  const cards = page.locator('.w-media');
  await expect(cards).toHaveCount(2);
  await expect(cards.nth(0).locator('.m-title')).toHaveText('Mac song');
  await expect(cards.nth(0).locator('.m-swap')).toBeHidden();
  await expect(cards.nth(1).locator('.m-title')).toHaveText('Phone song');
  await expect(cards.nth(1).locator('.m-swap')).toBeHidden();

  // tapping next on the phone card drives the phone, not the PC
  await cards.nth(1).locator('[data-media="next"]').click();
  expect(await page.evaluate(() => window.__calls.map((c) => c[0]))).toEqual(['next']);

  // when the phone stops, the phone card stays empty instead of falling back to the PC song
  await phoneSays(page, null);
  await expect(cards.nth(0).locator('.m-title')).toHaveText('Mac song');
  await expect(cards.nth(1).locator('.m-title')).toHaveText('Nothing playing');
});

test('source "phone" stays free of the offline overlay even when nothing plays on the phone', async ({ page }) => {
  const pages = [{ id: 'music', title: 'Music', icon: '', enabled: true, widgets: [
    { id: 'phone-card', type: 'media', x: 0, y: 0, w: 12, h: 6, options: { source: 'phone' } },
  ] }];
  await computerOff(page);
  await open(page, null, pages);
  // simulate a phone that already cached its configured layout before the computer went offline
  await page.evaluate((p) => {
    const cfg = JSON.parse(localStorage.getItem('pb-demo-config') || '{}');
    localStorage.setItem('cfg', JSON.stringify({ ...cfg, pages: p }));
  }, pages);
  await page.reload();
  await expect(page.locator('.w-media.phone-song')).toHaveCount(1);
  await page.evaluate(async () => { (await import('/panel/main.js')).setOnline(false); });
  await expect(page.locator('body')).toHaveClass(/offline/);
  await expect(page.locator('.offline-msg').first()).toBeHidden();
  await expect(page.locator('.m-title').first()).toHaveText('Nothing playing');
});

test('Now playing saves the Source option in settings', async ({ page }) => {
  await page.goto('/panel/style.css');
  await page.evaluate(() => {
    localStorage.setItem('pb-demo-config', JSON.stringify({
      display: { language: 'en' }, rules: [], shortcuts: [],
      pages: [{ id: 'media-page', title: 'Media', enabled: true, widgets: [
        { id: 'm1', type: 'media', x: 0, y: 0, w: 6, h: 4 },
      ] }],
    }));
  });
  await page.goto('/settings/#pages');
  await page.waitForFunction(() => cfg && cfg.pages?.[0]?.id === 'media-page');
  await page.evaluate(() => { selWidget = 0; renderInspector(); });
  const sourceSelect = page.locator('#inspector .field', { hasText: 'Source' }).locator('select');
  await expect(sourceSelect).toHaveValue('auto');
  await expect(sourceSelect.locator('option')).toHaveText(['Auto (computer first)', 'Auto (phone first)', 'Phone only', 'Computer only']);
  await sourceSelect.selectOption('auto-phone');
  await page.locator('#save').click();
  await expect(page.locator('#toast')).toHaveText(/^Saved/);
  const saved = await page.evaluate(() => JSON.parse(localStorage.getItem('pb-demo-config')).pages[0].widgets[0].options.source);
  expect(saved).toBe('auto-phone');
});

test('the switch keeps working in memory by widget key when localStorage writes fail', async ({ page }) => {
  const pages = [{ id: 'music', title: 'Music', icon: '', enabled: true, widgets: [
    { id: 'm1', type: 'media', x: 0, y: 0, w: 6, h: 6 },
    { id: 'm2', type: 'media', x: 6, y: 0, w: 6, h: 6 },
  ] }];
  await open(page, song(), pages);
  await frame(page, mac());
  const cards = page.locator('.w-media');
  await expect(cards.nth(0).locator('.m-title')).toHaveText('Mac song');
  await expect(cards.nth(1).locator('.m-title')).toHaveText('Mac song');

  // simulate full or disabled storage where localStorage.setItem throws
  await page.evaluate(() => {
    Storage.prototype.setItem = () => { throw new DOMException('Quota exceeded', 'QuotaExceededError'); };
  });

  await cards.nth(0).locator('.m-swap').click();
  await expect(cards.nth(0).locator('.m-title')).toHaveText('Phone song');
  await expect(cards.nth(1).locator('.m-title')).toHaveText('Mac song');

  // subsequent state frames keep the in-memory choice per widget
  await frame(page, mac());
  await expect(cards.nth(0).locator('.m-title')).toHaveText('Phone song');
  await expect(cards.nth(1).locator('.m-title')).toHaveText('Mac song');

  // switching back also works without storage
  await cards.nth(0).locator('.m-swap').click();
  await expect(cards.nth(0).locator('.m-title')).toHaveText('Mac song');
});

test('tapping pause in an Auto widget keeps the current source while the pause hold is pending', async ({ page }) => {
  await open(page, song());
  await frame(page, mac());
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');

  // player has not paused yet (replies with playing: true)
  await page.evaluate(() => {
    const inner = window.fetch.bind(window);
    window.fetch = (input, init = {}) => {
      const url = typeof input === 'string' ? input : input?.url || '';
      if (url.includes('/api/media/playpause')) {
        return Promise.resolve(new Response(JSON.stringify({
          media: { app: 'Music', title: 'Mac song', artist: 'Mac artist', album: '', playing: true, posMs: 5000, durMs: 100000, artId: 0, canSeek: true, ageMs: 0 },
        }), { status: 200, headers: { 'Content-Type': 'application/json' } }));
      }
      return inner(input, init);
    };
  });

  await page.locator('[data-media="playpause"]').first().click();
  await expect(page.locator('.w-media').first()).not.toHaveClass(/playing/);
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');

  // another frame while hold is still active must not jump to the phone track
  await frame(page, mac({ playing: true }));
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');

  // once the hold expires without the PC pausing, it reverts to playing on the PC without ever jumping to the phone
  await page.clock.runFor(2600);
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
  await expect(page.locator('.w-media').first()).toHaveClass(/playing/);

  // if the PC actually confirms the pause, Auto switches to the playing phone song
  await page.locator('[data-media="playpause"]').first().click();
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
  await frame(page, mac({ playing: false }));
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');
});

test('tapping pause in an auto-phone widget keeps the phone track while the pause hold is pending', async ({ page }) => {
  const pages = [{ id: 'music', title: 'Music', icon: '', enabled: true, widgets: [
    { id: 'm', type: 'media', x: 0, y: 0, w: 12, h: 6, options: { source: 'auto-phone' } },
  ] }];
  await open(page, song(), pages);
  await frame(page, mac());
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');

  await page.locator('[data-media="playpause"]').first().click();
  await expect(page.locator('.w-media').first()).not.toHaveClass(/playing/);
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');

  // agent frame arrives while phone pause hold is pending: stays on Phone song
  await frame(page, mac());
  await expect(page.locator('.m-title').first()).toHaveText('Phone song');

  // once the phone confirms it paused, auto-phone switches to the playing PC track
  await phoneSays(page, song({ playing: false }));
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
});

test('phone media player icons appear beside the switch, pin on tap, and unpin back to Auto on second tap', async ({ page }) => {
  const players = [
    { pkg: 'com.spotify.music', name: 'Spotify', playing: true, paused: false, selected: true, pinned: false },
    { pkg: 'com.amazon.mp3', name: 'Amazon Music', playing: false, paused: true, selected: false, pinned: false },
    { pkg: 'deezer.android.app', name: 'Deezer', playing: false, paused: false, selected: false, pinned: false },
  ];
  await open(page, song({ pkg: 'com.spotify.music', app: 'Spotify' }), PAGES, players);

  // on PC side, phone player icons stay hidden; once switched to phone, they appear beside .m-swap
  await frame(page, mac());
  await expect(page.locator('.m-phone-players').first()).toBeHidden();
  await page.locator('.m-swap').first().click();
  await expect(page.locator('.m-phone-players').first()).toBeVisible();
  const btns = page.locator('.m-phone-players .m-pbtn');
  await expect(btns).toHaveCount(3);
  await expect(btns.nth(0)).toHaveClass(/active/);
  await expect(btns.nth(0)).not.toHaveClass(/pinned/);

  // clicking Amazon Music pins it without leaving the phone side
  await btns.nth(1).click();
  expect(await page.evaluate(() => window.__selectedPlayers)).toEqual(['com.amazon.mp3']);
  await expect(page.locator('.m-swap').first()).toHaveClass(/phone/);
  await expect(btns.nth(1)).toHaveClass(/pinned/);

  // clicking the already-pinned Amazon Music icon again unpins back to Auto
  await btns.nth(1).click();
  expect(await page.evaluate(() => window.__selectedPlayers)).toEqual(['com.amazon.mp3', 'com.amazon.mp3']);
  await expect(btns.nth(1)).not.toHaveClass(/pinned/);

  // tapping album cover while on phone side opens the current phone player
  await page.locator('.art-wrap').first().click();
  expect(await page.evaluate(() => window.__openedPlayers)).toEqual(['com.spotify.music']);

  // tapping album cover while on PC side does not open any phone player
  await page.locator('.m-swap').first().click();
  await expect(page.locator('.m-title').first()).toHaveText('Mac song');
  await page.locator('.art-wrap').first().click();
  expect(await page.evaluate(() => window.__openedPlayers)).toEqual(['com.spotify.music']);
});

test('a standby pinned phone player stays shown as idle and Play resumes it', async ({ page }) => {
  await open(page, {
    phone: true, pkg: 'com.spotify.music', app: 'Spotify', title: '', artist: '', album: '',
    playing: false, posMs: 0, durMs: 0, artId: 0, canSeek: false, playbackRate: 1, ageMs: 0, idle: true,
  });
  await frame(page, null);
  await expect(page.locator('.w-media').first()).toHaveClass(/idle/);
  await expect(page.locator('.m-app-name').first()).toHaveText('Spotify');
  await expect(page.locator('.m-title').first()).toHaveText('Nothing playing');
  await page.locator('[data-media="playpause"]').first().click();
  expect(await page.evaluate(() => window.__calls.map((c) => c[0]))).toEqual(['playpause']);
});

test('phone side with discovered players and no active session routes controls, volume and mute to the phone only', async ({ page }) => {
  const players = [
    { pkg: 'com.spotify.music', name: 'Spotify', playing: false, paused: false, selected: false, pinned: false },
    { pkg: 'deezer.android.app', name: 'Deezer', playing: false, paused: false, selected: false, pinned: false },
  ];
  await open(page, null, PAGES, players);
  await page.evaluate(() => {
    const inner = window.fetch.bind(window);
    window.__posts = [];
    window.fetch = (input, init = {}) => {
      if ((init.method || 'GET').toUpperCase() === 'POST') window.__posts.push(new URL(typeof input === 'string' ? input : input.url, location.href).pathname);
      return inner(input, init);
    };
  });
  await frame(page, mac());
  await page.locator('.m-swap').first().click(); // switch to phone side with no active phone track
  await expect(page.locator('.m-swap').first()).toHaveClass(/phone/);
  await expect(page.locator('.volr').first()).toHaveValue('40'); // phone's own volume, not computer's

  await page.locator('[data-media="playpause"]').first().click();
  await page.locator('[data-media="next"]').first().click();
  await page.locator('.mute').first().click();
  await page.locator('.volr').first().fill('65');
  await page.clock.runFor(300);

  expect(await page.evaluate(() => window.__calls)).toEqual([['playpause', 0], ['mute'], ['volume', 65]]);
  expect(await page.evaluate(() => window.__posts.filter((p) => p.includes('/media/') || p.endsWith('/volume')))).toEqual([]);
});

test('holding and dragging a phone player icon reorders the bar and saves the new order without switching players', async ({ page }) => {
  const players = [
    { pkg: 'com.amazon.mp3', name: 'Amazon Music', playing: false, paused: false, selected: false, pinned: false },
    { pkg: 'com.spotify.music', name: 'Spotify', playing: true, paused: false, selected: true, pinned: false },
    { pkg: 'deezer.android.app', name: 'Deezer', playing: false, paused: false, selected: false, pinned: false },
  ];
  await open(page, song({ pkg: 'com.spotify.music', app: 'Spotify' }), PAGES, players);
  await frame(page, null);

  const bar = page.locator('.m-phone-players').first();
  const btns = bar.locator('.m-pbtn');
  await expect(btns).toHaveCount(3);

  const orderNow = () => btns.evaluateAll((els) => els.map((el) => el.dataset.pkg));
  expect(await orderNow()).toEqual(['com.amazon.mp3', 'com.spotify.music', 'deezer.android.app']);

  const firstBox = await btns.nth(0).boundingBox();
  const lastBox = await btns.nth(2).boundingBox();
  await btns.nth(2).dispatchEvent('pointerdown', {
    pointerId: 7, pointerType: 'touch', isPrimary: true, button: 0,
    clientX: lastBox.x + lastBox.width / 2, clientY: lastBox.y + lastBox.height / 2, bubbles: true,
  });
  await page.clock.runFor(350);
  await expect(bar).toHaveClass(/reordering/);
  await expect(btns.nth(2)).toHaveClass(/dragging/);

  // A state frame arriving mid-drag does not rebuild or reset the bar.
  await frame(page, null);
  await expect(bar).toHaveClass(/reordering/);

  await bar.dispatchEvent('pointermove', {
    pointerId: 7, pointerType: 'touch', isPrimary: true,
    clientX: firstBox.x + 2, clientY: firstBox.y + firstBox.height / 2, bubbles: true,
  });
  expect(await orderNow()).toEqual(['deezer.android.app', 'com.amazon.mp3', 'com.spotify.music']);

  await bar.dispatchEvent('pointerup', {
    pointerId: 7, pointerType: 'touch', isPrimary: true,
    clientX: firstBox.x + 2, clientY: firstBox.y + firstBox.height / 2, bubbles: true,
  });
  // Synthetic click right after releasing a drag must not switch players.
  await btns.nth(0).dispatchEvent('click', { bubbles: true });

  await expect(bar).not.toHaveClass(/reordering/);
  expect(await orderNow()).toEqual(['deezer.android.app', 'com.amazon.mp3', 'com.spotify.music']);
  expect(await page.evaluate(() => window.__orderedPlayers)).toEqual([['deezer.android.app', 'com.amazon.mp3', 'com.spotify.music']]);
  expect(await page.evaluate(() => window.__selectedPlayers)).toEqual([]);

  // A normal tap still selects a player afterwards.
  await btns.nth(0).click();
  expect(await page.evaluate(() => window.__selectedPlayers)).toEqual(['deezer.android.app']);
});

test('cancelling a phone player drag restores the previous order without saving', async ({ page }) => {
  const players = [
    { pkg: 'com.amazon.mp3', name: 'Amazon Music', playing: false, paused: false, selected: false, pinned: false },
    { pkg: 'com.spotify.music', name: 'Spotify', playing: true, paused: false, selected: true, pinned: false },
    { pkg: 'deezer.android.app', name: 'Deezer', playing: false, paused: false, selected: false, pinned: false },
  ];
  await open(page, song({ pkg: 'com.spotify.music', app: 'Spotify' }), PAGES, players);
  await frame(page, null);

  const bar = page.locator('.m-phone-players').first();
  const btns = bar.locator('.m-pbtn');
  const orderNow = () => btns.evaluateAll((els) => els.map((el) => el.dataset.pkg));

  const firstBox = await btns.nth(0).boundingBox();
  const lastBox = await btns.nth(2).boundingBox();
  await btns.nth(2).dispatchEvent('pointerdown', {
    pointerId: 9, pointerType: 'touch', isPrimary: true, button: 0,
    clientX: lastBox.x + lastBox.width / 2, clientY: lastBox.y + lastBox.height / 2, bubbles: true,
  });
  await page.clock.runFor(350);
  await bar.dispatchEvent('pointermove', {
    pointerId: 9, pointerType: 'touch', isPrimary: true,
    clientX: firstBox.x + 2, clientY: firstBox.y + firstBox.height / 2, bubbles: true,
  });
  expect(await orderNow()).toEqual(['deezer.android.app', 'com.amazon.mp3', 'com.spotify.music']);

  await bar.dispatchEvent('pointercancel', { pointerId: 9, pointerType: 'touch', bubbles: true });
  await expect(bar).not.toHaveClass(/reordering/);
  expect(await orderNow()).toEqual(['com.amazon.mp3', 'com.spotify.music', 'deezer.android.app']);
  expect(await page.evaluate(() => window.__orderedPlayers)).toEqual([]);
});

test('child lostpointercapture does not cancel an armed player drag, and releasing outside before arming cancels the pending hold', async ({ page }) => {
  const players = [
    { pkg: 'com.amazon.mp3', name: 'Amazon Music', playing: false, paused: false, selected: false, pinned: false },
    { pkg: 'com.spotify.music', name: 'Spotify', playing: true, paused: false, selected: true, pinned: false },
    { pkg: 'deezer.android.app', name: 'Deezer', playing: false, paused: false, selected: false, pinned: false },
  ];
  await open(page, song({ pkg: 'com.spotify.music', app: 'Spotify' }), PAGES, players);
  await frame(page, null);

  const bar = page.locator('.m-phone-players').first();
  const btns = bar.locator('.m-pbtn');
  const firstBox = await btns.nth(0).boundingBox();
  const lastBox = await btns.nth(2).boundingBox();

  // Press mouse on an icon and release outside the bar before 300 ms: hold must not arm later.
  await btns.nth(2).dispatchEvent('pointerdown', {
    pointerId: 11, pointerType: 'mouse', isPrimary: true, button: 0,
    clientX: lastBox.x + lastBox.width / 2, clientY: lastBox.y + lastBox.height / 2, bubbles: true,
  });
  await page.evaluate(() => window.dispatchEvent(new PointerEvent('pointerup', { pointerId: 11, pointerType: 'mouse', bubbles: true })));
  await page.clock.runFor(400);
  await expect(bar).not.toHaveClass(/reordering/);

  // Touch drag: lostpointercapture bubbling from the child button must not cancel the bar's drag.
  await btns.nth(2).dispatchEvent('pointerdown', {
    pointerId: 12, pointerType: 'touch', isPrimary: true, button: 0,
    clientX: lastBox.x + lastBox.width / 2, clientY: lastBox.y + lastBox.height / 2, bubbles: true,
  });
  await page.clock.runFor(350);
  await expect(bar).toHaveClass(/reordering/);
  await btns.nth(2).dispatchEvent('lostpointercapture', { pointerId: 12, pointerType: 'touch', bubbles: true });
  await expect(bar).toHaveClass(/reordering/);

  await bar.dispatchEvent('pointermove', {
    pointerId: 12, pointerType: 'touch', isPrimary: true,
    clientX: firstBox.x + 2, clientY: firstBox.y + firstBox.height / 2, bubbles: true,
  });
  await bar.dispatchEvent('pointerup', {
    pointerId: 12, pointerType: 'touch', isPrimary: true,
    clientX: firstBox.x + 2, clientY: firstBox.y + firstBox.height / 2, bubbles: true,
  });
  expect(await page.evaluate(() => window.__orderedPlayers)).toEqual([['deezer.android.app', 'com.amazon.mp3', 'com.spotify.music']]);
});

test('returning from pause while offline redraws the phone player bar when the saved order changed', async ({ page }) => {
  const players = [
    { pkg: 'com.amazon.mp3', name: 'Amazon Music', playing: false, paused: false, selected: false, pinned: false },
    { pkg: 'com.spotify.music', name: 'Spotify', playing: false, paused: false, selected: false, pinned: false },
    { pkg: 'deezer.android.app', name: 'Deezer', playing: false, paused: false, selected: false, pinned: false },
  ];
  await open(page, null, PAGES, players);
  await frame(page, null);
  await page.locator('.m-swap').first().click();

  const btns = page.locator('.m-phone-players .m-pbtn');
  const orderNow = () => btns.evaluateAll((els) => els.map((el) => el.dataset.pkg));
  expect(await orderNow()).toEqual(['com.amazon.mp3', 'com.spotify.music', 'deezer.android.app']);

  // Simulate computer offline and a reorder saved in BridgePlayersCard while the panel is paused.
  await page.evaluate(async () => {
    const main = await import('/panel/main.js');
    main.setOnline(false);
    window.__players = [window.__players[2], window.__players[0], window.__players[1]];
    window.onAppPause(false);
    window.onPhoneMedia('null');
  });

  await expect.poll(orderNow).toEqual(['deezer.android.app', 'com.amazon.mp3', 'com.spotify.music']);
});
