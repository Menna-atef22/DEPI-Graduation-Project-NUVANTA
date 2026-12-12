#pragma warning disable CS1591 // property names are self-describing; the types are documented
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Services;

/// <summary>Planned, committed, spent and available of one budget allocation (FR-BUD: "for every allocation").</summary>
public sealed record AllocationFigure(decimal Planned, decimal Committed, decimal Spent)
{
    public decimal Available => Planned - Committed - Spent;
}

/// <summary>The one place that works out what has been committed and spent, so budget screens and the submit-time check agree.</summary>
public static class BudgetFigures
{
    /// <summary>Paid payments, summed per purchase request (request -> order -> invoice -> payment allocation).</summary>
    public static async Task<Dictionary<int, decimal>> PaidByRequestAsync(IUnitOfWork uow, List<int> requestIds, CancellationToken ct)
    {
        var paidByRequest = new Dictionary<int, decimal>();
        if (requestIds.Count == 0) return paidByRequest;

        var orders = await uow.Repository<PurchaseOrder>()
            .FindAsync(o => o.PurchaseRequestID != null && requestIds.Contains(o.PurchaseRequestID.Value), ct);
        var orderIds = orders.Select(o => o.PurchaseOrderID).ToList();

        var invoices = await uow.Repository<SupplierInvoice>()
            .FindAsync(i => i.PurchaseOrderID != null && orderIds.Contains(i.PurchaseOrderID.Value), ct);
        var invoiceIds = invoices.Select(i => i.SupplierInvoiceID).ToList();

        var allocations = await uow.Repository<PaymentAllocation>()
            .FindAsync(a => invoiceIds.Contains(a.SupplierInvoiceID), ct);
        var paymentIds = allocations.Select(a => a.PaymentID).Distinct().ToList();

        var completedPaymentIds = (await uow.Repository<Payment>()
                .FindAsync(p => paymentIds.Contains(p.PaymentID) && p.Status == PaymentStatuses.Paid, ct))
            .Select(p => p.PaymentID)
            .ToHashSet();

        var requestByOrder = orders.ToDictionary(o => o.PurchaseOrderID, o => o.PurchaseRequestID!.Value);
        var orderByInvoice = invoices.ToDictionary(i => i.SupplierInvoiceID, i => i.PurchaseOrderID!.Value);

        foreach (var allocation in allocations.Where(a => completedPaymentIds.Contains(a.PaymentID)))
        {
            var requestId = requestByOrder[orderByInvoice[allocation.SupplierInvoiceID]];
            paidByRequest[requestId] = paidByRequest.GetValueOrDefault(requestId) + allocation.AllocatedAmount;
        }
        return paidByRequest;
    }

    /// <summary>
    /// Committed = what is still reserved after what was already paid; spent = what was paid on the requests reserved against
    /// the allocation. Available = planned - committed - spent.
    /// </summary>
    public static async Task<Dictionary<int, AllocationFigure>> ForAllocationsAsync(
        IUnitOfWork uow, IReadOnlyCollection<BudgetAllocation> allocations, CancellationToken ct)
    {
        var result = allocations.ToDictionary(a => a.AllocationID, a => new AllocationFigure(a.AllocatedAmount, 0m, 0m));
        if (allocations.Count == 0) return result;

        var allocationIds = allocations.Select(a => a.AllocationID).ToList();
        var reservations = await uow.Repository<BudgetReservation>().FindAsync(r => allocationIds.Contains(r.AllocationID) && r.Status == "Reserved", ct);
        if (reservations.Count == 0) return result;

        var paid = await PaidByRequestAsync(uow, reservations.Select(r => r.PurchaseRequestID).Distinct().ToList(), ct);
        foreach (var byAllocation in reservations.GroupBy(r => r.AllocationID))
        {
            decimal committed = 0m, spent = 0m;
            foreach (var request in byAllocation.GroupBy(r => r.PurchaseRequestID))
            {
                var reserved = request.Sum(r => r.ReservedAmount);
                var paidOnRequest = paid.GetValueOrDefault(request.Key);
                committed += Math.Max(reserved - paidOnRequest, 0m);
                spent += paidOnRequest;
            }
            result[byAllocation.Key] = new AllocationFigure(result[byAllocation.Key].Planned, committed, spent);
        }
        return result;
    }
}
