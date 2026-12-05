import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { AuthService } from '../../core/auth/auth.service';
import { Setup } from './setup';

describe('Setup', () => {
  const saveMaster = vi.fn((_path: string, _id: number | null, _body: unknown) => of({}));
  const periods = vi.fn(() => of([{ financialPeriodID: 1, periodName: 'FY2026', startDate: '2026-01-01', endDate: '2026-12-31', status: 'Open' }]));

  function setup(held: string[]) {
    saveMaster.mockClear(); periods.mockClear();
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: { hasPermission: (...n: string[]) => n.some((x) => held.includes(x)) } },
        {
          provide: ApiService,
          useValue: {
            saveMaster, periods, expenseCategories: () => of([]), costCenters: () => of([]), inventoryCategories: () => of([{ inventoryCategoryID: 4, categoryName: 'IT', description: null, isActive: true }]),
            inventoryItems: () => of({ items: [] }), warehouses: () => of([]), cashAccounts: () => of([]), ledgerAccounts: () => of([]), departments: () => of([]),
          },
        },
      ],
    });
    return TestBed.createComponent(Setup).componentInstance;
  }

  it('shows only the tabs the user may manage and opens on the first of them', () => {
    const page = setup(['Inventory.Manage']);
    expect(page.visibleTabs().map((t) => t.id)).toEqual(['inventory-categories', 'items', 'warehouses']);
    expect(page.active()?.id).toBe('inventory-categories');

  });

  it('a finance user sees the finance tabs', () => {
    const finance = setup(['Budget.Manage', 'Cash.Manage', 'Ledger.Manage']);
    expect(finance.visibleTabs().map((t) => t.id)).toEqual(['periods', 'expense-categories', 'cost-centers', 'cash-accounts', 'accounts']);
  });

  it('a user with no manage permission sees no tab and nothing is loaded', () => {
    const page = setup(['Budget.View']);
    expect(page.visibleTabs()).toEqual([]);
    expect(page.active()).toBeNull();
  });

  it('refuses to save while a required field is empty', () => {
    const page = setup(['Budget.Manage']);
    page.startNew();
    page.values = { periodName: '  ', startDate: '2027-01-01', endDate: '2027-12-31' };
    page.save();
    expect(page.error()).toContain('Name is required');
    expect(saveMaster).not.toHaveBeenCalled();
  });

  it('creates with a POST (no id) and sends numbers as numbers and empty optional text as null', () => {
    const page = setup(['Inventory.Manage']);
    page.choose(page.tabs.find((t) => t.id === 'items')!);
    page.startNew();
    page.values = { itemName: ' Laptop ', sku: 'LAP-1', unitOfMeasure: 'pcs', inventoryCategoryID: 4, minimumStockLevel: '5', description: '  ', isActive: true };
    page.save();

    expect(saveMaster).toHaveBeenCalledWith('/inventory/items', null,
      { itemName: 'Laptop', sku: 'LAP-1', unitOfMeasure: 'pcs', inventoryCategoryID: 4, minimumStockLevel: 5, description: null, isActive: true });
    expect(page.notice()).toContain('New item saved');
    expect(page.editing()).toBe(false);
  });

  it('edits with the id of the row, starting from that row\'s values', () => {
    const page = setup(['Budget.Manage']);
    page.edit({ financialPeriodID: 1, periodName: 'FY2026', startDate: '2026-01-01', endDate: '2026-12-31', status: 'Open' });
    expect(page.values['periodName']).toBe('FY2026');

    page.values['periodName'] = 'Fiscal Year 2026';
    page.save();
    expect(saveMaster).toHaveBeenCalledWith('/financial-periods', 1, { periodName: 'Fiscal Year 2026', startDate: '2026-01-01', endDate: '2026-12-31' });
    expect(page.notice()).toContain('was updated');
  });

  it('shows the server reason when a save is refused', () => {
    const page = setup(['Budget.Manage']);
    saveMaster.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 409, error: { title: 'Conflict', detail: 'The dates overlap "FY2026".' } })) as never);
    page.startNew();
    page.values = { periodName: 'Mid', startDate: '2026-06-01', endDate: '2027-06-01' };
    page.save();
    expect(page.error()).toContain('overlap');
    expect(page.busy()).toBe(false);
    expect(page.editing()).toBe(true);   // the form stays open so nothing typed is lost
  });
});
