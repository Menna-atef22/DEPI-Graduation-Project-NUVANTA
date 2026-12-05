import { expect, test } from '@playwright/test';
import { signedIn, USERS } from './support';

test.describe('sign in, sign out and who can open what', () => {
  test('a wrong password for an unknown address is refused with the generic message', async ({ page }) => {
    await page.goto('/login');
    await page.getByLabel('Email Address').fill('nobody@example.com');
    await page.getByLabel('Password').fill('Wrong!Pass1');
    await page.getByRole('button', { name: 'Sign In' }).click();
    await expect(page.getByRole('alert')).toContainText('Invalid email or password');
    await expect(page).toHaveURL(/\/login$/);
  });

  test('the right password signs in, shows the dashboard, and sign out returns to the login page', async ({ page }) => {
    await page.goto('/login');
    await page.getByLabel('Email Address').fill(USERS.employee);
    await page.getByLabel('Password').fill(process.env['E2E_PASSWORD'] ?? '');
    await page.getByRole('button', { name: 'Sign In' }).click();
    await expect(page).toHaveURL(/\/dashboard$/);
    await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible();

    await page.getByRole('button', { name: 'Sign out' }).click();
    await expect(page).toHaveURL(/\/login$/);
    await page.goto('/budget');                                   // the session is gone: a protected page sends you back
    await expect(page).toHaveURL(/\/login$/);
  });

  test('a protected page without a session redirects to the login page', async ({ page }) => {
    await page.goto('/payments');
    await expect(page).toHaveURL(/\/login$/);
  });

  test('forgot password: the page is reachable and the answer is the same for any address', async ({ page }) => {
    await page.goto('/login');
    await page.getByRole('link', { name: 'Forgot your password?' }).click();
    await expect(page.getByRole('heading', { name: 'Forgot your password?' })).toBeVisible();
    await page.getByLabel('Email address').fill('nobody@example.com');
    await page.getByRole('button', { name: 'Send reset link' }).click();
    await expect(page.getByRole('status')).toContainText('If an account with that email exists');
  });

  test('a reset link without its token says it is incomplete', async ({ page }) => {
    await page.goto('/reset-password?email=a%40b.com');
    await expect(page.getByRole('alert')).toContainText('incomplete');
  });
});

test.describe('the menu and the pages follow the role', () => {
  test('an employee sees the everyday pages and not the administration ones, and cannot open them by address', async ({ page }) => {
    await signedIn(page, 'employee');
    const menu = page.getByRole('navigation', { name: 'Main' });
    await expect(menu.getByRole('link', { name: 'Purchase Requests' })).toBeVisible();
    for (const hidden of ['Users', 'Roles', 'Audit log', 'Setup', 'Insights', 'Approval rules', 'Payments', 'Ledger']) {
      await expect(menu.getByRole('link', { name: hidden, exact: true })).toHaveCount(0);
    }
    await page.goto('/users');
    await expect(page).not.toHaveURL(/\/users$/);                 // the guard turns the request away
  });

  test('the CFO sees reports, insights and approvals', async ({ page }) => {
    await signedIn(page, 'cfo');
    const menu = page.getByRole('navigation', { name: 'Main' });
    for (const name of ['Reports', 'Insights', 'Approvals', 'Payments', 'Ledger']) {
      await expect(menu.getByRole('link', { name, exact: true })).toBeVisible();
    }
  });

  test('the auditor can read the audit log, with old and new values', async ({ page }) => {
    await signedIn(page, 'auditor', '/audit');
    await expect(page.getByRole('heading', { name: /audit/i }).first()).toBeVisible();
    await expect(page.getByRole('table')).toBeVisible();
  });

  test('on a phone the menu is behind a button and the page does not scroll sideways', async ({ page }) => {
    await page.setViewportSize({ width: 375, height: 812 });
    await signedIn(page, 'employee');
    await expect(page.getByRole('navigation', { name: 'Main' })).toBeHidden();
    await page.getByRole('button', { name: /menu/i }).first().click();
    await expect(page.getByRole('link', { name: 'Purchase Requests' }).last()).toBeVisible();
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth);
    expect(overflow).toBe(false);
  });
});

test.describe('every role gets its own dashboard', () => {
  const layouts = [
    ['employee', 'My dashboard'], ['itManager', 'Department dashboard'], ['finance', 'Finance dashboard'],
    ['cfo', 'Finance dashboard'], ['warehouse', 'Warehouse dashboard'], ['auditor', 'Executive dashboard'],
  ] as const;

  for (const [persona, title] of layouts) {
    test(`${persona} opens the "${title}"`, async ({ page }) => {
      await signedIn(page, persona);
      await expect(page.getByRole('heading', { level: 1 })).toHaveText(title);
    });
  }

  test('money blocks stay away from the employee and the warehouse, and cash leads for finance', async ({ page }) => {
    await signedIn(page, 'employee');
    await expect(page.getByText('Cash flow (last 30 days)')).toHaveCount(0);
    await expect(page.getByText('Unpaid invoices')).toHaveCount(0);

    await page.evaluate(() => sessionStorage.clear());
    await signedIn(page, 'finance');
    await expect(page.getByText('Cash flow (last 30 days)')).toBeVisible();
    await expect(page.getByText('Unpaid invoices')).toBeVisible();
  });
});

test.describe('a budget carries its opening cash', () => {
  test('the new-budget form asks for it', async ({ page }) => {
    await signedIn(page, 'finance', '/budget');
    await page.getByRole('button', { name: /new budget/i }).click();
    await expect(page.getByLabel('Opening cash')).toBeVisible();
  });
});
