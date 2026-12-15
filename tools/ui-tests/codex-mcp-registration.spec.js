const { test, expect } = require('@playwright/test');

test('MCP installation requires saved opt-in and can be removed after switching questions off', async ({ page }) => {
  await page.goto('/panel/style.css');
  await page.evaluate(() => localStorage.setItem('pb-demo-config', JSON.stringify({
    display: { language: 'en', theme: 'default' }, pages: [], claude: { phoneApprovals: true },
  })));
  await page.goto('/settings/#general');
  const optIn = page.locator('[data-bind="claude.codexQuestions"]');
  const button = page.locator('#codexMcpBtn');
  const launch = page.locator('#codexMcpLaunch');
  await page.locator('#codexMcpRegistration summary').click();
  await expect(page.locator('#codexMcpCliState')).toHaveText('Not installed');
  await expect(button).toHaveText('Install MCP');
  await expect(button).toBeDisabled();
  await expect(launch).toBeHidden();
  await expect(page.locator('#codexQuestionDetails')).toBeHidden();
  await optIn.check();
  await expect(page.locator('#codexQuestionDetails')).toBeVisible();
  await button.click();
  await expect(page.locator('#codexMcpCliState')).toHaveText('Not installed');
  await page.locator('#save').click();
  await expect(page.locator('#save')).toBeDisabled();
  await button.click();
  await expect(button).toHaveText('Remove MCP');
  await expect(launch).toBeVisible();
  await expect(launch).toContainText('$env:PHONEBOX_MCP_KEY');
  await expect(page.locator('#codexMcpRegistration')).not.toContainText('?key=');
  await optIn.uncheck();
  await expect(launch).toBeHidden();
  await page.locator('#save').click();
  await expect(page.locator('#save')).toBeDisabled();
  let removalPrompt;
  page.once('dialog', dialog => {
    removalPrompt = dialog.message();
    return dialog.dismiss();
  });
  await button.click();
  expect(removalPrompt).toContain('including settings the CLI does not show');
  await expect(button).toHaveText('Remove MCP');
  page.once('dialog', dialog => dialog.accept());
  await button.click();
  await expect(page.locator('#codexMcpCliState')).toHaveText('Not installed');
  await expect(button).toHaveText('Install MCP');
  await expect(button).toBeDisabled();
});

test('registration checks run on expansion and hide actions for a missing CLI, conflict or error', async ({ page }) => {
  await page.goto('/settings/#general');
  const summary = page.locator('#codexMcpRegistration summary');
  await expect(summary).toBeVisible();
  await page.evaluate(() => {
    const original = window.fetch;
    window.registrationCalls = [];
    window.fetch = (url, options) => {
      if (!String(url).includes('/api/codex/mcp/registration')) return original(url, options);
      window.registrationCalls.push([url, options.method]);
      return Promise.resolve(Response.json({ state: window.nextState }));
    };
  });
  for (const [state, message] of [['missing', 'Requires Codex CLI 0.174.0 or later.'],
    ['conflict', 'The phonebox entry differs or is disabled. Check it in Codex.'],
    ['failed', 'Cannot manage MCP. Check the Codex CLI.']]) {
    await page.evaluate(s => { window.nextState = s; }, state);
    await summary.click();
    await expect(page.locator('#codexMcpCliState')).toHaveText(message);
    await expect(page.locator('#codexMcpBtn')).toBeHidden();
    await summary.click();
  }
  expect(await page.evaluate(() => window.registrationCalls)).toEqual(
    Array(3).fill(['/api/codex/mcp/registration/status', 'POST']));
});

test('saving both opt-ins after a disabled install refreshes status without retrying the install', async ({ page }) => {
  await page.goto('/panel/style.css');
  await page.evaluate(() => localStorage.setItem('pb-demo-config', JSON.stringify({
    display: { language: 'en' }, pages: [], claude: { phoneApprovals: true, codexQuestions: true },
  })));
  await page.goto('/settings/#general');
  const state = page.locator('#codexMcpCliState');
  const button = page.locator('#codexMcpBtn');
  const questions = page.locator('[data-bind="claude.codexQuestions"]');
  const save = page.locator('#save');
  await page.locator('#codexMcpRegistration summary').click();
  await expect(state).toHaveText('Not installed');
  // Another Settings tab switched questions off while the agent was checking the entry.
  await page.evaluate(() => {
    const original = window.fetch;
    window.fetch = (url, options) => {
      if (url !== '/api/codex/mcp/registration' || options?.method !== 'POST') return original(url, options);
      window.fetch = original;
      return Promise.resolve(Response.json({ state: 'disabled' }));
    };
  });
  await button.click();
  await expect(state).toHaveText('Save your changes first');
  await questions.uncheck();
  await save.click();
  await expect(save).toBeDisabled();
  await questions.check();
  await expect(state).toHaveText('Save your changes first');
  await expect(button).toBeHidden();
  await save.click();
  await expect(state).toHaveText('Not installed');
  await button.click();
  await expect(button).toHaveText('Remove MCP');
});
