using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    /// <summary>Purchase orders created from approved purchase requests.</summary>
    public interface IPurchaseOrderService
    {
        /// <summary>
        /// Lists purchase orders with filters, limited to the ones the user may see.
        /// </summary>
        /// <returns>One page.</returns>
        Task<PagedResult<PurchaseOrderDto>> GetPagedAsync(
        int companyId, string? status, int? supplierId, int? purchaseRequestId,
        DateOnly? fromDate, DateOnly? toDate, int page, int pageSize, CancellationToken ct = default);

        /// <summary>
        /// Gets an order with its lines.
        /// </summary>
        /// <returns>The order, or <c>null</c>.</returns>
        Task<PurchaseOrderDetailDto?> GetDetailAsync(int id, CancellationToken ct = default);
        /// <summary>
        /// Creates an order from an approved request. A request can have only one active order.
        /// </summary>
        /// <returns>The order or a failure.</returns>
        Task<GenericResult<PurchaseOrderDetailDto>> CreateAsync(CreatePurchaseOrderDto dto, CancellationToken ct = default);
        /// <summary>
        /// Sends an order to the supplier.
        /// </summary>
        /// <returns>The order or a failure.</returns>
        Task<GenericResult<PurchaseOrderDetailDto>> SubmitAsync(int id, SubmitPurchaseOrderDto dto, CancellationToken ct = default);
        /// <summary>
        /// Cancels an order that has not been received.
        /// </summary>
        /// <returns>The order or a failure.</returns>
        Task<GenericResult<PurchaseOrderDetailDto>> CancelAsync(int id, CancelPurchaseOrderDto dto, CancellationToken ct = default);
    }
}
