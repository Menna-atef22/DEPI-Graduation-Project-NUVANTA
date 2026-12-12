# NUVANTA API Documentation

REST API of the NUVANTA backend (ASP.NET Core, .NET 10). **136 endpoints.**

- **Base URL:** `http://localhost:8080/api/v1` (Docker) or `https://localhost:7197/api/v1` (`dotnet run`). Every path below is relative to it.
- **Interactive docs:** Swagger UI at `/swagger` (Development environment only).
- **Format:** JSON, camelCase. Dates are ISO 8601. Money is a decimal number.

## Quick start

1. **Sign in** with `POST /api/v1/auth/login` and copy `accessToken` from the answer.

   ```http
   POST /api/v1/auth/login
   Content-Type: application/json

   { "email": "user@advancedtech.com", "password": "<password>" }
   ```

2. **Call any endpoint** with the header `Authorization: Bearer <accessToken>`.
3. **When the token expires**, call `POST /api/v1/auth/refresh` with the `refreshToken`. Each refresh token works once.

## Rules that apply to every endpoint

| Rule | Meaning |
|---|---|
| **Permission check** | The *Access* column lists the permission the caller needs (one of them is enough). Checked on the server, never only in the UI. |
| **Company isolation** | You only ever see your own company. The company, user and department come from the token, never from the request. |
| **Data scope** | Inside the company, a user sees only the records their role allows (own, department or company). See [DataScope_Matrix.md](DataScope_Matrix.md). |
| **Maker-checker** | The person who creates a financial request can never approve it (`403 MAKER_CANNOT_APPROVE`). |
| **Paging** | List endpoints accept `page` and `pageSize` and return `{ "page", "pageSize", "totalCount", "items" }`. |
| **Rate limit** | Public sign-in endpoints and the help assistant are rate limited (`429`). |

## Errors

Every error is `application/problem+json` with a stable `code` and a `traceId` (quote it when reporting a problem).

```json
{ "status": 409, "title": "Request is not in a state that allows this.", "code": "INVALID_STATE", "traceId": "0HN..." }
```


## Authentication

Sign-in, token refresh, sign-out and password handling. Public endpoints are rate limited.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| POST | `/auth/register` | public | Registers a new account (only when self-registration is turned on). Body: `{ firstName, lastName, email, password, companyId?, branchId?, departmentId? }`. |
| POST | `/auth/login` | public | Signs in and returns an access token and a refresh token. Body: `{ email, password }`. |
| POST | `/auth/refresh` | public | Exchanges a refresh token for a new token pair. Body: `{ refreshToken }`. |
| POST | `/auth/logout` | public | Revokes a refresh token. Body: `{ refreshToken?, revokeAllSessions? }`. |
| POST | `/auth/forgot-password` | public | Starts a password reset. The answer is the same whether or not the address exists. Body: `{ email }`. |
| POST | `/auth/reset-password` | public | Sets a new password with a single-use reset token. Body: `{ email, token, newPassword }`. |
| POST | `/auth/change-password` | signed-in | Changes the password of the signed-in user. Body: `{ currentPassword, newPassword }`. |
| GET | `/auth/me` | signed-in | Gets the profile, roles and permissions of the signed-in user. |

## Users

Users, their roles and reporting lines.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/users` | Users.View | Lists users with search and filters in the data scope of the caller. Query: `departmentId`, `roleId`, `isActive`, `search`, `page`, `pageSize`. |
| GET | `/users/hierarchy` | Users.View | Gets the reporting tree of the company. |
| GET | `/users/{id}` | Users.View | Gets one user. |
| GET | `/users/{id}/subordinates` | Users.View | Lists the people below a user. Query: `includeIndirect`. |
| POST | `/users` | Users.Manage | Creates a user. Body: `{ branchID?, departmentID?, managerUserID?, firstName, lastName, email, password, roleIds }`. |
| PUT | `/users/{id}` | Users.Manage | Changes the details of a user. Body: `{ branchID?, departmentID?, managerUserID?, firstName, lastName, email }`. |
| POST | `/users/{id}/activate` | Users.Manage | Activates a user. |
| POST | `/users/{id}/deactivate` | Users.Manage | Deactivates a user so they can no longer sign in. |
| PUT | `/users/{id}/roles` | Users.Manage | Replaces the roles of a user. Body: `{ roleIds }`. |
| PUT | `/users/{id}/manager` | Users.Manage | Sets the manager a user reports to. Body: `{ managerUserID? }`. |

## Roles and permissions

Roles, the role hierarchy and permissions.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/roles` | Roles.View | Lists the roles with their permissions. |
| GET | `/roles/hierarchy` | Roles.View | Gets the roles as a tree. |
| GET | `/roles/{id}` | Roles.View | Gets one role. |
| POST | `/roles` | Roles.Manage | Creates a role. Body: `{ roleName, description?, hierarchyLevel?, reportsToRoleID?, isTechnicalOnly?, dataScope?, permissionIds? }`. |
| PUT | `/roles/{id}` | Roles.Manage | Changes a role. Body: `{ roleName, description?, hierarchyLevel?, reportsToRoleID?, isTechnicalOnly?, dataScope? }`. |
| PUT | `/roles/{id}/permissions` | Roles.Manage | Replaces the permissions of a role. Permissions the caller does not hold cannot be granted. Body: `{ permissionIds }`. |
| GET | `/permissions` | Roles.View | Lists every permission that exists. |

## Companies

Companies (tenants). A user only ever sees their own company.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/companies` | Company.View | Lists the companies the user may see (their own). |
| GET | `/companies/{id}` | Company.View | Gets the user own company. |
| GET | `/companies/{id}/departments` | Company.View | Lists the departments of a company. |
| POST | `/companies` | Company.Manage | Creates a company. Body: `{ companyName, currencyCode, taxNumber?, email?, phone?, street?, city?, country? }`. |

## Departments and cost centers

Departments, their members and cost centers.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/departments` | Organization.View | Lists the departments of the company. Query: `page`, `pageSize`. |
| GET | `/departments/{id}` | Organization.View | Gets one department. |
| POST | `/departments` | Organization.Manage | Creates a department. Body: `{ branchID?, parentDepartmentID?, departmentName, description? }`. |
| PUT | `/departments/{id}` | Organization.Manage | Changes a department. Body: `{ branchID?, parentDepartmentID?, departmentName, description? }`. |
| GET | `/departments/{id}/members` | Organization.View | Lists the users of a department. |
| GET | `/cost-centers` | Organization.View | Lists the cost centers of the company. |

## Budgets

Budgets, their allocations and the approval workflow, plus financial periods and department summaries.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/budgets` | Budget.View | Lists the budgets the user may see, with period, status and department filters. Query: `financialPeriodId`, `status`, `departmentId`, `page`, `pageSize`. |
| GET | `/budgets/{budgetId}` | Budget.View | Gets a budget with its allocations. |
| POST | `/budgets` | Budget.Create | Creates a draft budget. Body: `{ financialPeriodID, budgetName, totalAmount, currencyCode, openingCash? }`. |
| PUT | `/budgets/{id}` | Budget.Create | Changes a draft budget. Body: `{ budgetName, totalAmount, currencyCode, openingCash? }`. |
| POST | `/budgets/{id}/allocations` | Budget.Create | Replaces the allocations of a draft budget. Body: `{ allocations }`. |
| POST | `/budgets/{id}/submit` | Budget.Create | Submits a draft budget for approval. |
| POST | `/budgets/{id}/approve` | Budget.Approve | Approves a submitted budget. The creator can never approve it (`MAKER_CANNOT_APPROVE`). Body: `{  }`. |
| POST | `/budgets/{id}/cancel` | Budget.Create | Cancels a budget that is not approved yet. |
| POST | `/budgets/{id}/reject` | Budget.Approve | Rejects a submitted budget with a reason. Body: `{ reson }`. |
| GET | `/financial-periods` | Budget.View | Lists the financial periods. |
| GET | `/budgets/{id}/summary` | Budget.View | Gets allocated, committed, spent and available amounts of a budget. |
| GET | `/departments/{id}/budget-summary` | Budget.View | Gets the budget position of one department. |

## Reference data

Maintenance of reference data: periods, categories, cost centers, items, warehouses, cash accounts and ledger accounts.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| POST | `/financial-periods` | Budget.Manage | Creates a financial period. Body: `{ periodName, startDate, endDate }`. |
| PUT | `/financial-periods/{id}` | Budget.Manage | Changes a financial period. Body: `{ periodName, startDate, endDate }`. |
| GET | `/expense-categories` | Budget.View / Budget.Manage | Lists the expense categories. |
| POST | `/expense-categories` | Budget.Manage | Creates an expense category. Body: `{ categoryName, description? }`. |
| PUT | `/expense-categories/{id}` | Budget.Manage | Changes an expense category. Body: `{ categoryName, description? }`. |
| POST | `/cost-centers` | Budget.Manage | Creates a cost center. Body: `{ departmentID?, costCenterName, description? }`. |
| PUT | `/cost-centers/{id}` | Budget.Manage | Changes a cost center. Body: `{ departmentID?, costCenterName, description? }`. |
| GET | `/inventory/categories` | Inventory.View / Inventory.Manage | Lists the inventory categories. |
| POST | `/inventory/categories` | Inventory.Manage | Creates an inventory category. Body: `{ categoryName, description?, isActive? }`. |
| PUT | `/inventory/categories/{id}` | Inventory.Manage | Changes an inventory category. Body: `{ categoryName, description?, isActive? }`. |
| POST | `/inventory/items` | Inventory.Manage | Creates an inventory item. Body: `{ inventoryCategoryID?, itemName, sKU, description?, unitOfMeasure, minimumStockLevel?, isActive? }`. |
| PUT | `/inventory/items/{id}` | Inventory.Manage | Changes an inventory item. Body: `{ inventoryCategoryID?, itemName, sKU, description?, unitOfMeasure, minimumStockLevel?, isActive? }`. |
| POST | `/inventory/warehouses` | Inventory.Manage | Creates a warehouse. Body: `{ warehouseName, location?, status? }`. |
| PUT | `/inventory/warehouses/{id}` | Inventory.Manage | Changes a warehouse. Body: `{ warehouseName, location?, status? }`. |
| POST | `/cash-accounts` | Cash.Manage | Creates a cash account. Body: `{ accountName, accountType, currencyCode, openingBalance, isActive? }`. |
| PUT | `/cash-accounts/{id}` | Cash.Manage | Changes a cash account. Body: `{ accountName, accountType, currencyCode, openingBalance, isActive? }`. |
| POST | `/ledger/accounts` | Ledger.Manage | Creates a ledger account. Body: `{ parentAccountID?, accountCode, accountName, accountType, isActive? }`. |
| PUT | `/ledger/accounts/{id}` | Ledger.Manage | Changes a ledger account. Body: `{ parentAccountID?, accountCode, accountName, accountType, isActive? }`. |

## Purchase requests and approvals

Purchase requests and their approval chain, plus the approval inbox.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/purchase-requests` | Request.View | Lists purchase requests in the data scope of the user. Query: `status`, `requestedBy`, `departmentId`, `fromDate`, `toDate`, `page`, `pageSize`. |
| GET | `/purchase-requests/{id}` | Request.View | Gets a purchase request with its lines and approval steps. |
| POST | `/purchase-requests` | Request.Create | Creates a draft purchase request for the signed-in user. Body: `{ departmentID, budgetID, costCenterID?, justification, items }`. |
| PUT | `/purchase-requests/{id}` | Request.Create | Changes a draft or returned request. Body: `{ departmentID, budgetID, costCenterID?, justification, items }`. |
| POST | `/purchase-requests/{id}/submit` | Request.Create | Submits a request and starts its approval chain. |
| POST | `/purchase-requests/{id}/cancel` | Request.Create | Cancels a request and releases any reserved budget. |
| POST | `/purchase-requests/{id}/approve` | Approval.Decide | Approves the current step. The requester can never approve their own request (`MAKER_CANNOT_APPROVE`). Body: `{ comments? }`. |
| POST | `/purchase-requests/{id}/reject` | Approval.Decide | Rejects a request with a reason. Body: `{ reason }`. |
| POST | `/purchase-requests/{id}/return` | Approval.Decide | Sends a request back to the requester for changes. Body: `{ reason }`. |
| GET | `/approvals/inbox` | Approval.View | Lists the requests waiting for the signed-in user to decide. Query: `page`, `pageSize`. |

## Purchase orders

Purchase orders created from approved requests.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/purchase-orders` | PO.View | Lists purchase orders with filters, limited to the ones the user may see. Query: `status`, `supplierId`, `purchaseRequestId`, `fromDate`, `toDate`, `page`, `pageSize`. |
| GET | `/purchase-orders/{id}` | PO.View | Gets a purchase order with its lines. |
| POST | `/purchase-orders` | PO.Manage | Creates an order from an approved purchase request. Body: `{ purchaseRequestID, supplierID, expectedDeliveryDate?, deliveryAddress? }`. |
| POST | `/purchase-orders/{id}/submit` | PO.Manage | Sends an order to the supplier. |
| POST | `/purchase-orders/{id}/cancel` | PO.Manage | Cancels an order that has not been received. Body: `{ reason? }`. |

## Goods receipts

Goods receipts that increase stock for a purchase order.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| POST | `/goods-receipts` | Receipt.Record | Records the receipt of goods for a purchase order and updates the stock. Body: `{ purchaseOrderID, warehouseID, receiptDate?, notes?, lines }`. |
| GET | `/goods-receipts/{id}` | Receipt.View | Gets a goods receipt with its lines. |

## Inventory

Read access to warehouses, items, stock levels, movements and low-stock alerts.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/inventory/warehouses` | Inventory.View / Receipt.Record | Lists the warehouses the user may see. |
| GET | `/inventory/items` | Inventory.View | Lists inventory items with search and filters. Query: `search`, `categoryId`, `isActive`, `page`, `pageSize`. |
| GET | `/inventory/stock` | Inventory.View | Lists the stock balance per item and warehouse. Query: `warehouseId`, `itemId`, `page`, `pageSize`. |
| GET | `/inventory/stock/{itemId}/movements` | Inventory.View | Lists the stock movements of one item. Query: `warehouseId`, `fromDate`, `toDate`, `page`, `pageSize`. |
| GET | `/inventory/alerts/low-stock` | Inventory.View | Lists items at or below their minimum level. Query: `warehouseId`. |

## Suppliers

Suppliers of the company.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/suppliers` | Supplier.View | Lists suppliers with search and status filters. Query: `search`, `status`, `page`, `pageSize`. |
| GET | `/suppliers/{id}` | Supplier.View | Gets a supplier with its summary. |
| POST | `/suppliers` | Supplier.Manage | Creates a supplier. Body: `{ supplierName, taxNumber?, email?, phone?, address? }`. |
| PUT | `/suppliers/{id}` | Supplier.Manage | Changes a supplier. Body: `{ supplierName, taxNumber?, email?, phone?, address?, status }`. |

## Supplier invoices

Supplier invoices and three-way matching.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| POST | `/supplier-invoices` | Invoice.Manage | Records a supplier invoice. Body: `{ purchaseOrderID, invoiceNumber, invoiceDate, dueDate?, lines }`. |
| GET | `/supplier-invoices` | Invoice.View | Lists invoices with supplier, status and due-date filters. Query: `supplierId`, `status`, `dueBefore`, `page`, `pageSize`. |
| GET | `/supplier-invoices/{id}` | Invoice.View | Gets an invoice with its lines. |
| POST | `/supplier-invoices/{id}/validate` | Invoice.Manage | Matches the invoice with its order and receipt (three-way matching). |

## Payments

Supplier payments and their life cycle.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| POST | `/payments` | Payment.Record | Creates a pending payment against one or more invoices. A repeated idempotency reference returns the existing payment. Body: `{ supplierID, paymentMethod, providerName?, paymentReference, notes?, allocations }`. |
| GET | `/payments` | Payment.View | Lists payments with filters. Query: `supplierId`, `status`, `fromDate`, `toDate`, `page`, `pageSize`. |
| GET | `/payments/{id}` | Payment.View | Gets a payment with its allocations. |
| POST | `/payments/{id}/confirm` | Payment.Approve | Confirms a payment: settles the invoices, moves cash and posts the journal entry once only. Body: `{ cashAccountID, transactionReference?, providerTransactionID? }`. |
| POST | `/payments/{id}/process` | Payment.Record / Payment.Approve | Moves a pending payment to processing. |
| POST | `/payments/{id}/refund` | Payment.Approve | Refunds a paid payment and reverses its effects. Body: `{ reason }`. |
| POST | `/payments/{id}/fail` | Payment.Record / Payment.Approve | Marks a payment as failed. The invoices stay unpaid. Body: `{ reason }`. |

## Cash

Cash and bank accounts and their transactions.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/cash-transactions/accounts` | Cash.View / Payment.Approve | Lists the cash accounts with their balances. |
| GET | `/cash-transactions` | Cash.View | Lists cash transactions with filters. Query: `cashAccountId`, `type`, `fromDate`, `toDate`, `page`, `pageSize`. |
| POST | `/cash-transactions` | Cash.Manage | Records a manual cash movement. Body: `{ cashAccountID, transactionType, amount, counterAccountID, referenceNumber?, description?, transactionDate? }`. |

## General ledger

The chart of accounts and journal entries, and reversal of posted entries.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/ledger/accounts` | Ledger.View | Lists the ledger accounts. |
| GET | `/ledger/journal-entries` | Ledger.View | Lists journal entries with date, source and status filters. Query: `fromDate`, `toDate`, `sourceType`, `status`, `page`, `pageSize`. |
| GET | `/ledger/journal-entries/{id}` | Ledger.View | Gets a journal entry with its lines. |
| POST | `/ledger/journal-entries/{id}/reverse` | Ledger.Post | Reverses a posted journal entry by posting its mirror image. Body: `{ reason }`. |

## Dashboards

Figures for the role dashboards.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/dashboard/overview` | signed-in | Gets the overview cards for the signed-in user. |
| GET | `/dashboard/budget` | Budget.View | Gets the budget figures for a period. Query: `financialPeriodId`. |
| GET | `/dashboard/cash-flow` | Cash.View | Gets cash inflow and outflow between two dates. Query: `fromDate`, `toDate`. |

## Reports

Financial reports, optionally exported as CSV.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/reports` | Report.View | Lists the reports available to the user. |
| GET | `/reports/{id}` | Report.View | Runs a report and returns its rows, or a CSV file when `format=csv`. Query: `fromDate`, `toDate`, `asOf`, `financialPeriodId`, `format`. |

## Insights (rule-based)

Rule-based insights: anomaly alerts, budget-overrun risk and a cash forecast.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/insights/anomalies` | AI.View | Lists the anomaly alerts, optionally filtered by review status. Query: `status`. |
| POST | `/insights/anomalies/review` | AI.Review | Records a reviewer decision on an anomaly alert. Body: `ReviewAnomalyRequest`. |
| GET | `/insights/budget-risk` | AI.View | Flags budgets that are being spent faster than their period passes. Query: `financialPeriodId`. |
| GET | `/insights/cash-forecast` | AI.View | Projects the cash balance for the coming days. Query: `horizonDays`. |

## Audit log

Read-only access to the audit trail of the company.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/audit-logs` | Audit.View | Searches the audit log by entity, user, action and date range. Query: `entityType`, `entityId`, `userId`, `actionType`, `fromDate`, `toDate`, `page`, `pageSize`. |
| GET | `/audit-logs/{id}` | Audit.View | Gets one audit entry. |

## Attachments

Files attached to purchase requests and other documents.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/attachments` | Attachment.View | Lists the files attached to a document (entity type and id in the query string). Query: `entityType`, `entityId`. |
| POST | `/attachments` | Attachment.Add | Attaches a file to a document. The size and type are checked. |
| GET | `/attachments/{id}/download` | Attachment.View | Downloads the content of an attachment. |
| DELETE | `/attachments/{id}` | Attachment.Add | Deletes an attachment. |

## Notifications

In-app notifications of the signed-in user.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/notifications` | signed-in | Lists the notifications of the signed-in user, optionally only the unread ones. Query: `unreadOnly`, `page`, `pageSize`. |
| GET | `/notifications/unread-count` | signed-in | Counts the unread notifications of the signed-in user. |
| POST | `/notifications/{id}/read` | signed-in | Marks one notification as read. |

## Help assistant

The in-app help assistant.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| POST | `/chat/messages` | signed-in | Sends a question to the help assistant and returns its answer. Body: `{ message, conversationId? }`. |

## Approval rules

Approval chains: the amount ranges and the ordered approver steps a purchase request must pass.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/approval-rules` | Approval.View / Approval.Configure | Lists approval rules, one page at a time where the list can be long. Query: `entityType`. |
| GET | `/approval-rules/{id}` | Approval.View / Approval.Configure | Gets one approval rule. |
| POST | `/approval-rules` | Approval.Configure | Creates a approval rule. Body: `{ ruleName, entityType, minAmount, maxAmount?, priority, isActive, steps }`. |
| PUT | `/approval-rules/{id}` | Approval.Configure | Changes a approval rule. Body: `{ ruleName, entityType, minAmount, maxAmount?, priority, isActive, steps }`. |
| POST | `/approval-rules/{id}/activate` | Approval.Configure | Turns an approval rule on. |
| POST | `/approval-rules/{id}/deactivate` | Approval.Configure | Turns an approval rule off so new approvals ignore it. |

## Health

Liveness and database health checks.

| Method | Endpoint | Access | What it does |
|---|---|---|---|
| GET | `/health` | public | Reports that the API is running. Public, so a load balancer or Docker health check can call it. |
| GET | `/health/database` | System.Health | Checks the database connection and the expected schema objects. |

## Error codes

| HTTP | Code | When |
|---|---|---|
| 400 | `VALIDATION` / `VALIDATION_ERROR` | A field is missing or invalid. |
| 400 | `WEAK_PASSWORD`, `INVALID_RESET_TOKEN` | Password problems. |
| 400 | `ALLOCATION_EXCEEDS_BUDGET`, `OVERPAYMENT`, `UNBALANCED_ENTRY`, `NO_OPEN_PERIOD` | A finance rule was broken. |
| 401 | `INVALID_CREDENTIALS`, `INVALID_REFRESH_TOKEN`, `REFRESH_TOKEN_EXPIRED`, `TOKEN_REUSE_DETECTED`, `UNAUTHORIZED` | Wrong credentials, a bad or expired token, or no token at all. |
| 403 | `FORBIDDEN` | The role lacks the permission, or the record is outside the user's scope. |
| 403 | `MAKER_CANNOT_APPROVE` | The creator tried to approve their own request. |
| 404 | `NOT_FOUND` | The record does not exist in the user's company. |
| 409 | `INVALID_STATE` | The action is not allowed in the current status (for example approving a draft). |
| 409 | `BUDGET_EXCEEDED` | Approving would exceed the available budget. |
| 409 | `CONFLICT`, `EMAIL_IN_USE`, `HIERARCHY_CYCLE` | A duplicate, or two users changed the same record. |
| 403 | `ACCOUNT_INACTIVE`, `REGISTRATION_DISABLED` | The account is deactivated, or self-registration is off. |
| 423 | `ACCOUNT_LOCKED` | Too many failed sign-ins; try again after the lockout time. |
| 429 | | Too many requests. |
| 500 | `INTERNAL_ERROR` | Unexpected error. No stack trace is returned outside Development. |

## Typical flows

**Purchase to payment**

1. `POST /purchase-requests` → `POST /purchase-requests/{id}/submit`
2. Approvers: `GET /approvals/inbox` → `POST /purchase-requests/{id}/approve`
3. `POST /purchase-orders` → `POST /purchase-orders/{id}/submit`
4. `POST /goods-receipts` (stock goes up)
5. `POST /supplier-invoices` → `POST /supplier-invoices/{id}/validate` (three-way match)
6. `POST /payments` → `POST /payments/{id}/confirm` (ledger and cash updated once)

**Budget**

`POST /budgets` → `POST /budgets/{id}/allocations` → `POST /budgets/{id}/submit` → `POST /budgets/{id}/approve`

---

Generated from the controllers. The request and response field lists are in the XML comments of the DTOs and in Swagger.
