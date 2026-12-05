using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Services;

public static class InvoiceStatuses
{
    public const string Unpaid = "Unpaid";            // registered, not yet validated
    public const string Matched = "Matched";          // passed PO / receipt / invoice matching, payable
    public const string Mismatch = "Mismatch";        // flagged for review, not payable
    public const string PartiallyPaid = "PartiallyPaid";
    public const string Paid = "Paid";
    public const string Cancelled = "Cancelled";

    public static bool IsPayable(string status) => status is Matched or PartiallyPaid;
}

public static class PaymentStatuses
{
    public const string Pending = "Pending";          // recorded, waiting for another person to confirm it
    public const string Processing = "Processing";    // handed to the bank / provider, outcome not known yet
    public const string Paid = "Paid";                // settled: spends budget, reaches cash and the ledger
    public const string Failed = "Failed";            // never settled; the invoice stays unpaid
    public const string Refunded = "Refunded";        // a Paid payment that was reversed
}

/// <summary>How much of each invoice has been settled. Only Paid payments settle an invoice.</summary>
public static class InvoiceBalances
{
    /// <param name="includePending">also count Pending and Processing payments (used to stop two open payments from over-allocating an invoice)</param>
    /// <param name="excludePaymentId">ignore this payment (when re-checking it at confirmation)</param>
    public static async Task<Dictionary<int, decimal>> AllocatedAsync(
        IUnitOfWork uow, IReadOnlyCollection<int> invoiceIds, bool includePending, int? excludePaymentId, CancellationToken ct)
    {
        var result = invoiceIds.ToDictionary(id => id, _ => 0m);
        if (invoiceIds.Count == 0) return result;

        var allocations = await uow.Repository<PaymentAllocation>().FindAsync(a => invoiceIds.Contains(a.SupplierInvoiceID), ct);
        var paymentIds = allocations.Select(a => a.PaymentID).Distinct().ToList();
        var payments = (await uow.Repository<Payment>().FindAsync(p => paymentIds.Contains(p.PaymentID), ct))
            .ToDictionary(p => p.PaymentID);

        foreach (var allocation in allocations)
        {
            if (allocation.PaymentID == excludePaymentId) continue;
            if (!payments.TryGetValue(allocation.PaymentID, out var payment)) continue;
            var counts = payment.Status == PaymentStatuses.Paid
                         || (includePending && payment.Status is PaymentStatuses.Pending or PaymentStatuses.Processing);
            if (counts) result[allocation.SupplierInvoiceID] += allocation.AllocatedAmount;
        }
        return result;
    }
}
