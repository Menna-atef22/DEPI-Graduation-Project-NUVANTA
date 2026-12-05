import { writeFileSync } from 'node:fs';
import { SESSIONS_FILE, USERS, type Persona } from './support';

/**
 * Once per run: sign every persona in through the API (the sign-in limit is 10 per minute per address) and prepare an approved,
 * funded budget for the IT department so the browser journey has something to raise a request against.
 */
export default async function globalSetup(): Promise<void> {
  const base = process.env['E2E_BASE_URL'] ?? 'http://localhost:8080';
  const password = process.env['E2E_PASSWORD'];
  if (!password) throw new Error('Set E2E_PASSWORD to the seed password of the stack under test.');
  const api = `${base}/api/v1`;

  const call = async (method: string, path: string, token?: string, body?: unknown) => {
    const response = await fetch(api + path, {
      method, headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
    const text = await response.text();
    if (!response.ok) throw new Error(`${method} ${path} -> ${response.status} ${text.slice(0, 200)}`);
    return text ? JSON.parse(text) : null;
  };

  const sessions = {} as Record<Persona, { accessToken: string }>;
  for (const persona of Object.keys(USERS) as Persona[]) {
    const r = await call('POST', '/auth/login', undefined, { email: USERS[persona], password });
    sessions[persona] = { accessToken: r.accessToken, refreshToken: r.refreshToken, user: r.user } as never;
  }

  const finance = sessions.finance.accessToken;
  const budgetName = `E2E budget ${Date.now()}`;
  const budget = await call('POST', '/budgets', finance, { financialPeriodID: 1, budgetName, totalAmount: 100000, currencyCode: 'EGP' });
  await call('POST', `/budgets/${budget.budgetID}/allocations`, finance, { allocations: [{ allocationId: null, departmentId: 5, costCenterId: null, categoryId: null, allocatedAmount: 60000 }] });
  await call('POST', `/budgets/${budget.budgetID}/submit`, finance);
  await call('POST', `/budgets/${budget.budgetID}/approve`, sessions.cfo.accessToken, {});

  writeFileSync(SESSIONS_FILE, JSON.stringify({ budgetName, sessions }));
}
