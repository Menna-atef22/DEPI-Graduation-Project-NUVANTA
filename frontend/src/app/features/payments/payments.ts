import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { CashAccount, Payment, PaymentDetail, Supplier, SupplierInvoice } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Alert } from '../../shared/components/alert/alert';
import { Attachments } from '../../shared/components/attachments/attachments';
import { PageHeader } from '../../shared/components/page-header/page-header';
import { Pager } from '../../shared/components/pager/pager';
import { StatusBadge } from '../../shared/components/status-badge/status-badge';

interface AllocationRow { invoice: SupplierInvoice; amount: number | null; }

@Component({
  selector: 'app-payments',
  standalone: true,
  imports: [FormsModule, DecimalPipe, DatePipe, Alert, Attachments, PageHeader, Pager, StatusBadge],
  templateUrl: './payments.html',
  styleUrl: './payments.css'
})
export class Payments {
  private readonly api = inject(ApiService);
  readonly auth = inject(AuthService);

  readonly payments = signal<Payment[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = 15;
  status = '';
  readonly loading = signal(true);
  readonly error = signal('');
  readonly notice = signal('');

  readonly suppliers = signal<Supplier[]>([]);
  readonly cashAccounts = signal<CashAccount[]>([]);
  readonly showCreate = signal(false);
  form = { supplierID: null as number | null, paymentMethod: 'Bank Transfer', providerName: '', notes: '' };
  /** Idempotency key: retrying the same form submission can never create a second payment. */
  private reference = crypto.randomUUID();
  allocations: AllocationRow[] = [];

  readonly detail = signal<PaymentDetail | null>(null);
  confirm = { cashAccountID: null as number | null, transactionReference: '', providerTransactionID: '' };
  failReason = '';
  refundReason = '';

  readonly canRecord = computed(() => this.auth.hasPermission('Payment.Record'));
  readonly canApprove = computed(() => this.auth.hasPermission('Payment.Approve'));
  readonly formTotal = computed(() => this.allocations.reduce((n, a) => n + (a.amount ?? 0), 0));
  readonly isMine = computed(() => this.detail()?.payment.recordedBy === this.auth.user()?.id);

  constructor() {
    this.load();
    if (this.canRecord() && this.auth.hasPermission('Supplier.View')) this.api.suppliers({ pageSize: 100 }).subscribe({ next: (r) => this.suppliers.set(r.items), error: () => undefined });
    if (this.canApprove()) this.api.cashAccounts().subscribe({ next: (a) => this.cashAccounts.set(a.filter((x) => x.isActive)), error: () => undefined });
  }

  load(page = this.page()): void {
    this.page.set(page);
    this.loading.set(true);
    this.api.payments({ status: this.status, page, pageSize: this.pageSize }).subscribe({
      next: (r) => { this.payments.set(r.items); this.total.set(r.totalCount); this.loading.set(false); },
      error: (e) => { this.error.set(errorMessage(e)); this.loading.set(false); },
    });
  }

  pickSupplier(): void {
    this.allocations = [];
    const id = this.form.supplierID;
    if (!id) return;
    // only validated invoices with a balance can be paid
    this.api.invoices({ supplierId: id, pageSize: 100 }).subscribe({
      next: (r) => {
        this.allocations = r.items.filter((i) => ['Matched', 'PartiallyPaid'].includes(i.status) && i.outstandingAmount > 0)
          .map((i) => ({ invoice: i, amount: null }));
        if (this.allocations.length === 0) this.error.set('This supplier has no validated invoice waiting for payment.');
      },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  payInFull(row: AllocationRow): void { row.amount = row.invoice.outstandingAmount; }

  create(): void {
    this.error.set(''); this.notice.set('');
    const f = this.form;
    const lines = this.allocations.filter((a) => a.amount && a.amount > 0);
    if (!f.supplierID || lines.length === 0) { this.error.set('Choose a supplier and enter an amount for at least one invoice.'); return; }
    if (lines.some((a) => a.amount! > a.invoice.outstandingAmount)) { this.error.set('An amount is higher than the invoice balance.'); return; }
    this.api.createPayment({
      supplierID: f.supplierID, paymentMethod: f.paymentMethod, providerName: f.providerName.trim() || null,
      paymentReference: this.reference, notes: f.notes.trim() || null,
      allocations: lines.map((a) => ({ supplierInvoiceID: a.invoice.supplierInvoiceID, amount: a.amount! })),
    }).subscribe({
      next: (d) => {
        this.showCreate.set(false);
        this.reference = crypto.randomUUID();
        this.form = { supplierID: null, paymentMethod: 'Bank Transfer', providerName: '', notes: '' };
        this.allocations = [];
        this.notice.set('Payment recorded as Pending. Someone else must confirm it.');
        this.detail.set(d);
        this.load(1);
      },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  open(p: Payment): void {
    this.error.set('');
    this.api.payment(p.paymentID).subscribe({ next: (d) => this.detail.set(d), error: (e) => this.error.set(errorMessage(e)) });
  }

  doConfirm(): void {
    const d = this.detail();
    if (!d) return;
    if (!this.confirm.cashAccountID) { this.error.set('Choose the cash account the money left from.'); return; }
    this.error.set(''); this.notice.set('');
    this.api.confirmPayment(d.payment.paymentID, {
      cashAccountID: this.confirm.cashAccountID,
      transactionReference: this.confirm.transactionReference.trim() || null,
      providerTransactionID: this.confirm.providerTransactionID.trim() || null,
    }).subscribe({
      next: (res) => { this.detail.set(res); this.notice.set('Payment confirmed: invoices updated, cash recorded and the ledger posted.'); this.load(); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  doProcess(): void {
    const d = this.detail();
    if (!d) return;
    this.error.set(''); this.notice.set('');
    this.api.processPayment(d.payment.paymentID).subscribe({
      next: (res) => { this.detail.set(res); this.notice.set('Payment marked as processing.'); this.load(); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  doRefund(): void {
    const d = this.detail();
    if (!d) return;
    if (!this.refundReason.trim()) { this.error.set('Enter the reason for the refund.'); return; }
    if (!confirm('Refund this payment? The ledger entry and the cash movement are reversed and the invoices become payable again.')) return;
    this.error.set(''); this.notice.set('');
    this.api.refundPayment(d.payment.paymentID, this.refundReason.trim()).subscribe({
      next: (res) => { this.detail.set(res); this.refundReason = ''; this.notice.set('Payment refunded: ledger and cash reversed, the invoices are payable again.'); this.load(); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  doFail(): void {
    const d = this.detail();
    if (!d) return;
    if (!this.failReason.trim()) { this.error.set('Enter the reason the payment failed.'); return; }
    this.error.set(''); this.notice.set('');
    this.api.failPayment(d.payment.paymentID, this.failReason.trim()).subscribe({
      next: (res) => { this.detail.set(res); this.failReason = ''; this.notice.set('Payment marked as failed. The invoices stay unpaid.'); this.load(); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }
}
