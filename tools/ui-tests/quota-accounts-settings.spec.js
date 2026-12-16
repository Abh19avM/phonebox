// The other accounts of the plans that are read with an API key are edited as rows (a provider, a label and a key)
// with add and remove buttons, and what the rows hold is what the page saves.
const { test, expect } = require('@playwright/test');

async function seed(page, accounts) {
  await page.goto('/panel/style.css');
  await page.evaluate((c) => localStorage.setItem('pb-demo-config', JSON.stringify(c)), {
    display: { language: 'en', theme: 'default' },
    pages: [],
    quotaAccounts: accounts,
  });
  await page.goto('/settings/#general');
}

test('accounts can be added, edited and removed, and are saved as provider, label and key', async ({ page }) => {
  await seed(page, [{ provider: 'zai', label: 'work', apiKeySet: true }]);
  const rows = page.locator('#quotaAccountList .qacct-row');
  await expect(rows).toHaveCount(1);
  await expect(rows.nth(0).locator('select')).toHaveValue('zai');
  await expect(rows.nth(0).locator('input[type=text]')).toHaveValue('work');
  // the key is write-only: the page shows a placeholder, never the key itself
  await expect(rows.nth(0).locator('input[type=password]')).toHaveValue('');
  await expect(rows.nth(0).locator('input[type=password]')).toHaveAttribute('placeholder', '••••••••');

  await page.locator('#quotaAccountAdd').click();
  await expect(rows).toHaveCount(2);
  await rows.nth(1).locator('select').selectOption('ollama');
  await rows.nth(1).locator('input[type=text]').fill('personal');
  await rows.nth(1).locator('input[type=password]').fill('secret-key');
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
  expect(saved.quotaAccounts).toEqual([{ provider: 'ollama', label: 'personal', apiKey: 'secret-key' }]);
});

test('changing the provider clears the saved-key placeholder', async ({ page }) => {
  await seed(page, [{ provider: 'zai', label: 'work', apiKeySet: true }]);
  const row = page.locator('#quotaAccountList .qacct-row').first();
  await expect(row.locator('input[type=password]')).toHaveAttribute('placeholder', '••••••••');
  await row.locator('select').selectOption('ollama');
  await expect(page.locator('#quotaAccountList .qacct-row').first().locator('input[type=password]')).toHaveAttribute('placeholder', '');
});

test('changing the provider clears a typed key too', async ({ page }) => {
  await seed(page, [{ provider: 'zai', label: 'work', apiKeySet: true }]);
  const row = page.locator('#quotaAccountList .qacct-row').first();
  await row.locator('input[type=password]').fill('typed-for-zai');
  await expect(row.locator('input[type=password]')).toHaveValue('typed-for-zai');
  await row.locator('select').selectOption('ollama');
  const after = page.locator('#quotaAccountList .qacct-row').first();
  await expect(after.locator('input[type=password]')).toHaveValue('');
  await expect(after.locator('input[type=password]')).toHaveAttribute('placeholder', '');
});

test('without an account the page offers only the button that adds one', async ({ page }) => {
  await seed(page, []);
  await expect(page.locator('#quotaAccountList .qacct-row')).toHaveCount(0);
  await expect(page.locator('#quotaAccountAdd')).toBeVisible();
});
