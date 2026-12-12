using Microsoft.Extensions.Options;
using Nuvanta.Application.Common;
using Nuvanta.Application.Common.Security;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Services;

/// <summary>Supplier invoices and three-way matching.</summary>
public sealed class SupplierInvoiceService : ISupplierInvoiceService
{
    private static readonly HashSet<string> PoStatusesAllowingInvoice = new() { "Issued", "PartiallyReceived", "Received" };

    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly ILedgerPostingService _ledger;
    private readonly FinanceSettings _settings;

    private readonly Nuvanta.Application.Common.Security.IRecordScope? _recordScope;
    private static readonly string[] FullView = { "Invoice.Manage", "Invoice.Approve", "Payment.Record", "Payment.Approve" };

    /// <summary>Creates the service with the dependencies it needs.</summary>
    public SupplierInvoiceService(IUnitOfWork uow, ICurrentUserService currentUser, ILedgerPostingService ledger, IOptions<FinanceSettings> settings, Nuvanta.Application.Common.Security.IRecordScope? recordScope = null)
    {
        _recordScope = recordScope;
        _uow = uow;
        _currentUser = currentUser;
        _ledger = ledger;
        _settings = settings.Value;
    }

    private int CompanyId => _currentUser.CompanyId ?? throw new InvalidOperationException("No company in token.");
    private int UserId => _currentUser.UserId ?? throw new InvalidOperationException("No user in token.");

    /// <inheritdoc />
    public async Task<GenericResult<SupplierInvoiceDetailDto>> CreateAsync(CreateSupplierInvoiceDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.InvoiceNumber))
            return Fail("VALIDATION", "InvoiceNumber is required.");
        if (dto.Lines is null || dto.Lines.Count == 0)
            return Fail("VALIDATION", "At least one invoice line is required.");
        if (dto.DueDate is not null && dto.DueDate < dto.InvoiceDate)
            return Fail("VALIDATION", "DueDate cannot be before InvoiceDate.");
        foreach (var l in dto.Lines)
        {
            if (l.Quantity <= 0) return Fail("VALIDATION", "Line quantity must be greater than zero.");
            if (l.UnitPrice < 0 || l.TaxAmount < 0 || l.DiscountAmount < 0)
                return Fail("VALIDATION", "Unit price, tax and discount cannot be negative.");
        }
        if (dto.Lines.Select(l => l.PurchaseOrderItemID).Distinct().Count() != dto.Lines.Count)
            return Fail("VALIDATION", "Each purchase order line can appear only once per invoice.");

        var order = await _uow.Repository<PurchaseOrder>().GetByIdAsync(dto.PurchaseOrderID, ct);
        if (order is null || !_currentUser.IsInCompany(order.CompanyID))
            return Fail("NOT_FOUND", "Purchase order not found.");
        if (!PoStatusesAllowingInvoice.Contains(order.Status))
            return Fail("INVALID_STATE", $"A purchase order in status '{order.Status}' cannot be invoiced.");

        var number = dto.InvoiceNumber.Trim();
        if (await _uow.Repository<SupplierInvoice>().AnyAsync(
                i => i.CompanyID == order.CompanyID && i.SupplierID == order.SupplierID && i.InvoiceNumber == number && i.Status != InvoiceStatuses.Cancelled, ct))
            return Fail("CONFLICT", "This supplier already has an invoice with the same number.");

        var orderItems = (await _uow.Repository<PurchaseOrderItem>().FindAsync(i => i.PurchaseOrderID == order.PurchaseOrderID, ct))
            .ToDictionary(i => i.PurchaseOrderItemID);
        if (dto.Lines.Any(l => !orderItems.ContainsKey(l.PurchaseOrderItemID)))
            return Fail("VALIDATION", "An invoice line references an item that is not on the purchase order.");

        var total = dto.Lines.Sum(l => Math.Round(l.Quantity * l.UnitPrice - l.DiscountAmount + l.TaxAmount, 4));

        var invoice = new SupplierInvoice
        {
            CompanyID = order.CompanyID,
            SupplierID = order.SupplierID,
            PurchaseOrderID = order.PurchaseOrderID,
            InvoiceNumber = number,
            InvoiceDate = dto.InvoiceDate,
            DueDate = dto.DueDate,
            CurrencyCode = order.CurrencyCode,
            TotalAmount = total,
            Status = InvoiceStatuses.Unpaid,
            CreatedBy = UserId,
            CreatedAt = DateTime.UtcNow
        };

        await _uow.ExecuteInTransactionAsync(async () =>
        {
            await _uow.Repository<SupplierInvoice>().AddAsync(invoice, ct);
            await _uow.SaveChangesAsync(ct);
            foreach (var l in dto.Lines)
            {
                var poItem = orderItems[l.PurchaseOrderItemID];
                await _uow.Repository<SupplierInvoiceItem>().AddAsync(new SupplierInvoiceItem
                {
                    SupplierInvoiceID = invoice.SupplierInvoiceID,
                    PurchaseOrderItemID = poItem.PurchaseOrderItemID,
                    ItemID = poItem.ItemID,
                    Description = string.IsNullOrWhiteSpace(l.Description) ? $"PO item {poItem.PurchaseOrderItemID}" : l.Description.Trim(),
                    Quantity = l.Quantity,
                    UnitPrice = l.UnitPrice,
                    TaxAmount = l.TaxAmount,
                    DiscountAmount = l.DiscountAmount
                }, ct);
            }
            await _uow.SaveChangesAsync(ct);
            return true;
        }, ct);

        return GenericResult<SupplierInvoiceDetailDto>.Success((await GetDetailAsync(invoice.SupplierInvoiceID, ct))!);
    }

    /// <inheritdoc />
    public async Task<PagedResult<SupplierInvoiceDto>> GetPagedAsync(
        int? supplierId, string? status, DateOnly? dueBefore, int page, int pageSize, CancellationToken ct = default)
    {
        var companyId = CompanyId;
        var visible = _recordScope is null ? null : await _recordScope.VisibleInvoiceIdsAsync(companyId, FullView, ct);
        var result = await _uow.Repository<SupplierInvoice>().GetPageAsync(
            i => i.CompanyID == companyId
                 && (visible == null || visible.Contains(i.SupplierInvoiceID))
                 && (supplierId == null || i.SupplierID == supplierId)
                 && (status == null || i.Status == status)
                 && (dueBefore == null || (i.DueDate != null && i.DueDate <= dueBefore)),
            q => q.OrderByDescending(i => i.InvoiceDate).ThenByDescending(i => i.SupplierInvoiceID), page, pageSize, ct);
        var pageItems = result.Items;
        var paid = await InvoiceBalances.AllocatedAsync(_uow, pageItems.Select(i => i.SupplierInvoiceID).ToList(), false, null, ct);
        var names = await SupplierNamesAsync(pageItems.Select(i => i.SupplierID).Distinct().ToList(), ct);

        return new PagedResult<SupplierInvoiceDto>(page, pageSize, result.TotalCount,
            pageItems.Select(i => ToDto(i, paid[i.SupplierInvoiceID], names.GetValueOrDefault(i.SupplierID))).ToList());
    }

    /// <inheritdoc />
    public async Task<SupplierInvoiceDetailDto?> GetDetailAsync(int id, CancellationToken ct = default)
    {
        var invoice = await _uow.Repository<SupplierInvoice>().GetByIdAsync(id, ct);
        if (invoice is null || !_currentUser.IsInCompany(invoice.CompanyID)) return null;
        if (_recordScope is not null && await _recordScope.VisibleInvoiceIdsAsync(invoice.CompanyID, FullView, ct) is { } visible && !visible.Contains(id)) return null;

        var lines = await _uow.Repository<SupplierInvoiceItem>().FindAsync(i => i.SupplierInvoiceID == id, ct);
        var paid = await InvoiceBalances.AllocatedAsync(_uow, new[] { id }, false, null, ct);
        var names = await SupplierNamesAsync(new List<int> { invoice.SupplierID }, ct);
        var matching = await MatchAsync(invoice, lines, ct);

        return new SupplierInvoiceDetailDto(
            ToDto(invoice, paid[id], names.GetValueOrDefault(invoice.SupplierID)),
            lines.Select(l => new SupplierInvoiceLineDto(l.InvoiceItemID, l.PurchaseOrderItemID, l.ItemID, l.Description,
                l.Quantity, l.UnitPrice, l.TaxAmount ?? 0m, l.DiscountAmount ?? 0m, LineTotal(l))).ToList(),
            matching);
    }

    /// <inheritdoc />
    public async Task<GenericResult<SupplierInvoiceDetailDto>> ValidateAsync(int id, CancellationToken ct = default)
    {
        var invoice = await _uow.Repository<SupplierInvoice>().GetByIdAsync(id, ct);
        if (invoice is null || !_currentUser.IsInCompany(invoice.CompanyID))
            return Fail("NOT_FOUND", "Invoice not found.");
        if (invoice.Status is not (InvoiceStatuses.Unpaid or InvoiceStatuses.Mismatch))
            return Fail("INVALID_STATE", $"An invoice in status '{invoice.Status}' cannot be validated.");

        var lines = await _uow.Repository<SupplierInvoiceItem>().FindAsync(i => i.SupplierInvoiceID == id, ct);
        var matching = await MatchAsync(invoice, lines, ct);

        if (!matching.IsMatch)
        {
            invoice.Status = InvoiceStatuses.Mismatch;
            await _uow.SaveChangesAsync(ct);
            return GenericResult<SupplierInvoiceDetailDto>.Success((await GetDetailAsync(id, ct))!);
        }

        var expenseAccount = await _ledger.ResolveAccountIdAsync(invoice.CompanyID, _settings.DefaultExpenseAccountCode, ct);
        var payablesAccount = await _ledger.ResolveAccountIdAsync(invoice.CompanyID, _settings.PayablesAccountCode, ct);
        if (expenseAccount is null || payablesAccount is null)
            return Fail("ACCOUNT_NOT_CONFIGURED", "The expense or accounts-payable account is not configured for this company.");

        var posting = await _uow.ExecuteInTransactionAsync(async () =>
        {
            // Dr expense / Cr accounts payable: the liability exists once the invoice matches the receipt.
            var result = await _ledger.PostAsync(invoice.CompanyID, invoice.InvoiceDate,
                $"Supplier invoice {invoice.InvoiceNumber}", "SupplierInvoice", invoice.SupplierInvoiceID,
                invoice.CurrencyCode, UserId,
                new[]
                {
                    new PostingLine(expenseAccount.Value, invoice.TotalAmount, 0m, "Debit expense"),
                    new PostingLine(payablesAccount.Value, 0m, invoice.TotalAmount, "Credit accounts payable")
                }, ct);
            if (!result.IsSuccess) return result;

            invoice.Status = InvoiceStatuses.Matched;
            await _uow.SaveChangesAsync(ct);
            return result;
        }, ct);

        if (!posting.IsSuccess)
            return Fail(posting.ErrorCode!, posting.Error!);

        return GenericResult<SupplierInvoiceDetailDto>.Success((await GetDetailAsync(id, ct))!);
    }

    // ---------- three-way matching: supplier / purchase order / received quantities / invoice lines ----------
    private async Task<InvoiceMatchResultDto> MatchAsync(SupplierInvoice invoice, IReadOnlyList<SupplierInvoiceItem> lines, CancellationToken ct)
    {
        var issues = new List<InvoiceMatchIssueDto>();

        var order = invoice.PurchaseOrderID is null ? null
            : await _uow.Repository<PurchaseOrder>().GetByIdAsync(invoice.PurchaseOrderID.Value, ct);
        if (order is null)
        {
            issues.Add(new("NO_PURCHASE_ORDER", "The invoice is not linked to a purchase order.", null));
            return new InvoiceMatchResultDto(false, issues);
        }

        if (order.SupplierID != invoice.SupplierID)
            issues.Add(new("SUPPLIER_MISMATCH", "The invoice supplier differs from the purchase order supplier.", null));
        if (!PoStatusesAllowingInvoice.Contains(order.Status))
            issues.Add(new("PO_NOT_INVOICEABLE", $"The purchase order is '{order.Status}'.", null));
        if (invoice.CurrencyCode != order.CurrencyCode)
            issues.Add(new("CURRENCY_MISMATCH", "The invoice currency differs from the purchase order currency.", null));

        var poItems = (await _uow.Repository<PurchaseOrderItem>().FindAsync(i => i.PurchaseOrderID == order.PurchaseOrderID, ct))
            .ToDictionary(i => i.PurchaseOrderItemID);

        var receipts = await _uow.Repository<GoodsReceipt>().FindAsync(r => r.PurchaseOrderID == order.PurchaseOrderID && r.Status == "Completed", ct);
        var receiptIds = receipts.Select(r => r.GoodsReceiptID).ToList();
        var accepted = (await _uow.Repository<GoodsReceiptItem>().FindAsync(i => receiptIds.Contains(i.GoodsReceiptID), ct))
            .GroupBy(i => i.PurchaseOrderItemID).ToDictionary(g => g.Key, g => g.Sum(x => x.AcceptedQuantity));

        // quantities already invoiced on other open invoices for the same PO
        var otherInvoices = (await _uow.Repository<SupplierInvoice>().FindAsync(
            i => i.PurchaseOrderID == order.PurchaseOrderID && i.SupplierInvoiceID != invoice.SupplierInvoiceID && i.Status != InvoiceStatuses.Cancelled, ct))
            .Select(i => i.SupplierInvoiceID).ToList();
        var alreadyInvoiced = (await _uow.Repository<SupplierInvoiceItem>().FindAsync(i => otherInvoices.Contains(i.SupplierInvoiceID), ct))
            .Where(i => i.PurchaseOrderItemID != null)
            .GroupBy(i => i.PurchaseOrderItemID!.Value).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

        foreach (var line in lines)
        {
            if (line.PurchaseOrderItemID is not int poItemId || !poItems.TryGetValue(poItemId, out var poItem))
            {
                issues.Add(new("LINE_NOT_ON_PO", $"Line '{line.Description}' is not on the purchase order.", line.PurchaseOrderItemID));
                continue;
            }

            var receivedOk = accepted.GetValueOrDefault(poItemId);
            var invoicedAfter = alreadyInvoiced.GetValueOrDefault(poItemId) + line.Quantity;
            if (invoicedAfter > receivedOk)
                issues.Add(new("QTY_EXCEEDS_RECEIPT",
                    $"Invoiced quantity {invoicedAfter} exceeds the accepted received quantity {receivedOk}.", poItemId));

            var allowed = poItem.UnitPrice * (1m + _settings.PriceTolerancePercent / 100m);
            if (line.UnitPrice > allowed)
                issues.Add(new("PRICE_MISMATCH",
                    $"Unit price {line.UnitPrice} is higher than the purchase order price {poItem.UnitPrice}.", poItemId));
        }

        return new InvoiceMatchResultDto(issues.Count == 0, issues);
    }

    private async Task<Dictionary<int, string>> SupplierNamesAsync(List<int> ids, CancellationToken ct)
        => (await _uow.Repository<Supplier>().FindAsync(s => ids.Contains(s.SupplierID), ct))
            .ToDictionary(s => s.SupplierID, s => s.SupplierName);

    private static decimal LineTotal(SupplierInvoiceItem l)
        => l.LineTotal ?? Math.Round(l.Quantity * l.UnitPrice - (l.DiscountAmount ?? 0m) + (l.TaxAmount ?? 0m), 4);

    private static SupplierInvoiceDto ToDto(SupplierInvoice i, decimal paid, string? supplierName) => new(
        i.SupplierInvoiceID, i.CompanyID, i.SupplierID, supplierName, i.PurchaseOrderID, i.InvoiceNumber, i.InvoiceDate,
        i.DueDate, i.CurrencyCode, i.TotalAmount, paid, i.TotalAmount - paid, i.Status, i.CreatedBy, i.CreatedAt);

    private static GenericResult<SupplierInvoiceDetailDto> Fail(string code, string message)
        => GenericResult<SupplierInvoiceDetailDto>.Failure(code, message);
}
