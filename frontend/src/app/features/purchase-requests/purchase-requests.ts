import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { Budget, CostCenter, Department, PurchaseRequest, PurchaseRequestDetail } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Alert } from '../../shared/components/alert/alert';
import { Attachments } from '../../shared/components/attachments/attachments';
import { PageHeader } from '../../shared/components/page-header/page-header';
import { Pager } from '../../shared/components/pager/pager';
import { StatusBadge } from '../../shared/components/status-badge/status-badge';

interface ItemRow { itemDescription: string; quantity: number | null; estimatedUnitPrice: number | null; }

@Component({
  selector: 'app-purchase-requests',
  standalone: true,
  imports: [FormsModule, DecimalPipe, Alert, Attachments, PageHeader, Pager, StatusBadge],
  templateUrl: './purchase-requests.html',
  styleUrl: './purchase-requests.css'
})
export class PurchaseRequests {
  private readonly api = inject(ApiService);
  readonly auth = inject(AuthService);

  readonly requests = signal<PurchaseRequest[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = 15;
  status = '';
  mineOnly = false;
  readonly loading = signal(true);
  readonly error = signal('');
  readonly notice = signal('');

  readonly departments = signal<Department[]>([]);
  readonly costCenters = signal<CostCenter[]>([]);
  readonly budgets = signal<Budget[]>([]);

  readonly showCreate = signal(false);
  private defaultDepartment: number | null = null;
  form = { departmentID: null as number | null, budgetID: null as number | null, costCenterID: null as number | null, justification: '' };
  items: ItemRow[] = [{ itemDescription: '', quantity: 1, estimatedUnitPrice: null }];

  readonly detail = signal<PurchaseRequestDetail | null>(null);

  readonly canCreate = computed(() => this.auth.hasPermission('Request.Create'));
  readonly isMine = computed(() => this.detail()?.request.requestedBy === this.auth.user()?.id);
  readonly formTotal = computed(() => this.items.reduce((n, i) => n + (i.quantity ?? 0) * (i.estimatedUnitPrice ?? 0), 0));

  constructor() {
    this.load();
    const own = this.auth.user()?.scope.departmentId ?? null;
    this.defaultDepartment = this.auth.hasPermission('Organization.View') ? null : own;
    if (this.auth.hasPermission('Organization.View')) {
      this.api.departments().subscribe({ next: (d) => this.departments.set(Array.isArray(d) ? d : d.items), error: () => undefined });
    } else if (own !== null) {
      // Requesters cannot list departments; they raise requests for their own, which the server checks anyway.
      this.departments.set([{ departmentID: own, companyID: this.auth.user()?.scope.companyId ?? 0, branchID: null, parentDepartmentID: null, departmentName: 'My department', description: null }]);
      this.form.departmentID = own;
    }
    this.api.costCenters().subscribe({ next: (c) => this.costCenters.set(c), error: () => undefined });
    if (this.auth.hasPermission('Budget.View')) {
      this.api.budgets({ status: 'Approved', pageSize: 100 }).subscribe({ next: (r) => this.budgets.set(r.items), error: () => undefined });
    }
  }

  load(page = this.page()): void {
    this.page.set(page);
    this.loading.set(true);
    this.api.purchaseRequests({ status: this.status, requestedBy: this.mineOnly ? this.auth.user()?.id : null, page, pageSize: this.pageSize }).subscribe({
      next: (r) => { this.requests.set(r.items); this.total.set(r.totalCount); this.loading.set(false); },
      error: (e) => { this.error.set(errorMessage(e)); this.loading.set(false); },
    });
  }

  addItem(): void { this.items = [...this.items, { itemDescription: '', quantity: 1, estimatedUnitPrice: null }]; }
  removeItem(i: number): void { this.items = this.items.filter((_, idx) => idx !== i); }

  create(): void {
    this.error.set(''); this.notice.set('');
    const f = this.form;
    const lines = this.items.filter((i) => i.itemDescription.trim());
    if (!f.departmentID || !f.budgetID || !f.justification.trim() || lines.length === 0) {
      this.error.set('Choose a department and an approved budget, explain why, and add at least one item.');
      return;
    }
    if (lines.some((l) => !l.quantity || l.quantity <= 0 || l.estimatedUnitPrice === null || l.estimatedUnitPrice < 0)) {
      this.error.set('Every item needs a quantity above zero and a price.');
      return;
    }
    this.api.createPurchaseRequest({
      departmentID: f.departmentID, budgetID: f.budgetID, costCenterID: f.costCenterID, justification: f.justification.trim(),
      items: lines.map((l) => ({ itemID: null, itemDescription: l.itemDescription.trim(), quantity: l.quantity!, estimatedUnitPrice: l.estimatedUnitPrice! })),
    }).subscribe({
      next: (d) => {
        this.showCreate.set(false);
        this.form = { departmentID: this.defaultDepartment, budgetID: null, costCenterID: null, justification: '' };
        this.items = [{ itemDescription: '', quantity: 1, estimatedUnitPrice: null }];
        this.notice.set(`Request #${d.request.purchaseRequestID} saved as a draft. Open it to submit for approval.`);
        this.load(1);
      },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  open(r: PurchaseRequest): void {
    this.error.set('');
    this.api.purchaseRequest(r.purchaseRequestID).subscribe({ next: (d) => this.detail.set(d), error: (e) => this.error.set(errorMessage(e)) });
  }

  submit(): void {
    const d = this.detail();
    if (!d) return;
    this.error.set(''); this.notice.set('');
    this.api.submitPurchaseRequest(d.request.purchaseRequestID).subscribe({
      next: (res) => { this.detail.set(res); this.notice.set('Submitted. The approvers were notified.'); this.load(); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  /** The requester withdraws the request; for an approved one the budget commitment is released. */
  cancel(): void {
    const d = this.detail();
    if (!d) return;
    const approved = d.request.status === 'Approved';
    if (!confirm(approved ? 'Cancel this approved request? Its budget commitment will be released.' : 'Cancel this request?')) return;
    this.error.set(''); this.notice.set('');
    this.api.cancelPurchaseRequest(d.request.purchaseRequestID).subscribe({
      next: (res) => { this.detail.set(res); this.notice.set(approved ? 'Request cancelled and its budget released.' : 'Request cancelled.'); this.load(); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  departmentName(id: number): string { return this.departments().find((d) => d.departmentID === id)?.departmentName ?? `#${id}`; }
}
