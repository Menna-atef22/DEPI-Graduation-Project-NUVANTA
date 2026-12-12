using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Common.Security;

/// <summary>
/// Data scope for the purchasing and finance records that hang off a purchase request: orders, receipts, invoices, payments.
/// A record belongs to the department of the request it came from. Company / All scope sees everything; so does anyone who holds
/// one of the "function" permissions for that record type (procurement must see every order to place it, finance every invoice to pay it).
/// Everyone else sees the records of requests inside their own scope (own, or their department tree) and the records they created themselves.
/// A result of <c>null</c> means "no restriction".
/// </summary>
public interface IRecordScope
{
    /// <summary>
    /// Gets the ids of the purchase orders the current user may see, or <c>null</c> when every order of the company is visible.
    /// </summary>
    /// <returns>The visible ids, or <c>null</c> for no restriction.</returns>
    Task<List<int>?> VisibleOrderIdsAsync(int companyId, string[] fullViewPermissions, CancellationToken ct = default);
    /// <summary>
    /// Gets the ids of the supplier invoices the current user may see, or <c>null</c> when every invoice of the company is visible.
    /// </summary>
    /// <returns>The visible ids, or <c>null</c> for no restriction.</returns>
    Task<List<int>?> VisibleInvoiceIdsAsync(int companyId, string[] fullViewPermissions, CancellationToken ct = default);
    /// <summary>
    /// Gets the ids of the payments the current user may see, or <c>null</c> when every payment of the company is visible.
    /// </summary>
    /// <returns>The visible ids, or <c>null</c> for no restriction.</returns>
    Task<List<int>?> VisiblePaymentIdsAsync(int companyId, string[] fullViewPermissions, CancellationToken ct = default);
}

/// <summary>Applies the data scope to purchase orders, supplier invoices and payments. These records have no owner column of their own, so they follow the department of the request they came from.</summary>
public sealed class RecordScope : IRecordScope
{
    private readonly IUnitOfWork _uow;
    private readonly IDataScopeService _scope;

    /// <summary>Creates the service.</summary>
    public RecordScope(IUnitOfWork uow, IDataScopeService scope) { _uow = uow; _scope = scope; }

    private async Task<(DataScope Scope, bool All)> StartAsync(string[] full, CancellationToken ct)
    {
        var scope = await _scope.GetAsync(ct);
        return (scope, scope.SeesWholeCompany || scope.HasAnyPermission(full));
    }

    /// <inheritdoc />
    public async Task<List<int>?> VisibleOrderIdsAsync(int companyId, string[] full, CancellationToken ct = default)
    {
        var (scope, all) = await StartAsync(full, ct);
        if (all) return null;

        var requests = await _uow.Repository<PurchaseRequest>().FindAsync(r => r.CompanyID == companyId, ct);
        var visibleRequests = requests.Where(r => scope.Allows(r.RequestedBy, r.DepartmentID)).Select(r => r.PurchaseRequestID).ToHashSet();
        var orders = await _uow.Repository<PurchaseOrder>().FindAsync(o => o.CompanyID == companyId, ct);
        return orders
            .Where(o => o.CreatedBy == scope.UserId || (o.PurchaseRequestID is int rid && visibleRequests.Contains(rid)))
            .Select(o => o.PurchaseOrderID).ToList();
    }

    /// <inheritdoc />
    public async Task<List<int>?> VisibleInvoiceIdsAsync(int companyId, string[] full, CancellationToken ct = default)
    {
        var (scope, all) = await StartAsync(full, ct);
        if (all) return null;

        // an invoice follows its order; the orders count as visible with the same function permissions an invoice reader would need for them
        var orderIds = (await VisibleOrderIdsAsync(companyId, Array.Empty<string>(), ct))!.ToHashSet();
        var invoices = await _uow.Repository<SupplierInvoice>().FindAsync(i => i.CompanyID == companyId, ct);
        return invoices
            .Where(i => i.CreatedBy == scope.UserId || (i.PurchaseOrderID is int oid && orderIds.Contains(oid)))
            .Select(i => i.SupplierInvoiceID).ToList();
    }

    /// <inheritdoc />
    public async Task<List<int>?> VisiblePaymentIdsAsync(int companyId, string[] full, CancellationToken ct = default)
    {
        var (scope, all) = await StartAsync(full, ct);
        if (all) return null;

        var invoiceIds = (await VisibleInvoiceIdsAsync(companyId, Array.Empty<string>(), ct))!.ToHashSet();
        var payments = await _uow.Repository<Payment>().FindAsync(p => p.CompanyID == companyId, ct);
        var paymentIds = payments.Select(p => p.PaymentID).ToList();
        var allocations = await _uow.Repository<PaymentAllocation>().FindAsync(a => paymentIds.Contains(a.PaymentID), ct);
        var viaInvoice = allocations.Where(a => invoiceIds.Contains(a.SupplierInvoiceID)).Select(a => a.PaymentID).ToHashSet();
        return payments.Where(p => p.RecordedBy == scope.UserId || viaInvoice.Contains(p.PaymentID)).Select(p => p.PaymentID).ToList();
    }
}
