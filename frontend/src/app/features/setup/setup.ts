import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { AuthService } from '../../core/auth/auth.service';
import { Alert } from '../../shared/components/alert/alert';
import { PageHeader } from '../../shared/components/page-header/page-header';

type Row = Record<string, string | number | boolean | null>;
type Value = string | number | boolean | null;

interface Option { value: string | number | null; label: string; }
interface Field { key: string; label: string; type: 'text' | 'number' | 'date' | 'select' | 'checkbox'; required?: boolean; options?: () => Option[]; hint?: string; }
interface Column { key: string; label: string; format?: 'yesno' | 'money'; }
export interface SetupTab {
  id: string; label: string; permission: string; idKey: string; singular: string;
  columns: Column[]; fields: Field[]; defaults: Row;
  load: () => Observable<Row[]>; create: (body: Row) => Observable<unknown>; update: (id: number, body: Row) => Observable<unknown>;
}

/**
 * Reference data: financial periods, expense categories, cost centers, inventory categories / items / warehouses, cash accounts and the
 * chart of accounts. One screen driven by a table per tab, so every list behaves the same: nothing is deleted, only edited or deactivated.
 */
@Component({
  selector: 'app-setup',
  standalone: true,
  imports: [FormsModule, Alert, PageHeader],
  templateUrl: './setup.html',
})
export class Setup {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);

  readonly departments = signal<Option[]>([]);
  readonly expenseCategories = signal<Option[]>([]);
  readonly inventoryCategories = signal<Option[]>([]);
  readonly accounts = signal<Option[]>([]);

  readonly tabs: SetupTab[] = [
    {
      id: 'periods', label: 'Financial periods', permission: 'Budget.Manage', idKey: 'financialPeriodID', singular: 'period',
      columns: [{ key: 'periodName', label: 'Name' }, { key: 'startDate', label: 'From' }, { key: 'endDate', label: 'To' }, { key: 'status', label: 'Status' }],
      fields: [{ key: 'periodName', label: 'Name', type: 'text', required: true }, { key: 'startDate', label: 'Starts', type: 'date', required: true }, { key: 'endDate', label: 'Ends', type: 'date', required: true, hint: 'Periods cannot overlap. Dates lock once budgets use the period.' }],
      defaults: { periodName: '', startDate: '', endDate: '' },
      load: () => this.api.periods() as unknown as Observable<Row[]>,
      create: (b) => this.api.saveMaster('/financial-periods', null, b), update: (id, b) => this.api.saveMaster('/financial-periods', id, b),
    },
    {
      id: 'expense-categories', label: 'Expense categories', permission: 'Budget.Manage', idKey: 'categoryID', singular: 'category',
      columns: [{ key: 'categoryName', label: 'Name' }, { key: 'description', label: 'Description' }],
      fields: [{ key: 'categoryName', label: 'Name', type: 'text', required: true }, { key: 'description', label: 'Description', type: 'text' }],
      defaults: { categoryName: '', description: '' },
      load: () => this.api.expenseCategories() as unknown as Observable<Row[]>,
      create: (b) => this.api.saveMaster('/expense-categories', null, b), update: (id, b) => this.api.saveMaster('/expense-categories', id, b),
    },
    {
      id: 'cost-centers', label: 'Cost centers', permission: 'Budget.Manage', idKey: 'costCenterID', singular: 'cost center',
      columns: [{ key: 'costCenterName', label: 'Name' }, { key: 'departmentID', label: 'Department' }, { key: 'description', label: 'Description' }],
      fields: [{ key: 'costCenterName', label: 'Name', type: 'text', required: true }, { key: 'departmentID', label: 'Department', type: 'select', options: () => this.departments() }, { key: 'description', label: 'Description', type: 'text' }],
      defaults: { costCenterName: '', departmentID: null, description: '' },
      load: () => this.api.costCenters() as unknown as Observable<Row[]>,
      create: (b) => this.api.saveMaster('/cost-centers', null, b), update: (id, b) => this.api.saveMaster('/cost-centers', id, b),
    },
    {
      id: 'inventory-categories', label: 'Item categories', permission: 'Inventory.Manage', idKey: 'inventoryCategoryID', singular: 'category',
      columns: [{ key: 'categoryName', label: 'Name' }, { key: 'description', label: 'Description' }, { key: 'isActive', label: 'Active', format: 'yesno' }],
      fields: [{ key: 'categoryName', label: 'Name', type: 'text', required: true }, { key: 'description', label: 'Description', type: 'text' }, { key: 'isActive', label: 'Active', type: 'checkbox' }],
      defaults: { categoryName: '', description: '', isActive: true },
      load: () => this.api.inventoryCategories() as unknown as Observable<Row[]>,
      create: (b) => this.api.saveMaster('/inventory/categories', null, b), update: (id, b) => this.api.saveMaster('/inventory/categories', id, b),
    },
    {
      id: 'items', label: 'Items', permission: 'Inventory.Manage', idKey: 'itemID', singular: 'item',
      columns: [{ key: 'sku', label: 'SKU' }, { key: 'itemName', label: 'Name' }, { key: 'unitOfMeasure', label: 'Unit' }, { key: 'minimumStockLevel', label: 'Minimum' }, { key: 'quantityOnHand', label: 'On hand' }, { key: 'isActive', label: 'Active', format: 'yesno' }],
      fields: [
        { key: 'itemName', label: 'Name', type: 'text', required: true }, { key: 'sku', label: 'SKU', type: 'text', required: true, hint: 'Must be unique in the company.' },
        { key: 'unitOfMeasure', label: 'Unit of measure', type: 'text', required: true }, { key: 'inventoryCategoryID', label: 'Category', type: 'select', options: () => this.inventoryCategories() },
        { key: 'minimumStockLevel', label: 'Minimum stock', type: 'number', hint: 'A low-stock alert is raised at or below this level.' }, { key: 'description', label: 'Description', type: 'text' },
        { key: 'isActive', label: 'Active', type: 'checkbox', hint: 'An item that still holds stock cannot be deactivated.' },
      ],
      defaults: { itemName: '', sku: '', unitOfMeasure: '', inventoryCategoryID: null, minimumStockLevel: null, description: '', isActive: true },
      load: () => this.api.inventoryItems({ pageSize: 100 }) as unknown as Observable<Row[]>,
      create: (b) => this.api.saveMaster('/inventory/items', null, b), update: (id, b) => this.api.saveMaster('/inventory/items', id, b),
    },
    {
      id: 'warehouses', label: 'Warehouses', permission: 'Inventory.Manage', idKey: 'warehouseID', singular: 'warehouse',
      columns: [{ key: 'warehouseName', label: 'Name' }, { key: 'location', label: 'Location' }, { key: 'status', label: 'Status' }],
      fields: [{ key: 'warehouseName', label: 'Name', type: 'text', required: true }, { key: 'location', label: 'Location', type: 'text' },
        { key: 'status', label: 'Status', type: 'select', required: true, options: () => [{ value: 'Active', label: 'Active' }, { value: 'Inactive', label: 'Inactive' }], hint: 'A warehouse that still holds stock cannot be made inactive.' }],
      defaults: { warehouseName: '', location: '', status: 'Active' },
      load: () => this.api.warehouses() as unknown as Observable<Row[]>,
      create: (b) => this.api.saveMaster('/inventory/warehouses', null, b), update: (id, b) => this.api.saveMaster('/inventory/warehouses', id, b),
    },
    {
      id: 'cash-accounts', label: 'Cash accounts', permission: 'Cash.Manage', idKey: 'cashAccountID', singular: 'cash account',
      columns: [{ key: 'accountName', label: 'Name' }, { key: 'accountType', label: 'Type' }, { key: 'currencyCode', label: 'Currency' }, { key: 'currentBalance', label: 'Balance', format: 'money' }, { key: 'isActive', label: 'Active', format: 'yesno' }],
      fields: [
        { key: 'accountName', label: 'Name', type: 'text', required: true },
        { key: 'accountType', label: 'Type', type: 'select', required: true, options: () => [{ value: 'Bank', label: 'Bank' }, { value: 'Cash', label: 'Cash' }] },
        { key: 'currencyCode', label: 'Currency', type: 'text', required: true, hint: '3 letters, e.g. EGP.' },
        { key: 'openingBalance', label: 'Opening balance', type: 'number', required: true, hint: 'Currency and opening balance lock once the account has transactions.' },
        { key: 'isActive', label: 'Active', type: 'checkbox' },
      ],
      defaults: { accountName: '', accountType: 'Bank', currencyCode: '', openingBalance: 0, isActive: true },
      load: () => this.api.cashAccounts() as unknown as Observable<Row[]>,
      create: (b) => this.api.saveMaster('/cash-accounts', null, b), update: (id, b) => this.api.saveMaster('/cash-accounts', id, b),
    },
    {
      id: 'accounts', label: 'Chart of accounts', permission: 'Ledger.Manage', idKey: 'accountID', singular: 'account',
      columns: [{ key: 'accountCode', label: 'Code' }, { key: 'accountName', label: 'Name' }, { key: 'accountType', label: 'Type' }, { key: 'isActive', label: 'Active', format: 'yesno' }],
      fields: [
        { key: 'accountCode', label: 'Code', type: 'text', required: true, hint: 'Code and type lock once entries are posted.' }, { key: 'accountName', label: 'Name', type: 'text', required: true },
        { key: 'accountType', label: 'Type', type: 'select', required: true, options: () => ['Asset', 'Liability', 'Equity', 'Revenue', 'Expense'].map((v) => ({ value: v, label: v })) },
        { key: 'parentAccountID', label: 'Parent account', type: 'select', options: () => this.accounts() }, { key: 'isActive', label: 'Active', type: 'checkbox', hint: 'The cash, payables and expense accounts used for automatic posting must stay active.' },
      ],
      defaults: { accountCode: '', accountName: '', accountType: 'Asset', parentAccountID: null, isActive: true },
      load: () => this.api.ledgerAccounts() as unknown as Observable<Row[]>,
      create: (b) => this.api.saveMaster('/ledger/accounts', null, b), update: (id, b) => this.api.saveMaster('/ledger/accounts', id, b),
    },
  ];

  /** Only the tabs the signed-in user may manage. */
  readonly visibleTabs = computed(() => this.tabs.filter((t) => this.auth.hasPermission(t.permission)));
  readonly active = signal<SetupTab | null>(null);
  readonly rows = signal<Row[]>([]);
  readonly error = signal('');
  readonly notice = signal('');
  readonly busy = signal(false);
  readonly editing = signal(false);
  values: Row = {};
  private editId: number | null = null;

  constructor() {
    const first = this.visibleTabs()[0];
    if (this.auth.hasPermission('Organization.View', 'Organization.Manage')) this.api.departments().subscribe({
      next: (d) => this.departments.set((Array.isArray(d) ? d : d.items).map((x) => ({ value: x.departmentID, label: x.departmentName }))), error: () => undefined });
    if (this.auth.hasPermission('Inventory.View', 'Inventory.Manage')) this.api.inventoryCategories().subscribe({
      next: (c) => this.inventoryCategories.set(c.map((x) => ({ value: x.inventoryCategoryID, label: x.categoryName }))), error: () => undefined });
    if (this.auth.hasPermission('Ledger.View', 'Ledger.Manage')) this.api.ledgerAccounts().subscribe({
      next: (a) => this.accounts.set(a.map((x) => ({ value: x.accountID, label: `${x.accountCode} ${x.accountName}` }))), error: () => undefined });
    if (first) this.choose(first);
  }

  choose(tab: SetupTab): void {
    this.active.set(tab);
    this.editing.set(false);
    this.error.set(''); this.notice.set('');
    this.reload();
  }

  reload(): void {
    const tab = this.active();
    if (!tab) return;
    tab.load().subscribe({
      next: (r) => this.rows.set(this.asRows(r)),
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  // lists come back as an array or as a page: show whichever it is
  private asRows(r: unknown): Row[] { return Array.isArray(r) ? (r as Row[]) : ((r as { items?: Row[] }).items ?? []); }

  startNew(): void {
    const tab = this.active();
    if (!tab) return;
    this.editId = null;
    this.values = { ...tab.defaults };
    this.editing.set(true);
    this.error.set(''); this.notice.set('');
  }

  edit(row: Row): void {
    const tab = this.active();
    if (!tab) return;
    this.editId = row[tab.idKey] as number;
    // an edit form starts from the row, falling back to the defaults for fields a list does not carry (e.g. the opening balance)
    this.values = Object.fromEntries(tab.fields.map((f) => [f.key, row[f.key] ?? tab.defaults[f.key] ?? null]));
    this.editing.set(true);
    this.error.set(''); this.notice.set('');
  }

  cancel(): void { this.editing.set(false); }

  /** What is sent: only the declared fields, numbers as numbers, empty optional text as null. */
  body(): Row {
    const tab = this.active();
    const body: Row = {};
    for (const f of tab?.fields ?? []) {
      const v = this.values[f.key];
      body[f.key] = f.type === 'number' ? (v === '' || v === null || v === undefined ? null : Number(v))
        : f.type === 'select' ? (v === '' || v === undefined ? null : (v as Value))
        : f.type === 'checkbox' ? !!v
        : typeof v === 'string' ? (v.trim() === '' && !f.required ? null : v.trim())
        : (v ?? null);
    }
    return body;
  }

  save(): void {
    const tab = this.active();
    if (!tab) return;
    const missing = tab.fields.find((f) => f.required && (this.values[f.key] === null || this.values[f.key] === undefined || String(this.values[f.key]).trim() === ''));
    if (missing) { this.error.set(`${missing.label} is required.`); return; }
    this.busy.set(true); this.error.set(''); this.notice.set('');
    const call = this.editId === null ? tab.create(this.body()) : tab.update(this.editId, this.body());
    call.subscribe({
      next: () => { this.busy.set(false); this.editing.set(false); this.notice.set(this.editId === null ? `New ${tab.singular} saved.` : `The ${tab.singular} was updated.`); this.reload(); this.refreshLookups(tab); },
      error: (e) => { this.busy.set(false); this.error.set(errorMessage(e)); },
    });
  }

  private refreshLookups(tab: SetupTab): void {
    if (tab.id === 'inventory-categories') this.api.inventoryCategories().subscribe((c) => this.inventoryCategories.set(c.map((x) => ({ value: x.inventoryCategoryID, label: x.categoryName }))));
    if (tab.id === 'accounts') this.api.ledgerAccounts().subscribe((a) => this.accounts.set(a.map((x) => ({ value: x.accountID, label: `${x.accountCode} ${x.accountName}` }))));
  }

  cell(row: Row, column: Column): string {
    const v = row[column.key];
    if (column.format === 'yesno') return v ? 'Yes' : 'No';
    if (column.format === 'money') return typeof v === 'number' ? v.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 }) : '';
    if (column.key === 'departmentID') return this.departments().find((d) => d.value === v)?.label ?? (v ? `#${v}` : '—');
    return v === null || v === undefined || v === '' ? '—' : String(v);
  }
}
