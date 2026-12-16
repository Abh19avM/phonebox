const { test, expect } = require('@playwright/test');

// #855: the agent streams PC audio only for a Listen to PC audio widget the phone shows, so the panel names the widget
// that asks (widget=<page>/<widget>); and Settings binds the listening switch per system: Linux has its own opt-in
// (controls.linuxListening), so an allowListening turned on for Windows is not taken as consent there.

test('the listen request names the widget as page/widget', async ({ page }) => {
  await page.goto('/panel/style.css');
  await page.evaluate(() => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, shortcuts: [],
      pages: [{ id: 'deck', title: 'Deck', widgets: [{ id: 'ears', type: 'pc-listen', x: 0, y: 0, w: 6, h: 4, options: {} }] }] }));
  });
  await page.goto('/panel/');
  await page.evaluate(() => {
    window.__listen = [];
    const inner = window.fetch;
    window.fetch = (input, init) => {
      const url = new URL(typeof input === 'string' ? input : input.url, location.href);
      if (url.pathname.endsWith('/api/controls/listen')) {
        window.__listen.push(url.search);
        return Promise.resolve(new Response('', { status: 403 }));
      }
      // the demo agent has listening off; the agent reports the switch for this system as allowListening
      if (url.pathname.endsWith('/api/controls/state')) return inner(input, init).then((r) => r.json()).then((d) =>
        new Response(JSON.stringify({ ...d, allowListening: true }), { headers: { 'Content-Type': 'application/json' } }));
      return inner(input, init);
    };
  });
  await page.getByRole('button', { name: 'Listen', exact: true }).click();
  await expect.poll(() => page.evaluate(() => window.__listen)).toEqual(['?widget=deck%2Fears']);
});

async function stubListen(page, { os = null } = {}) {
  await page.goto('/panel/');
  await page.evaluate((forcedOs) => {
    window.__listen = [];
    window.__listenReady = false;
    window.__forcedOs = forcedOs;
    const inner = window.fetch;
    window.fetch = (input, init) => {
      const url = new URL(typeof input === 'string' ? input : input.url, location.href);
      if (url.pathname.endsWith('/api/controls/listen')) {
        window.__listen.push({ search: url.search, signal: init?.signal || null });
        // a stream that stays open, like the agent's: the fetch resolves, the reads never end
        const body = new ReadableStream({ start() {}, cancel() {} });
        return Promise.resolve().then(() => {
          window.__listenReady = true;
          return new Response(body, { headers: { 'Content-Type': 'application/x-ndjson' } });
        });
      }
      if (url.pathname.endsWith('/api/controls/state')) return inner(input, init).then((r) => r.json()).then((d) =>
        new Response(JSON.stringify({ ...d, allowListening: true }), { headers: { 'Content-Type': 'application/json' } }));
      if (window.__forcedOs && url.pathname.endsWith('/api/state')) return inner(input, init).then((r) => r.json()).then((d) =>
        new Response(JSON.stringify({ ...d, os: window.__forcedOs }), { headers: { 'Content-Type': 'application/json' } }));
      return inner(input, init);
    };
  }, os);
}

test('in the settings preview iframe the Listen button stays disabled and starts nothing', async ({ page }) => {
  // the agent would allow listening here (state stubbed on): only the preview guard may keep it off
  await page.addInitScript(() => {
    window.__previewListen = 0;
    const inner = window.fetch;
    window.fetch = (input, init) => {
      const url = new URL(typeof input === 'string' ? input : input.url, location.href);
      if (url.pathname.endsWith('/api/controls/listen')) {
        window.__previewListen++;
        return Promise.resolve(new Response('', { status: 403 }));
      }
      if (url.pathname.endsWith('/api/controls/state')) return inner(input, init).then((r) => r.json()).then((d) =>
        new Response(JSON.stringify({ ...d, allowListening: true }), { headers: { 'Content-Type': 'application/json' } }));
      return inner(input, init);
    };
  });
  await page.goto('/panel/style.css');
  await page.evaluate(() => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, shortcuts: [],
      pages: [{ id: 'deck', title: 'Deck', widgets: [{ id: 'ears', type: 'pc-listen', x: 0, y: 0, w: 6, h: 4, options: {} }] }] }));
  });
  await page.goto('/panel/');
  await page.evaluate(() => {
    const iframe = document.createElement('iframe');
    iframe.id = 'listen-preview';
    iframe.style.cssText = 'width:780px;height:360px;border:0';
    iframe.src = '/panel/?preview=1';
    document.body.appendChild(iframe);
    iframe.addEventListener('load', () => {
      const config = JSON.parse(localStorage.getItem('pb-demo-config'));
      iframe.contentWindow.postMessage({ type: 'phonebox-preview', config, page: 0 }, location.origin);
    });
  });
  const preview = page.frameLocator('#listen-preview');
  const button = preview.getByRole('button', { name: 'Listen', exact: true });
  await expect(button).toBeVisible();
  // the demo's own state says listening is off, which would disable the button anyway: put the desktop-style
  // "allowed" answer in place inside the preview and refresh, so only the PREVIEW guard can keep it off
  const frame = page.frames().find((f) => f.url().includes('preview=1'));
  await frame.evaluate(async () => {
    const inner = window.fetch;
    window.fetch = (input, init) => {
      const url = new URL(typeof input === 'string' ? input : input.url, location.href);
      if (url.pathname.endsWith('/controls/listen')) { window.__previewListen++; return Promise.resolve(new Response('', { status: 403 })); }
      if (url.pathname.endsWith('/controls/state')) return inner(input, init).then((r) => r.json()).then((d) =>
        new Response(JSON.stringify({ ...d, allowListening: true }), { headers: { 'Content-Type': 'application/json' } }));
      return inner(input, init);
    };
    const controls = await import('/panel/widgets/controls.js');
    controls.invalidateDeckState();
    const main = await import('/panel/main.js');
    main.emit('tick');
  });
  await page.waitForTimeout(600);
  await expect(button).toBeDisabled();
  await button.evaluate((b) => b.click());   // a forced click on the disabled button must not start a stream either
  await page.waitForTimeout(400);
  expect(await frame.evaluate(() => window.__previewListen)).toBe(0);
});

async function showListenPages(page, deckOptions) {
  const listenPage = (id, options = {}) => ({ id, title: id, widgets: [{ id: 'ears', type: 'pc-listen', x: 0, y: 0, w: 6, h: 4, options }] });
  await page.goto('/panel/style.css');
  await page.evaluate((pages) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, shortcuts: [],
      display: { idleReturnSec: 0, minDwellSec: 0, switchCountdownSec: 0 }, pages }));
  }, [listenPage('deck', deckOptions), listenPage('music')]);
  await stubListen(page);
  await expect(page.locator('#dots .dot')).toHaveCount(2);
}

test('with Keep playing on, listening keeps playing after switching pages, shows its sign, and any page\'s button stops it', async ({ page }) => {
  await showListenPages(page, { keepPlaying: true });
  const deckButton = page.locator('section[data-id="deck"]').getByRole('button', { name: 'Listen', exact: true });
  await deckButton.click();
  await expect.poll(() => page.evaluate(() => window.__listen.length)).toBe(1);
  await expect.poll(() => page.evaluate(() => window.__listen[0].search)).toBe('?widget=deck%2Fears');
  // every Listen button paints the shared player's state, also on pages not showing right now
  await expect.poll(() => page.locator('section[data-id="music"] button').first().textContent()).toBe('Stop listening');

  await page.locator('#dots .dot').nth(1).click();
  await expect.poll(() => page.locator('#dots i').evaluateAll((d) => d.findIndex((x) => x.classList.contains('on')))).toBe(1);
  await page.waitForTimeout(600); // the old off-screen check stopped the stream within 250 ms of the switch
  expect(await page.evaluate(() => window.__listen[0].signal?.aborted)).toBe(false);
  await expect(page.locator('.pb-listen-sign')).toBeVisible();
  await expect(page.locator('section[data-id="music"]').getByRole('button', { name: 'Stop listening', exact: true })).toBeVisible();

  const captionOnStop = await page.evaluate(() => {
    document.querySelector('section[data-id="music"] button').click();
    return document.querySelector('section[data-id="music"] .deck-caption').textContent;
  });
  expect(captionOnStop).toBe('Listening is off');
  await expect.poll(() => page.evaluate(() => window.__listen[0].signal?.aborted)).toBe(true);
  await expect.poll(() => page.locator('section[data-id="deck"] button').first().textContent()).toBe('Listen');
  await expect(page.locator('.pb-listen-sign')).toBeHidden();
});


test('by default (Keep playing off), switching pages still stops listening', async ({ page }) => {
  await showListenPages(page, {});
  await page.locator('section[data-id="deck"]').getByRole('button', { name: 'Listen', exact: true }).click();
  await expect.poll(() => page.evaluate(() => window.__listen.length)).toBe(1);
  await page.locator('#dots .dot').nth(1).click();
  await expect.poll(() => page.evaluate(() => window.__listen[0].signal?.aborted)).toBe(true);
  await expect.poll(() => page.locator('section[data-id="music"] button').first().textContent()).toBe('Listen');
  await expect(page.locator('.pb-listen-sign')).toBeHidden();
});


test('by default, rotating the Listen card away in a Smart Stack stops listening', async ({ page }) => {
  await page.goto('/panel/style.css');
  await page.evaluate(() => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, shortcuts: [],
      display: { idleReturnSec: 0, minDwellSec: 0, switchCountdownSec: 0 },
      pages: [{ id: 'deck', title: 'Deck', widgets: [{ id: 'stk', type: 'stack', x: 0, y: 0, w: 12, h: 6,
        options: { interval: 0, widgets: [
          { id: 'ears', type: 'pc-listen', enabled: true, options: {} },
          { id: 'clk', type: 'clock', enabled: true, options: {} },
        ] } }] }] }));
  });
  await stubListen(page);
  await page.locator('section[data-id="deck"]').getByRole('button', { name: 'Listen', exact: true }).click();
  await expect.poll(() => page.evaluate(() => window.__listen.length)).toBe(1);
  await page.locator('.stack-dot').nth(1).click();
  await expect.poll(() => page.evaluate(() => window.__listen[0].signal?.aborted)).toBe(true);
  await expect(page.locator('.pb-listen-sign')).toBeHidden();
});

test('a media widget names itself to the agent and keeps an opaque listening sign on white e-ink', async ({ page }) => {
  await page.goto('/panel/style.css');
  await page.evaluate(() => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, shortcuts: [],
      display: { theme: 'white', eInk: true, idleReturnSec: 0, minDwellSec: 0, switchCountdownSec: 0 },
      pages: [
        { id: 'deck', title: 'Deck', widgets: [{ id: 'player', type: 'media', x: 0, y: 0, w: 12, h: 6, options: { listen: true, keepPlaying: true } }] },
        { id: 'music', title: 'Music', widgets: [{ id: 'n', type: 'note', x: 0, y: 0, w: 12, h: 6, options: { text: 'Music' } }] },
      ] }));
  });
  await stubListen(page);
  await expect(page.locator('#dots .dot')).toHaveCount(2);
  await page.locator('section[data-id="deck"]').getByRole('button', { name: 'Listen', exact: true }).click();
  await expect.poll(() => page.evaluate(() => window.__listen.length)).toBe(1);
  await expect.poll(() => page.evaluate(() => window.__listen[0].search)).toBe('?widget=deck%2Fplayer');
  await page.locator('#dots .dot').nth(1).click();
  await page.waitForTimeout(600);
  expect(await page.evaluate(() => window.__listen[0].signal?.aborted)).toBe(false);
  const sign = page.locator('.pb-listen-sign');
  await expect(sign).toBeVisible();
  await expect(sign).toHaveCSS('background-color', 'rgb(255, 255, 255)');
  await expect(sign).toHaveCSS('color', 'rgb(0, 0, 0)');
  await expect(sign).toHaveCSS('border-top-color', 'rgb(0, 0, 0)');
  await sign.click();
  await expect.poll(() => page.evaluate(() => window.__listen[0].signal?.aborted)).toBe(true);
});

test('a narrow media widget hides the volume row but keeps its Listen button', async ({ page }) => {
  await page.setViewportSize({ width: 592, height: 360 });
  await page.goto('/panel/style.css');
  await page.evaluate(() => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, shortcuts: [],
      pages: [{ id: 'home', title: 'Home', widgets: [
        { id: 'clock', type: 'clock', x: 0, y: 0, w: 8, h: 4, options: {} },
        { id: 'media', type: 'media', x: 8, y: 0, w: 4, h: 4, options: { listen: true } },
        { id: 'cpu', type: 'stat', x: 0, y: 4, w: 6, h: 2, options: { metric: 'cpu' } },
        { id: 'ram', type: 'stat', x: 6, y: 4, w: 6, h: 2, options: { metric: 'ram' } },
      ] }] }));
  });
  await stubListen(page);
  await expect(page.locator('.w-media .vol')).toBeHidden();
  await expect(page.locator('.w-media .m-listen')).toBeVisible();
});

async function settings(page, os, controls) {
  await page.setViewportSize({ width: 1280, height: 860 });
  await page.goto('/panel/style.css');
  await page.evaluate((c) => localStorage.setItem('pb-demo-config', JSON.stringify({
    display: { language: 'en', theme: 'default' }, pages: [], controls: c })), controls);
  await page.goto('/settings/#general');
  await page.evaluate(async (osName) => {
    const real = window.fetch;
    window.fetch = async (input, init) => {
      const r = await real(input, init);
      if (String(input).endsWith('/api/info')) {
        const d = await r.json();
        d.os = osName;
        return new Response(JSON.stringify(d), { headers: { 'Content-Type': 'application/json' } });
      }
      return r;
    };
    await loadInfo();
  }, os);
  return page.locator('#controlSettings').getByRole('checkbox', { name: 'Allow PC audio listening', exact: true });
}

test('on Linux the listening switch is controls.linuxListening, off even with allowListening on', async ({ page }) => {
  const box = await settings(page, 'linux', { allowListening: true, linuxListening: false });
  await expect(box).toHaveCount(1);
  await expect(box).not.toBeChecked();
  await expect(page.locator('#controlSettings')).toContainText('KDE Plasma');
  await box.check();
  expect(await page.evaluate(() => [cfg.controls.linuxListening, cfg.controls.allowListening])).toEqual([true, true]);
  await box.uncheck();
  expect(await page.evaluate(() => [cfg.controls.linuxListening, cfg.controls.allowListening])).toEqual([false, true]);
});

test('on Windows the listening switch is controls.allowListening', async ({ page }) => {
  const box = await settings(page, 'windows', { allowListening: false, linuxListening: true });
  await expect(box).toHaveCount(1);
  await expect(box).not.toBeChecked();
  await box.check();
  expect(await page.evaluate(() => [cfg.controls.allowListening, cfg.controls.linuxListening])).toEqual([true, true]);
});

test('the silenceSpeakers option on Now playing appears only on Linux when Listen to PC audio is on', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 860 });
  await page.goto('/panel/style.css');
  await page.evaluate(() => {
    localStorage.setItem('pb-demo-config', JSON.stringify({
      display: { language: 'en' }, rules: [], shortcuts: [],
      pages: [{ id: 'media-page', title: 'Media', enabled: true, widgets: [
        { id: 'm1', type: 'media', x: 0, y: 0, w: 6, h: 4, options: { listen: false } },
      ] }],
    }));
  });
  await page.goto('/settings/#pages');
  await page.waitForFunction(() => cfg && cfg.pages?.[0]?.id === 'media-page');

  const cb = page.locator('#inspector').getByRole('checkbox', { name: "Silence the computer's speakers while listening", exact: true });

  // On Windows: hidden even when listen is turned on.
  await page.evaluate(() => { osName = 'windows'; selWidget = 0; cfg.pages[0].widgets[0].options.listen = true; renderInspector(); });
  await expect(cb).toHaveCount(0);

  // On Linux with listen off: hidden.
  await page.evaluate(() => { osName = 'linux'; selWidget = 0; cfg.pages[0].widgets[0].options.listen = false; renderInspector(); });
  await expect(cb).toHaveCount(0);

  // On Linux with listen on: shown, defaults to unchecked, and saves when checked.
  await page.evaluate(() => { cfg.pages[0].widgets[0].options.listen = true; renderInspector(); });
  await expect(cb).toBeVisible();
  await expect(cb).not.toBeChecked();
  await cb.check();
  await page.locator('#save').click();
  await expect(page.locator('#toast')).toHaveText(/^Saved/);
  const saved = await page.evaluate(() => JSON.parse(localStorage.getItem('pb-demo-config')).pages[0].widgets[0].options.silenceSpeakers);
  expect(saved).toBe(true);
});

test('a media widget with silenceSpeakers routes volume and mute to the phone while listening on Linux, and not on Windows or from pc-listen', async ({ page }) => {
  await page.addInitScript(() => {
    window.__phoneCalls = [];
    window.Android = {
      phoneMedia: () => 'null',
      phoneMediaArt: () => '',
      // Mirrors MainActivity.kt: phoneAudio returns "null" until the /api/controls/listen stream is accepted.
      phoneAudio: () => (window.__listenReady ? JSON.stringify({ volume: 35, muted: false, canControl: true, phone: true }) : 'null'),
      phoneVolume: (key, percent) => { window.__phoneCalls.push(['volume', percent]); return true; },
      phoneMute: () => { window.__phoneCalls.push(['mute']); return true; },
    };
  });
  await page.goto('/panel/style.css');
  await page.evaluate(() => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, shortcuts: [],
      pages: [{ id: 'deck', title: 'Deck', widgets: [
        { id: 'player', type: 'media', x: 0, y: 0, w: 8, h: 6, options: { listen: true, silenceSpeakers: true } },
        { id: 'ears', type: 'pc-listen', x: 8, y: 0, w: 4, h: 6, options: {} },
      ] }] }));
  });
  await stubListen(page, { os: 'linux' });
  await expect(page.locator('.w-media .volr')).toBeVisible();
  // Ensure state has settled to Linux before toggling.
  await expect.poll(() => page.evaluate(async () => (await import('/panel/main.js')).D.state?.os)).toBe('linux');

  // 1) Starting from the separate pc-listen widget does NOT silence speakers, so volume stays on the computer.
  await page.locator('.w-pc-listen button').click();
  await expect.poll(() => page.evaluate(() => window.__listen.length)).toBe(1);
  await expect(page.locator('.w-media .volr')).not.toHaveValue('35');
  await page.locator('.w-pc-listen button').click();
  await expect.poll(() => page.evaluate(() => window.__listen[0].signal?.aborted)).toBe(true);
  await page.evaluate(() => { window.__listenReady = false; });

  // 2) Starting from the media widget with silenceSpeakers on Linux switches to phone volume once ready.
  await page.locator('.w-media .m-listen').click();
  await expect.poll(() => page.evaluate(() => window.__listen.length)).toBe(2);
  await expect(page.locator('.w-media .volr')).toHaveValue('35');
  await page.locator('.w-media .volr').fill('75');
  await page.waitForTimeout(200);
  await page.locator('.w-media .mute').click();
  expect(await page.evaluate(() => window.__phoneCalls)).toEqual([['volume', 75], ['mute']]);

  // 3) Stop listening: returns to computer audio.
  await page.locator('.w-media .m-listen').click();
  await expect.poll(() => page.evaluate(() => window.__listen[1].signal?.aborted)).toBe(true);
  await expect(page.locator('.w-media .volr')).not.toHaveValue('35');

  // 4) On Windows (imported Linux config), retained silenceSpeakers must NOT redirect volume to the phone.
  await page.evaluate(async () => {
    window.__forcedOs = 'windows';
    window.__listenReady = false;
    window.__phoneCalls = [];
    const main = await import('/panel/main.js');
    if (main.D.state) main.D.state.os = 'windows';
    main.emit('state');
  });
  await page.locator('.w-media .m-listen').click();
  await expect.poll(() => page.evaluate(() => window.__listen.length)).toBe(3);
  await expect(page.locator('.w-media .volr')).not.toHaveValue('35');
  await page.locator('.w-media .mute').click();
  expect(await page.evaluate(() => window.__phoneCalls)).toEqual([]);
});
