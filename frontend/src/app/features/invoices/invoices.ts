import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { InvoiceDetail, PurchaseOrder, PurchaseOrderDetail, SupplierInvoice } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Alert } from '../../shared/components/alert/alert';
import { Attachments } from '../../shared/components/attachments/attachments';
import { PageHeader } from '../../shared/components/page-header/page-header';
import { Pager } from '../../shared/components/pager/pager';
import { StatusBadge } from '../../shared/components/status-badge/status-badge';

interface LineRow { purchaseOrderItemID: number; name: string; quantity: number | null; unitPrice: number | null; taxAmount: number | null; }

@Component({
  selector: 'app-invoices',
  standalone: true,
  imports: [FormsModule, DecimalPipe, Alert, Attachments, PageHeader, Pager, StatusBadge],
  templateUrl: './invoices.html',
  styleUrl: './invoices.css'
})
export class Invoices {
  private readonly api = inject(ApiService);
  readonly auth = inject(AuthService);

  readonly invoices = signal<SupplierInvoice[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = 15;
  status = '';
  readonly loading = signal(true);
  readonly error = signal('');
  readonly notice = signal('');

  readonly orders = signal<PurchaseOrder[]>([]);
  readonly showCreate = signal(false);
  form = { purchaseOrderID: null as number | null, invoiceNumber: '', invoiceDate: new Date().toISOString().slice(0, 10), dueDate: '' };
  lines: LineRow[] = [];
  readonly detail = signal<InvoiceDetail | null>(null);

  readonly canManage = computed(() => this.auth.hasPermission('Invoice.Manage'));
  readonly formTotal = computed(() => this.lines.reduce((n, l) => n + (l.quantity ?? 0) * (l.unitPrice ?? 0) + (l.taxAmount ?? 0), 0));

  constructor() {
    this.load();
    if (this.canManage() && this.auth.hasPermission('PO.View')) {
      this.api.purchaseOrders({ pageSize: 100 }).subscribe({
        next: (r) => this.orders.set(r.items.filter((o) => ['Issued', 'PartiallyReceived', 'Received'].includes(o.status))),
        error: () => undefined,
      });
    }
  }

  load(page = this.page()): void {
    this.page.set(page);
    this.loading.set(true);
    this.api.invoices({ status: this.status, page, pageSize: this.pageSize }).subscribe({
      next: (r) => { this.invoices.set(r.items); this.total.set(r.totalCount); this.loading.set(false); },
      error: (e) => { this.error.set(errorMessage(e)); this.loading.set(false); },
    });
  }

  /** Picking a PO pre-fills one line per PO item with the PO price; the accountant adjusts to the supplier's paper. */
  pickOrder(): void {
    this.lines = [];
    const id = this.form.purchaseOrderID;
    if (!id) return;
    this.api.purchaseOrder(id).subscribe({
      next: (d: PurchaseOrderDetail) => {
        this.lines = d.lines.map((l) => ({ purchaseOrderItemID: l.purchaseOrderItemID, name: l.itemName ?? `Item ${l.itemID}`, quantity: l.receivedQuantity, unitPrice: l.unitPrice, taxAmount: 0 }));
      },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  create(): void {
    this.error.set(''); this.notice.set('');
    const f = this.form;
    const lines = this.lines.filter((l) => l.quantity && l.quantity > 0);
    if (!f.purchaseOrderID || !f.invoiceNumber.trim() || lines.length === 0) { this.error.set('Choose a purchase order, enter the invoice number and at least one line quantity.'); return; }
    this.api.createInvoice({
      purchaseOrderID: f.purchaseOrderID, invoiceNumber: f.invoiceNumber.trim(), invoiceDate: f.invoiceDate, dueDate: f.dueDate || null,
      lines: lines.map((l) => ({ purchaseOrderItemID: l.purchaseOrderItemID, description: l.name, quantity: l.quantity!, unitPrice: l.unitPrice ?? 0, taxAmount: l.taxAmount ?? 0, discountAmount: 0 })),
    }).subscribe({
      next: (d) => {
        this.showCreate.set(false);
        this.form = { purchaseOrderID: null, invoiceNumber: '', invoiceDate: new Date().toISOString().slice(0, 10), dueDate: '' };
        this.lines = [];
        this.notice.set(`Invoice ${d.invoice.invoiceNumber} registered. Validate it to match it with the order and receipts.`);
        this.detail.set(d);
        this.load(1);
      },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  open(i: SupplierInvoice): void {
    this.error.set('');
    this.api.invoice(i.supplierInvoiceID).subscribe({ next: (d) => this.detail.set(d), error: (e) => this.error.set(errorMessage(e)) });
  }

  validate(): void {
    const d = this.detail();
    if (!d) return;
    this.error.set(''); this.notice.set('');
    this.api.validateInvoice(d.invoice.supplierInvoiceID).subscribe({
      next: (res) => {
        this.detail.set(res);
        this.notice.set(res.matching.isMatch ? 'The invoice matches the order and the receipts. It can be paid.' : 'The invoice does not match. Review the issues below.');
        this.load();
      },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }
}
