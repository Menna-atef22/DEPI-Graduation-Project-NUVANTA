import { expect, test, type Page } from '@playwright/test';
import { USERS } from './support';

/**
 * Forgot password for real: the message is sent over SMTP to the Mailpit inbox of the stack (http://localhost:8025),
 * the test opens the link found in that message, chooses a new password and signs in with it, then restores the old one the same way.
 */
const mail = process.env['E2E_MAIL_URL'] ?? 'http://localhost:8025';
const email = USERS.warehouse;
const original = process.env['E2E_PASSWORD'] ?? '';
const temporary = 'E2e!Temp-9xQ';

async function resetLinkFor(address: string, since: number): Promise<string> {
  for (let i = 0; i < 30; i++) {
    const list = await (await fetch(`${mail}/api/v1/messages`)).json() as { messages: { ID: string; Created: string; To: { Address: string }[] }[] };
    const hit = list.messages.find((m) => m.To.some((t) => t.Address.toLowerCase() === address) && Date.parse(m.Created) >= since);
    if (hit) {
      const body = await (await fetch(`${mail}/api/v1/message/${hit.ID}`)).json() as { Text: string };
      const link = /https?:\/\/\S+\/reset-password\?\S+/.exec(body.Text)?.[0];
      if (link) return link;
    }
    await new Promise((r) => setTimeout(r, 500));
  }
  throw new Error('No reset email arrived in the Mailpit inbox.');
}

/** The stack allows 10 sign-in / reset requests a minute per client; a "too many requests" answer waits out the minute and repeats the step. */
async function patiently(page: Page, step: () => Promise<void>, done: () => Promise<void>): Promise<void> {
  for (let attempt = 0; attempt < 3; attempt++) {
    await step();
    try { await done(); return; }
    catch (error) {
      const limited = await page.getByText(/too many requests/i).count();
      if (!limited || attempt === 2) throw error;
      await page.waitForTimeout(62_000);
    }
  }
}

async function resetPassword(page: Page, to: string): Promise<void> {
  const asked = Date.now() - 2000;
  await patiently(page, async () => {
    await page.goto('/forgot-password');
    await page.getByLabel('Email address').fill(email);
    await page.getByRole('button', { name: 'Send reset link' }).click();
  }, () => expect(page.getByRole('status')).toContainText('If an account with that email exists'));

  const link = new URL(await resetLinkFor(email, asked));
  await patiently(page, async () => {
    await page.goto(link.pathname + link.search);
    await page.getByLabel('New password', { exact: true }).fill(to);
    await page.getByLabel('Repeat the new password').fill(to);
    await page.getByRole('button', { name: 'Change password' }).click();
  }, () => expect(page).toHaveURL(/\/login/));
}

/** Signs in; the stack allows 10 sign-ins a minute per client, so a "too many requests" answer waits out the minute and tries once more. */
async function signIn(page: Page, password: string, expectRefusal = false): Promise<void> {
  for (let attempt = 0; attempt < 2; attempt++) {
    await page.goto('/login');
    await page.getByLabel('Email Address').fill(email);
    await page.getByLabel('Password').fill(password);
    await page.getByRole('button', { name: 'Sign In' }).click();
    const alert = page.getByRole('alert');
    const outcome = await Promise.race([
      page.waitForURL(/\/dashboard$/).then(() => 'in'),
      alert.waitFor().then(() => 'alert'),
    ]);
    if (outcome === 'alert' && /too many requests/i.test(await alert.innerText()) && attempt === 0) { await page.waitForTimeout(62_000); continue; }
    if (expectRefusal) await expect(alert).toBeVisible();
    return;
  }
}

test.setTimeout(240_000);

test('forgot password: the emailed link sets a new password, the old one stops working, and it can be restored', async ({ page }) => {
  await resetPassword(page, temporary);

  await signIn(page, original, true);                            // the old password no longer works
  await signIn(page, temporary);                                 // the new one does
  await expect(page).toHaveURL(/\/dashboard$/);
  await page.getByRole('button', { name: 'Sign out' }).click();

  await resetPassword(page, original);                           // put it back for the next run
  await signIn(page, original);
  await expect(page).toHaveURL(/\/dashboard$/);
});

test('a reset link works once only', async ({ page }) => {
  const asked = Date.now() - 2000;
  await patiently(page, async () => {
    await page.goto('/forgot-password');
    await page.getByLabel('Email address').fill(email);
    await page.getByRole('button', { name: 'Send reset link' }).click();
  }, () => expect(page.getByRole('status')).toContainText('If an account with that email exists'));
  const link = new URL(await resetLinkFor(email, asked));

  const choose = async () => {
    await page.goto(link.pathname + link.search);
    await page.getByLabel('New password', { exact: true }).fill(original);
    await page.getByLabel('Repeat the new password').fill(original);
    await page.getByRole('button', { name: 'Change password' }).click();
  };
  await patiently(page, choose, () => expect(page).toHaveURL(/\/login/));

  await patiently(page, choose, async () => {                     // the second use of the same link is refused for being used, not for the rate limit
    await expect(page.getByRole('alert')).toBeVisible();
    await expect(page.getByRole('alert')).not.toContainText(/too many requests/i);
  });
});
