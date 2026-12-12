#pragma warning disable CS1591 // property names are self-describing; the types are documented
using Microsoft.Extensions.Options;
using Nuvanta.Application.Common;
using Nuvanta.Application.Common.Security;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Services;

/// <summary>
/// Phase 1 never moves real money: a payment is a sandbox simulation or the record of an externally completed
/// transfer. Pending -> (Processing) -> Paid | Failed, and Paid -> Refunded. Only Paid payments settle invoices, spend budget and reach the ledger.
/// </summary>
public sealed class PaymentService : IPaymentService
{
    public static readonly string[] Methods = { "Bank Transfer", "Sandbox", "External Transfer" };

    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly ILedgerPostingService _ledger;
    private readonly FinanceSettings _settings;
    private readonly INotificationService _notifications;

    private readonly IRecordScope? _recordScope;
    private static readonly string[] FullView = { "Payment.Record", "Payment.Approve" };

    /// <summary>Creates the service with the dependencies it needs.</summary>
    public PaymentService(IUnitOfWork uow, ICurrentUserService currentUser, ILedgerPostingService ledger, IOptions<FinanceSettings> settings, INotificationService notifications, IRecordScope? recordScope = null)
    {
        _recordScope = recordScope;
        _notifications = notifications;
        _uow = uow;
        _currentUser = currentUser;
        _ledger = ledger;
        _settings = settings.Value;
    }

    private int CompanyId => _currentUser.CompanyId ?? throw new InvalidOperationException("No company in token.");
    private int UserId => _currentUser.UserId ?? throw new InvalidOperationException("No user in token.");

    /// <inheritdoc />
    public async Task<GenericResult<PaymentDetailDto>> CreateAsync(CreatePaymentDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.PaymentReference))
            return Fail("VALIDATION", "PaymentReference (idempotency key) is required.");
        if (!Methods.Contains(dto.PaymentMethod, StringComparer.OrdinalIgnoreCase))
            return Fail("VALIDATION", $"PaymentMethod must be one of: {string.Join(", ", Methods)}.");
        if (dto.Allocations is null || dto.Allocations.Count == 0)
            return Fail("VALIDATION", "At least one invoice allocation is required.");
        if (dto.Allocations.Any(a => a.Amount <= 0))
            return Fail("VALIDATION", "Allocation amounts must be greater than zero.");
        if (dto.Allocations.Select(a => a.SupplierInvoiceID).Distinct().Count() != dto.Allocations.Count)
            return Fail("VALIDATION", "Each invoice can appear only once in a payment.");

        var companyId = CompanyId;
        var reference = dto.PaymentReference.Trim();

        // idempotent create: the same reference returns the payment that already exists
        var existing = await _uow.Repository<Payment>().FirstOrDefaultAsync(p => p.CompanyID == companyId && p.PaymentReference == reference, ct);
        if (existing is not null)
            return GenericResult<PaymentDetailDto>.Success((await GetDetailAsync(existing.PaymentID, ct))!);

        var supplier = await _uow.Repository<Supplier>().GetByIdAsync(dto.SupplierID, ct);
        if (supplier is null || !_currentUser.IsInCompany(supplier.CompanyID))
            return Fail("NOT_FOUND", "Supplier not found.");

        var invoiceIds = dto.Allocations.Select(a => a.SupplierInvoiceID).ToList();
        // tracked copies, read BEFORE computing what is already allocated: the save below touches them, so if a concurrent
        // payment for the same invoice commits first, our UPDATE hits a different RowVersion and fails with 409
        // instead of letting both payments over-allocate the invoice
        var invoices = new Dictionary<int, SupplierInvoice>();
        foreach (var invoiceId in invoiceIds)
            if (await _uow.Repository<SupplierInvoice>().GetByIdAsync(invoiceId, ct) is { } tracked) invoices[invoiceId] = tracked;
        if (invoices.Count != invoiceIds.Count || invoices.Values.Any(i => i.CompanyID != companyId))
            return Fail("NOT_FOUND", "One or more invoices were not found.");
        if (invoices.Values.Any(i => i.SupplierID != dto.SupplierID))
            return Fail("VALIDATION", "All invoices must belong to the payment supplier.");
        if (invoices.Values.Select(i => i.CurrencyCode).Distinct().Count() != 1)
            return Fail("VALIDATION", "All invoices in one payment must use the same currency.");
        if (invoices.Values.Any(i => !InvoiceStatuses.IsPayable(i.Status)))
            return Fail("INVALID_STATE", "Only validated (Matched or PartiallyPaid) invoices can be paid.");

        // open payments count too, so two pending payments cannot over-allocate one invoice
        var allocated = await InvoiceBalances.AllocatedAsync(_uow, invoiceIds, includePending: true, excludePaymentId: null, ct);
        foreach (var a in dto.Allocations)
        {
            var outstanding = invoices[a.SupplierInvoiceID].TotalAmount - allocated[a.SupplierInvoiceID];
            if (a.Amount > outstanding)
                return Fail("OVERPAYMENT", $"Allocation {a.Amount} exceeds the outstanding balance {outstanding} of invoice {invoices[a.SupplierInvoiceID].InvoiceNumber}.");
        }

        var payment = new Payment
        {
            CompanyID = companyId,
            SupplierID = dto.SupplierID,
            PaymentDate = DateTime.UtcNow,
            Amount = dto.Allocations.Sum(a => a.Amount),
            PaymentMethod = Methods.First(m => m.Equals(dto.PaymentMethod, StringComparison.OrdinalIgnoreCase)),
            ProviderName = dto.ProviderName?.Trim(),
            PaymentReference = reference,
            Status = PaymentStatuses.Pending,
            RecordedBy = UserId,
            Notes = dto.Notes?.Trim()
        };

        await _uow.ExecuteInTransactionAsync(async () =>
        {
            await _uow.Repository<Payment>().AddAsync(payment, ct);
            await _uow.SaveChangesAsync(ct);
            foreach (var a in dto.Allocations)
                await _uow.Repository<PaymentAllocation>().AddAsync(new PaymentAllocation
                {
                    PaymentID = payment.PaymentID,
                    SupplierInvoiceID = a.SupplierInvoiceID,
                    AllocatedAmount = a.Amount
                }, ct);
            // touch the invoices so the optimistic lock (RowVersion) is checked for this save
            foreach (var invoice in invoices.Values)
                _uow.Repository<SupplierInvoice>().Update(invoice);
            await _uow.SaveChangesAsync(ct);
            return true;
        }, ct);

        return GenericResult<PaymentDetailDto>.Success((await GetDetailAsync(payment.PaymentID, ct))!);
    }

    /// <inheritdoc />
    public async Task<PagedResult<PaymentDto>> GetPagedAsync(
        int? supplierId, string? status, DateTime? fromDate, DateTime? toDate, int page, int pageSize, CancellationToken ct = default)
    {
        var companyId = CompanyId;
        var toExclusive = toDate?.Date.AddDays(1);
        var visible = _recordScope is null ? null : await _recordScope.VisiblePaymentIdsAsync(companyId, FullView, ct);
        var result = await _uow.Repository<Payment>().GetPageAsync(
            p => p.CompanyID == companyId
                 && (visible == null || visible.Contains(p.PaymentID))
                 && (supplierId == null || p.SupplierID == supplierId)
                 && (status == null || p.Status == status)
                 && (fromDate == null || p.PaymentDate >= fromDate)
                 && (toExclusive == null || p.PaymentDate < toExclusive),
            q => q.OrderByDescending(p => p.PaymentDate).ThenByDescending(p => p.PaymentID), page, pageSize, ct);
        return new PagedResult<PaymentDto>(page, pageSize, result.TotalCount, result.Items.Select(ToDto).ToList());
    }

    /// <inheritdoc />
    public async Task<PaymentDetailDto?> GetDetailAsync(int id, CancellationToken ct = default)
    {
        var payment = await _uow.Repository<Payment>().GetByIdAsync(id, ct);
        if (payment is null || !_currentUser.IsInCompany(payment.CompanyID)) return null;
        if (_recordScope is not null && await _recordScope.VisiblePaymentIdsAsync(payment.CompanyID, FullView, ct) is { } visible && !visible.Contains(id)) return null;

        var allocations = await _uow.Repository<PaymentAllocation>().FindAsync(a => a.PaymentID == id, ct);
        var invoiceIds = allocations.Select(a => a.SupplierInvoiceID).ToList();
        var numbers = (await _uow.Repository<SupplierInvoice>().FindAsync(i => invoiceIds.Contains(i.SupplierInvoiceID), ct))
            .ToDictionary(i => i.SupplierInvoiceID, i => i.InvoiceNumber);
        var cash = await _uow.Repository<CashTransaction>().FirstOrDefaultAsync(c => c.PaymentID == id, ct);
        var entry = await _uow.Repository<LedgerEntry>().FirstOrDefaultAsync(
            e => e.CompanyID == payment.CompanyID && e.SourceType == "Payment" && e.SourceID == id, ct);

        return new PaymentDetailDto(
            ToDto(payment),
            allocations.Select(a => new PaymentAllocationDto(a.PaymentAllocationID, a.SupplierInvoiceID, numbers.GetValueOrDefault(a.SupplierInvoiceID), a.AllocatedAmount)).ToList(),
            cash?.CashTransactionID, entry?.LedgerEntryID);
    }

    /// <inheritdoc />
    public async Task<GenericResult<PaymentDetailDto>> ConfirmAsync(int id, ConfirmPaymentDto dto, CancellationToken ct = default)
    {
        var payment = await _uow.Repository<Payment>().GetByIdAsync(id, ct);
        if (payment is null || !_currentUser.IsInCompany(payment.CompanyID))
            return Fail("NOT_FOUND", "Payment not found.");

        // idempotent: confirming an already paid payment returns it unchanged, it never settles twice
        if (payment.Status == PaymentStatuses.Paid)
            return GenericResult<PaymentDetailDto>.Success((await GetDetailAsync(id, ct))!);
        if (payment.Status is not (PaymentStatuses.Pending or PaymentStatuses.Processing))
            return Fail("INVALID_STATE", $"A {payment.Status} payment cannot be confirmed.");

        if (payment.RecordedBy == UserId)
            return Fail("MAKER_CANNOT_APPROVE", "The user who recorded a payment cannot confirm it.");

        if (payment.PaymentMethod == "External Transfer" && string.IsNullOrWhiteSpace(dto.TransactionReference))
            return Fail("VALIDATION", "An externally completed transfer needs its transaction reference as evidence.");

        var cashAccount = await _uow.Repository<CashAccount>().GetByIdAsync(dto.CashAccountID, ct);
        if (cashAccount is null || !_currentUser.IsInCompany(cashAccount.CompanyID) || !cashAccount.IsActive)
            return Fail("VALIDATION", "The cash account does not exist or is inactive.");

        var allocations = await _uow.Repository<PaymentAllocation>().FindAsync(a => a.PaymentID == id, ct);
        var invoiceIds = allocations.Select(a => a.SupplierInvoiceID).ToList();
        // tracked copies, read BEFORE computing what is already settled: if another payment settles one of these invoices
        // before our save, our UPDATE hits a different RowVersion and fails with 409 instead of over-paying the invoice
        var invoices = new Dictionary<int, SupplierInvoice>();
        foreach (var invoiceId in invoiceIds)
            if (await _uow.Repository<SupplierInvoice>().GetByIdAsync(invoiceId, ct) is { } tracked) invoices[invoiceId] = tracked;
        if (invoices.Values.Any(i => i.CurrencyCode != cashAccount.CurrencyCode))
            return Fail("VALIDATION", "The cash account currency differs from the invoice currency.");
        if (invoices.Values.Any(i => !InvoiceStatuses.IsPayable(i.Status)))
            return Fail("INVALID_STATE", "An invoice of this payment is no longer payable.");

        var settled = await InvoiceBalances.AllocatedAsync(_uow, invoiceIds, includePending: false, excludePaymentId: id, ct);
        foreach (var a in allocations)
            if (a.AllocatedAmount > invoices[a.SupplierInvoiceID].TotalAmount - settled[a.SupplierInvoiceID])
                return Fail("OVERPAYMENT", $"Invoice {invoices[a.SupplierInvoiceID].InvoiceNumber} was already paid by another payment.");

        var cashLedger = await _ledger.ResolveAccountIdAsync(payment.CompanyID, _settings.CashAccountCode, ct);
        var payables = await _ledger.ResolveAccountIdAsync(payment.CompanyID, _settings.PayablesAccountCode, ct);
        if (cashLedger is null || payables is null)
            return Fail("ACCOUNT_NOT_CONFIGURED", "The cash or accounts-payable ledger account is not configured for this company.");

        var now = DateTime.UtcNow;
        var outcome = await _uow.ExecuteInTransactionAsync(async () =>
        {
            // Post first: if the ledger refuses (no open period, bad account) nothing else has been touched.
            // Dr accounts payable / Cr cash and bank. Posting is idempotent per (Payment, id).
            var posted = await _ledger.PostAsync(payment.CompanyID, DateOnly.FromDateTime(now),
                $"Payment {payment.PaymentReference}", "Payment", id, cashAccount.CurrencyCode, UserId,
                new[]
                {
                    new PostingLine(payables.Value, payment.Amount, 0m, "Settle accounts payable"),
                    new PostingLine(cashLedger.Value, 0m, payment.Amount, "Cash out")
                }, ct);
            if (!posted.IsSuccess) return posted;

            payment.Status = PaymentStatuses.Paid;
            payment.PaymentDate = now;
            payment.TransactionReference = dto.TransactionReference?.Trim();
            payment.ProviderTransactionID = dto.ProviderTransactionID?.Trim();

            foreach (var a in allocations)
            {
                // FindAsync returns untracked rows, so load the tracked copy to have the status change saved
                var invoice = (await _uow.Repository<SupplierInvoice>().GetByIdAsync(a.SupplierInvoiceID, ct))!;
                invoice.Status = settled[a.SupplierInvoiceID] + a.AllocatedAmount >= invoice.TotalAmount
                    ? InvoiceStatuses.Paid : InvoiceStatuses.PartiallyPaid;
            }

            if (!await _uow.Repository<CashTransaction>().AnyAsync(c => c.PaymentID == id, ct))
                await _uow.Repository<CashTransaction>().AddAsync(new CashTransaction
                {
                    CashAccountID = cashAccount.CashAccountID,
                    PaymentID = id,
                    TransactionDate = now,
                    TransactionType = "Outgoing",
                    Amount = payment.Amount,
                    ReferenceNumber = payment.TransactionReference ?? payment.PaymentReference,
                    Status = "Completed"
                }, ct);

            await _uow.SaveChangesAsync(ct);
            return posted;
        }, ct);

        if (!outcome.IsSuccess)
            return Fail(outcome.ErrorCode!, outcome.Error!);

        await _notifications.NotifyAsync(payment.CompanyID, new[] { payment.RecordedBy }, "PaymentCompleted", "Payment confirmed",
            $"Payment {payment.PaymentReference} of {payment.Amount} was confirmed.", "Payment", id, ct);

        return GenericResult<PaymentDetailDto>.Success((await GetDetailAsync(id, ct))!);
    }

    /// <inheritdoc />
    public async Task<GenericResult<PaymentDetailDto>> FailAsync(int id, FailPaymentDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Reason))
            return Fail("VALIDATION", "A failure reason is required.");

        var payment = await _uow.Repository<Payment>().GetByIdAsync(id, ct);
        if (payment is null || !_currentUser.IsInCompany(payment.CompanyID))
            return Fail("NOT_FOUND", "Payment not found.");
        if (payment.Status == PaymentStatuses.Failed)
            return GenericResult<PaymentDetailDto>.Success((await GetDetailAsync(id, ct))!);
        if (payment.Status is not (PaymentStatuses.Pending or PaymentStatuses.Processing))
            return Fail("INVALID_STATE", "Only a Pending or Processing payment can be marked as failed.");

        // a failed attempt leaves the invoices unpaid: no settlement, no cash movement, no ledger entry
        payment.Status = PaymentStatuses.Failed;
        payment.FailureReason = dto.Reason.Trim();
        await _uow.SaveChangesAsync(ct);
        await _notifications.NotifyAsync(payment.CompanyID, new[] { payment.RecordedBy }, "PaymentFailed", "Payment failed",
            $"Payment {payment.PaymentReference} failed: {payment.FailureReason}", "Payment", id, ct);
        return GenericResult<PaymentDetailDto>.Success((await GetDetailAsync(id, ct))!);
    }

    /// <summary>Pending -> Processing: the transfer was handed to the bank or provider and its outcome is not known yet.</summary>
    public async Task<GenericResult<PaymentDetailDto>> ProcessAsync(int id, CancellationToken ct = default)
    {
        var payment = await _uow.Repository<Payment>().GetByIdAsync(id, ct);
        if (payment is null || !_currentUser.IsInCompany(payment.CompanyID))
            return Fail("NOT_FOUND", "Payment not found.");
        if (payment.Status == PaymentStatuses.Processing)
            return GenericResult<PaymentDetailDto>.Success((await GetDetailAsync(id, ct))!);
        if (payment.Status != PaymentStatuses.Pending)
            return Fail("INVALID_STATE", $"A {payment.Status} payment cannot be marked as processing.");

        payment.Status = PaymentStatuses.Processing;
        await _uow.SaveChangesAsync(ct);
        return GenericResult<PaymentDetailDto>.Success((await GetDetailAsync(id, ct))!);
    }

    /// <summary>
    /// Reverses a Paid payment. In one transaction: a reversing journal entry (Dr cash / Cr payables), an incoming cash movement,
    /// the invoices go back to what the remaining payments justify, and the payment becomes Refunded. Budget "spent" is derived from
    /// Paid payments, so it drops and the amount becomes committed again by itself. The person who recorded the payment cannot refund it.
    /// </summary>
    public async Task<GenericResult<PaymentDetailDto>> RefundAsync(int id, RefundPaymentDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Reason))
            return Fail("VALIDATION", "A refund reason is required.");

        var payment = await _uow.Repository<Payment>().GetByIdAsync(id, ct);
        if (payment is null || !_currentUser.IsInCompany(payment.CompanyID))
            return Fail("NOT_FOUND", "Payment not found.");
        if (payment.Status == PaymentStatuses.Refunded)
            return GenericResult<PaymentDetailDto>.Success((await GetDetailAsync(id, ct))!);   // idempotent
        if (payment.Status != PaymentStatuses.Paid)
            return Fail("INVALID_STATE", "Only a Paid payment can be refunded.");
        if (payment.RecordedBy == UserId)
            return Fail("MAKER_CANNOT_APPROVE", "The user who recorded a payment cannot refund it.");

        var cash = await _uow.Repository<CashTransaction>().FirstOrDefaultAsync(c => c.PaymentID == id, ct);
        var account = cash is null ? null : await _uow.Repository<CashAccount>().GetByIdAsync(cash.CashAccountID, ct);
        if (cash is null || account is null)
            return Fail("INVALID_STATE", "The payment has no cash movement to reverse.");

        var allocations = await _uow.Repository<PaymentAllocation>().FindAsync(a => a.PaymentID == id, ct);
        var invoiceIds = allocations.Select(a => a.SupplierInvoiceID).ToList();
        var invoices = new Dictionary<int, SupplierInvoice>();
        foreach (var invoiceId in invoiceIds)
            if (await _uow.Repository<SupplierInvoice>().GetByIdAsync(invoiceId, ct) is { } tracked) invoices[invoiceId] = tracked;

        var cashLedger = await _ledger.ResolveAccountIdAsync(payment.CompanyID, _settings.CashAccountCode, ct);
        var payables = await _ledger.ResolveAccountIdAsync(payment.CompanyID, _settings.PayablesAccountCode, ct);
        if (cashLedger is null || payables is null)
            return Fail("ACCOUNT_NOT_CONFIGURED", "The cash or accounts-payable ledger account is not configured for this company.");

        var now = DateTime.UtcNow;
        var reason = dto.Reason.Trim();
        var outcome = await _uow.ExecuteInTransactionAsync(async () =>
        {
            // the mirror image of the confirmation posting; a unique (source type, source id) keeps it from posting twice
            var posted = await _ledger.PostAsync(payment.CompanyID, DateOnly.FromDateTime(now),
                $"Refund of payment {payment.PaymentReference}", "PaymentRefund", id, account.CurrencyCode, UserId,
                new[]
                {
                    new PostingLine(cashLedger.Value, payment.Amount, 0m, "Cash back in"),
                    new PostingLine(payables.Value, 0m, payment.Amount, "Accounts payable owed again")
                }, ct);
            if (!posted.IsSuccess) return posted;

            // what the invoices still have settled once this payment is not counted
            var remaining = await InvoiceBalances.AllocatedAsync(_uow, invoiceIds, includePending: false, excludePaymentId: id, ct);
            foreach (var (invoiceId, invoice) in invoices)
                invoice.Status = remaining[invoiceId] >= invoice.TotalAmount ? InvoiceStatuses.Paid
                    : remaining[invoiceId] > 0m ? InvoiceStatuses.PartiallyPaid : InvoiceStatuses.Matched;

            var reference = $"REFUND-{payment.TransactionReference ?? payment.PaymentReference}";
            await _uow.Repository<CashTransaction>().AddAsync(new CashTransaction
            {
                CashAccountID = account.CashAccountID,
                TransactionDate = now,
                TransactionType = "Incoming",
                Amount = payment.Amount,
                ReferenceNumber = reference.Length <= 100 ? reference : reference[..100],
                Status = "Completed"
            }, ct);

            payment.Status = PaymentStatuses.Refunded;
            payment.Notes = string.IsNullOrWhiteSpace(payment.Notes) ? $"Refunded: {reason}" : $"{payment.Notes} | Refunded: {reason}";
            await _uow.SaveChangesAsync(ct);
            return posted;
        }, ct);

        if (!outcome.IsSuccess)
            return Fail(outcome.ErrorCode!, outcome.Error!);

        await _notifications.NotifyAsync(payment.CompanyID, new[] { payment.RecordedBy }, "PaymentRefunded", "Payment refunded",
            $"Payment {payment.PaymentReference} of {payment.Amount} was refunded: {reason}", "Payment", id, ct);
        return GenericResult<PaymentDetailDto>.Success((await GetDetailAsync(id, ct))!);
    }

    private static PaymentDto ToDto(Payment p) => new(
        p.PaymentID, p.CompanyID, p.SupplierID, p.PaymentDate, p.Amount, p.PaymentMethod, p.ProviderName,
        p.ProviderTransactionID, p.PaymentReference, p.TransactionReference, p.FailureReason, p.Status, p.RecordedBy, p.Notes);

    private static GenericResult<PaymentDetailDto> Fail(string code, string message)
        => GenericResult<PaymentDetailDto>.Failure(code, message);
}
