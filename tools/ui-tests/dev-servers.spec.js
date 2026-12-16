// Development servers: cards by default (the grid the widget drew before), a list as the `layout` option, and in both only the
// action the server's state allows, so a Stop never shows for a server that is not running. Against the web demo,
// whose agent reports a server control as Running after a start and Stopped after a stop.
const { test, expect } = require('@playwright/test');

const SERVERS = [
  { id: 'web', label: 'Web dev server', kind: 'server', target: 'web' },
  { id: 'api', label: 'API dev server', kind: 'server', target: 'api' },
];

async function show(page, options = {}) {
  await page.goto('/panel/style.css');
  await page.evaluate(({ options, actions }) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, shortcuts: [], controls: { actions },
      pages: [{ id: 'dev', title: 'Dev', widgets: [{ id: 'servers', type: 'dev-servers', x: 0, y: 0, w: 12, h: 4, options }] }] }));
  }, { options, actions: SERVERS });
  await page.goto('/panel/');
  const box = page.locator('.dev-servers');
  await expect(box).toBeVisible();
  return box;
}

// States the demo agent never reports (an exit code, a time-out, a stop still in progress), per control id.
async function reportStates(page, states) {
  await page.evaluate((states) => {
    window.__devStates = states;
    if (window.__devWrapped) return;
    window.__devWrapped = true;
    const orig = window.fetch.bind(window);
    window.fetch = async (url, init) => {
      const response = await orig(url, init);
      if (!String(url).includes('/controls/state')) return response;
      const data = await response.clone().json();
      for (const a of data.actions || []) if (a.id in window.__devStates) a.state = window.__devStates[a.id];
      return Response.json(data);
    };
  }, states);
}

test('cards are the default, also for a widget saved before the layout option, and the card is the only switch: Start while idle, Stop while running', async ({ page }) => {
  const box = await show(page, { title: '' });
  await expect(box).toHaveClass(/dev-cards/);
  await expect(box.getByRole('button')).toHaveCount(2);
  const web = box.getByRole('button', { name: /^Web dev server/ });
  await expect(web).toHaveAccessibleName('Web dev server · Not started · Start');
  await web.click();
  await expect(web).toHaveAccessibleName('Web dev server · Running · Stop');
  await expect(web).toHaveClass(/is-on/);
  await expect(web).toHaveCSS('background-color', 'rgba(52, 211, 153, 0.22)');
  await expect(box.getByRole('button', { name: /^API dev server/ })).toHaveAccessibleName('API dev server · Not started · Start');
  await web.click();
  await expect(web).toHaveAccessibleName('Web dev server · Stopped · Start');
  await expect(web).not.toHaveClass(/is-on/);
});

test('the list layout gives each server Start while idle and Stop only while it runs', async ({ page }) => {
  const box = await show(page, { layout: 'list' });
  await expect(box).toHaveClass(/dev-rows/);
  await expect(box.getByRole('button', { name: /^Stop / })).toHaveCount(0);
  await box.getByRole('button', { name: 'Start Web dev server' }).click();
  await expect(box.getByRole('button', { name: 'Stop Web dev server' })).toBeVisible();
  await expect(box.getByRole('button', { name: 'Start Web dev server' })).toHaveCount(0);
  await expect(box.getByRole('button', { name: 'Start API dev server' })).toBeVisible();
  await expect(box.locator('.dev-row').first()).toContainText('Running');
  await box.getByRole('button', { name: 'Stop Web dev server' }).click();
  await expect(box.getByRole('button', { name: 'Start Web dev server' })).toBeVisible();
  await expect(box.locator('.dev-row').first()).toContainText('Stopped');
});

test('a server that ended reads as stopped, with its exit code or the time-out', async ({ page }) => {
  const box = await show(page, { layout: 'list' });
  await reportStates(page, { web: 'Failed (1)', api: 'Timed out' });
  const rows = box.locator('.dev-row');
  await expect(rows.nth(0)).toContainText('Stopped (Exit code 1)');
  await expect(rows.nth(0)).toHaveClass(/dev-err/);
  await expect(rows.nth(1)).toContainText('Stopped (Timed out)');
  await reportStates(page, { web: 'Completed', api: 'Failed to start' });
  await expect(rows.nth(0)).toContainText('Stopped (Exit code 0)');
  await expect(rows.nth(0)).not.toHaveClass(/dev-err/);
  await expect(rows.nth(1)).toContainText('Failed to start');
  await expect(box.getByRole('button', { name: /^Start / })).toHaveCount(2);
});

test('a stop reads Stopping until the agent no longer reports the server running', async ({ page }) => {
  const box = await show(page, { layout: 'list' });
  await reportStates(page, { web: 'Running' });
  const stop = box.getByRole('button', { name: 'Stop Web dev server' });
  await stop.click();
  await expect(box.locator('.dev-row').first()).toContainText('Stopping');
  await expect(stop).toBeDisabled();
  await reportStates(page, { web: 'Stopped' });
  await expect(box.getByRole('button', { name: 'Start Web dev server' })).toBeEnabled();
  await expect(box.locator('.dev-row').first()).toContainText('Stopped');
});

test('a stop the agent never confirms reads Stopping for ten seconds, then the server can be stopped again', async ({ page }) => {
  await page.clock.install({ time: new Date('2026-01-01T12:00:00Z') });
  const box = await show(page, { layout: 'list' });
  await reportStates(page, { web: 'Running' });
  // From here only runFor moves the time, so an assertion that waits and retries cannot carry it past the ten seconds.
  await page.clock.pauseAt(await page.evaluate(() => Date.now() + 1000));
  const row = box.locator('.dev-row').first();
  const stop = box.getByRole('button', { name: 'Stop Web dev server' });
  await stop.click();
  await expect(row).toContainText('Stopping');
  await page.clock.runFor(8_000);
  await expect(row).toContainText('Stopping');
  await expect(stop).toBeDisabled();
  // past the ten seconds the agent's own word counts again: still running, so Stop is offered once more
  await page.clock.runFor(3_000);
  await expect(row).toContainText('Running');
  await expect(stop).toBeEnabled();
  await stop.click();
  await expect(row).toContainText('Stopping');
});

test('custom card colours tint the cards only in the cards layout with the option on', async ({ page }) => {
  let box = await show(page, { customColors: true, runningColor: '#a855f7', stoppedColor: '#3b82f6' });
  await expect(box).toHaveClass(/dev-custom/);
  const web = box.getByRole('button', { name: /^Web dev server/ });
  // worked out as rgba in the panel, not with color-mix(), which WebViews before Chromium 111 drop
  await expect(web).toHaveCSS('background-color', 'rgba(59, 130, 246, 0.22)');
  await web.click();
  await expect(web).toHaveAccessibleName('Web dev server · Running · Stop');
  await expect(web).toHaveCSS('background-color', 'rgba(168, 85, 247, 0.22)');

  box = await show(page, { layout: 'list', customColors: true, runningColor: '#a855f7' });
  await expect(box).not.toHaveClass(/dev-custom/);
  box = await show(page, { runningColor: '#a855f7' });
  await expect(box).not.toHaveClass(/dev-custom/);
});

test('the editor offers the card colours only for the cards layout with custom colours on', async ({ page }) => {
  await page.goto('/settings/#pages');
  await page.waitForFunction(() => typeof optionShown === 'function' && typeof widgetDef === 'function' && widgetDef('dev-servers'));
  const shown = (options) => page.evaluate((options) => {
    const d = widgetDef('dev-servers');
    return d.options.filter((o) => optionShown({ type: 'dev-servers', options }, d, o)).map((o) => o.key);
  }, options);
  expect(await shown({})).toEqual(['title', 'layout', 'customColors']);
  expect(await shown({ customColors: true })).toEqual(['title', 'layout', 'customColors', 'runningColor', 'stoppedColor']);
  // a colour hangs off the switch, and the switch off the layout: the list layout hides both, even with the switch on
  expect(await shown({ layout: 'list', customColors: true })).toEqual(['title', 'layout']);
});

test('a keyboard user starts and stops a server from a card, and keeps the focus on it', async ({ page }) => {
  const box = await show(page);
  const web = box.getByRole('button', { name: /^Web dev server/ });
  await web.focus();
  await page.keyboard.press('Enter');
  // the card is drawn again with the new state; the focus moves to it, so its name is read out with that state
  await expect(page.locator(':focus')).toHaveAccessibleName('Web dev server · Running · Stop');
  await page.keyboard.press('Space');
  await expect(page.locator(':focus')).toHaveAccessibleName('Web dev server · Stopped · Start');
  await page.keyboard.press('Tab');
  await expect(page.locator(':focus')).toHaveAccessibleName('API dev server · Not started · Start');
});

test('in the list a server button is described by its state, and Stopping keeps the focus', async ({ page }) => {
  const box = await show(page, { layout: 'list' });
  await reportStates(page, { web: 'Running', api: 'Failed (1)' });
  const stop = box.getByRole('button', { name: 'Stop Web dev server' });
  await expect(stop).toHaveAccessibleDescription('Running');
  await expect(box.getByRole('button', { name: 'Start API dev server' })).toHaveAccessibleDescription('Stopped (Exit code 1)');
  await stop.focus();
  await page.keyboard.press('Enter');
  const focused = page.locator(':focus');
  await expect(focused).toHaveAccessibleDescription('Stopping');
  await expect(focused).toHaveAttribute('aria-disabled', 'true');
  await reportStates(page, { web: 'Stopped', api: 'Failed (1)' });
  await expect(focused).toHaveAccessibleName('Start Web dev server');
  await expect(focused).toHaveAccessibleDescription('Stopped');
});

test('options that name each other in a loop (a plugin may define one) do not hang the editor', async ({ page }) => {
  await page.goto('/settings/#pages');
  await page.waitForFunction(() => typeof optionShown === 'function');
  const shown = (values) => page.evaluate((values) => {
    const d = { options: [
      { key: 'a', type: 'bool', default: true, showWhen: { key: 'b', is: true } },
      { key: 'b', type: 'bool', default: true, showWhen: { key: 'a', is: true } },
      { key: 'c', type: 'bool', default: false, showWhen: { key: 'a', is: true } },
    ] };
    return d.options.map((o) => optionShown({ type: 'plugin', options: values }, d, o));
  }, values);
  // the loop is cut, so each call returns; past the cut only the values count
  expect(await shown({ a: true, b: true })).toEqual([true, true, true]);
  // a needs b (off), so it hides, and b and c hang off the hidden a
  expect(await shown({ a: true, b: false })).toEqual([false, false, false]);
});
