// Shapes returned by the NUVANTA API (JSON is camelCase of the C# record names).

export interface Paged<T> {
  page: number;
  pageSize: number;
  totalCount: number;
  items: T[];
}

export interface Budget {
  budgetID: number; companyID: number; financialPeriodID: number; budgetName: string; totalAmount: number;
  currencyCode: string; status: string; createBy: number; approvedBy: number | null; approvedAt: string | null; createDate: string | null; openingCash: number;
}
export interface BudgetAllocation {
  allocationId: number; budgetId: number; departmentId: number | null; costCenterId: number | null; categoryId: number | null; allocatedAmount: number;
  committedAmount: number; spentAmount: number; availableAmount: number;
}
export interface BudgetDetail { budget: Budget; allocations: BudgetAllocation[]; totalAllocated: number; }
export interface BudgetSummary {
  budgetId: number; currency: string; approvedAmount: number; plannedAmount: number; committedAmount: number; spentAmount: number; availableAmount: number;
}

export interface Department { departmentID: number; companyID: number; branchID: number | null; parentDepartmentID: number | null; departmentName: string; description: string | null; }
export interface CostCenter { costCenterID: number; companyID: number; departmentID: number | null; costCenterName: string; description: string | null; }
export interface Attachment {
  attachmentID: number; entityType: string; entityID: number; fileName: string; contentType: string; sizeBytes: number;
  uploadedBy: number; uploadedByName: string | null; uploadedAt: string;
}
export interface ExpenseCategory { categoryID: number; categoryName: string; description: string | null; }
export interface InventoryCategory { inventoryCategoryID: number; categoryName: string; description: string | null; isActive: boolean; }

export interface PurchaseRequest {
  purchaseRequestID: number; companyID: number; requestedBy: number; departmentID: number; budgetID: number; costCenterID: number | null;
  requestDate: string; submittedAt: string | null; approvedAt: string | null; status: string; justification: string; expectedTotalAmount: number;
}
export interface PurchaseRequestItem { requestItemID: number; itemID: number | null; itemDescription: string; quantity: number; estimatedUnitPrice: number; lineTotal: number; }
export interface ApprovalStep { approvalStepID: number; stepNumber: number; assignedTo: number | null; requiredRoleID: number | null; isRequired: boolean; status: string; decisionDate: string | null; }
export interface ApprovalAction { approvalActionID: number; approvalStepID: number; actionBy: number; actionType: string; actionDate: string | null; comments: string | null; }
export interface PurchaseRequestDetail { request: PurchaseRequest; items: PurchaseRequestItem[]; steps: ApprovalStep[]; history: ApprovalAction[]; }
export interface ApprovalInboxItem {
  approvalStepID: number; approvalRequestID: number; purchaseRequestID: number; stepNumber: number; requestedBy: number;
  departmentID: number; justification: string; totalAmount: number; submittedAt: string | null;
}
export interface CreatePurchaseRequest {
  departmentID: number; budgetID: number; costCenterID: number | null; justification: string;
  items: { itemID: number | null; itemDescription: string; quantity: number; estimatedUnitPrice: number }[];
}

export interface Supplier { supplierID: number; companyID: number; supplierName: string; taxNumber: string | null; email: string | null; phone: string | null; address: string | null; status: string; createdAt: string | null; }
export interface PurchaseOrder {
  purchaseOrderID: number; companyID: number; supplierID: number; purchaseRequestID: number | null; orderDate: string; expectedDeliveryDate: string | null;
  deliveryAddress: string | null; currencyCode: string; status: string; totalAmount: number; createdBy: number;
}
export interface PurchaseOrderLine { purchaseOrderItemID: number; requestItemID: number | null; itemID: number; itemName: string | null; quantity: number; unitPrice: number; lineTotal: number; receivedQuantity: number; outstandingQuantity: number; }
export interface PurchaseOrderDetail { order: PurchaseOrder; supplier: Supplier; lines: PurchaseOrderLine[]; receiptStatus: string; }

export interface InventoryItem { itemID: number; companyID: number; inventoryCategoryID: number | null; itemName: string; sku: string; description: string | null; unitOfMeasure: string; minimumStockLevel: number | null; isActive: boolean; quantityOnHand: number; }
export interface Stock { itemID: number; itemName: string; sku: string; unitOfMeasure: string; warehouseID: number; warehouseName: string; quantityOnHand: number; lastUpdatedAt: string | null; }
export interface LowStockAlert { itemID: number; itemName: string; sku: string; unitOfMeasure: string; minimumStockLevel: number | null; quantityOnHand: number; warehouseID: number | null; warehouseName: string | null; }

export interface SupplierInvoice {
  supplierInvoiceID: number; companyID: number; supplierID: number; supplierName: string | null; purchaseOrderID: number | null; invoiceNumber: string;
  invoiceDate: string; dueDate: string | null; currencyCode: string; totalAmount: number; paidAmount: number; outstandingAmount: number; status: string; createdBy: number; createdAt: string | null;
}
export interface InvoiceLine { invoiceItemID: number; purchaseOrderItemID: number | null; itemID: number | null; description: string; quantity: number; unitPrice: number; taxAmount: number; discountAmount: number; lineTotal: number; }
export interface InvoiceMatchIssue { code: string; message: string; purchaseOrderItemID: number | null; }
export interface InvoiceDetail { invoice: SupplierInvoice; lines: InvoiceLine[]; matching: { isMatch: boolean; issues: InvoiceMatchIssue[] }; }

export interface Payment {
  paymentID: number; companyID: number; supplierID: number | null; paymentDate: string; amount: number; paymentMethod: string; providerName: string | null;
  providerTransactionID: string | null; paymentReference: string | null; transactionReference: string | null; failureReason: string | null; status: string; recordedBy: number; notes: string | null;
}
export interface PaymentDetail { payment: Payment; allocations: { paymentAllocationID: number; supplierInvoiceID: number; invoiceNumber: string | null; allocatedAmount: number }[]; cashTransactionID: number | null; ledgerEntryID: number | null; }
export interface CashAccount { cashAccountID: number; accountName: string; accountType: string; currencyCode: string; isActive: boolean; currentBalance: number; }

export interface LedgerAccount { accountID: number; parentAccountID: number | null; accountCode: string; accountName: string; accountType: string; isActive: boolean; }
export interface JournalEntry {
  ledgerEntryID: number; companyID: number; financialPeriodID: number; entryDate: string; description: string | null; sourceType: string | null; sourceID: number | null;
  status: string; createdBy: number; postedAt: string | null; reversedByEntryID: number | null; currencyCode: string; totalDebit: number; totalCredit: number;
}
export interface JournalEntryDetail { entry: JournalEntry; lines: { ledgerEntryLineID: number; accountID: number; accountCode: string; accountName: string; debitAmount: number; creditAmount: number; description: string | null }[]; }

export interface StatusCount { status: string; count: number; }
export interface DashboardOverview {
  companyId: number; purchaseRequests: StatusCount[]; purchaseOrders: StatusCount[]; unpaidInvoicesCount: number; unpaidInvoicesAmount: number;
  paymentsCompletedAmount: number; lowStockItems: number; myPendingApprovals: number | null;
}
export interface DashboardBudget {
  companyId: number; currencyCode: string; budgetsCount: number; approvedAmount: number; plannedAmount: number; committedAmount: number; spentAmount: number; availableAmount: number;
  departments: { departmentId: number; departmentName: string; approverdAmount: number; plannedAmount: number; commitedAmount: number; spentAmount: number; availableAmount: number }[];
}
export interface DashboardCashFlow {
  companyId: number; fromDate: string; toDate: string; totalInflow: number; totalOutflow: number; netCashFlow: number; totalBalance: number;
  accounts: { cashAccountID: number; accountName: string; currencyCode: string; openingBalance: number; inflow: number; outflow: number; currentBalance: number }[];
}

export interface AppNotification { notificationID: number; notificationType: string; title: string; message: string; entityType: string | null; entityID: number | null; isRead: boolean; createdAt: string; readAt: string | null; }

export interface RoleSummary { roleID: number; roleName: string; hierarchyLevel: number | null; dataScope: string | null; isTechnicalOnly: boolean; }
export interface UserListItem {
  userID: number; companyID: number; branchID: number | null; departmentID: number | null; departmentName: string | null; managerUserID: number | null; managerName: string | null;
  firstName: string; lastName: string; email: string; isActive: boolean; lastLoginAt: string | null; roles: RoleSummary[];
}
export interface RoleDetail { roleID: number; companyID: number | null; roleName: string; description: string | null; hierarchyLevel: number | null; reportsToRoleID: number | null; reportsToRoleName: string | null; isTechnicalOnly: boolean; dataScope: string | null; permissions: string[]; }

export interface AuditLog { auditLogID: number; userID: number | null; actionType: string; entityType: string; entityID: number | null; oldValues: string | null; newValues: string | null; ipAddress: string | null; correlationID: string | null; createdAt: string | null; }
export interface ApprovalRule {
  approvalRuleID: number; ruleName: string; entityType: string; minAmount: number; maxAmount: number | null; priority: number; isActive: boolean;
  steps: { approvalRuleStepID: number; stepNumber: number; stepType: string; requiredRoleID: number | null; requiredRoleName: string | null; isRequired: boolean }[];
}

export interface FinancialPeriod { financialPeriodID: number; periodName: string; startDate: string; endDate: string; status: string; }
export interface Warehouse { warehouseID: number; warehouseName: string; location: string | null; status: string; }
export interface ChatReply { conversationId: string; reply: string; sources: string[]; answered: boolean; }
export interface ReportParameter { key: string; label: string; type: string; }
export interface ReportInfo { id: string; title: string; description: string; parameters: ReportParameter[]; }
export interface ReportColumn { key: string; label: string; type: string; }
export interface ReportResult {
  id: string; title: string; generatedAtUtc: string; parameters: string; columns: ReportColumn[];
  rows: Record<string, string | number | null>[]; totals: Record<string, number>; note: string | null;
}
export interface Permission { permissionID: number; permissionName: string; description: string | null; }
export interface CashTransaction { cashTransactionID: number; cashAccountID: number; cashAccountName: string; paymentID: number | null; transactionDate: string; transactionType: string; amount: number; referenceNumber: string | null; status: string; }

// rule-based insights
export interface AnomalyRuleInfo { code: string; title: string; description: string; sourceType: string; }
export interface AnomalyAlert {
  ruleCode: string; severity: string; title: string; detail: string; sourceType: string; sourceId: number; amount: number;
  occurredAt: string; actorId: number; actorName: string | null; status: string; reviewNote: string | null; reviewedBy: number | null; reviewedAt: string | null;
}
export interface AnomalyList { openCount: number; confirmedCount: number; dismissedCount: number; items: AnomalyAlert[]; rules: AnomalyRuleInfo[]; }
export interface BudgetRiskItem {
  departmentId: number; departmentName: string; approved: number; committed: number; spent: number; available: number;
  usedPercent: number; projectedPercent: number | null; level: string; message: string;
}
export interface BudgetRiskResult { currencyCode: string; financialPeriodId: number | null; periodName: string | null; elapsedPercent: number | null; items: BudgetRiskItem[]; method: string; }
export interface CashForecastPoint { day: number; date: string; expectedBalance: number; }
export interface CashForecastCurrency {
  currencyCode: string; currentBalance: number; avgDailyInflow: number; avgDailyOutflow: number; payablesDue: number;
  expectedBalance: number; balanceAfterDuePayables: number; level: string; message: string; points: CashForecastPoint[];
}
export interface CashForecastResult { horizonDays: number; lookbackDays: number; currencies: CashForecastCurrency[]; method: string; }
