import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { PurchaseOrder, PurchaseOrderDetail, PurchaseRequest, Supplier, Warehouse } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Alert } from '../../shared/components/alert/alert';
import { Attachments } from '../../shared/components/attachments/attachments';
import { PageHeader } from '../../shared/components/page-header/page-header';
import { Pager } from '../../shared/components/pager/pager';
import { StatusBadge } from '../../shared/components/status-badge/status-badge';

interface ReceiptRow { purchaseOrderItemID: number; name: string; outstanding: number; received: number | null; rejected: number | null; }

@Component({
  selector: 'app-suppliers',
  standalone: true,
  imports: [FormsModule, DecimalPipe, Alert, Attachments, PageHeader, Pager, StatusBadge],
  templateUrl: './suppliers.html',
  styleUrl: './suppliers.css'
})
export class Suppliers {
  private readonly api = inject(ApiService);
  readonly auth = inject(AuthService);

  readonly tab = signal<'suppliers' | 'orders'>(this.auth.hasPermission('Supplier.View') ? 'suppliers' : 'orders');
  readonly error = signal('');
  readonly notice = signal('');

  // suppliers
  readonly suppliers = signal<Supplier[]>([]);
  readonly supplierTotal = signal(0);
  readonly supplierPage = signal(1);
  search = '';
  readonly showSupplierForm = signal(false);
  readonly editingSupplier = signal<Supplier | null>(null);
  editForm = { supplierName: '', taxNumber: '', email: '', phone: '', address: '', status: 'Active' };
  supplierForm = { supplierName: '', taxNumber: '', email: '', phone: '', address: '' };

  // orders
  readonly orders = signal<PurchaseOrder[]>([]);
  readonly orderTotal = signal(0);
  readonly orderPage = signal(1);
  orderStatus = '';
  readonly approvedRequests = signal<PurchaseRequest[]>([]);
  readonly showOrderForm = signal(false);
  orderForm = { purchaseRequestID: null as number | null, supplierID: null as number | null, expectedDeliveryDate: '', deliveryAddress: '' };
  readonly detail = signal<PurchaseOrderDetail | null>(null);

  // goods receipt
  readonly warehouses = signal<Warehouse[]>([]);
  readonly showReceipt = signal(false);
  warehouseID: number | null = null;
  receiptRows: ReceiptRow[] = [];

  readonly pageSize = 15;
  readonly canManageSuppliers = computed(() => this.auth.hasPermission('Supplier.Manage'));
  readonly canManageOrders = computed(() => this.auth.hasPermission('PO.Manage'));
  readonly canReceive = computed(() => this.auth.hasPermission('Receipt.Record'));

  constructor() {
    if (this.auth.hasPermission('Supplier.View')) this.loadSuppliers(1);
    if (this.auth.hasPermission('PO.View')) this.loadOrders(1);
    if (this.canManageOrders()) {
      this.api.purchaseRequests({ status: 'Approved', pageSize: 100 }).subscribe({ next: (r) => this.approvedRequests.set(r.items), error: () => undefined });
    }
    if (this.canReceive()) this.api.warehouses().subscribe({ next: (w) => this.warehouses.set(w), error: () => undefined });
  }

  loadSuppliers(page = this.supplierPage()): void {
    this.supplierPage.set(page);
    this.api.suppliers({ search: this.search, page, pageSize: this.pageSize }).subscribe({
      next: (r) => { this.suppliers.set(r.items); this.supplierTotal.set(r.totalCount); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  loadOrders(page = this.orderPage()): void {
    this.orderPage.set(page);
    this.api.purchaseOrders({ status: this.orderStatus, page, pageSize: this.pageSize }).subscribe({
      next: (r) => { this.orders.set(r.items); this.orderTotal.set(r.totalCount); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  createSupplier(): void {
    this.error.set(''); this.notice.set('');
    const f = this.supplierForm;
    if (!f.supplierName.trim()) { this.error.set('Supplier name is required.'); return; }
    this.api.createSupplier({ supplierName: f.supplierName.trim(), taxNumber: f.taxNumber.trim() || null, email: f.email.trim() || null, phone: f.phone.trim() || null, address: f.address.trim() || null }).subscribe({
      next: (s) => {
        this.showSupplierForm.set(false);
        this.supplierForm = { supplierName: '', taxNumber: '', email: '', phone: '', address: '' };
        this.notice.set(`Supplier "${s.supplierName}" added.`);
        this.loadSuppliers(1);
      },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  editSupplier(s: Supplier): void {
    this.error.set(''); this.notice.set('');
    this.editingSupplier.set(s);
    this.editForm = { supplierName: s.supplierName, taxNumber: s.taxNumber ?? '', email: s.email ?? '', phone: s.phone ?? '', address: s.address ?? '', status: s.status };
  }

  saveSupplierEdit(): void {
    const s = this.editingSupplier();
    if (!s) return;
    this.error.set(''); this.notice.set('');
    const f = this.editForm;
    if (!f.supplierName.trim()) { this.error.set('Supplier name is required.'); return; }
    this.api.updateSupplier(s.supplierID, { supplierName: f.supplierName.trim(), taxNumber: f.taxNumber.trim() || null, email: f.email.trim() || null, phone: f.phone.trim() || null, address: f.address.trim() || null, status: f.status }).subscribe({
      next: () => { this.editingSupplier.set(null); this.notice.set('Supplier updated. Past orders and invoices keep their history.'); this.loadSuppliers(); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  createOrder(): void {
    this.error.set(''); this.notice.set('');
    const f = this.orderForm;
    if (!f.purchaseRequestID || !f.supplierID) { this.error.set('Choose an approved request and a supplier.'); return; }
    this.api.createPurchaseOrder({ purchaseRequestID: f.purchaseRequestID, supplierID: f.supplierID, expectedDeliveryDate: f.expectedDeliveryDate || null, deliveryAddress: f.deliveryAddress.trim() || null }).subscribe({
      next: (d) => {
        this.showOrderForm.set(false);
        this.orderForm = { purchaseRequestID: null, supplierID: null, expectedDeliveryDate: '', deliveryAddress: '' };
        this.notice.set(`Purchase order #${d.order.purchaseOrderID} created as a draft.`);
        this.detail.set(d);
        this.loadOrders(1);
      },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  open(o: PurchaseOrder): void {
    this.error.set(''); this.showReceipt.set(false);
    this.api.purchaseOrder(o.purchaseOrderID).subscribe({ next: (d) => this.detail.set(d), error: (e) => this.error.set(errorMessage(e)) });
  }

  act(kind: 'submit' | 'cancel'): void {
    const d = this.detail();
    if (!d) return;
    this.error.set(''); this.notice.set('');
    const id = d.order.purchaseOrderID;
    (kind === 'submit' ? this.api.submitPurchaseOrder(id) : this.api.cancelPurchaseOrder(id)).subscribe({
      next: (res) => { this.detail.set(res); this.notice.set(kind === 'submit' ? 'Purchase order issued.' : 'Purchase order cancelled.'); this.loadOrders(); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  startReceipt(): void {
    const d = this.detail();
    if (!d) return;
    this.receiptRows = d.lines.filter((l) => l.outstandingQuantity > 0)
      .map((l) => ({ purchaseOrderItemID: l.purchaseOrderItemID, name: l.itemName ?? `Item ${l.itemID}`, outstanding: l.outstandingQuantity, received: l.outstandingQuantity, rejected: 0 }));
    this.showReceipt.set(true);
  }

  /** The receipt that was just recorded, so its delivery note can be attached. */
  readonly lastReceipt = signal<{ id: number; number: string } | null>(null);

  saveReceipt(): void {
    const d = this.detail();
    if (!d || !this.warehouseID) { this.error.set('Choose the warehouse that receives the goods.'); return; }
    const lines = this.receiptRows.filter((r) => r.received && r.received > 0);
    if (lines.length === 0) { this.error.set('Enter a received quantity for at least one line.'); return; }
    if (lines.some((r) => r.received! > r.outstanding || (r.rejected ?? 0) > r.received!)) { this.error.set('Received cannot exceed the outstanding quantity, and rejected cannot exceed received.'); return; }
    this.error.set('');
    this.api.createGoodsReceipt({
      purchaseOrderID: d.order.purchaseOrderID, warehouseID: this.warehouseID, notes: null,
      lines: lines.map((r) => ({ purchaseOrderItemID: r.purchaseOrderItemID, receivedQuantity: r.received!, acceptedQuantity: r.received! - (r.rejected ?? 0), rejectedQuantity: r.rejected ?? 0, notes: null })),
    }).subscribe({
      next: (res) => { this.lastReceipt.set({ id: res.receipt.goodsReceiptID, number: res.receipt.receiptNumber }); this.showReceipt.set(false); this.notice.set('Goods received. Stock was updated.'); this.open(d.order); this.loadOrders(); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  supplierName(id: number): string { return this.suppliers().find((s) => s.supplierID === id)?.supplierName ?? `#${id}`; }
}
