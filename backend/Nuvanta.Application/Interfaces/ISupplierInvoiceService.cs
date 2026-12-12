using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

/// <summary>Supplier invoices and their three-way matching against the purchase order and the goods receipt.</summary>
public interface ISupplierInvoiceService
{
    /// <summary>
    /// Records an invoice from a supplier.
    /// </summary>
    /// <returns>The invoice or a failure.</returns>
    Task<GenericResult<SupplierInvoiceDetailDto>> CreateAsync(CreateSupplierInvoiceDto dto, CancellationToken ct = default);
    /// <summary>
    /// Lists invoices with supplier, status and due-date filters.
    /// </summary>
    /// <returns>One page.</returns>
    Task<PagedResult<SupplierInvoiceDto>> GetPagedAsync(int? supplierId, string? status, DateOnly? dueBefore, int page, int pageSize, CancellationToken ct = default);
    /// <summary>
    /// Gets an invoice with its lines.
    /// </summary>
    /// <returns>The invoice, or <c>null</c>.</returns>
    Task<SupplierInvoiceDetailDto?> GetDetailAsync(int id, CancellationToken ct = default);
    /// <summary>
    /// Matches the invoice with the order and receipt. A match makes it payable, a difference leaves it for review.
    /// </summary>
    /// <returns>The invoice or a failure.</returns>
    Task<GenericResult<SupplierInvoiceDetailDto>> ValidateAsync(int id, CancellationToken ct = default);
}
