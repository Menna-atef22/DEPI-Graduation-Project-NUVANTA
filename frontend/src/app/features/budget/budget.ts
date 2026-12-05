import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { Budget as BudgetModel, BudgetDetail, BudgetSummary, CostCenter, Department, ExpenseCategory, FinancialPeriod } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Alert } from '../../shared/components/alert/alert';
import { PageHeader } from '../../shared/components/page-header/page-header';
import { Pager } from '../../shared/components/pager/pager';
import { StatusBadge } from '../../shared/components/status-badge/status-badge';

interface AllocationRow { allocationId: number | null; departmentId: number | null; costCenterId: number | null; categoryId: number | null; allocatedAmount: number | null; }

@Component({
  selector: 'app-budget',
  standalone: true,
  imports: [FormsModule, DecimalPipe, Alert, PageHeader, Pager, StatusBadge],
  templateUrl: './budget.html',
  styleUrl: './budget.css'
})
export class Budget {
  private readonly api = inject(ApiService);
  readonly auth = inject(AuthService);

  readonly budgets = signal<BudgetModel[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = 10;
  status = '';
  readonly loading = signal(true);
  readonly error = signal('');
  readonly notice = signal('');

  readonly periods = signal<FinancialPeriod[]>([]);
  readonly departments = signal<Department[]>([]);
  readonly costCenters = signal<CostCenter[]>([]);
  readonly categories = signal<ExpenseCategory[]>([]);

  // create form
  readonly showCreate = signal(false);
  form = { financialPeriodID: null as number | null, budgetName: '', totalAmount: null as number | null, currencyCode: 'EGP', openingCash: 0 as number | null };

  // detail panel
  readonly detail = signal<BudgetDetail | null>(null);
  readonly summary = signal<BudgetSummary | null>(null);
  rows: AllocationRow[] = [];
  rejectReason = '';

  readonly canCreate = computed(() => this.auth.hasPermission('Budget.Create'));
  readonly canApprove = computed(() => this.auth.hasPermission('Budget.Approve'));
  readonly allocatedTotal = computed(() => this.rows.reduce((n, r) => n + (r.allocatedAmount ?? 0), 0));

  constructor() {
    this.load();
    this.api.periods().subscribe({ next: (p) => this.periods.set(p), error: () => undefined });
    this.api.departments().subscribe({ next: (d) => this.departments.set(Array.isArray(d) ? d : d.items), error: () => undefined });
    this.api.costCenters().subscribe({ next: (c) => this.costCenters.set(c), error: () => undefined });
    this.api.expenseCategories().subscribe({ next: (c) => this.categories.set(c), error: () => undefined });
  }

  load(page = this.page()): void {
    this.page.set(page);
    this.loading.set(true);
    this.api.budgets({ status: this.status, page, pageSize: this.pageSize }).subscribe({
      next: (r) => { this.budgets.set(r.items); this.total.set(r.totalCount); this.loading.set(false); },
      error: (e) => { this.error.set(errorMessage(e)); this.loading.set(false); },
    });
  }

  create(): void {
    this.error.set(''); this.notice.set('');
    const f = this.form;
    if (!f.financialPeriodID || !f.budgetName.trim() || !f.totalAmount || f.totalAmount <= 0) {
      this.error.set('Choose a period, enter a name and an amount above zero.');
      return;
    }
    if ((f.openingCash ?? 0) < 0) {
      this.error.set('Opening cash cannot be negative.');
      return;
    }
    this.api.createBudget({ financialPeriodID: f.financialPeriodID, budgetName: f.budgetName.trim(), totalAmount: f.totalAmount, currencyCode: f.currencyCode.trim().toUpperCase(), openingCash: f.openingCash ?? 0 }).subscribe({
      next: (b) => {
        this.showCreate.set(false);
        this.form = { financialPeriodID: null, budgetName: '', totalAmount: null, currencyCode: 'EGP', openingCash: 0 };
        this.notice.set(`Budget "${b.budgetName}" created as a draft.`);
        this.load(1);
      },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  open(b: BudgetModel): void {
    this.error.set(''); this.notice.set('');
    this.api.budget(b.budgetID).subscribe({
      next: (d) => this.show(d),
      error: (e) => this.error.set(errorMessage(e)),
    });
    this.api.budgetSummary(b.budgetID).subscribe({ next: (s) => this.summary.set(s), error: () => this.summary.set(null) });
  }

  private show(d: BudgetDetail): void {
    this.detail.set(d);
    this.rows = d.allocations.map((a) => ({ allocationId: a.allocationId, departmentId: a.departmentId, costCenterId: a.costCenterId, categoryId: a.categoryId, allocatedAmount: a.allocatedAmount }));
    if (this.rows.length === 0) this.addRow();
  }

  close(): void { this.detail.set(null); this.summary.set(null); }

  addRow(): void { this.rows = [...this.rows, { allocationId: null, departmentId: null, costCenterId: null, categoryId: null, allocatedAmount: null }]; }

  saveAllocations(): void {
    const d = this.detail();
    if (!d) return;
    const items = this.rows.filter((r) => r.allocatedAmount && r.allocatedAmount > 0);
    if (items.some((r) => !r.departmentId && !r.costCenterId)) { this.error.set('Every allocation needs a department or a cost center.'); return; }
    if (this.allocatedTotal() > d.budget.totalAmount) { this.error.set('Allocations cannot exceed the budget amount.'); return; }
    this.error.set('');
    this.api.saveAllocations(d.budget.budgetID, items.map((r) => ({ allocationId: r.allocationId, departmentId: r.departmentId, costCenterId: r.costCenterId, categoryId: r.categoryId, allocatedAmount: r.allocatedAmount! }))).subscribe({
      next: (res) => { this.show(res); this.notice.set('Allocations saved.'); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  act(kind: 'submit' | 'approve' | 'reject' | 'cancel'): void {
    const d = this.detail();
    if (!d) return;
    const id = d.budget.budgetID;
    this.error.set(''); this.notice.set('');
    if (kind === 'cancel') {
      if (!confirm('Cancel this budget? It was never approved, and a cancelled budget cannot be reopened.')) return;
      this.api.cancelBudget(id).subscribe({
        next: () => { this.notice.set('Budget cancelled.'); this.detail.set(null); this.load(); },
        error: (e) => this.error.set(errorMessage(e)),
      });
      return;
    }
    if (kind === 'reject' && !this.rejectReason.trim()) { this.error.set('A reason is required to reject a budget.'); return; }
    const call = kind === 'submit' ? this.api.submitBudget(id) : kind === 'approve' ? this.api.approveBudget(id) : this.api.rejectBudget(id, this.rejectReason.trim());
    call.subscribe({
      next: () => { this.notice.set(`Budget ${kind === 'submit' ? 'submitted for approval' : kind + 'd'}.`); this.rejectReason = ''; this.load(); this.open(d.budget); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  departmentName(id: number | null): string { return this.departments().find((d) => d.departmentID === id)?.departmentName ?? (id ? `#${id}` : '—'); }
}
