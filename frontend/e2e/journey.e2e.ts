import { expect, test } from '@playwright/test';
import { loadSessions, signedIn } from './support';

/** One request travels the whole way through the browser: raise → attach → submit → approve by someone else. */
test.describe.configure({ mode: 'serial' });

const why = `E2E journey ${Date.now()}`;

test('the employee raises a draft request, attaches a quote and submits it', async ({ page }) => {
  await signedIn(page, 'employee', '/purchase-requests');
  await page.getByRole('button', { name: 'New request' }).click();
  await page.getByLabel('Department').selectOption({ label: 'My department' });
  await page.getByLabel('Approved budget').selectOption({ label: loadSessions().budgetName });
  await page.getByLabel('Justification').fill(why);
  await page.getByPlaceholder('Description').fill('E2E laptop dock');
  await page.getByPlaceholder('Qty').fill('2');
  await page.getByPlaceholder('Unit price').fill('500');
  await page.getByRole('button', { name: 'Save draft' }).click();
  await expect(page.getByText('saved as a draft')).toBeVisible();

  await page.getByRole('row', { name: new RegExp(why) }).getByRole('button', { name: 'Open' }).click();
  await expect(page.getByRole('heading', { name: /Request #/ })).toBeVisible();

  await page.locator('input[type=file]').setInputFiles({ name: 'quote.txt', mimeType: 'text/plain', buffer: Buffer.from('Quote: 2 x 500') });
  await expect(page.getByText('quote.txt')).toBeVisible();

  await page.getByRole('button', { name: 'Submit for approval' }).click();
  await expect(page.getByRole('heading', { name: /Request #/ })).toContainText(/Pending/i);
  // once submitted the owner cannot approve it
  await page.goto('/approvals');
  await expect(page.getByRole('button', { name: 'Review' })).toHaveCount(0);
});

test('the IT manager finds it in Approvals and approves it', async ({ page }) => {
  await signedIn(page, 'itManager', '/approvals');
  await page.getByRole('row', { name: new RegExp(why) }).getByRole('button', { name: 'Review' }).click();
  await page.getByRole('button', { name: 'Approve', exact: true }).click();
  await expect(page.getByRole('button', { name: 'Approve', exact: true })).toBeHidden();
});

test('the employee sees the request as Approved', async ({ page }) => {
  await signedIn(page, 'employee', '/purchase-requests');
  await expect(page.getByRole('row', { name: new RegExp(why) })).toContainText('Approved');
});
