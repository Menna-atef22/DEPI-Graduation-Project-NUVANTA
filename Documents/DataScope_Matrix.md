# Data scope matrix

The authorization spec asks for "a Data Scope table per role and per module". Company isolation (company A never sees
company B) is a separate, stricter check that applies everywhere. **Data scope is what a user may see inside their own company.**

## 1. Role → scope (seeded in `Roles.DataScope`, GROUP10)

| Scope | Roles | What it means |
|---|---|---|
| **All** | Platform Administrator | Whole company (technical role, outside the approval chain) |
| **Company** | CEO, CFO, Operations Director, Internal Audit Manager, Auditor | Every record of the company |
| **Department** | Finance Manager, Procurement Manager, IT Manager, Accountant, Procurement Officer | Records of their own department and the departments below it |
| **Warehouse** | Warehouse Manager, Warehouse Officer | Treated as **Department**: there is no user-to-warehouse assignment table yet |
| **Own** | Employee | Only records they created |

- A user with several roles gets the **widest** scope. A role with no scope recorded, an unknown value, or a token with no role means **Own** (least privilege).
- The scope is read from the database on each request (not from the token), so changing a role takes effect immediately.
- Implementation: `Nuvanta.Application/Common/Security/DataScope.cs` (`IDataScopeService`, `DataScope.Allows(owner, department)`).

## 2. Module → what the scope restricts

| Module | Rule |
|---|---|
| **Purchase requests** (list, detail) | Own: my requests. Department: my department(s) too. Company/All: all. **Always visible regardless of scope:** requests I must approve or have an approval step on; and, for holders of `PO.Manage` (procurement), every *Approved* request (that is what they turn into orders). Outside scope = 404. |
| **Budgets** (list, detail, summary, department summary) | Company/All scope and holders of `Budget.Create` / `Budget.Approve` see every budget. Everyone else sees only budgets that give *their department(s)* an allocation, **only those allocations**, and the budget total shown is their share. Another department's summary = 404. The dashboard budget cards follow the same rule. |
| **Users** (list, detail) | Own: only themselves. Department: users of their department(s). Company/All: everyone. (The organisation chart stays visible: it is structure, not personal data.) |
| **Dashboard overview** | Request counts follow the scope. Purchase-order, invoice, payment and low-stock figures are shown only to holders of `PO.View` / `Invoice.View` / `Payment.View` / `Inventory.View`; otherwise they read 0. |
| **Approvals inbox, notifications** | Always "mine": by assignment / by recipient. |

## 3. Not scoped by department, on purpose (permission-gated, company-wide by function)

Purchase orders, goods receipts, inventory, supplier invoices, payments, the ledger and cash, suppliers, reports,
audit log, insights. These are functional processes: a user either holds the permission (finance, procurement,
warehouse, audit, executives) or gets 403. Splitting them by the requester's department would stop procurement
from ordering for other departments or finance from paying them. **Known limit:** warehouse users see every warehouse,
because a user can't be assigned to a warehouse yet (needs a `UserWarehouses` table).

## 4. How it is tested
`DataScopeTests` and `DataScopeModuleTests` (unit, 24 tests) and `DataScopeApiTests` (HTTP, same endpoint with different
roles). Checked on SQL Server with the seeded users: Employee sees 1 request / 1 budget; IT Manager 1 request / 4 users;
CFO all.
