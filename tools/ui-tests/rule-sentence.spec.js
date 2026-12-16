const { test, expect } = require('@playwright/test');

// The sentence under each rule in Settings > Rules (#943): written from the rule's own condition tree, kept up to date
// while the rule is edited, translated, and the two phone battery conditions in the trigger list.
async function openRules(page, language, rules) {
  await page.goto('/panel/');
  await page.evaluate(async ({ language, rules }) => {
    localStorage.clear();
    const config = await (await fetch('/api/settings')).json();
    config.display.language = language;
    config.rules = rules;
    localStorage.setItem('pb-demo-config', JSON.stringify(config));
  }, { language, rules });
  await page.goto('/settings/#rules');
  await expect(page.locator('#ruleList > .rule').first()).toBeVisible();
  return page.locator('#ruleList > .rule');
}

const sentence = (card) => card.locator(':scope > .rsentence');
const savedRule = (page, i = 0) => page.evaluate((n) => JSON.parse(localStorage.getItem('pb-demo-config')).rules[n], i);

test('a single condition, its action and the options read as one sentence, and follow edits at once', async ({ page }) => {
  const cards = await openRules(page, 'en', [
    { id: 'cpu', name: 'CPU busy', enabled: true, when: 'cpu-above', value: 90, forSec: 30, then: 'notify', text: 'CPU busy', whileActive: false,
      holdSec: 20, days: 'mon,tue', during: '09:00-18:00', cooldownMin: 15 },
  ]);
  const card = cards.first();
  await expect(sentence(card)).toHaveText(
    'When the CPU load is 90% or higher for 30 s, show the notification “CPU busy”. It stays active for 20 s after the condition ends. '
    + 'Only on Mon, Tue. Only between 09:00 and 18:00. It acts at most once every 15 min.');

  // typing changes the sentence while the box still has the focus: no blur, no redraw of the card
  const number = card.locator('input[type="number"]').first();
  await number.fill('75');
  await expect(sentence(card)).toContainText('When the CPU load is 75% or higher for 30 s,');
  await card.locator('select').nth(1).selectOption('night');          // the action
  await expect(sentence(card)).toContainText('show the night screen.');
  await expect(sentence(card)).toContainText('The night screen goes away when the condition ends.');
});

test('the CPU conditions without a wait of their own say the 15 s the agent applies', async ({ page }) => {
  const card = (await openRules(page, 'en', [
    { id: 'cpu', name: 'Hot', enabled: true, when: 'cpu-temp-above', then: 'notify', whileActive: false },
  ])).first();
  await expect(sentence(card)).toHaveText('When the CPU temperature is 85 °C or higher for 15 s, show a notification.');
});

test('groups, not, a release value and a match list are read out', async ({ page }) => {
  const card = (await openRules(page, 'en', [
    { id: 'g', name: 'G', enabled: true, when: 'all', then: 'push', key: 'busy', pushValue: '{detail}', whileActive: true, forSec: 5,
      conditions: [
        { when: 'push', match: 'temp', op: '>', arg: '35', releaseArg: '32' },
        { when: 'idle', not: true, value: 10 },
        { when: 'any', conditions: [{ when: 'app-in-front', match: 'Teams|Zoom' }, { when: 'mic-in-use' }] },
      ] },
  ])).first();
  await expect(sentence(card)).toHaveText(
    'When (the pushed value “temp” is above 35 (released at 32) and it is not true that you have been away from the computer for 10 min '
    + 'and (an app is in front (matching Teams, Zoom) or the microphone is in use)) for 5 s, push the value “{detail}” as “busy”. '
    + 'The value is removed when the condition ends.');
});

test('a time window, a stale value, always, and a rule that is switched off', async ({ page }) => {
  const cards = await openRules(page, 'en', [
    { id: 'a', name: 'A', enabled: true, when: 'time', match: '22:00-07:00', then: 'notify', text: 'Late', whileActive: false },
    { id: 'b', name: 'B', enabled: false, when: 'push', match: 'sensor', op: 'stale', arg: '120', then: 'notify', whileActive: false },
    { id: 'c', name: 'C', enabled: true, when: 'always', during: '08:30-09:30', then: 'night' },
  ]);
  await expect(sentence(cards.nth(0))).toHaveText('When the time is between 22:00 and 07:00, show the notification “Late”.');
  await expect(sentence(cards.nth(1))).toHaveText('When the pushed value “sensor” has had no update for 120 s, show a notification. This rule is switched off.');
  await expect(sentence(cards.nth(2))).toHaveText('Always: show the night screen. The night screen goes away when the condition ends. Only between 08:30 and 09:30.');
});

test('text a user typed is shown as text', async ({ page }) => {
  const card = (await openRules(page, 'en', [
    { id: 'x', name: 'X', enabled: true, when: 'process-running', match: '<b>zoom</b>', then: 'notify', text: '<img src=x onerror=alert(1)>', whileActive: false },
  ])).first();
  await expect(sentence(card)).toContainText('(matching <b>zoom</b>)');
  await expect(sentence(card).locator('b, img')).toHaveCount(0);
});

test('the phone battery conditions are offered, default to 20 and 80, and save', async ({ page }) => {
  const card = (await openRules(page, 'en', [
    { id: 'p', name: 'Phone', enabled: true, when: 'session-waiting', then: 'notify', whileActive: false },
  ])).first();
  const trigger = card.locator('select').first();
  await expect(trigger.locator('option[value="phone-battery-below"]')).toHaveText('the phone battery is at or below');
  await expect(trigger.locator('option[value="phone-battery-above"]')).toHaveText('the phone battery is at or above');

  await trigger.selectOption('phone-battery-below');
  await expect(card.locator('input[type="number"]').first()).toHaveValue('20');
  await expect(card.getByText('% (not charging)')).toBeVisible();
  await expect(sentence(card)).toHaveText('When the phone battery is at 20% or lower and not charging, show a notification.');

  await trigger.selectOption('phone-battery-above');
  await expect(card.locator('input[type="number"]').first()).toHaveValue('80');
  await card.locator('input[type="number"]').first().fill('90');
  await expect(sentence(card)).toHaveText('When the phone battery is at 90% or higher, show a notification.');

  await page.locator('#save').click();
  await expect.poll(async () => (await savedRule(page)).when).toBe('phone-battery-above');
  expect(await savedRule(page)).toMatchObject({ when: 'phone-battery-above', value: 90 });
});

test('the quota conditions are offered, default to 20% left and 60 min, and read out', async ({ page }) => {
  const card = (await openRules(page, 'en', [
    { id: 'q', name: 'Quota', enabled: true, when: 'quota-below', then: 'notify', text: '{detail}', whileActive: false },
  ])).first();
  const trigger = card.locator('select').first();
  await expect(trigger.locator('option[value="quota-below"]')).toHaveText('an AI quota is left at or below');
  await expect(card.locator('input[type="number"]').first()).toHaveValue('20');
  await expect(sentence(card)).toHaveText('When an AI quota has 20% or less left, show the notification “{detail}”.');

  await trigger.selectOption('quota-error');
  await expect(sentence(card)).toHaveText('When an AI quota has an error, show the notification “{detail}”.');

  await trigger.selectOption('quota-stale');
  await expect(card.locator('input[type="number"]').first()).toHaveValue('60');
  await expect(sentence(card)).toHaveText('When an AI quota has had no update for 60 min, show the notification “{detail}”.');

  await card.locator('input.grow.technical-input').fill('work');
  await expect(sentence(card)).toHaveText('When an AI quota has had no update for 60 min (matching work), show the notification “{detail}”.');
});

test('the sentence and the new labels are translated', async ({ page }) => {
  const card = (await openRules(page, 'de', [
    { id: 'p', name: 'Phone', enabled: true, when: 'phone-battery-below', value: 15, then: 'notify', whileActive: false },
  ])).first();
  const text = await sentence(card).textContent();
  expect(text).toMatch(/^Wenn /);
  expect(text).toContain('15');
  await expect(card.locator('select').first().locator('option[value="phone-battery-below"]')).not.toHaveText('the phone battery is at or below');
});

test('abbreviated weekdays do not double the full stop and Japanese sentences have no space after 。', async ({ page }) => {
  const rule = { id: 'p', name: 'P', enabled: true, when: 'idle', value: 5, then: 'night', days: 'tue,wed', during: '09:00-18:00' };
  let card = (await openRules(page, 'pl', [rule])).first();
  const pl = await sentence(card).textContent();
  expect(pl).toContain('Tylko w dni:');
  expect(pl).not.toMatch(/\.\./);
  card = (await openRules(page, 'ja', [rule])).first();
  const ja = await sentence(card).textContent();
  expect(ja).toContain('。');
  expect(ja).not.toMatch(/。 /);
});

test('every language has all the sentence strings and the new labels', async ({ page }) => {
  await page.goto('/settings/');
  const result = await page.evaluate(async () => {
    const text = await (await fetch('/panel/locale-zz-rule-sentence.js')).text();
    const data = JSON.parse(text.slice(text.indexOf('{', text.indexOf('{', text.indexOf('Object.assign')) + 1), text.lastIndexOf('}') + 1));
    const keys = Object.keys(data.en.strings);
    const out = [];
    for (const [code, pack] of Object.entries(data)) {
      for (const k of keys) if (!pack.strings?.[k]) out.push(`${code} ${k}`);
      if (code !== 'en') for (const k of ['the phone battery is at or below', 'the phone battery is at or above', '% (not charging)', 'an AI quota is left at or below', 'an AI quota has an error', 'an AI quota has not been updated for']) if (!pack.catalog?.[k]) out.push(`${code} ${k}`);
    }
    return { languages: Object.keys(data).length, keys: keys.length, out };
  });
  expect(result.languages).toBe(25);
  expect(result.keys).toBeGreaterThan(50);
  expect(result.out).toEqual([]);
});
