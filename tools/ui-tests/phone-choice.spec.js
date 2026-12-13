// Choosing the phone, made clearer (#951): Settings › Phone connection names the phones next to their serials (in Phone to
// use and Ignored USB devices), shows a phone adb lists twice as one entry, warns when Phone to use names a phone that is
// not connected, and the Phones card shows each phone's app version.
const { test, expect } = require('@playwright/test');

const MDNS = 'adb-R58M12345-AbCdEf._adb-tls-connect._tcp';
const ADDRESS = '192.168.1.20:41555';

// info: what /api/info says besides the demo's own answer; config: saved settings; phones: /api/phones
async function open(page, { info = {}, config = {}, phones = null, language = 'en' } = {}) {
  await page.goto('/panel/style.css');
  await page.evaluate(([language, config]) => localStorage.setItem('pb-demo-config',
    JSON.stringify({ display: { language, theme: 'default' }, pages: [], ...config })), [language, config]);
  await page.goto('/settings/#s/system/conn');
  await page.evaluate(([info, phones]) => {
    const before = window.fetch;
    window.fetch = async (input, init) => {
      const url = String(input);
      const json = (body) => new Response(JSON.stringify(body), { status: 200, headers: { 'Content-Type': 'application/json' } });
      if (url.endsWith('/api/phones') && phones) return json(phones);
      if (!url.endsWith('/api/info')) return before(input, init);
      return json({ ...(await (await before(input, init)).json()), ...info });
    };
  }, [info, phones]);
  await page.evaluate(() => loadInfo());
  await expect(page.locator('#serial')).toBeVisible();
}

const TWICE = {
  devices: [MDNS, ADDRESS, 'emulator-5554'],
  deviceEntries: [
    { serial: ADDRESS, serials: [MDNS, ADDRESS], name: "Anna's S24", model: 'SM-S921B', hw: 'R58M12345' },
    { serial: 'emulator-5554', serials: ['emulator-5554'], name: 'sdk_gphone64', model: 'sdk_gphone64', hw: 'EMU1' },
  ],
};

test('Phone to use names each phone next to its serial, and a phone adb lists twice is one entry', async ({ page }) => {
  await open(page, { info: TWICE });
  const options = await page.locator('#serial option').evaluateAll((o) => o.map((x) => [x.value, x.textContent]));
  expect(options).toEqual([
    ['', 'All connected devices'],
    [ADDRESS, `Anna's S24 · ${ADDRESS}`],
    ['emulator-5554', 'sdk_gphone64 · emulator-5554'],
  ]);
  await expect(page.locator('#phoneMissing')).toBeHidden();
  await page.selectOption('#serial', ADDRESS);
  expect(await page.evaluate(() => cfg.deviceSerial)).toBe(ADDRESS);
});

test('a saved serial that is one of a phone\'s two listings stays what is saved', async ({ page }) => {
  await open(page, { info: TWICE, config: { deviceSerial: MDNS } });
  await expect(page.locator('#serial')).toHaveValue(MDNS);
  await expect(page.locator('#serial option[selected], #serial option:checked')).toHaveText(`Anna's S24 · ${MDNS}`);
  await expect(page.locator('#serial option')).toHaveCount(3); // no "not connected" entry for it
  await expect(page.locator('#phoneMissing')).toBeHidden();
});

test('the names are text, never markup', async ({ page }) => {
  await open(page, { info: { devices: ['A1'], deviceEntries: [{ serial: 'A1', serials: ['A1'], name: '<b>Desk</b>', model: 'x', hw: 'A1' }] } });
  await expect(page.locator('#serial option[value="A1"]')).toHaveText('<b>Desk</b> · A1');
  await expect(page.locator('#ignoreDevice option[value="A1"]')).toHaveText('<b>Desk</b> · A1');
});

test('Ignored USB devices lists the named phones, and ignoring one phone ignores every serial it is listed under', async ({ page }) => {
  await open(page, { info: TWICE });
  const picker = page.locator('#ignoreDevice option');
  await expect(picker).toHaveText([`Anna's S24 · ${MDNS}`, 'sdk_gphone64 · emulator-5554']);
  await page.selectOption('#ignoreDevice', MDNS);
  await page.click('#ignoreDeviceAdd');
  await expect(page.locator('#ignoredDeviceSerials')).toHaveValue(`${MDNS}\n${ADDRESS}`);
  await expect(page.locator('#ignoredDeviceNames')).toHaveText(`Ignored devices attached now: Anna's S24 · ${MDNS}, Anna's S24 · ${ADDRESS}`);
  await page.evaluate(() => loadInfo());
  await expect(page.locator('#ignoreDevice option')).toHaveText(['sdk_gphone64 · emulator-5554']);
  expect(await page.evaluate(() => cfg.ignoredDeviceSerials)).toEqual([MDNS, ADDRESS]);
});

test('the ignored list names only the phones that are attached now', async ({ page }) => {
  await open(page, { info: TWICE, config: { ignoredDeviceSerials: ['emulator-5554', 'GONE0001'] } });
  await expect(page.locator('#ignoredDeviceNames')).toHaveText('Ignored devices attached now: sdk_gphone64 · emulator-5554');
  await page.fill('#ignoredDeviceSerials', 'GONE0001');
  await expect(page.locator('#ignoredDeviceNames')).toBeHidden(); // typing follows at once
});

test('an agent that sends no names still lists the serials', async ({ page }) => {
  await open(page, { info: { devices: ['R5CT0XYZ', 'emulator-5554'], deviceEntries: undefined } });
  await expect(page.locator('#serial option')).toHaveText(['All connected devices', 'R5CT0XYZ', 'emulator-5554']);
  await expect(page.locator('#ignoreDevice option')).toHaveText(['R5CT0XYZ', 'emulator-5554']);
  await expect(page.locator('#phoneMissing')).toBeHidden();
  await expect(page.locator('#ignoredDeviceNames')).toBeHidden();
});

test('Phone to use warns when it names a phone that is not connected', async ({ page }) => {
  await open(page, { info: TWICE, config: { deviceSerial: 'R5CT0XYZ' } });
  await expect(page.locator('#serial option[value="R5CT0XYZ"]')).toHaveText('R5CT0XYZ (not connected)');
  const warning = page.locator('#phoneMissing');
  await expect(warning).toBeVisible();
  await expect(warning).toContainText('“Phone to use” is set to R5CT0XYZ, which is not connected right now.');
  await expect(warning).toContainText('no other phone is set up or updated');
  // choosing a connected phone (or all of them) takes the warning away before anything is saved
  await page.selectOption('#serial', ADDRESS);
  await expect(warning).toBeHidden();
  await page.selectOption('#serial', 'R5CT0XYZ');
  await expect(warning).toBeVisible();
  await page.selectOption('#serial', '');
  await expect(warning).toBeHidden();
});

test('a USB serial saved while the phone is attached only over Wi-Fi is missing, though its serial number is listed', async ({ page }) => {
  // not remembered: it is used only under the exact adb serial that is saved, so the other listing does not count
  await open(page, { info: TWICE, config: { deviceSerial: 'R58M12345' } });
  await expect(page.locator('#serial option[value="R58M12345"]')).toHaveText('R58M12345 (not connected)');
  await expect(page.locator('#phoneMissing')).toContainText('“Phone to use” is set to R58M12345, which is not connected');
});

test('a remembered phone chosen by its serial number is missing only while it is not connected, and is named', async ({ page }) => {
  const remembered = (state) => ({
    devices: ['DEMO0001'], deviceEntries: [{ serial: 'DEMO0001', serials: ['DEMO0001'], name: null, model: null, hw: null }],
    wifiAdb: { autoConnect: true, phones: [{ hwSerial: 'R58M12345', name: 'Pixel 8', endpoint: ADDRESS, autoConnect: true, prefer: 'auto',
      state, via: null, suppressed: false, errorKind: null, retryInSeconds: 0 }] },
  });
  await open(page, { info: remembered('reconnecting'), config: { deviceSerial: 'R58M12345' } });
  await expect(page.locator('#serial')).toHaveValue('R58M12345');
  await expect(page.locator('#phoneMissing')).toContainText('“Phone to use” is set to Pixel 8 · R58M12345, which is not connected');
  await page.evaluate((info) => {
    const before = window.fetch;
    window.fetch = async (input, init) => {
      if (!String(input).endsWith('/api/info')) return before(input, init);
      return new Response(JSON.stringify({ ...(await (await before(input, init)).json()), ...info }), { status: 200, headers: { 'Content-Type': 'application/json' } });
    };
  }, { ...remembered('connected'), devices: ['DEMO0001', ADDRESS], deviceEntries: [
    { serial: 'DEMO0001', serials: ['DEMO0001'], name: null, model: null, hw: null },
    { serial: ADDRESS, serials: [ADDRESS], name: 'Pixel 8', model: 'Pixel 8', hw: 'R58M12345' }] });
  await page.evaluate(() => loadInfo());
  await expect(page.locator('#phoneMissing')).toBeHidden();
});

test('the Phones card shows each phone\'s app version, and none for a phone that has not sent one', async ({ page }) => {
  const now = Date.now();
  await open(page, { phones: [
    { id: 'aaaa1111', model: 'UMIDIGI BISON', lastSeen: now - 1000, via: 'USB', webView: null, name: null, pages: null, appVersion: '0.11.2' },
    { id: 'bbbb2222', model: 'samsung SM-X200', lastSeen: now - 2000, via: 'Wi-Fi', webView: null, name: null, pages: null, appVersion: '0.9.25+local' },
    { id: 'cccc3333', model: 'Pixel 9', lastSeen: now - 3000, via: 'Wi-Fi', webView: null, name: null, pages: null },
  ] });
  await page.evaluate(() => loadPhones());
  const rows = page.locator('#phoneList .phone-row');
  await expect(rows).toHaveCount(3);
  await expect(rows.nth(0).locator('[data-field="appVersion"]')).toHaveText('App 0.11.2');
  await expect(rows.nth(1).locator('[data-field="appVersion"]')).toHaveText('App 0.9.25+local');
  await expect(rows.nth(2).locator('[data-field="appVersion"]')).toHaveCount(0);
});

test('the new messages are translated', async ({ page }) => {
  await open(page, { language: 'de', info: TWICE, config: { deviceSerial: 'R5CT0XYZ', ignoredDeviceSerials: ['emulator-5554'] },
    phones: [{ id: 'aaaa1111', model: 'UMIDIGI BISON', lastSeen: Date.now(), via: 'USB', webView: null, name: null, pages: null, appVersion: '0.11.2' }] });
  await expect(page.locator('#phoneMissing')).toContainText('„Verwendetes Telefon“ ist auf R5CT0XYZ gesetzt');
  await expect(page.locator('#ignoredDeviceNames')).toHaveText('Jetzt angeschlossene ignorierte Geräte: sdk_gphone64 · emulator-5554');
  await page.evaluate(() => loadPhones());
  await expect(page.locator('#phoneList [data-field="appVersion"]')).toHaveText('App 0.11.2');
});
