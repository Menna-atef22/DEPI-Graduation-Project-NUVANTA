import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import type { Page } from '@playwright/test';

export const SESSIONS_FILE = join(__dirname, '.sessions.json');

export const USERS = {
  employee: 'employee@advancedtech.com',
  itManager: 'it.manager@advancedtech.com',
  finance: 'finance.manager@advancedtech.com',
  cfo: 'cfo@advancedtech.com',
  warehouse: 'wh.officer@advancedtech.com',
  auditor: 'auditor@advancedtech.com',
} as const;
export type Persona = keyof typeof USERS;

interface Sessions { budgetName: string; sessions: Record<Persona, unknown>; }
export const loadSessions = (): Sessions => JSON.parse(readFileSync(SESSIONS_FILE, 'utf8')) as Sessions;

/** Opens the app already signed in as the persona (the session the app keeps in sessionStorage). */
export async function signedIn(page: Page, persona: Persona, path = '/dashboard'): Promise<void> {
  const session = JSON.stringify(loadSessions().sessions[persona]);
  await page.addInitScript((s) => sessionStorage.setItem('nuvanta.session', s), session);
  await page.goto(path);
}
