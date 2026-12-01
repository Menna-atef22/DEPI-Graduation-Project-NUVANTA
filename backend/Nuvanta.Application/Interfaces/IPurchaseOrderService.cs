using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    public interface IPurchaseOrderService
    {
        Task<PagedResult<PurchaseOrderDto>> GetPagedAsync(
        int companyId, string? status, int? supplierId, int? purchaseRequestId,
        DateOnly? fromDate, DateOnly? toDate, int page, int pageSize, CancellationToken ct = default);

        Task<PurchaseOrderDetailDto?> GetDetailAsync(int id, CancellationToken ct = default);
        Task<GenericResult<PurchaseOrderDetailDto>> CreateAsync(CreatePurchaseOrderDto dto, CancellationToken ct = default);
        Task<GenericResult<PurchaseOrderDetailDto>> SubmitAsync(int id, SubmitPurchaseOrderDto dto, CancellationToken ct = default);
        Task<GenericResult<PurchaseOrderDetailDto>> CancelAsync(int id, CancelPurchaseOrderDto dto, CancellationToken ct = default);
    }
}
