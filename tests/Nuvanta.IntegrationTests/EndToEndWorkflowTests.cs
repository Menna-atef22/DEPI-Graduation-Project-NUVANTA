using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Nuvanta.Domain.Entities;

namespace Nuvanta.IntegrationTests;

/// <summary>
/// The demonstration from the Core Backend spec (section 14), driven through HTTP with one token per persona:
/// budget -> purchase request -> approval -> PO -> goods receipt -> invoice -> payment -> ledger -> audit.
/// </summary>
public class EndToEndWorkflowTests : IClassFixture<ApiFactory>
{
    private const int Co = 1;
    private const int Employee = 1, FinanceManager = 2, Cfo = 3, DeptManager = 4, Procurement = 5, Warehouse = 6, Accountant = 7, PaymentApprover = 8, Auditor = 9;

    private readonly ApiFactory _factory;
    public EndToEndWorkflowTests(ApiFactory factory) => _factory = factory;

    private HttpClient As(int user, params string[] permissions) => _factory.ClientFor(user, Co, permissions);

    private static async Task<JsonElement> Ok(HttpResponseMessage r, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var text = await r.Content.ReadAsStringAsync();
        Assert.True(r.StatusCode == expected, $"{(int)r.StatusCode} {r.RequestMessage?.Method} {r.RequestMessage?.RequestUri?.PathAndQuery}: {text}");
        return string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement;
    }

    private static async Task<JsonElement> Created(HttpResponseMessage r) => await Ok(r, HttpStatusCode.Created);

    private static async Task<string?> Code(HttpResponseMessage r)
    {
        var body = JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;
        return body.TryGetProperty("code", out var c) ? c.GetString() : body.TryGetProperty("errorCode", out var e) ? e.GetString() : null;
    }

    private void SeedCompany()
    {
        _factory.Seed(db =>
        {
            db.Companies.Add(new Company { CompanyID = Co, CompanyName = "Acme", CurrencyCode = "EGP", IsActive = true });
            db.Departments.Add(new Department { DepartmentID = 10, CompanyID = Co, DepartmentName = "IT" });
            db.FinancialPeriods.Add(new FinancialPeriod { FinancialPeriodID = 1, CompanyID = Co, PeriodName = "FY", Status = "Open", StartDate = new DateOnly(2000, 1, 1), EndDate = new DateOnly(2099, 12, 31) });
            db.Accounts.AddRange(
                new Account { AccountID = 1, CompanyID = Co, AccountCode = "1100", AccountName = "Cash and Bank", AccountType = "Asset", IsActive = true },
                new Account { AccountID = 2, CompanyID = Co, AccountCode = "2100", AccountName = "Accounts Payable", AccountType = "Liability", IsActive = true },
                new Account { AccountID = 3, CompanyID = Co, AccountCode = "5100", AccountName = "Equipment Expenses", AccountType = "Expense", IsActive = true });
            db.CashAccounts.Add(new CashAccount { CashAccountID = 1, CompanyID = Co, AccountName = "Main bank", AccountType = "Bank", CurrencyCode = "EGP", OpeningBalance = 100_000m, IsActive = true });
            db.Warehouses.Add(new Warehouse { WarehouseID = 1, CompanyID = Co, WarehouseName = "Main", Status = "Active" });
            db.InventoryItems.Add(new InventoryItem { ItemID = 1, CompanyID = Co, ItemName = "Monitor", SKU = "MON-1", UnitOfMeasure = "pcs", IsActive = true });
            db.Suppliers.Add(new Supplier { SupplierID = 1, CompanyID = Co, SupplierName = "ACME Supplies", Status = "Active" });

            db.Users.AddRange(
                U(Employee, "Employee", manager: DeptManager), U(FinanceManager, "FinMgr"), U(Cfo, "CFO"), U(DeptManager, "DeptMgr"),
                U(Procurement, "Procurement"), U(Warehouse, "Warehouse"), U(Accountant, "Accountant"), U(PaymentApprover, "PayApprover"), U(Auditor, "Auditor"));

            // up to 50,000: the requester's direct manager approves
            db.ApprovalRules.Add(new ApprovalRule { ApprovalRuleID = 1, CompanyID = Co, RuleName = "Small", EntityType = "PurchaseRequest", MinAmount = 0, MaxAmount = 50_000m, Priority = 1, IsActive = true });
            db.ApprovalRuleSteps.Add(new ApprovalRuleStep { ApprovalRuleID = 1, StepNumber = 1, StepType = "DirectManager" });
        });
    }

    private static User U(int id, string name, int? manager = null) => new()
    {
        UserID = id, CompanyID = Co, ManagerUserID = manager, FirstName = name, LastName = "Test", Email = $"{name.ToLower()}@test.com", IsActive = true,
    };

    [Fact]
    public async Task Budget_to_payment_to_ledger_with_a_different_person_at_every_control_point()
    {
        SeedCompany();

        // 1. Finance Manager creates a budget with an allocation; the CFO approves it (maker != checker)
        var finance = As(FinanceManager, "Budget.View", "Budget.Create");
        var budget = await Created(await finance.PostAsJsonAsync("/api/v1/budgets", new { financialPeriodID = 1, budgetName = "IT 2026", totalAmount = 100_000, currencyCode = "EGP" }));
        var budgetId = budget.GetProperty("budgetID").GetInt32();
        await Ok(await finance.PostAsJsonAsync($"/api/v1/budgets/{budgetId}/allocations", new { allocations = new[] { new { allocationId = (int?)null, departmentId = 10, costCenterId = (int?)null, categoryId = (int?)null, allocatedAmount = 100_000 } } }));
        await Ok(await finance.PostAsync($"/api/v1/budgets/{budgetId}/submit", null));

        var selfApprove = await As(FinanceManager, "Budget.Approve").PostAsJsonAsync($"/api/v1/budgets/{budgetId}/approve", new { });
        Assert.Equal(HttpStatusCode.Forbidden, selfApprove.StatusCode);
        Assert.Equal("MAKER_CANNOT_APPROVE", await Code(selfApprove));

        await Ok(await As(Cfo, "Budget.Approve").PostAsJsonAsync($"/api/v1/budgets/{budgetId}/approve", new { }));

        // 2. Employee requests 2 monitors; the requester cannot approve; the direct manager can
        var employee = As(Employee, "Request.View", "Request.Create");
        var pr = await Created(await employee.PostAsJsonAsync("/api/v1/purchase-requests", new
        {
            departmentID = 10, budgetID = budgetId, costCenterID = (int?)null, justification = "Replacement monitors",
            items = new[] { new { itemID = (int?)1, itemDescription = "Office monitor", quantity = 2, estimatedUnitPrice = 4500 } },
        }));
        var prId = pr.GetProperty("request").GetProperty("purchaseRequestID").GetInt32();
        await Ok(await employee.PostAsync($"/api/v1/purchase-requests/{prId}/submit", null));

        var inbox = await Ok(await As(DeptManager, "Approval.View", "Approval.Decide").GetAsync("/api/v1/approvals/inbox"));
        Assert.Equal(1, inbox.GetProperty("totalCount").GetInt32());
        var ownInbox = await Ok(await As(Employee, "Approval.View").GetAsync("/api/v1/approvals/inbox"));
        Assert.Equal(0, ownInbox.GetProperty("totalCount").GetInt32());

        var selfDecision = await As(Employee, "Approval.Decide").PostAsJsonAsync($"/api/v1/purchase-requests/{prId}/approve", new { comments = "me" });
        Assert.Equal("MAKER_CANNOT_APPROVE", await Code(selfDecision));
        await Ok(await As(DeptManager, "Approval.Decide").PostAsJsonAsync($"/api/v1/purchase-requests/{prId}/approve", new { comments = "ok" }));

        var summaryAfterApproval = await Ok(await finance.GetAsync($"/api/v1/budgets/{budgetId}/summary"));
        Assert.Equal(9000m, summaryAfterApproval.GetProperty("committedAmount").GetDecimal()); // reserved exactly once
        Assert.Equal(0m, summaryAfterApproval.GetProperty("spentAmount").GetDecimal());

        // 3. Procurement orders from an active supplier and issues the PO
        var procurement = As(Procurement, "PO.View", "PO.Manage", "Supplier.View");
        var po = await Created(await procurement.PostAsJsonAsync("/api/v1/purchase-orders", new { purchaseRequestID = prId, supplierID = 1 }));
        var poId = po.GetProperty("order").GetProperty("purchaseOrderID").GetInt32();
        var poLineId = po.GetProperty("lines")[0].GetProperty("purchaseOrderItemID").GetInt32();
        await Ok(await procurement.PostAsync($"/api/v1/purchase-orders/{poId}/submit", null));

        // 4. Warehouse receives the goods; stock rises through a movement
        var warehouse = As(Warehouse, "Receipt.Record", "Receipt.View", "Inventory.View");
        await Created(await warehouse.PostAsJsonAsync("/api/v1/goods-receipts", new
        {
            purchaseOrderID = poId, warehouseID = 1,
            lines = new[] { new { purchaseOrderItemID = poLineId, receivedQuantity = 2, acceptedQuantity = 2, rejectedQuantity = 0, notes = (string?)null } },
        }));
        var stock = await Ok(await warehouse.GetAsync("/api/v1/inventory/stock"));
        Assert.Equal(2m, stock.GetProperty("items")[0].GetProperty("quantityOnHand").GetDecimal());
        var overReceipt = await warehouse.PostAsJsonAsync("/api/v1/goods-receipts", new
        {
            purchaseOrderID = poId, warehouseID = 1,
            lines = new[] { new { purchaseOrderItemID = poLineId, receivedQuantity = 1, acceptedQuantity = 1, rejectedQuantity = 0, notes = (string?)null } },
        });
        Assert.NotEqual(HttpStatusCode.Created, overReceipt.StatusCode); // nothing outstanding any more

        // 5. Accountant registers the invoice and validates it against the PO and receipt
        var accountant = As(Accountant, "Invoice.Manage", "Invoice.View", "Payment.Record", "Payment.View", "Ledger.View", "Cash.View");
        var invoice = await Ok(await accountant.PostAsJsonAsync("/api/v1/supplier-invoices", new
        {
            purchaseOrderID = poId, invoiceNumber = "INV-1", invoiceDate = "2026-03-01",
            lines = new[] { new { purchaseOrderItemID = poLineId, description = "Monitors", quantity = 2, unitPrice = 4500, taxAmount = 0, discountAmount = 0 } },
        }), HttpStatusCode.Created);
        var invoiceId = invoice.GetProperty("invoice").GetProperty("supplierInvoiceID").GetInt32();
        var validated = await Ok(await accountant.PostAsync($"/api/v1/supplier-invoices/{invoiceId}/validate", null));
        Assert.Equal("Matched", validated.GetProperty("invoice").GetProperty("status").GetString());

        // 6. Accountant records the payment; someone else confirms it; confirming twice settles once
        var payment = await Created(await accountant.PostAsJsonAsync("/api/v1/payments", new
        {
            supplierID = 1, paymentMethod = "Sandbox", paymentReference = "PAY-1",
            allocations = new[] { new { supplierInvoiceID = invoiceId, amount = 9000 } },
        }));
        var paymentId = payment.GetProperty("payment").GetProperty("paymentID").GetInt32();

        var ownConfirm = await As(Accountant, "Payment.Approve").PostAsJsonAsync($"/api/v1/payments/{paymentId}/confirm", new { cashAccountID = 1 });
        Assert.Equal("MAKER_CANNOT_APPROVE", await Code(ownConfirm));

        var approver = As(PaymentApprover, "Payment.Approve", "Payment.View");
        var confirmed = await Ok(await approver.PostAsJsonAsync($"/api/v1/payments/{paymentId}/confirm", new { cashAccountID = 1 }));
        Assert.Equal("Completed", confirmed.GetProperty("payment").GetProperty("status").GetString());
        await Ok(await approver.PostAsJsonAsync($"/api/v1/payments/{paymentId}/confirm", new { cashAccountID = 1 }));

        // 7. Books and budget reflect it once: balanced ledger, one cash row, invoice paid, budget spent
        var entries = await Ok(await accountant.GetAsync("/api/v1/ledger/journal-entries"));
        Assert.Equal(2, entries.GetProperty("totalCount").GetInt32()); // invoice + payment
        foreach (var e in entries.GetProperty("items").EnumerateArray())
            Assert.Equal(e.GetProperty("totalDebit").GetDecimal(), e.GetProperty("totalCredit").GetDecimal());

        var cash = await Ok(await accountant.GetAsync("/api/v1/cash-transactions/accounts"));
        Assert.Equal(91_000m, cash[0].GetProperty("currentBalance").GetDecimal());

        var paidInvoice = await Ok(await accountant.GetAsync($"/api/v1/supplier-invoices/{invoiceId}"));
        Assert.Equal("Paid", paidInvoice.GetProperty("invoice").GetProperty("status").GetString());

        var summaryAfterPayment = await Ok(await finance.GetAsync($"/api/v1/budgets/{budgetId}/summary"));
        Assert.Equal(9000m, summaryAfterPayment.GetProperty("spentAmount").GetDecimal());
        Assert.Equal(0m, summaryAfterPayment.GetProperty("committedAmount").GetDecimal());
        Assert.Equal(91_000m, summaryAfterPayment.GetProperty("availableAmount").GetDecimal());

        // 7b. A mistake is corrected by a reversal entry by someone else; the original stays untouched and links to it
        var firstEntryId = entries.GetProperty("items").EnumerateArray().Select(e => e.GetProperty("ledgerEntryID").GetInt32()).Min();
        var ownReversal = await As(Accountant, "Ledger.Post").PostAsJsonAsync($"/api/v1/ledger/journal-entries/{firstEntryId}/reverse", new { reason = "own" });
        Assert.Equal("MAKER_CANNOT_APPROVE", await Code(ownReversal));

        var reversal = await Ok(await As(Cfo, "Ledger.Post").PostAsJsonAsync($"/api/v1/ledger/journal-entries/{firstEntryId}/reverse", new { reason = "wrong supplier" }));
        Assert.Equal(reversal.GetProperty("entry").GetProperty("totalDebit").GetDecimal(), reversal.GetProperty("entry").GetProperty("totalCredit").GetDecimal());
        var original = await Ok(await accountant.GetAsync($"/api/v1/ledger/journal-entries/{firstEntryId}"));
        Assert.Equal(reversal.GetProperty("entry").GetProperty("ledgerEntryID").GetInt32(), original.GetProperty("entry").GetProperty("reversedByEntryID").GetInt32());
        var again = await As(Cfo, "Ledger.Post").PostAsJsonAsync($"/api/v1/ledger/journal-entries/{firstEntryId}/reverse", new { reason = "twice" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        // 8. The requester was told, and the auditor can trace who did what
        var notifications = await Ok(await As(Employee).GetAsync("/api/v1/notifications"));
        Assert.Contains(notifications.GetProperty("items").EnumerateArray(), n => n.GetProperty("notificationType").GetString() == "PurchaseRequestApproved");

        var audit = await Ok(await As(Auditor, "Audit.View").GetAsync("/api/v1/audit-logs?pageSize=100"));
        var actions = audit.GetProperty("items").EnumerateArray().Select(a => a.GetProperty("actionType").GetString()).ToList();
        Assert.Contains("Budgets.approve", actions);
        Assert.Contains("PurchaseRequests.Approve", actions);
        Assert.Contains("Payments.Confirm", actions);
        Assert.All(audit.GetProperty("items").EnumerateArray(), a => Assert.NotEqual(JsonValueKind.Null, a.GetProperty("userID").ValueKind));
    }
}
