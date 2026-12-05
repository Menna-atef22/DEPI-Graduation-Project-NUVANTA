import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { environment } from '../config/environment';
import * as M from './models';

type Query = Record<string, string | number | boolean | null | undefined>;

function params(query: Query = {}): HttpParams {
  let p = new HttpParams();
  for (const [k, v] of Object.entries(query)) if (v !== null && v !== undefined && v !== '') p = p.set(k, String(v));
  return p;
}

/**
 * Typed access to every NUVANTA endpoint the UI uses. Identity (user, company) is never sent:
 * the API reads it from the access token.
 */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiBaseUrl;

  private get<T>(path: string, query?: Query): Observable<T> { return this.http.get<T>(`${this.base}${path}`, { params: params(query) }); }
  private post<T>(path: string, body: unknown = {}): Observable<T> { return this.http.post<T>(`${this.base}${path}`, body); }
  private put<T>(path: string, body: unknown): Observable<T> { return this.http.put<T>(`${this.base}${path}`, body); }

  // dashboard
  dashboardOverview() { return this.get<M.DashboardOverview>('/dashboard/overview'); }
  dashboardBudget() { return this.get<M.DashboardBudget>('/dashboard/budget'); }
  dashboardCashFlow() { return this.get<M.DashboardCashFlow>('/dashboard/cash-flow'); }

  // organization
  createDepartment(d: { branchID: number | null; parentDepartmentID: number | null; departmentName: string; description: string | null }) { return this.post<M.Department>('/departments', d); }
  updateDepartment(id: number, d: { branchID: number | null; parentDepartmentID: number | null; departmentName: string; description: string | null }) { return this.put<M.Department>(`/departments/${id}`, d); }
  departments(pageSize = 100) { return this.get<M.Paged<M.Department> | M.Department[]>('/departments', { pageSize }); }
  costCenters() { return this.get<M.CostCenter[]>('/cost-centers'); }

  // budgets
  periods() { return this.get<M.FinancialPeriod[]>('/financial-periods'); }
  budgets(q: Query) { return this.get<M.Paged<M.Budget>>('/budgets', q); }
  budget(id: number) { return this.get<M.BudgetDetail>(`/budgets/${id}`); }
  budgetSummary(id: number) { return this.get<M.BudgetSummary>(`/budgets/${id}/summary`); }
  createBudget(b: { financialPeriodID: number; budgetName: string; totalAmount: number; currencyCode: string; openingCash: number }) { return this.post<M.Budget>('/budgets', b); }
  saveAllocations(id: number, allocations: { allocationId: number | null; departmentId: number | null; costCenterId: number | null; categoryId: number | null; allocatedAmount: number }[]) {
    return this.post<M.BudgetDetail>(`/budgets/${id}/allocations`, { allocations });
  }
  cancelBudget(id: number) { return this.post<M.Budget>(`/budgets/${id}/cancel`); }
  submitBudget(id: number) { return this.post<M.Budget>(`/budgets/${id}/submit`); }
  approveBudget(id: number) { return this.post<M.Budget>(`/budgets/${id}/approve`); }
  rejectBudget(id: number, reson: string) { return this.post<M.Budget>(`/budgets/${id}/reject`, { reson }); }

  // purchase requests and approvals
  purchaseRequests(q: Query) { return this.get<M.Paged<M.PurchaseRequest>>('/purchase-requests', q); }
  purchaseRequest(id: number) { return this.get<M.PurchaseRequestDetail>(`/purchase-requests/${id}`); }
  createPurchaseRequest(r: M.CreatePurchaseRequest) { return this.post<M.PurchaseRequestDetail>('/purchase-requests', r); }
  cancelPurchaseRequest(id: number) { return this.post<M.PurchaseRequestDetail>(`/purchase-requests/${id}/cancel`); }
  submitPurchaseRequest(id: number) { return this.post<M.PurchaseRequestDetail>(`/purchase-requests/${id}/submit`); }
  approvePurchaseRequest(id: number, comments: string | null) { return this.post<M.PurchaseRequestDetail>(`/purchase-requests/${id}/approve`, { comments }); }
  rejectPurchaseRequest(id: number, reason: string) { return this.post<M.PurchaseRequestDetail>(`/purchase-requests/${id}/reject`, { reason }); }
  returnPurchaseRequest(id: number, reason: string) { return this.post<M.PurchaseRequestDetail>(`/purchase-requests/${id}/return`, { reason }); }
  approvalInbox(page = 1, pageSize = 20) { return this.get<M.Paged<M.ApprovalInboxItem>>('/approvals/inbox', { page, pageSize }); }
  approvalRules() { return this.get<M.ApprovalRule[]>('/approval-rules'); }
  saveApprovalRule(id: number | null, r: { ruleName: string; entityType: string; minAmount: number; maxAmount: number | null; priority: number; isActive: boolean; steps: { stepNumber: number; stepType: string; requiredRoleID: number | null; isRequired: boolean }[] }) {
    return id === null ? this.post<M.ApprovalRule>('/approval-rules', r) : this.put<M.ApprovalRule>(`/approval-rules/${id}`, r);
  }
  setApprovalRuleActive(id: number, active: boolean) { return this.post<M.ApprovalRule>(`/approval-rules/${id}/${active ? 'activate' : 'deactivate'}`); }

  // suppliers and purchase orders
  suppliers(q: Query) { return this.get<M.Paged<M.Supplier>>('/suppliers', q); }
  updateSupplier(id: number, s: { supplierName: string; taxNumber: string | null; email: string | null; phone: string | null; address: string | null; status: string }) { return this.put<M.Supplier>(`/suppliers/${id}`, s); }
  createSupplier(s: { supplierName: string; taxNumber: string | null; email: string | null; phone: string | null; address: string | null }) { return this.post<M.Supplier>('/suppliers', s); }
  purchaseOrders(q: Query) { return this.get<M.Paged<M.PurchaseOrder>>('/purchase-orders', q); }
  purchaseOrder(id: number) { return this.get<M.PurchaseOrderDetail>(`/purchase-orders/${id}`); }
  createPurchaseOrder(o: { purchaseRequestID: number; supplierID: number; expectedDeliveryDate: string | null; deliveryAddress: string | null }) { return this.post<M.PurchaseOrderDetail>('/purchase-orders', o); }
  submitPurchaseOrder(id: number) { return this.post<M.PurchaseOrderDetail>(`/purchase-orders/${id}/submit`); }
  cancelPurchaseOrder(id: number) { return this.post<M.PurchaseOrderDetail>(`/purchase-orders/${id}/cancel`, {}); }

  // inventory
  warehouses() { return this.get<M.Warehouse[]>('/inventory/warehouses'); }
  inventoryItems(q: Query) { return this.get<M.Paged<M.InventoryItem>>('/inventory/items', q); }
  inventoryStock(q: Query) { return this.get<M.Paged<M.Stock>>('/inventory/stock', q); }
  lowStock() { return this.get<M.LowStockAlert[]>('/inventory/alerts/low-stock'); }
  createGoodsReceipt(r: { purchaseOrderID: number; warehouseID: number; notes: string | null; lines: { purchaseOrderItemID: number; receivedQuantity: number; acceptedQuantity: number; rejectedQuantity: number; notes: string | null }[] }) {
    return this.post<{ receipt: { goodsReceiptID: number; receiptNumber: string } }>('/goods-receipts', r);
  }

  // invoices and payments
  invoices(q: Query) { return this.get<M.Paged<M.SupplierInvoice>>('/supplier-invoices', q); }
  invoice(id: number) { return this.get<M.InvoiceDetail>(`/supplier-invoices/${id}`); }
  createInvoice(i: { purchaseOrderID: number; invoiceNumber: string; invoiceDate: string; dueDate: string | null; lines: { purchaseOrderItemID: number; description: string | null; quantity: number; unitPrice: number; taxAmount: number; discountAmount: number }[] }) {
    return this.post<M.InvoiceDetail>('/supplier-invoices', i);
  }
  validateInvoice(id: number) { return this.post<M.InvoiceDetail>(`/supplier-invoices/${id}/validate`); }
  payments(q: Query) { return this.get<M.Paged<M.Payment>>('/payments', q); }
  payment(id: number) { return this.get<M.PaymentDetail>(`/payments/${id}`); }
  createPayment(p: { supplierID: number; paymentMethod: string; providerName: string | null; paymentReference: string; notes: string | null; allocations: { supplierInvoiceID: number; amount: number }[] }) {
    return this.post<M.PaymentDetail>('/payments', p);
  }
  confirmPayment(id: number, c: { cashAccountID: number; transactionReference: string | null; providerTransactionID: string | null }) { return this.post<M.PaymentDetail>(`/payments/${id}/confirm`, c); }
  processPayment(id: number) { return this.post<M.PaymentDetail>(`/payments/${id}/process`); }
  refundPayment(id: number, reason: string) { return this.post<M.PaymentDetail>(`/payments/${id}/refund`, { reason }); }
  failPayment(id: number, reason: string) { return this.post<M.PaymentDetail>(`/payments/${id}/fail`, { reason }); }
  cashTransactions(q: Query) { return this.get<M.Paged<M.CashTransaction>>('/cash-transactions', q); }
  createCashTransaction(t: { cashAccountID: number; transactionType: string; amount: number; counterAccountID: number; referenceNumber: string | null; description: string | null; transactionDate: string | null }) { return this.post<M.CashTransaction>('/cash-transactions', t); }
  cashAccounts() { return this.get<M.CashAccount[]>('/cash-transactions/accounts'); }

  // ledger
  ledgerAccounts() { return this.get<M.LedgerAccount[]>('/ledger/accounts'); }
  journalEntries(q: Query) { return this.get<M.Paged<M.JournalEntry>>('/ledger/journal-entries', q); }
  journalEntry(id: number) { return this.get<M.JournalEntryDetail>(`/ledger/journal-entries/${id}`); }
  reverseJournalEntry(id: number, reason: string) { return this.post<M.JournalEntryDetail>(`/ledger/journal-entries/${id}/reverse`, { reason }); }

  // help assistant
  chat(message: string, conversationId: string | null) { return this.post<M.ChatReply>('/chat/messages', { message, conversationId }); }

  // notifications
  notifications(q: Query) { return this.get<M.Paged<M.AppNotification>>('/notifications', q); }
  unreadCount() { return this.get<{ count: number }>('/notifications/unread-count'); }
  markNotificationRead(id: number) { return this.post<void>(`/notifications/${id}/read`); }

  // documents on requests, invoices, receipts and payments
  attachments(entityType: string, entityId: number) { return this.get<M.Attachment[]>('/attachments', { entityType, entityId }); }
  uploadAttachment(entityType: string, entityId: number, file: File) {
    const body = new FormData();
    body.append('entityType', entityType); body.append('entityId', String(entityId)); body.append('file', file, file.name);
    return this.http.post<M.Attachment>(`${this.base}/attachments`, body);
  }
  downloadAttachment(id: number) { return this.http.get(`${this.base}/attachments/${id}/download`, { responseType: 'blob' }); }
  deleteAttachment(id: number) { return this.http.delete<void>(`${this.base}/attachments/${id}`); }

  // reference data (create when `id` is null, otherwise edit)
  expenseCategories() { return this.get<M.ExpenseCategory[]>('/expense-categories'); }
  inventoryCategories() { return this.get<M.InventoryCategory[]>('/inventory/categories'); }
  saveMaster(path: string, id: number | null, body: unknown) { return id === null ? this.post<unknown>(path, body) : this.put<unknown>(`${path}/${id}`, body); }

  // rule-based insights
  anomalies(status: string) { return this.get<M.AnomalyList>('/insights/anomalies', { status }); }
  reviewAnomaly(a: M.AnomalyAlert, decision: 'Confirmed' | 'Dismissed', note: string) {
    return this.post<M.AnomalyAlert>('/insights/anomalies/review', { ruleCode: a.ruleCode, sourceType: a.sourceType, sourceId: a.sourceId, decision, note });
  }
  budgetRisk(financialPeriodId?: number | null) { return this.get<M.BudgetRiskResult>('/insights/budget-risk', { financialPeriodId }); }
  cashForecast(horizonDays: number) { return this.get<M.CashForecastResult>('/insights/cash-forecast', { horizonDays }); }

  // reports
  reportCatalogue() { return this.get<M.ReportInfo[]>('/reports'); }
  runReport(id: string, q: Query) { return this.get<M.ReportResult>(`/reports/${id}`, q); }
  /** CSV download: needs Report.Export; the file name comes from the server. */
  exportReport(id: string, q: Query): Observable<HttpResponse<Blob>> {
    return this.http.get(`${this.base}/reports/${id}`, { params: params({ ...q, format: 'csv' }), observe: 'response', responseType: 'blob' });
  }

  // administration
  users(q: Query) { return this.get<M.Paged<M.UserListItem>>('/users', q); }
  createUser(u: { branchID: number | null; departmentID: number | null; managerUserID: number | null; firstName: string; lastName: string; email: string; password: string; roleIds: number[] }) { return this.post<unknown>('/users', u); }
  setUserActive(id: number, active: boolean) { return this.post<unknown>(`/users/${id}/${active ? 'activate' : 'deactivate'}`); }
  roles() { return this.get<M.RoleDetail[]>('/roles'); }
  permissions() { return this.get<M.Permission[]>('/permissions'); }
  saveRole(id: number | null, r: { roleName: string; description: string | null; hierarchyLevel: number | null; reportsToRoleID: number | null; isTechnicalOnly: boolean; dataScope: string | null; permissionIds?: number[] }) {
    return id === null ? this.post<M.RoleDetail>('/roles', r) : this.put<M.RoleDetail>(`/roles/${id}`, r);
  }
  setRolePermissions(id: number, permissionIds: number[]) { return this.put<M.RoleDetail>(`/roles/${id}/permissions`, { permissionIds }); }
  auditLogs(q: Query) { return this.get<M.Paged<M.AuditLog>>('/audit-logs', q); }
}
