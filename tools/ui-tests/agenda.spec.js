const { test, expect } = require('@playwright/test');

test.use({ timezoneId: 'America/New_York' });

test('a one-day agenda ends at local midnight when clocks spring forward', async ({ page }) => {
  await page.clock.setFixedTime(new Date('2026-03-09T01:00:00Z')); // Sunday 21:00 after the change
  await page.addInitScript(() => {
    const config = JSON.stringify({
      night: { enabled: false }, rules: [], shortcuts: [],
      pages: [{ id: 'agenda-test', title: 'Agenda', widgets: [
        { id: 'agenda', type: 'agenda', x: 0, y: 0, w: 12, h: 6, options: { days: 1 } },
      ] }],
    });
    localStorage.setItem('cfg', config);
    localStorage.setItem('pb-demo-config', config);
  });
  await page.goto('/panel/');
  const agenda = page.locator('[data-id="agenda-test"] .w-agenda');
  await expect(agenda).toBeVisible();
  await page.evaluate(async () => {
    const { D, emit } = await import('/panel/main.js');
    const event = (title, start) => ({
      title, start: Date.parse(start), end: Date.parse(start) + 30 * 60_000, calendar: 'Work',
    });
    D.calendar = { updated: Date.now(), events: [
      event('Late Sunday', '2026-03-09T03:00:00Z'),
      event('Early Monday', '2026-03-09T04:30:00Z'),
    ] };
    emit('calendar');
  });

  await expect(agenda).toContainText('Late Sunday');
  await expect(agenda).not.toContainText('Early Monday');
});

test.describe('where the clocks change at midnight', () => {
  test.use({ timezoneId: 'America/Santiago' });

  test('a one-day agenda ends at midnight on the day whose own midnight was skipped', async ({ page }) => {
    // Sunday 6 September 2026 starts at 01:00 in Santiago; it is 21:00 that Sunday, and the window ends at Monday 00:00
    await page.clock.setFixedTime(new Date('2026-09-07T00:00:00Z'));
    await page.addInitScript(() => {
      const config = JSON.stringify({
        night: { enabled: false }, rules: [], shortcuts: [],
        pages: [{ id: 'agenda-test', title: 'Agenda', widgets: [
          { id: 'agenda', type: 'agenda', x: 0, y: 0, w: 12, h: 6, options: { days: 1 } },
        ] }],
      });
      localStorage.setItem('cfg', config);
      localStorage.setItem('pb-demo-config', config);
    });
    await page.goto('/panel/');
    const agenda = page.locator('[data-id="agenda-test"] .w-agenda');
    await expect(agenda).toBeVisible();
    await page.evaluate(async () => {
      const { D, emit } = await import('/panel/main.js');
      const event = (title, start) => ({
        title, start: Date.parse(start), end: Date.parse(start) + 30 * 60_000, calendar: 'Work',
      });
      D.calendar = { updated: Date.now(), events: [
        event('Late Sunday', '2026-09-07T02:00:00Z'),
        event('Early Monday', '2026-09-07T03:30:00Z'),
      ] };
      emit('calendar');
    });

    await expect(agenda).toContainText('Late Sunday');
    await expect(agenda).not.toContainText('Early Monday');
  });
});


for (const { width, hour12 = false } of [{ width: 360 }, { width: 780 }, { width: 780, hour12: true }]) {
  const language = hour12 ? 'en' : 'de';
  test(`agenda time and title remain readable at 150% (${language}, ${width}px viewport)`, async ({ page }) => {
    await page.setViewportSize({ width, height: 420 });
    await page.clock.setFixedTime(new Date('2026-03-10T19:00:00Z'));
    await page.addInitScript(({ language, hour12 }) => {
      const w = hour12 ? 4 : 6;
      const config = JSON.stringify({
        night: { enabled: false }, rules: [], shortcuts: [],
        display: { language, hour12, appearance: { fontScale: 150 } },
        pages: [{ id: 'agenda-layout', title: 'Agenda', widgets: [
          { id: 'agenda', type: 'agenda', x: 0, y: 0, w, h: 6, options: {} },
          { id: 'stack', type: 'stack', x: w, y: 0, w, h: 6, options: {
            widgets: [{ id: 'stack-agenda', type: 'agenda', options: {} }],
          } },
        ] }],
      });
      localStorage.setItem('cfg', config);
      localStorage.setItem('pb-demo-config', config);
    }, { language, hour12 });
    await page.goto('/panel/');
    const agendas = [
      page.locator('[data-id="agenda-layout"] .w-agenda').first(),
      page.locator('[data-id="agenda-layout"] .w-stack .stack-item.active .w-agenda'),
    ];
    for (const agenda of agendas) await expect(agenda).toBeVisible();

    await page.evaluate(async (hour12) => {
      const { D, emit } = await import('/panel/main.js');
      const now = Date.now();
      const event = hour12
        ? { start: now + 3_600_000, end: now + 7_200_000 }
        : { allDay: true, start: new Date(2026, 2, 10).getTime(), end: new Date(2026, 2, 11).getTime() };
      D.calendar = { updated: now, events: [{
        ...event, title: 'Sample calendar event', calendar: 'Demo', color: '#60a5fa',
      }] };
      emit('calendar');
      await document.fonts.ready;
    }, hour12);

    for (const agenda of agendas) {
      const row = agenda.locator('.ag-row').filter({ hasText: 'Sample calendar event' });
      await expect(row.locator('.ag-time')).toHaveText(hour12 ? /4:00\s*PM/i : 'ganztägig');
      await expect(row.locator('.ag-time')).toHaveCSS('font-size', '19.5px');
      if (hour12) await expect(row.locator('.ag-when')).not.toBeEmpty();
      const layout = await row.evaluate(row => {
        const time = row.querySelector('.ag-time');
        const column = time.getBoundingClientRect();
        const title = row.querySelector('.ag-title').getBoundingClientRect();
        const range = document.createRange();
        range.selectNodeContents(time);
        const lines = [...range.getClientRects()];
        return {
          lineCount: lines.length,
          timeFits: lines.every(line => line.left >= column.left - 1 && line.right <= column.right + 1),
          titleWidth: title.width,
        };
      });
      expect.soft(layout.timeFits).toBe(true);
      expect(layout.titleWidth).toBeGreaterThan(30);
      if (width === 780) expect(layout.lineCount).toBe(1);
    }
  });
}


test('short time labels keep agenda titles aligned at the default font size', async ({ page }) => {
  await page.clock.setFixedTime(new Date('2026-03-10T19:00:00Z'));
  await page.addInitScript(() => {
    const config = JSON.stringify({
      night: { enabled: false }, rules: [], shortcuts: [],
      display: { language: 'en', hour12: false, appearance: { fontScale: 100 } },
      pages: [{ id: 'agenda-layout', title: 'Agenda', widgets: [
        { id: 'agenda', type: 'agenda', x: 0, y: 0, w: 6, h: 6, options: {} },
      ] }],
    });
    localStorage.setItem('cfg', config);
    localStorage.setItem('pb-demo-config', config);
  });
  await page.goto('/panel/');
  const agenda = page.locator('[data-id="agenda-layout"] .w-agenda');
  await expect(agenda).toBeVisible();

  await page.evaluate(async () => {
    const { D, emit } = await import('/panel/main.js');
    const now = Date.now();
    const day = new Date(now);
    day.setHours(0, 0, 0, 0);
    D.calendar = { updated: now, events: [
      { title: 'All-day event', allDay: true, start: day.getTime(), end: day.getTime() + 86_400_000, calendar: 'Demo' },
      { title: 'Timed event', start: now + 3_600_000, end: now + 7_200_000, calendar: 'Demo' },
    ] };
    emit('calendar');
    await document.fonts.ready;
  });

  await expect(agenda.locator('.ag-row')).toHaveCount(2);
  const titleStarts = await agenda.locator('.ag-title').evaluateAll(titles =>
    titles.map(title => title.getBoundingClientRect().left));
  expect(titleStarts[0]).toBeCloseTo(titleStarts[1], 0);
});

for (const compact of [false, true]) {
  for (const showCountdown of [undefined, false]) {
    const mode = compact ? 'compact' : 'full';
    test('Agenda ' + mode + ' countdown ' + (showCountdown === false ? 'can be hidden' : 'is on by default'), async ({ page }) => {
      await page.clock.setFixedTime(new Date('2026-03-10T19:00:00Z'));
      await page.addInitScript(({ compact, showCountdown }) => {
        const height = compact ? 1 : 6;
        const options = { showCountdown };
        const config = JSON.stringify({
          night: { enabled: false }, rules: [], shortcuts: [],
          display: { language: 'en', hour12: false },
          pages: [{ id: 'agenda-countdown', title: 'Agenda', widgets: [
            { id: 'agenda', type: 'agenda', x: 0, y: 0, w: 6, h: height, options },
            { id: 'stack', type: 'stack', x: 6, y: 0, w: 6, h: height, options: {
              widgets: [{ id: 'stack-agenda', type: 'agenda', options }],
            } },
          ] }],
        });
        localStorage.setItem('cfg', config);
        localStorage.setItem('pb-demo-config', config);
      }, { compact, showCountdown });
      await page.goto('/panel/');
      const cards = page.locator('[data-id="agenda-countdown"] .w-agenda');
      await expect(cards).toHaveCount(2);
      await page.evaluate(async () => {
        const { D, emit } = await import('/panel/main.js');
        const now = Date.now();
        D.calendar = { updated: now, events: [
          { title: 'Test event', start: now + 3_600_000, end: now + 7_200_000, calendar: 'Demo', color: '#60a5fa' },
        ] };
        emit('calendar');
      });

      for (const card of await cards.all()) {
        await expect(card).toContainText('Test event');
        await expect(card).toContainText('16:00');
        if (showCountdown === false) {
          if (compact) await expect(card.locator('.ag-big-s')).toHaveText('Today · 16:00');
          else await expect(card.locator('.ag-when')).toBeEmpty();
        } else {
          await expect(card.locator(compact ? '.ag-big-s' : '.ag-when')).toContainText(/\bin 1 h/i);
        }
      }
    });
  }
}
