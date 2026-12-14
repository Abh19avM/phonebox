// The first-run setup guide (docs/SETTINGS-REDESIGN.md, stage 2): a card above the page tabs for a computer nobody has
// connected a phone to yet. It must show for that computer and for no other, offer looks without ever deleting or copying
// a page, and carry a Wi-Fi pairing through the restart it needs.
const { test, expect } = require('@playwright/test');
const fs = require('fs');
const path = require('path');

const AGENT = path.resolve(__dirname, '..', '..', 'agent', 'PhoneBox.Agent');
const TEMPLATES = JSON.parse(fs.readFileSync(path.join(AGENT, 'templates.json'), 'utf8'));
const template = (id) => TEMPLATES.find((x) => x.id === id);

// The pages of a config.default*.json: the "pages" block is plain JSON in a file that has comments elsewhere (and
// "https://" inside strings), so only that block is cut out and parsed.
function shippedFrom(file) {
  const text = fs.readFileSync(path.join(AGENT, file), 'utf8');
  const block = /"pages"\s*:\s*(\[[\s\S]*?\n\s*\])/.exec(text)[1].split('\n').filter((l) => !/^\s*\/\//.test(l)).join('\n');
  return JSON.parse(block).map((p) => [p.template, p.enabled !== false]);
}
const SHIPPED = shippedFrom('config.default.json');

// A page as the agent serves one it expanded from a template: the template's widgets as they are (no default options
// written out), ids made from the types, and the template's title and icon.
function servedPage(id, enabled = true) {
  const tpl = template(id), seen = {};
  return { id, title: tpl.title, icon: tpl.icon, enabled, widgets: tpl.widgets.map((w) => {
    const n = (seen[w.type] = (seen[w.type] || 0) + 1);
    return { ...JSON.parse(JSON.stringify(w)), id: n === 1 ? w.type : `${w.type}-${n}` };
  }) };
}
const shippedPages = () => SHIPPED.map(([id, on]) => servedPage(id, on));

const NO_PHONE = { connected: false, via: null, devices: [], unauthorized: [], appMissing: [], usbProblem: null, wifiAdb: { phones: [] } };

// What the page's fetch answers instead of the demo's (installed after the load, as phone-choice.spec.js does, so it is
// installed again after a reload): info over /api/info, phones over /api/phones, the Wi-Fi state, and a log of the
// calls that matter, kept in sessionStorage so it survives the reload a restart ends in.
async function fake(page, { info = NO_PHONE, phones = [], lan = null, putStatus = 200, geocode = null } = {}) {
  await page.evaluate(({ info, phones, lan, putStatus, geocode }) => {
    window.__realFetch ??= window.fetch;
    const real = window.__realFetch;
    const log = (line) => sessionStorage.setItem('calls', JSON.stringify([...JSON.parse(sessionStorage.getItem('calls') || '[]'), line]));
    const json = (body, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } });
    window.fetch = async (input, init) => {
      const url = String(input?.url ?? input), method = (init?.method || 'GET').toUpperCase();
      const at = url.indexOf('/api/'), path = at >= 0 ? url.slice(at).split('?')[0] : '';
      if (url.startsWith('https://geocoding-api.open-meteo.com/') && geocode) return json({ results: geocode });
      if (path === '/api/info') return json({ ...(await (await real(input, init)).json()), ...info });
      if (path === '/api/phones') return json(phones);
      if (path === '/api/lan' && lan) {
        const enabled = !!JSON.parse(localStorage.getItem('pb-demo-config') || '{}').lan?.enabled;
        return json({ configured: enabled, active: lan.active, port: 8766, hosts: ['192.168.1.20'], restartNeeded: enabled !== lan.active });
      }
      if (path === '/api/restart' && method === 'POST') { log('POST /api/restart'); return json({}); }
      if (path.startsWith('/api/goto/') && method === 'POST') { log(`POST ${url.slice(at)}`); return json({ ok: true }); }
      if (path === '/api/phone/open' && method === 'POST') { log('POST /api/phone/open'); return json({ ok: true }); }
      if (path === '/api/settings' && method === 'PUT') {
        const body = JSON.parse(init.body);
        log(`PUT /api/settings lan=${!!body.lan?.enabled} pages=${(body.pages || []).length}`);
        if (putStatus !== 200) return json({ error: 'The settings were changed in another tab.' }, putStatus);
      }
      return real(input, init);
    };
  }, { info, phones, lan, putStatus, geocode });
  await page.evaluate(() => Promise.all([loadInfo(), loadPhones()]));
}
const calls = (page) => page.evaluate(() => JSON.parse(sessionStorage.getItem('calls') || '[]'));

async function open(page, { pages = shippedPages(), language = 'en', local = {}, hash = '#pages', width = 1300, config = {}, ...faked } = {}) {
  await page.setViewportSize({ width, height: 1100 });
  await page.goto('/panel/style.css');
  await page.evaluate(({ pages, language, local, config }) => {
    localStorage.clear(); sessionStorage.clear();
    for (const [k, v] of Object.entries(local)) localStorage.setItem(k, v);
    localStorage.setItem('pb-demo-config', JSON.stringify({ display: { language, theme: 'default', idleReturnSec: 0 }, pages, ...config }));
  }, { pages, language, local, config });
  await page.goto('/settings/' + hash);
  await expect(page.locator('#pageTabs .ptab').first()).toBeVisible();
  await fake(page, faked);
}
// The guide decides after /api/info and /api/phones were both read: wait for that, so a "hidden" answer is a decision
// and not a page that has not looked yet.
const decided = (page) => page.waitForFunction(() => guidePhonesLoaded && guideInfo && !!cfg && !!catalogRaw);
const guide = (page) => page.locator('#setupGuide');
const state = (page) => page.evaluate(() => ({ eligible: guideEligible(), latched: guideLatched }));
const shape = (page) => page.evaluate(() => cfg.pages.map((p) => ({ id: p.id, title: p.title, enabled: p.enabled !== false, widgets: JSON.stringify(p.widgets) })));

test('a new user sees the guide above the page tabs, with nothing ticked', async ({ page }) => {
  await open(page);
  await expect(guide(page)).toBeVisible();
  await decided(page);
  const [bottom, tabs] = await page.evaluate(() => [$('setupGuide').getBoundingClientRect().bottom, $('pageTabs').getBoundingClientRect().top]);
  expect(bottom).toBeLessThanOrEqual(tabs);
  await expect(page.locator('#guideTitle')).toHaveText('Set up PhoneBox');
  for (const n of [1, 2, 3]) await expect(page.locator(`#guideStep${n}`)).toHaveAttribute('data-done', '0');
  // a card, not a modal: the editor stays reachable under it
  await expect(page.locator('#modal')).toBeHidden();
  await expect(page.locator('#canvas')).toBeVisible();
});

test('nobody else sees it: a phone seen, remembered or connected, an edited layout, or a stop', async ({ page }) => {
  const reasons = {
    'a phone in the list': { phones: [{ id: 'a1', model: 'Pixel', lastSeen: Date.now() - 5000, via: 'USB' }] },
    'a Wi-Fi ADB phone remembered': { info: { ...NO_PHONE, wifiAdb: { phones: [{ hwSerial: 'R5', name: 'Anna', state: 'seen' }] } } },
    'a phone connected now': { info: { ...NO_PHONE, connected: true, via: 'USB', devices: ['R5'] } },
    'a widget moved': { pages: (() => { const p = shippedPages(); p[0].widgets[1].x = 5; return p; })() },
    'an option changed': { pages: (() => { const p = shippedPages(); p[0].widgets[2].options.metric = 'ram'; return p; })() },
    'a page switched off': { pages: (() => { const p = shippedPages(); p[0].enabled = false; return p; })() },
    'a page missing': { pages: shippedPages().slice(0, 8) },
    'a page added': { pages: [...shippedPages(), servedPage('clock')] },
    'pages in another order': { pages: shippedPages().reverse() },
    'Don\'t show again': { local: { 'pb-guide-done': '1' } },
  };
  // the harness works: the same setup with nothing in the way shows it
  await open(page);
  await decided(page);
  expect((await state(page)).eligible).toBe(true);
  await expect(guide(page)).toBeVisible();
  for (const [why, setup] of Object.entries(reasons)) {
    await open(page, setup);
    await decided(page);
    expect(await state(page), why).toEqual({ eligible: false, latched: false });
    await expect(guide(page), why).toBeHidden();
  }
  // a skip lasts for the tab only
  await open(page);
  await page.evaluate(() => sessionStorage.setItem('pb-guide-skip', '1'));
  await page.evaluate(() => Promise.all([loadInfo(), loadPhones()]));
  expect((await state(page)).eligible).toBe(false);
});

test('a layout read the way the agent writes it back after a Save still counts as the shipped one', async ({ page }) => {
  // the agent keeps a shipped page's options as the template has them, and the page writes the defaults out when it adds
  // a template page: both are the same page
  await open(page);
  await decided(page);
  expect((await state(page)).eligible).toBe(true);
  // options with their defaults filled in (what Settings writes) are the same page
  await page.evaluate(() => { for (const p of cfg.pages) for (const w of p.widgets) w.options = { ...defaultOptions(w.type), ...(w.options || {}) }; });
  expect(await page.evaluate(() => guideShippedLayout(cfg.pages))).toBe(true);
});

test('Skip lasts for the tab, Don\'t show again for the browser, and the index row brings it back', async ({ page }) => {
  await open(page);
  await expect(guide(page)).toBeVisible();
  await page.locator('#guideSkip').click();
  await expect(guide(page)).toBeHidden();
  // reloaded, and the page looks again: still gone
  await page.reload();
  await expect(page.locator('#pageTabs .ptab').first()).toBeVisible();
  await fake(page); await decided(page);
  await expect(guide(page)).toBeHidden();
  // a new tab (no session) asks again; Don't show again ends it for good
  await page.evaluate(() => sessionStorage.clear());
  await page.reload();
  await expect(page.locator('#pageTabs .ptab').first()).toBeVisible();
  await fake(page); await decided(page);
  await expect(guide(page)).toBeVisible();
  await page.locator('#guideNever').click();
  await expect(guide(page)).toBeHidden();
  expect(await page.evaluate(() => localStorage.getItem('pb-guide-done'))).toBe('1');
  await page.evaluate(() => sessionStorage.clear());
  await page.reload();
  await expect(page.locator('#pageTabs .ptab').first()).toBeVisible();
  await fake(page); await decided(page);
  await expect(guide(page)).toBeHidden();
  // the index row reopens it, from any section, and leaves the address at Pages
  await page.goto('/settings/#s/device/display');
  await expect(page.locator('#pages')).not.toHaveClass(/on/);
  await expect(page.locator('#idxGuide')).toHaveText('Setup guide');
  await fake(page);
  await page.locator('#idxGuide').click();
  await expect(guide(page)).toBeVisible();
  await expect(page.locator('#pages')).toHaveClass(/on/);
  expect(new URL(page.url()).hash).toBe('#pages');
  // and it did not cancel Don't show again: the next visit is quiet again
  expect(await page.evaluate(() => localStorage.getItem('pb-guide-done'))).toBe('1');
});

test('the index row is a plain row of Layout and leaves the Pages row alone', async ({ page }) => {
  await open(page);
  await expect(page.locator('#idx-links-layout #idxGuide')).toHaveCount(1);
  await expect(page.locator('#nav a[href="#pages"]')).toHaveCount(1);
  await expect(page.locator('#nav a[aria-current]')).toHaveCount(1);
  await page.locator('#idxFilter').fill('setup');
  await expect(page.locator('#idxGuide')).toBeVisible();
});

test('a connected phone ticks step 1 and the card stays', async ({ page }) => {
  await open(page);
  await expect(guide(page)).toBeVisible();
  await expect(page.locator('#guideStep1')).toHaveAttribute('data-done', '0');
  await fake(page, { info: { ...NO_PHONE, connected: true, via: 'USB', devices: ['R5'] } });
  await expect(page.locator('#guideStep1')).toHaveAttribute('data-done', '1');
  await expect(page.locator('#guideState')).toHaveText('Phone connected · USB');
  await expect(guide(page)).toBeVisible();
});

test('the USB way says what the phone is waiting for', async ({ page }) => {
  await open(page);
  await expect(page.locator('#guideState')).toHaveText('No phone seen over USB yet.');
  await fake(page, { info: { ...NO_PHONE, devices: ['R5'] } });
  await expect(page.locator('#guideState')).toHaveText('Phone found. Waiting for the panel to open.');
  await fake(page, { info: { ...NO_PHONE, devices: ['R5'], unauthorized: ['R5'] } });
  await expect(page.locator('#guideState')).toContainText('tap Allow');
  await fake(page, { info: { ...NO_PHONE, devices: ['R5'], appMissing: ['R5'] } });
  await expect(page.locator('#guideState')).toHaveText('The phone has no PhoneBox app yet.');
  await expect(page.locator('#guideInstall')).toBeVisible();
  await fake(page, { info: { ...NO_PHONE, usbProblem: 'The USB cable carries no data.' } });
  await expect(page.locator('#guideStep1')).toContainText('The USB cable carries no data.');
});

test('a look adds the pages it lacks once, deletes and copies none, and only turns the others off and reorders', async ({ page }) => {
  await open(page);
  const before = await shape(page);
  expect(before).toHaveLength(9);
  await page.locator('#guideLook-deck').click();
  let now = await shape(page);
  // three pages added (Audio deck, Computer controls, Music deck); none of the nine is gone, copied or edited
  expect(now).toHaveLength(12);
  expect(now.slice(0, 3).map((p) => p.title)).toEqual(['Audio deck', 'Computer controls', 'Music deck']);
  expect(now.slice(0, 3).every((p) => p.enabled && p.id === '')).toBe(true);
  for (const old of before) {
    const kept = now.find((p) => p.id === old.id);
    expect(kept, old.id).toBeTruthy();
    expect(kept.widgets).toBe(old.widgets);
    expect(kept.title).toBe(old.title);
    expect(kept.enabled).toBe(false);
  }
  await expect(page.locator('#guideLook-deck')).toHaveAttribute('aria-pressed', 'true');
  await expect(page.locator('#guideStep2')).toHaveAttribute('data-done', '1');
  // the page list follows, with the new pages first
  await expect(page.locator('#pageTabs .ptab .pt-name').first()).toHaveText('Audio deck');
  // another look names pages the page list already has: nothing is added, only the on/off and the order change
  await page.locator('#guideLook-desk').click();
  now = await shape(page);
  expect(now).toHaveLength(12);
  expect(now.slice(0, 3).map((p) => p.id)).toEqual(['home', 'system', 'music']);
  expect(now.filter((p) => p.enabled).map((p) => p.id)).toEqual(['home', 'system', 'music']);
  for (const old of before) expect(now.find((p) => p.id === old.id).widgets).toBe(old.widgets);
  // the same look twice, and a look back to the first: still twelve pages
  await page.locator('#guideLook-desk').click();
  await page.locator('#guideLook-deck').click();
  now = await shape(page);
  expect(now).toHaveLength(12);
  expect(now.filter((p) => p.title === 'Audio deck')).toHaveLength(1);
  // Keep the standard pages brings the old list back, on and off as shipped, and puts the added pages after it, off
  await page.locator('#guideLook-standard').click();
  now = await shape(page);
  expect(now.slice(0, 9).map((p) => [p.id, p.enabled])).toEqual(SHIPPED);
  expect(now.slice(9).every((p) => !p.enabled)).toBe(true);
  expect(now).toHaveLength(12);
  await expect(page.locator('#guideLook-standard')).toHaveAttribute('aria-pressed', 'true');
});

test('after a Save the look is still the last change, and any other edit ends the offer', async ({ page }) => {
  await open(page);
  await page.locator('#guideLook-work').click();
  await page.locator('#save').click();
  await expect(page.locator('#save')).toBeDisabled();
  await page.reload();
  await expect(page.locator('#pageTabs .ptab').first()).toBeVisible();
  await fake(page); await decided(page);
  // pages made in Settings got ids of their own; the guide still knows its look
  await expect(guide(page)).toBeVisible();
  await expect(page.locator('#guideLook-work')).toHaveAttribute('aria-pressed', 'true');
  await expect(page.locator('#guideStep2')).toHaveAttribute('data-done', '1');
  // another look from here is still offered, and still never copies a page
  expect(await page.evaluate(() => cfg.pages.length)).toBe(10); // the nine and the DevOps page the look added
  await page.locator('#guideLook-calm').click();
  expect(await page.evaluate(() => cfg.pages.length)).toBe(13);
  await page.locator('#guideLook-work').click();
  expect(await page.evaluate(() => cfg.pages.length)).toBe(13);
  // any other edit: the card open now says so and offers no looks; a new visit does not show it at all
  await page.evaluate(() => { cfg.pages[0].widgets.pop(); renderPages(); changed(); });
  await expect(page.locator('#guideLooks')).toHaveCount(0);
  await expect(page.locator('#guideEdited')).toBeVisible();
  await page.locator('#save').click();
  await expect(page.locator('#save')).toBeDisabled();
  await page.reload();
  await expect(page.locator('#pageTabs .ptab').first()).toBeVisible();
  await fake(page); await decided(page);
  expect(await state(page)).toEqual({ eligible: false, latched: false });
  await expect(guide(page)).toBeHidden();
});

test('a stale look in this browser does not count for pages that are not the look\'s', async ({ page }) => {
  await open(page, { local: { 'pb-guide-look': JSON.stringify({ look: 'desk', sig: 'zzz:9' }) }, pages: [...shippedPages(), servedPage('clock'), servedPage('calm'), servedPage('ambient')] });
  await decided(page);
  expect((await state(page)).eligible).toBe(false);
});

test('Wi-Fi pairing asks before it saves and restarts, then opens the pairing codes after the reload', async ({ page }) => {
  await open(page, { config: { lan: { enabled: false } }, lan: { active: false } });
  await page.locator('#guideWay-wifi').click();
  await expect(page.locator('#guideWifi')).toHaveText('Turn on Wi-Fi pairing');
  await page.locator('#guideWifi').click();
  // asked first: it says what it does, and nothing was saved or restarted
  await expect(page.locator('#guideAsk')).toContainText('switches on Wi-Fi, saves your settings and restarts the agent');
  expect(await calls(page)).toEqual([]);
  await page.locator('#guideAskNo').click();
  await expect(page.locator('#guideAsk')).toHaveCount(0);
  expect(await calls(page)).toEqual([]);
  expect(await page.evaluate(() => !!cfg.lan?.enabled)).toBe(false);
  await page.locator('#guideWifi').click();
  await page.locator('#guideAskYes').click();
  // saved with Wi-Fi on, then restarted; the page reloads at the fragment and the pairing codes open
  // (the page reloads about a second and a half later, so a read can land in the reload: that is not an answer)
  await expect.poll(() => calls(page).catch(() => null)).toEqual(['PUT /api/settings lan=true pages=9', 'POST /api/restart']);
  await expect(page.locator('#modal .pair-qrs')).toBeVisible({ timeout: 15000 });
  expect(new URL(page.url()).hash).toBe('#pages');
  await expect(page.locator('#pages')).toHaveClass(/on/);
  await expect(page.locator('#modal h3')).toContainText('DEMO-PC');
});

test('Wi-Fi already on and listening goes straight to the pairing codes, with no restart', async ({ page }) => {
  await open(page, { config: { lan: { enabled: true } }, lan: { active: true } });
  await page.locator('#guideWay-wifi').click();
  await expect(page.locator('#guideWifi')).toHaveText('Pair a phone over Wi-Fi');
  await page.locator('#guideWifi').click();
  await expect(page.locator('#modal .pair-qrs')).toBeVisible();
  expect(await calls(page)).toEqual([]);
});

test('a failed save in the Wi-Fi step restarts nothing and says so', async ({ page }) => {
  await open(page, { config: { lan: { enabled: false } }, lan: { active: false }, putStatus: 409 });
  await page.locator('#guideWay-wifi').click();
  await page.locator('#guideWifi').click();
  await page.locator('#guideAskYes').click();
  await expect(page.locator('#guideStep1')).toContainText('Wi-Fi pairing was not turned on.');
  expect(await calls(page)).toEqual(['PUT /api/settings lan=true pages=9']);
});

test('#resume=pair is read at the start, cleared, and the pairing codes open', async ({ page }) => {
  await page.goto('/panel/style.css');
  await page.evaluate(() => { localStorage.clear(); sessionStorage.clear(); });
  await page.goto('/settings/#resume=pair');
  await expect(page.locator('#modal .pair-qrs')).toBeVisible({ timeout: 15000 });
  // the fragment is gone, Pages is the section on (an unknown fragment would have turned every section off)
  expect(new URL(page.url()).hash).toBe('#pages');
  await expect(page.locator('#pages')).toHaveClass(/on/);
  await expect(guide(page)).toBeVisible();
  expect(await page.evaluate(() => guideWay)).toBe('wifi');
  // closed, it does not open again by itself
  await page.evaluate(() => closeModal());
  await page.evaluate(() => loadInfo());
  await expect(page.locator('#modal')).toBeHidden();
});

test('step 3 saves, selects the page the look put first, and opens the phone only after a good save', async ({ page }) => {
  await open(page);
  await page.locator('#guideLook-work').click();
  // another page is selected by hand: the guide shows the look's first
  await page.locator('#pageTabs .ptab').nth(5).click();
  await fake(page, { info: { ...NO_PHONE, connected: true, via: 'USB', devices: ['R5'], deviceEntries: [{ serial: 'R5', serials: ['R5'], name: 'Anna\'s Pixel' }] } });
  await page.locator('#guideShow').click();
  await expect(page.locator('#guideStep3')).toHaveAttribute('data-done', '1');
  expect(await calls(page)).toEqual(['PUT /api/settings lan=false pages=10', 'POST /api/phone/open', 'POST /api/goto/work?countdown=0']);
  await expect(page.locator('#guideShowing')).toHaveText('Showing Sessions on Anna\'s Pixel.');
  await expect(guide(page)).toBeVisible();
});

test('step 3: a save that fails opens nothing and stays unticked', async ({ page }) => {
  await open(page);
  await page.locator('#guideLook-work').click();
  await fake(page, { info: { ...NO_PHONE, connected: true, via: 'USB', devices: ['R5'] }, putStatus: 409 });
  await page.locator('#guideShow').click();
  await expect(page.locator('#guideStep3')).toContainText('The settings were not saved, so nothing was opened.');
  await expect(page.locator('#guideStep3')).toHaveAttribute('data-done', '0');
  expect(await calls(page)).toEqual(['PUT /api/settings lan=false pages=10']);
});

test('step 3 with no phone yet saves, opens nothing, and says the pages follow', async ({ page }) => {
  await open(page);
  await page.locator('#guideLook-work').click();
  await page.locator('#guideShow').click();
  await expect(page.locator('#guideSavedOnly')).toBeVisible();
  await expect(page.locator('#guideStep3')).toHaveAttribute('data-done', '0');
  expect(await calls(page)).toEqual(['PUT /api/settings lan=false pages=10']);
});

test('the city search sets the weather city from the guide', async ({ page }) => {
  await open(page, { config: { weather: { city: 'Tallinn', lat: 59.437, lon: 24.745, unit: 'celsius' } }, geocode: [{ name: 'Berlin', latitude: 52.52, longitude: 13.405, admin1: 'Berlin', country: 'Germany' }] });
  await expect(page.locator('#guideCityNow')).toHaveText('Weather city now: Tallinn');
  await page.locator('#guideCity').fill('Berlin');
  await page.locator('#guideCityBtn').click();
  await page.locator('#guideCityResults button', { hasText: 'Berlin' }).click();
  await expect(page.locator('#guideCityNow')).toHaveText('Weather city now: Berlin');
  expect(await page.evaluate(() => [cfg.weather.city, cfg.weather.lat, cfg.weather.lon])).toEqual(['Berlin', 52.52, 13.405]);
  // the Weather card's own field follows, and its search still works with its own result list
  await expect(page.locator('#save')).toBeEnabled();
});

test('the pages the guide calls shipped are the ones the three default configs ship', async ({ page }) => {
  await page.goto('/settings/');
  const inPage = await page.evaluate(() => SHIPPED_PAGES);
  expect(inPage).toEqual(SHIPPED);
  for (const file of ['config.default.linux.json', 'config.default.macos.json']) expect(shippedFrom(file), file).toEqual(SHIPPED);
  // and the agent expands each from a template that exists
  for (const [id] of SHIPPED) expect(template(id), id).toBeTruthy();
});

test('every look is made of templates that exist', async ({ page }) => {
  await page.goto('/settings/');
  const looks = await page.evaluate(() => GUIDE_LOOKS);
  expect(looks.length).toBeGreaterThanOrEqual(4);
  for (const look of looks) {
    expect(look.pages.length, look.id).toBeGreaterThan(0);
    for (const id of look.pages) expect(template(id), `${look.id}: ${id}`).toBeTruthy();
    expect(new Set(look.pages).size, look.id).toBe(look.pages.length);
  }
  expect(new Set(looks.map((l) => l.id)).size).toBe(looks.length);
});

test('the guide is translated, and reads right to left in Arabic', async ({ page }) => {
  await open(page, { language: 'tr' });
  await expect(page.locator('#guideTitle')).toHaveText('PhoneBox kurulumu');
  await expect(page.locator('#idxGuide')).toHaveText('Kurulum rehberi');
  await open(page, { language: 'ar', width: 900 });
  await expect(guide(page)).toBeVisible();
  const fits = await page.evaluate(() => {
    const g = $('setupGuide'), n = document.querySelector('#guideStep1 .guide-n').getBoundingClientRect(), b = document.querySelector('#guideStep1 .guide-body').getBoundingClientRect();
    return { rtl: getComputedStyle(g).direction, number: n.left > b.left, overflow: g.scrollWidth - g.clientWidth };
  });
  expect(fits.rtl).toBe('rtl');
  expect(fits.number).toBe(true); // the step number sits at the start, which is the right in this direction
  expect(fits.overflow).toBeLessThanOrEqual(0);
  // narrow: the looks wrap, nothing runs off
  await page.setViewportSize({ width: 420, height: 900 });
  expect(await page.evaluate(() => $('setupGuide').scrollWidth - $('setupGuide').clientWidth)).toBeLessThanOrEqual(0);
});
