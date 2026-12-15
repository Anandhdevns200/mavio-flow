import { expect, test } from '../Client/node_modules/@playwright/test';

const headers = { 'X-Product-Request': '1' };

test('isolates demo sessions, validates state changes, resets and exports reports', async ({ playwright, baseURL }) => {
  const first = await playwright.request.newContext({ baseURL });
  const second = await playwright.request.newContext({ baseURL });
  try {
    expect((await first.get('/api/dashboard')).status()).toBe(401);
    expect((await first.post('/api/demo')).status()).toBe(403);
    const start = await first.post('/api/demo', { headers, data: {} });
    expect(start.ok()).toBeTruthy();
    const firstState = await start.json();

    const request = firstState.tables.requests[0].id;
    const decisions = await Promise.all([first.post('/api/actions/decision', { headers, data: { request, actor: 'Manager', decision: 'Approve' } }),
      first.post('/api/actions/decision', { headers, data: { request, actor: 'Manager', decision: 'Approve' } })]);
    expect(decisions.map(result => result.status()).sort()).toEqual([200, 409]);
    expect((await (await first.get('/api/dashboard')).json()).tables.requests[0].values.assignee).toBe('Finance');

    const secondState = await (await second.post('/api/demo', { headers, data: {} })).json();
    expect(secondState.tables.requests[0].values.assignee).toBe('Manager');
    expect((await first.get('/api/staff/accounts')).status()).toBe(403);
    expect((await first.get('/api/reports/export.csv')).headers()['content-type']).toContain('text/csv');
    expect((await first.post('/api/demo/reset', { headers, data: {} })).ok()).toBeTruthy();
  } finally {
    await first.dispose();
    await second.dispose();
  }
});

test('works on a mobile viewport with keyboard-accessible controls', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto('/');
  await expect(page.getByRole('link', { name: 'Back to MAVIO Infotech' })).toHaveAttribute('href', 'https://mavio-infotech.onrender.com/');
  await page.getByRole('button', { name: 'Launch demo workspace' }).click();
  await expect(page.getByRole('heading', { name: 'Overview' })).toBeVisible();
  await page.getByRole('button', { name: 'Menu', exact: true }).click();
  await page.getByRole('button', { name: 'Requests', exact: true }).click();
  await page.getByRole('combobox', { name: 'Workflow', exact: true }).selectOption('leave');
  await expect(page.getByLabel('Start date', { exact: true })).toBeVisible();
  await page.getByLabel('Request title').fill('Demo leave request');
  await page.getByLabel('Requester').fill('Casey Park');
  await page.getByLabel('Start date', { exact: true }).fill('2027-01-04');
  await page.getByLabel('Days', { exact: true }).fill('2');
  await page.getByRole('button', { name: 'Submit request' }).click();
  await expect(page.getByText('Demo leave request', { exact: true })).toBeVisible();
  await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth)).toBe(390);
});
