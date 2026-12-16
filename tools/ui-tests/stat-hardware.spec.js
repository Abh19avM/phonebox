const { test, expect } = require('@playwright/test');

// "Show the model and more sensors" (details) on a CPU or GPU Metric tile: the model goes into the label, so the line
// below holds the sensors; the GPU tile adds a line for memory and clock. Off (the default), the tile is unchanged.
// The demo reports a Ryzen 9 7950X and an RTX 4080.
async function show(page, widgets) {
  await page.goto('/panel/style.css');
  await page.evaluate((widgets) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, shortcuts: [],
      pages: [{ id: 'metrics', title: 'Metrics', widgets }] }));
  }, widgets);
  await page.goto('/panel/');
}

/** A state from the agent with these CPU and GPU fields; its ts stays ahead of the demo's own states. */
const report = (page, pc) => page.evaluate(async (pc) => {
  const m = await import('/panel/main.js');
  const gpu = pc.gpu ? { ...m.D.state.pc.gpu, ...pc.gpu } : m.D.state.pc.gpu;
  m.applyState({ ...m.D.state, ts: Date.now() + 8000, pc: { ...m.D.state.pc, ...pc, gpu, gpus: [gpu] } });
}, pc);

const fits = (locator) => locator.evaluate((e) => getComputedStyle(e).display !== 'none' && e.scrollWidth <= e.clientWidth + 1);

test('home-size CPU and GPU tiles carry the model, the sensors and the GPU memory without cutting text', async ({ page }) => {
  await show(page, [
    { id: 'cpu', type: 'stat', x: 0, y: 4, w: 3, h: 2, options: { metric: 'cpu', details: true } },
    { id: 'gpu', type: 'stat', x: 3, y: 4, w: 3, h: 2, options: { metric: 'gpu', details: true } },
  ]);
  const cpu = page.locator('.w-stat').nth(0), gpu = page.locator('.w-stat').nth(1);
  await expect(cpu.locator('.t-label')).toHaveText('CPU · Ryzen 9 7950X');
  await expect(cpu.locator('.t-sub')).toHaveText(/^\d+°C · \d+ W$/);
  await expect(gpu.locator('.t-label')).toHaveText('GPU · RTX 4080');
  await expect(gpu.locator('.t-sub').first()).toHaveText(/^\d+°C · \d+ W · Fan 34%$/);
  await expect(gpu.locator('.t-sub2')).toHaveText(/^\d+(\.\d)?\/16 GB · 2520 MHz$/);
  for (const line of [cpu.locator('.t-label'), cpu.locator('.t-sub'), gpu.locator('.t-label'), gpu.locator('.t-sub').first(), gpu.locator('.t-sub2')])
    expect(await fits(line)).toBe(true);
});

test('with the option off the tiles are the plain ones', async ({ page }) => {
  await show(page, [
    { id: 'cpu', type: 'stat', x: 0, y: 4, w: 3, h: 2, options: { metric: 'cpu' } },
    { id: 'gpu', type: 'stat', x: 3, y: 4, w: 3, h: 2, options: { metric: 'gpu', details: false } },
    { id: 'ram', type: 'stat', x: 6, y: 4, w: 3, h: 2, options: { metric: 'ram', details: true } },
  ]);
  const tiles = page.locator('.w-stat');
  await expect(tiles.nth(0).locator('.t-label')).toHaveText('CPU');
  await expect(tiles.nth(1).locator('.t-label')).toHaveText('GPU');
  await expect(page.locator('.stat-named, .t-sub2')).toHaveCount(0);
  // the line below is METRICS' own, as on a tile from before the option
  const expected = await page.evaluate(async () => {
    const m = await import('/panel/main.js');
    return ['cpu', 'gpu', 'ram'].map((k) => m.METRICS[k].sub?.(m.D.state) || ' ');
  });
  for (const [i, text] of expected.entries()) await expect(tiles.nth(i).locator('.t-sub')).toHaveText(text);
});

test('a tile without a metric is the CPU tile, with the option too', async ({ page }) => {
  await show(page, [{ id: 'cpu', type: 'stat', x: 0, y: 4, w: 3, h: 2, options: { details: true } }]);
  await expect(page.locator('.w-stat .t-label')).toHaveText('CPU · Ryzen 9 7950X');
  await expect(page.locator('.w-stat .t-sub')).toHaveText(/^\d+°C · \d+ W$/);
});

test('a one-row GPU tile drops the memory line', async ({ page }) => {
  await show(page, [{ id: 'gpu', type: 'stat', x: 0, y: 0, w: 3, h: 1, options: { metric: 'gpu', details: true } }]);
  await expect(page.locator('.w-stat .t-label')).toHaveText('GPU · RTX 4080');
  await expect(page.locator('.w-stat .t-sub2')).toBeHidden();
});

test('a GPU that reports only memory shows it once', async ({ page }) => {
  await show(page, [{ id: 'gpu', type: 'stat', x: 0, y: 4, w: 3, h: 2, options: { metric: 'gpu', details: true } }]);
  // an Apple GPU: load and memory, no temperature, power, fan or clock
  await report(page, { gpu: { name: 'Apple M2', util: 20, vramUsed: 3, vramTotal: 16, temp: null, power: null, powerPct: null, fan: null, fanRpm: null, clock: null } });
  const tile = page.locator('.w-stat');
  await expect(tile.locator('.t-label')).toHaveText('GPU · Apple M2');
  await expect(tile.locator('.t-sub').first()).toHaveText(/GB/);
  await expect(tile.locator('.t-sub2')).not.toHaveText(/GB/);
});

test('Intel processor names come down to the model', async ({ page }) => {
  await show(page, [{ id: 'cpu', type: 'stat', x: 0, y: 4, w: 3, h: 2, options: { metric: 'cpu', details: true } }]);
  const names = {
    'Intel(R) Core(TM) i7-9700K CPU @ 3.60GHz': 'Core i7-9700K',
    '12th Gen Intel(R) Core(TM) i7-12700K': 'Core i7-12700K',
    '13th Gen Intel(R) Core(TM) i9-13900KF': 'Core i9-13900KF',
    'Intel(R) Core(TM) Ultra 7 155H': 'Core Ultra 7 155H',
    'Intel(R) Xeon(R) CPU E5-2680 v4 @ 2.40GHz': 'Xeon E5-2680 v4',
    'Intel(R) Pentium(R) CPU G4560 @ 3.50GHz': 'Pentium G4560',
    'AMD Ryzen 9 7950X 16-Core Processor': 'Ryzen 9 7950X',
    'AMD Ryzen 5 PRO 4650G with Radeon Graphics': 'Ryzen 5 PRO 4650G',
    'AMD Ryzen AI 9 HX 370 w/ Radeon 890M': 'Ryzen AI 9 HX 370',
    'Apple M2 Pro': 'Apple M2 Pro',
  };
  const models = await page.evaluate(async (names) => {
    const { cpuModel } = await import('/panel/main.js');
    return Object.fromEntries(Object.keys(names).map((n) => [n, cpuModel(n)]));
  }, names);
  expect(models).toEqual(names);
  await report(page, { cpuName: '12th Gen Intel(R) Core(TM) i7-12700K' });
  const label = page.locator('.w-stat .t-label');
  await expect(label).toHaveText('CPU · Core i7-12700K');
  expect(await fits(label)).toBe(true);
});

test('the widget editor offers the option for the CPU and GPU metrics only', async ({ page }) => {
  await page.goto('/settings/#pages');
  await page.waitForFunction(() => cfg && cfg.pages);
  await page.evaluate(() => {
    const p = curPage();
    p.widgets.push({ id: 'stat-details-test', type: 'stat', x: 0, y: 0, w: 3, h: 2, options: { metric: 'ram' } });
    selWidget = p.widgets.length - 1;
    renderInspector();
  });
  const inspector = page.locator('#inspector');
  const details = inspector.getByRole('checkbox', { name: 'Show the model and more sensors' });
  const metric = inspector.locator('.field', { has: page.getByText('Metric', { exact: true }) }).locator('select');
  await expect(details).toHaveCount(0);
  await metric.selectOption('cpu');
  await expect(details).not.toBeChecked();
  await details.check();
  await expect.poll(() => page.evaluate(() => curPage().widgets[selWidget].options)).toMatchObject({ metric: 'cpu', details: true });
  await metric.selectOption('gpu');
  await expect(details).toBeChecked();
  await metric.selectOption('net');
  await expect(details).toHaveCount(0);
});
