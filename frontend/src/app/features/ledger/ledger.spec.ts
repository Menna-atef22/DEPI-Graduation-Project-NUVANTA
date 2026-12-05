import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { AuthService } from '../../core/auth/auth.service';
import { Ledger } from './ledger';

describe('Ledger cash tab', () => {
  const createCash = vi.fn((_t: Record<string, unknown>) => of({}));
  const empty = of({ page: 1, pageSize: 15, totalCount: 0, items: [] });

  function setup(held: string[]) {
    createCash.mockClear();
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: { hasPermission: (...n: string[]) => n.some((x) => held.includes(x)) } },
        { provide: ApiService, useValue: { journalEntries: () => empty, ledgerAccounts: () => of([]), cashTransactions: () => empty, cashAccounts: () => of([]), createCashTransaction: createCash } },
      ],
    });
    return TestBed.createComponent(Ledger).componentInstance;
  }

  it('hides the cash tab from people who cannot view cash', () => {
    expect(setup(['Ledger.View']).canViewCash()).toBe(false);
  });

  it('shows the cash tab to people who can view cash', () => {
    expect(setup(['Cash.View']).canViewCash()).toBe(true);
  });

  it('needs an account, the other side of the entry and a positive amount', () => {
    const page = setup(['Cash.View', 'Cash.Manage']);
    page.saveCash();
    expect(page.error()).toContain('amount above zero');
    expect(createCash).not.toHaveBeenCalled();
  });

  it('records the transaction with the chosen sides', () => {
    const page = setup(['Cash.View', 'Cash.Manage']);
    page.cashForm = { cashAccountID: 1, transactionType: 'Outgoing', amount: 250, counterAccountID: 6, referenceNumber: ' R1 ', description: '' };
    page.saveCash();

    expect(createCash).toHaveBeenCalledTimes(1);
    expect(createCash.mock.calls[0][0]).toMatchObject({ cashAccountID: 1, transactionType: 'Outgoing', amount: 250, counterAccountID: 6, referenceNumber: 'R1', description: null });
  });
});
