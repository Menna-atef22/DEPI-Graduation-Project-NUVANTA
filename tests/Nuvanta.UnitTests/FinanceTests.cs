using Nuvanta.Application.Common;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

public class FinanceTests
{
    private const int Accountant = 10, Approver = 11;

    private static (InMemoryUnitOfWork Uow, FakeUser User) Seed()
    {
        var uow = new InMemoryUnitOfWork();
        uow.Set<Account>().AddRange(new[]
        {
            new Account { AccountID = 1, CompanyID = 1, AccountCode = "1100", AccountName = "Cash and Bank", AccountType = "Asset" },
            new Account { AccountID = 2, CompanyID = 1, AccountCode = "2100", AccountName = "Accounts Payable", AccountType = "Liability" },
            new Account { AccountID = 3, CompanyID = 1, AccountCode = "5100", AccountName = "Expenses", AccountType = "Expense" },
        });
        uow.Set<FinancialPeriod>().Add(new FinancialPeriod
        {
            FinancialPeriodID = 1, CompanyID = 1, PeriodName = "FY", Status = "Open",
            StartDate = new DateOnly(2000, 1, 1), EndDate = new DateOnly(2099, 12, 31)
        });
        uow.Set<CashAccount>().Add(new CashAccount { CashAccountID = 1, CompanyID = 1, AccountName = "Main", AccountType = "Bank", CurrencyCode = "EGP", IsActive = true });
        uow.Set<Supplier>().Add(new Supplier { SupplierID = 1, CompanyID = 1, SupplierName = "ACME", Status = "Active" });
        uow.Set<PurchaseOrder>().Add(new PurchaseOrder { PurchaseOrderID = 1, CompanyID = 1, SupplierID = 1, Status = "Received", CurrencyCode = "EGP", TotalAmount = 1000m });
        uow.Set<PurchaseOrderItem>().Add(new PurchaseOrderItem { PurchaseOrderItemID = 1, PurchaseOrderID = 1, ItemID = 1, Quantity = 10, UnitPrice = 100m, LineTotal = 1000m });
        uow.Set<GoodsReceipt>().Add(new GoodsReceipt { GoodsReceiptID = 1, PurchaseOrderID = 1, Status = "Completed" });
        uow.Set<GoodsReceiptItem>().Add(new GoodsReceiptItem { GoodsReceiptItemID = 1, GoodsReceiptID = 1, PurchaseOrderItemID = 1, ReceivedQuantity = 10, AcceptedQuantity = 10 });
        return (uow, new FakeUser { UserId = Accountant, CompanyId = 1 });
    }

    private static SupplierInvoiceService Invoices(InMemoryUnitOfWork uow, FakeUser user)
        => new(uow, user, new LedgerPostingService(uow), Opts.Of(new FinanceSettings()));

    private static PaymentService Payments(InMemoryUnitOfWork uow, FakeUser user)
        => new(uow, user, new LedgerPostingService(uow), Opts.Of(new FinanceSettings()), new RecordingNotifications());

    private static CreateSupplierInvoiceDto Invoice(decimal qty = 10, decimal price = 100m, string number = "INV-1")
        => new(1, number, new DateOnly(2026, 1, 1), null, new[] { new InvoiceLineInputDto(1, "Goods", qty, price) });

    private static async Task<int> MatchedInvoice(InMemoryUnitOfWork uow, FakeUser user)
    {
        var invoices = Invoices(uow, user);
        var created = await invoices.CreateAsync(Invoice());
        var validated = await invoices.ValidateAsync(created.Value!.Invoice.SupplierInvoiceID);
        Assert.Equal("Matched", validated.Value!.Invoice.Status);
        return created.Value.Invoice.SupplierInvoiceID;
    }

    [Fact]
    public async Task Invoice_that_matches_receipt_and_po_posts_one_balanced_entry()
    {
        var (uow, user) = Seed();
        var id = await MatchedInvoice(uow, user);

        var entry = Assert.Single(uow.Set<LedgerEntry>());
        Assert.Equal("SupplierInvoice", entry.SourceType);
        var lines = uow.Set<LedgerEntryLine>();
        Assert.Equal(lines.Sum(l => l.DebitAmount), lines.Sum(l => l.CreditAmount));
        Assert.Equal(1000m, lines.Sum(l => l.DebitAmount));

        // validating again is refused and never posts a second entry
        var again = await Invoices(uow, user).ValidateAsync(id);
        Assert.Equal("INVALID_STATE", again.ErrorCode);
        Assert.Single(uow.Set<LedgerEntry>());
    }

    [Fact]
    public async Task Invoice_quantity_above_received_or_price_above_po_is_flagged_and_not_payable()
    {
        var (uow, user) = Seed();
        var invoices = Invoices(uow, user);

        var created = await invoices.CreateAsync(Invoice(qty: 12, price: 150m));
        var validated = await invoices.ValidateAsync(created.Value!.Invoice.SupplierInvoiceID);

        Assert.Equal("Mismatch", validated.Value!.Invoice.Status);
        var codes = validated.Value.Matching.Issues.Select(i => i.Code).ToList();
        Assert.Contains("QTY_EXCEEDS_RECEIPT", codes);
        Assert.Contains("PRICE_MISMATCH", codes);
        Assert.Empty(uow.Set<LedgerEntry>());
    }

    [Fact]
    public async Task Duplicate_invoice_number_for_same_supplier_is_rejected()
    {
        var (uow, user) = Seed();
        var invoices = Invoices(uow, user);
        Assert.True((await invoices.CreateAsync(Invoice())).IsSuccess);
        Assert.Equal("CONFLICT", (await invoices.CreateAsync(Invoice())).ErrorCode);
    }

    [Fact]
    public async Task Payment_cannot_exceed_the_outstanding_invoice_balance()
    {
        var (uow, user) = Seed();
        var invoiceId = await MatchedInvoice(uow, user);

        var result = await Payments(uow, user).CreateAsync(new CreatePaymentDto(1, "Sandbox", null, "PAY-1", null,
            new[] { new PaymentAllocationInputDto(invoiceId, 1000.01m) }));
        Assert.Equal("OVERPAYMENT", result.ErrorCode);
    }

    [Fact]
    public async Task Creating_a_payment_twice_with_the_same_reference_returns_the_same_payment()
    {
        var (uow, user) = Seed();
        var invoiceId = await MatchedInvoice(uow, user);
        var payments = Payments(uow, user);
        var dto = new CreatePaymentDto(1, "Sandbox", null, "PAY-1", null, new[] { new PaymentAllocationInputDto(invoiceId, 400m) });

        var first = await payments.CreateAsync(dto);
        var second = await payments.CreateAsync(dto);

        Assert.Equal(first.Value!.Payment.PaymentID, second.Value!.Payment.PaymentID);
        Assert.Single(uow.Set<Payment>());
    }

    [Fact]
    public async Task Recorder_cannot_confirm_their_own_payment()
    {
        var (uow, user) = Seed();
        var invoiceId = await MatchedInvoice(uow, user);
        var payments = Payments(uow, user);
        var created = await payments.CreateAsync(new CreatePaymentDto(1, "Sandbox", null, "PAY-1", null, new[] { new PaymentAllocationInputDto(invoiceId, 1000m) }));

        var result = await payments.ConfirmAsync(created.Value!.Payment.PaymentID, new ConfirmPaymentDto(1, null, null));
        Assert.Equal("MAKER_CANNOT_APPROVE", result.ErrorCode);
        Assert.Equal("Pending", uow.Set<Payment>().Single().Status);
    }

    [Fact]
    public async Task Confirming_twice_settles_once_posts_one_entry_and_one_cash_row()
    {
        var (uow, user) = Seed();
        var invoiceId = await MatchedInvoice(uow, user);
        var created = await Payments(uow, user).CreateAsync(new CreatePaymentDto(1, "Sandbox", null, "PAY-1", null, new[] { new PaymentAllocationInputDto(invoiceId, 1000m) }));
        var paymentId = created.Value!.Payment.PaymentID;

        var approver = Payments(uow, new FakeUser { UserId = Approver, CompanyId = 1 });
        var first = await approver.ConfirmAsync(paymentId, new ConfirmPaymentDto(1, "REF-9", null));
        var second = await approver.ConfirmAsync(paymentId, new ConfirmPaymentDto(1, "REF-9", null));

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal("Completed", uow.Set<Payment>().Single().Status);
        Assert.Equal("Paid", uow.Set<SupplierInvoice>().Single().Status);
        Assert.Single(uow.Set<CashTransaction>());
        Assert.Equal(2, uow.Set<LedgerEntry>().Count); // invoice entry + payment entry, no duplicate
        Assert.Single(uow.Set<LedgerEntry>(), e => e.SourceType == "Payment");
        var lines = uow.Set<LedgerEntryLine>();
        Assert.Equal(lines.Sum(l => l.DebitAmount), lines.Sum(l => l.CreditAmount));
    }

    [Fact]
    public async Task Failed_payment_leaves_the_invoice_unpaid_and_creates_no_ledger_or_cash_rows()
    {
        var (uow, user) = Seed();
        var invoiceId = await MatchedInvoice(uow, user);
        var payments = Payments(uow, user);
        var created = await payments.CreateAsync(new CreatePaymentDto(1, "Sandbox", null, "PAY-1", null, new[] { new PaymentAllocationInputDto(invoiceId, 1000m) }));

        var failed = await payments.FailAsync(created.Value!.Payment.PaymentID, new FailPaymentDto("Bank declined"));
        Assert.Equal("Failed", failed.Value!.Payment.Status);

        Assert.Equal("Matched", uow.Set<SupplierInvoice>().Single().Status);
        Assert.Empty(uow.Set<CashTransaction>());
        Assert.Single(uow.Set<LedgerEntry>()); // only the invoice entry

        var confirm = await Payments(uow, new FakeUser { UserId = Approver, CompanyId = 1 })
            .ConfirmAsync(created.Value.Payment.PaymentID, new ConfirmPaymentDto(1, null, null));
        Assert.Equal("INVALID_STATE", confirm.ErrorCode);
    }

    [Fact]
    public async Task Partial_payment_marks_invoice_partially_paid_and_remaining_balance_is_payable()
    {
        var (uow, user) = Seed();
        var invoiceId = await MatchedInvoice(uow, user);
        var approver = Payments(uow, new FakeUser { UserId = Approver, CompanyId = 1 });
        var recorder = Payments(uow, user);

        var p1 = await recorder.CreateAsync(new CreatePaymentDto(1, "Sandbox", null, "PAY-1", null, new[] { new PaymentAllocationInputDto(invoiceId, 400m) }));
        await approver.ConfirmAsync(p1.Value!.Payment.PaymentID, new ConfirmPaymentDto(1, null, null));
        Assert.Equal("PartiallyPaid", uow.Set<SupplierInvoice>().Single().Status);

        var tooMuch = await recorder.CreateAsync(new CreatePaymentDto(1, "Sandbox", null, "PAY-2", null, new[] { new PaymentAllocationInputDto(invoiceId, 700m) }));
        Assert.Equal("OVERPAYMENT", tooMuch.ErrorCode);
        var rest = await recorder.CreateAsync(new CreatePaymentDto(1, "Sandbox", null, "PAY-3", null, new[] { new PaymentAllocationInputDto(invoiceId, 600m) }));
        Assert.True(rest.IsSuccess);
    }

    [Fact]
    public async Task Another_companys_invoice_is_not_found()
    {
        var (uow, user) = Seed();
        var id = await MatchedInvoice(uow, user);
        var stranger = Invoices(uow, new FakeUser { UserId = 99, CompanyId = 2 });

        Assert.Null(await stranger.GetDetailAsync(id));
        Assert.Equal("NOT_FOUND", (await stranger.ValidateAsync(id)).ErrorCode);
    }

    // ---------- ledger ----------
    [Fact]
    public async Task Ledger_refuses_an_unbalanced_entry_and_posts_the_same_source_only_once()
    {
        var (uow, _) = Seed();
        var ledger = new LedgerPostingService(uow);
        var date = new DateOnly(2026, 1, 1);

        var bad = await ledger.PostAsync(1, date, "x", "Manual", 1, "EGP", 10,
            new[] { new Nuvanta.Application.Interfaces.PostingLine(1, 100m, 0m), new Nuvanta.Application.Interfaces.PostingLine(2, 0m, 99m) });
        Assert.Equal("UNBALANCED_ENTRY", bad.ErrorCode);
        Assert.Empty(uow.Set<LedgerEntry>());

        var lines = new[] { new Nuvanta.Application.Interfaces.PostingLine(1, 100m, 0m), new Nuvanta.Application.Interfaces.PostingLine(2, 0m, 100m) };
        var first = await ledger.PostAsync(1, date, "x", "Manual", 1, "EGP", 10, lines);
        var second = await ledger.PostAsync(1, date, "x", "Manual", 1, "EGP", 10, lines);
        Assert.Equal(first.Value, second.Value);
        Assert.Single(uow.Set<LedgerEntry>());
    }

    [Fact]
    public async Task Reversal_creates_a_swapped_entry_links_the_original_and_cannot_repeat()
    {
        var (uow, user) = Seed();
        await MatchedInvoice(uow, user);
        var original = uow.Set<LedgerEntry>().Single();
        var amounts = uow.Set<LedgerEntryLine>().Select(l => (l.AccountID, l.DebitAmount, l.CreditAmount)).ToList();

        var reverser = new LedgerService(uow, new FakeUser { UserId = Approver, CompanyId = 1 }, new LedgerPostingService(uow));
        var result = await reverser.ReverseAsync(original.LedgerEntryID, new ReverseJournalEntryDto("wrong invoice"));

        Assert.True(result.IsSuccess);
        Assert.Equal(2, uow.Set<LedgerEntry>().Count);
        Assert.Equal(result.Value!.Entry.LedgerEntryID, original.ReversedByEntryID);
        Assert.Equal(amounts, uow.Set<LedgerEntryLine>().Where(l => l.LedgerEntryID == original.LedgerEntryID)
            .Select(l => (l.AccountID, l.DebitAmount, l.CreditAmount)).ToList()); // original untouched
        Assert.Equal(result.Value.Entry.TotalDebit, result.Value.Entry.TotalCredit);

        var again = await reverser.ReverseAsync(original.LedgerEntryID, new ReverseJournalEntryDto("again"));
        Assert.Equal("INVALID_STATE", again.ErrorCode);
    }

    [Fact]
    public async Task Creator_cannot_reverse_their_own_entry()
    {
        var (uow, user) = Seed();
        await MatchedInvoice(uow, user);
        var ledger = new LedgerService(uow, user, new LedgerPostingService(uow));

        var result = await ledger.ReverseAsync(uow.Set<LedgerEntry>().Single().LedgerEntryID, new ReverseJournalEntryDto("oops"));
        Assert.Equal("MAKER_CANNOT_APPROVE", result.ErrorCode);
    }
}

public class CashAccountTests
{
    [Fact]
    public async Task Cash_account_balance_is_opening_plus_incoming_minus_outgoing_and_ignores_other_companies()
    {
        var uow = new Nuvanta.UnitTests.TestSupport.InMemoryUnitOfWork();
        uow.Set<Nuvanta.Domain.Entities.CashAccount>().AddRange(new[]
        {
            new Nuvanta.Domain.Entities.CashAccount { CashAccountID = 1, CompanyID = 1, AccountName = "Main", AccountType = "Bank", CurrencyCode = "EGP", OpeningBalance = 1000m, IsActive = true },
            new Nuvanta.Domain.Entities.CashAccount { CashAccountID = 2, CompanyID = 2, AccountName = "Other", AccountType = "Bank", CurrencyCode = "EGP", OpeningBalance = 5m, IsActive = true },
        });
        uow.Set<Nuvanta.Domain.Entities.CashTransaction>().AddRange(new[]
        {
            new Nuvanta.Domain.Entities.CashTransaction { CashTransactionID = 1, CashAccountID = 1, TransactionType = "Incoming", Amount = 300m, Status = "Completed" },
            new Nuvanta.Domain.Entities.CashTransaction { CashTransactionID = 2, CashAccountID = 1, TransactionType = "Outgoing", Amount = 120m, Status = "Completed" },
            new Nuvanta.Domain.Entities.CashTransaction { CashTransactionID = 3, CashAccountID = 1, TransactionType = "Outgoing", Amount = 999m, Status = "Pending" },
        });
        var cash = new Nuvanta.Application.Services.CashService(uow, new Nuvanta.UnitTests.TestSupport.FakeUser { UserId = 1, CompanyId = 1 },
            new Nuvanta.Application.Services.LedgerPostingService(uow),
            Nuvanta.UnitTests.TestSupport.Opts.Of(new Nuvanta.Application.Common.FinanceSettings()));

        var account = Assert.Single(await cash.GetAccountsAsync());
        Assert.Equal("Main", account.AccountName);
        Assert.Equal(1180m, account.CurrentBalance);
    }
}
