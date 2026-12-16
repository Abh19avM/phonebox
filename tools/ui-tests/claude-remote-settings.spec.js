// Claude Code on other machines: one named key per machine, made on save, removable on its own; Set up shows the line
// that writes the key on that machine (shortened on screen) and the hooks, which hold no key.
const { test, expect } = require('@playwright/test');

const KEY = 'demoKeyAbcdefghijklmnopqrstuvwxyz0123456789';

async function seed(page, claude, lan = { enabled: true }) {
  await page.goto('/panel/style.css');
  await page.evaluate((c) => localStorage.setItem('pb-demo-config', JSON.stringify(c)), {
    display: { language: 'en', theme: 'default' },
    pages: [],
    lan,
    claude,
  });
  await page.goto('/settings/#general');
}

test('the machines stay hidden until the switch is on', async ({ page }) => {
  await seed(page, { remoteHooks: false, remoteMachines: [] });
  await expect(page.locator('#claudeRemote')).toBeHidden();
  await page.locator('[data-bind="claude.remoteHooks"]').check();
  await expect(page.locator('#claudeRemote')).toBeVisible();
  await expect(page.locator('#claudeRemote')).toContainText('No machine yet');
});

test('without Wi-Fi & Tailscale the section says to turn it on first', async ({ page }) => {
  await seed(page, { remoteHooks: true, remoteMachines: [] }, { enabled: false });
  await expect(page.locator('#claudeRemote')).toContainText('Wi-Fi & Tailscale');
  await expect(page.locator('#claudeRemote button')).toHaveCount(0);
});

test('a machine added and saved gets its own key, and Set up shows the hooks without it', async ({ page }) => {
  await seed(page, { remoteHooks: true, remoteMachines: [] });
  const box = page.locator('#claudeRemote');
  await box.getByRole('button', { name: /Add a machine/ }).click();
  await box.locator('input[type=text]').last().fill('nas');
  // nothing to set up before the key exists
  await expect(box.getByRole('button', { name: 'Set up' })).toBeDisabled();
  await page.locator('#save').click();
  await expect(page.locator('#toast')).toHaveText(/^Saved/);

  await expect(box.locator('input[type=text]')).toHaveValue('nas');
  await box.getByRole('button', { name: 'Set up' }).click();
  const line = box.locator('code.cmdline');
  await expect(line).toContainText("printf 'Authorization: Bearer %s\\n'");
  await expect(line).toContainText('~/.claude/phonebox-hook.key');
  // a subshell (the umask does not stay set), an older file removed, and the mode made sure of
  await expect(line).toHaveText(/^\(umask 077; mkdir -p ~\/\.claude && rm -f ~\/\.claude\/phonebox-hook\.key && printf .* && chmod 600 ~\/\.claude\/phonebox-hook\.key\)$/);
  const stored = await page.evaluate(() => JSON.parse(localStorage.getItem('pb-demo-config')).claude.remoteMachines[0].key);
  expect(stored.length).toBeGreaterThanOrEqual(32);
  await expect(line).not.toContainText(stored); // only its start is on screen
  const hooks = await box.locator('pre').textContent();
  expect(hooks).toContain('--pinnedpubkey');
  expect(hooks).not.toContain('Bearer');
  expect(hooks).not.toContain(stored);
  // the address picked is the one the hooks call
  await box.locator('select').selectOption('100.101.102.103');
  await expect(box.locator('pre')).toContainText('https://100.101.102.103:8766/api/hooks/claude/permission');
});

test('New key and Remove change one machine only, and the save keeps the other key as it is', async ({ page }) => {
  await seed(page, { remoteHooks: true, remoteMachines: [
    { id: 'aaaaaaaaaaaa', name: 'nas', key: KEY },
    { id: 'bbbbbbbbbbbb', name: 'vm', key: KEY.replace('demo', 'vmvm') },
    { id: 'cccccccccccc', name: 'pi', key: KEY.replace('demo', 'pipi') },
  ] });
  const box = page.locator('#claudeRemote');
  const rows = box.locator('.row:has(input[type=text])');
  await expect(rows).toHaveCount(3);
  await rows.nth(1).getByRole('button', { name: 'New key' }).click();
  await rows.nth(2).getByRole('button', { name: 'Remove' }).click();
  await expect(rows).toHaveCount(2);
  await page.evaluate(() => {
    const original = window.fetch;
    window.__savedBodies = [];
    window.fetch = (url, options) => {
      if (String(url).includes('/api/settings') && options?.method === 'PUT') window.__savedBodies.push(options.body);
      return original(url, options);
    };
  });
  await page.locator('#save').click();
  await expect(page.locator('#toast')).toHaveText(/^Saved/);
  const saved = JSON.parse((await page.evaluate(() => window.__savedBodies))[0]);
  expect(saved.claude.remoteMachines).toEqual([
    { id: 'aaaaaaaaaaaa', name: 'nas', key: KEY },
    { id: 'bbbbbbbbbbbb', name: 'vm', key: '' }, // made anew by the agent
  ]);
});
