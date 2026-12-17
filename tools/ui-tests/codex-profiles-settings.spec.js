// Extra Codex profiles are edited as rows (a label and a CODEX_HOME folder) with add and remove buttons, and what
// the rows hold is what the page saves.
const { test, expect } = require('@playwright/test');

async function seed(page, homes) {
  await page.goto('/panel/style.css');
  await page.evaluate((c) => localStorage.setItem('pb-demo-config', JSON.stringify(c)), {
    display: { language: 'en', theme: 'default' },
    pages: [],
    codexBar: { providers: ['claude', 'codex'], rotate: true, pageSize: 2, rotateInterval: 8, extraCodexHomes: homes },
  });
  await page.goto('/settings/#general');
}

test('profiles can be added, edited and removed, and are saved as label and folder', async ({ page }) => {
  await seed(page, [{ label: 'work', dir: '~/.codex-work' }]);
  const rows = page.locator('#codexHomeList .cdir-row');
  await expect(rows).toHaveCount(1);
  await expect(rows.nth(0).locator('input').nth(1)).toHaveValue('~/.codex-work');
  // grouped under the Other accounts heading, with its strings from locale-zz-codex-profiles.js
  const field = page.locator('.field', { has: page.locator('#codexHomeList') });
  await expect(field.locator('label').first()).toHaveText('Other accounts');
  await expect(page.locator('#codexHomeAdd')).toHaveText('＋ Add a profile');

  await page.locator('#codexHomeAdd').click();
  await expect(rows).toHaveCount(2);
  await rows.nth(1).locator('input').nth(0).fill('personal');
  await rows.nth(1).locator('input').nth(1).fill(' ~/.codex-personal ');
  await rows.nth(0).getByRole('button').click(); // remove "work"
  await expect(rows).toHaveCount(1);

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
  expect(saved.codexBar.extraCodexHomes).toEqual([{ label: 'personal', dir: '~/.codex-personal' }]);
});

test('the add button hides at ten profiles', async ({ page }) => {
  await seed(page, Array.from({ length: 9 }, (_, i) => ({ label: 'p' + i, dir: '~/.codex-' + i })));
  await expect(page.locator('#codexHomeAdd')).toBeVisible();
  await page.locator('#codexHomeAdd').click();
  await expect(page.locator('#codexHomeList .cdir-row')).toHaveCount(10);
  await expect(page.locator('#codexHomeAdd')).toBeHidden();
});
