const { test, expect } = require('@playwright/test');

test('Windows MCP is opt-in, and only copies the private address after saving', async ({ page }) => {
  await page.goto('/panel/style.css');
  await page.evaluate(() => localStorage.setItem('pb-demo-config', JSON.stringify({
    display: { language: 'en', theme: 'default' }, pages: [], claude: { phoneApprovals: true },
  })));
  await page.goto('/settings/#general');
  const optIn = page.locator('[data-bind="claude.codexQuestions"]');
  const typed = page.locator('[data-bind="claude.codexTypedAnswers"]');
  const copy = page.locator('#codexMcpCopy');
  const status = page.locator('#codexMcpState');
  await expect(optIn).not.toBeChecked();
  await expect(typed).toBeHidden();
  await optIn.check();
  await expect(typed).toBeVisible();
  await expect(typed).not.toBeChecked();
  await expect(page.locator('#codexQuestionDetails')).toContainText('The caller receives the text');
  await copy.click();
  await expect(status).toBeEmpty();
  await page.locator('#save').click();
  await expect(page.locator('#save')).toBeDisabled();
  await copy.click();
  await expect(status).toHaveText('Copied');
  await expect(page.locator('#codexMcp')).not.toContainText('?key=');
  await page.locator('label.switch:has([data-bind="claude.phoneApprovals"])').click();
  await expect(copy).toBeDisabled();
  await optIn.uncheck();
  await expect(copy).toBeHidden();
});

for (const os of ['linux', 'macos']) {
  test('Windows MCP controls stay hidden on simulated ' + os, async ({ page }) => {
    await page.addInitScript(os => { window.__demoOs = os; }, os);
    await page.goto('/settings/#general');
    await expect(page.locator('#codexHookBtn')).toBeVisible();
    await expect(page.locator('#codexMcp')).toBeHidden();
  });
}
