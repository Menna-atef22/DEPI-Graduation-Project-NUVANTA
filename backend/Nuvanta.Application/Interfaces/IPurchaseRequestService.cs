using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    public interface IPurchaseRequestService
    {
        Task<PagedResult<PurchaseRequestDtos>> GetPagedAsync(
        int companyId, string? status, int? requestedBy, int? departmentId,
        DateTime? fromDate, DateTime? toDate, int page, int pageSize, CancellationToken ct = default);

        Task<PurchaseRequestDetailDto?> GetDetailAsync(int id, CancellationToken ct = default);

        Task<GenericResult<PurchaseRequestDetailDto>> CreateAsync(CreatePurchaseRequestDto dto, CancellationToken ct = default);

        Task<GenericResult<PurchaseRequestDetailDto>> UpdateAsync(int id, UpdatePurchaseRequestDto dto, CancellationToken ct = default);
        Task<GenericResult<PurchaseRequestDetailDto>> SubmitAsync(int id, SubmitPurchaseRequestDto dto, CancellationToken ct = default);
        Task<GenericResult<PurchaseRequestDetailDto>> CancelAsync(int id, CancelPurchaseRequestDto dto, CancellationToken ct = default);
        Task<GenericResult<PurchaseRequestDetailDto>> ApproveAsync(int id, ApprovePurchaseRequestDto dto, CancellationToken ct = default);
        Task<GenericResult<PurchaseRequestDetailDto>> RejectAsync(int id, RejectPurchaseRequestDto dto, CancellationToken ct = default);
        Task<GenericResult<PurchaseRequestDetailDto>> ReturnAsync(int id, ReturnPurchaseRequestDto dto, CancellationToken ct = default);
        Task<PagedResult<ApprovalInboxItemDto>> GetInboxAsync(int userId, int page, int pageSize, CancellationToken ct = default);
    }
}

