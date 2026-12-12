const { test, expect } = require('@playwright/test');

// The rule editor's conditions (#943, #242): a rule grows from one condition into an all / any group with "not" per row,
// groups nest, a pushed number gets a release value, and the rule holds for a while after its condition ends. The
// agent test RuleConditionTests.TheEditorsRuleRoundTrips loads the same rule.
async function openRules(page, language, rule) {
  await page.goto('/panel/');
  await page.evaluate(async ({ language, rule }) => {
    localStorage.clear();
    const config = await (await fetch('/api/settings')).json();
    config.display.language = language;
    config.rules = [rule];
    localStorage.setItem('pb-demo-config', JSON.stringify(config));
  }, { language, rule });
  await page.goto('/settings/#rules');
  const card = page.locator('#ruleList > .rule').first();
  await expect(card).toBeVisible();
  return card;
}

const savedRule = (page) => page.evaluate(() => JSON.parse(localStorage.getItem('pb-demo-config')).rules[0]);

test('a nested rule is built, saved and comes back after a reload', async ({ page }) => {
  const card = await openRules(page, 'en',
    { id: 'hot', name: 'Hot', enabled: true, when: 'push', match: 'temp', op: '>', arg: '35', then: 'notify', text: '{detail}', whileActive: false });

  // one condition: "+ Condition" turns it into a group with a second one
  await card.getByRole('button', { name: '+ Condition' }).click();
  const group = card.locator(':scope > .rgroup');
  await expect(card.locator('select.rjoin').first()).toHaveValue('all');
  await expect(group.locator(':scope > .line')).toHaveCount(3);   // two conditions and the add buttons

  // the first keeps the push comparison; it gets a release value
  const first = group.locator(':scope > .line').nth(0);
  await expect(first.locator('input.technical-input')).toHaveValue('temp');
  await first.getByRole('textbox', { name: 'release at' }).fill('32');

  // the second becomes "not away for 5 minutes"
  const second = group.locator(':scope > .line').nth(1);
  await second.locator('select').first().selectOption('idle');
  await group.locator(':scope > .line').nth(1).getByLabel('not', { exact: true }).check();

  // a group inside: any of "Teams in front"
  await card.getByRole('button', { name: '+ Group' }).click();
  const sub = group.locator(':scope > .rsub');
  await expect(sub.locator('select.rjoin')).toHaveValue('any');
  await sub.locator('.rgroup > .line').first().locator('select').first().selectOption('app-in-front');
  await sub.locator('.rgroup > .line').first().locator('input.technical-input').fill('Teams');

  // and holds 20 s after the condition ends
  await card.locator('details.ropts > summary').click();
  await card.locator('input[type="number"][max="3600"]').nth(1).fill('20');

  await page.locator('#save').click();
  await expect.poll(async () => (await savedRule(page)).when).toBe('all');
  expect(await savedRule(page)).toMatchObject({
    when: 'all', holdSec: 20,
    conditions: [
      { when: 'push', match: 'temp', op: '>', arg: '35', releaseArg: '32' },
      { when: 'idle', not: true },
      { when: 'any', conditions: [{ when: 'app-in-front', match: 'Teams' }] },
    ],
  });
  const saved = await savedRule(page);
  expect(saved.match).toBeUndefined();
  expect(saved.not).toBeUndefined();

  await page.reload();
  const again = page.locator('#ruleList > .rule').first();
  const g = again.locator(':scope > .rgroup');
  await expect(again.locator('select.rjoin').first()).toHaveValue('all');
  await expect(g.locator(':scope > .line').nth(0).getByRole('textbox', { name: 'release at' })).toHaveValue('32');
  await expect(g.locator(':scope > .line').nth(1).locator('select').first()).toHaveValue('idle');
  await expect(g.locator(':scope > .line').nth(1).getByLabel('not', { exact: true })).toBeChecked();
  await expect(g.locator(':scope > .rsub select.rjoin')).toHaveValue('any');
  await expect(g.locator(':scope > .rsub .rgroup > .line').first().locator('input.technical-input')).toHaveValue('Teams');
  await expect(again.locator('details.ropts')).toHaveAttribute('open', '');
  await expect(again.locator('input[type="number"][max="3600"]').nth(1)).toHaveValue('20');
});

test('removing down to one condition makes it a single-condition rule again', async ({ page }) => {
  const card = await openRules(page, 'en', { id: 'r', name: 'R', when: 'any', not: true, then: 'night',
    conditions: [{ when: 'push', match: 'a' }, { when: 'push', match: 'b', not: true }] });
  await card.locator(':scope > .rgroup > .line').nth(0).getByRole('button', { name: 'Remove this condition' }).click();
  await expect(card.locator('select.rjoin')).toHaveCount(0);
  await page.locator('#save').click();
  await expect.poll(async () => (await savedRule(page)).when).toBe('push');
  const saved = await savedRule(page);
  expect(saved.match).toBe('b');
  expect(saved.conditions).toBeUndefined();
  expect(saved.not).toBeUndefined();            // "not any of (not b)" is just b
});

test('groups stop at three levels', async ({ page }) => {
  const leaf = { when: 'push', match: 'a' };
  const card = await openRules(page, 'en', { id: 'r', name: 'R', when: 'all', then: 'night',
    conditions: [leaf, { when: 'any', conditions: [leaf, { when: 'all', conditions: [leaf] }] }] });
  await expect(card.locator('select.rjoin')).toHaveCount(3);
  // the first two levels can take a group, the third cannot
  await expect(card.getByRole('button', { name: '+ Group' })).toHaveCount(2);
});

test('a release value on the wrong side is marked and not saved', async ({ page }) => {
  const card = await openRules(page, 'en', { id: 'r', name: 'R', when: 'push', match: 't', op: '>', arg: '35', then: 'night' });
  const release = card.getByRole('textbox', { name: 'release at' });
  await release.fill('40');
  await expect(release).toHaveAttribute('aria-invalid', 'true');
  await page.locator('#save').click();
  await expect(page.locator('#toast')).toContainText('Must be at or below 35');
  expect((await savedRule(page)).releaseArg).toBeUndefined();
  await release.fill('30');
  await expect(release).toHaveAttribute('aria-invalid', 'false');
});

test('the condition editor is translated in Persian', async ({ page }) => {
  const card = await openRules(page, 'fa', { id: 'r', name: 'R', when: 'all', then: 'night',
    conditions: [{ when: 'push', match: 't', op: '>', arg: '35' }, { when: 'push', match: 'b' }] });
  await expect(card.locator('select.rjoin option[value="all"]')).toHaveText('همه این‌ها درست‌اند');
  await expect(card.getByRole('button', { name: '+ شرط' })).toBeVisible();
  await expect(card.getByText('رها کردن در')).toBeVisible();
  await expect(card.getByText('نه', { exact: true }).first()).toBeVisible();
});
