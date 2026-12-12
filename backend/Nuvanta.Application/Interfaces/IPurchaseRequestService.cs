using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    /// <summary>Purchase requests and their approval chain. Approval reserves budget exactly once; rejection or cancellation releases it exactly once.</summary>
    public interface IPurchaseRequestService
    {
        /// <summary>
        /// Lists requests with filters, limited to the ones in the user scope.
        /// </summary>
        /// <returns>One page.</returns>
        Task<PagedResult<PurchaseRequestDtos>> GetPagedAsync(
        int companyId, string? status, int? requestedBy, int? departmentId,
        DateTime? fromDate, DateTime? toDate, int page, int pageSize, CancellationToken ct = default);

        /// <summary>
        /// Gets a request with its lines and approval steps.
        /// </summary>
        /// <returns>The request, or <c>null</c> if it is not visible.</returns>
        Task<PurchaseRequestDetailDto?> GetDetailAsync(int id, CancellationToken ct = default);

        /// <summary>
        /// Creates a draft request for the signed-in user.
        /// </summary>
        /// <returns>The request or a failure.</returns>
        Task<GenericResult<PurchaseRequestDetailDto>> CreateAsync(CreatePurchaseRequestDto dto, CancellationToken ct = default);

        /// <summary>
        /// Changes a draft or returned request.
        /// </summary>
        /// <returns>The request or a failure.</returns>
        Task<GenericResult<PurchaseRequestDetailDto>> UpdateAsync(int id, UpdatePurchaseRequestDto dto, CancellationToken ct = default);
        /// <summary>
        /// Submits a request: picks the approval rule by amount, creates the steps and checks the budget.
        /// </summary>
        /// <returns>The request or a failure.</returns>
        Task<GenericResult<PurchaseRequestDetailDto>> SubmitAsync(int id, SubmitPurchaseRequestDto dto, CancellationToken ct = default);
        /// <summary>
        /// Cancels a request and releases any reserved budget.
        /// </summary>
        /// <returns>The request or a failure.</returns>
        Task<GenericResult<PurchaseRequestDetailDto>> CancelAsync(int id, CancelPurchaseRequestDto dto, CancellationToken ct = default);
        /// <summary>
        /// Approves the current step. The requester can never approve their own request (<c>MAKER_CANNOT_APPROVE</c>). The last approval reserves the budget.
        /// </summary>
        /// <returns>The request or a failure.</returns>
        Task<GenericResult<PurchaseRequestDetailDto>> ApproveAsync(int id, ApprovePurchaseRequestDto dto, CancellationToken ct = default);
        /// <summary>
        /// Rejects the request with a reason and releases any reserved budget.
        /// </summary>
        /// <returns>The request or a failure.</returns>
        Task<GenericResult<PurchaseRequestDetailDto>> RejectAsync(int id, RejectPurchaseRequestDto dto, CancellationToken ct = default);
        /// <summary>
        /// Sends the request back to the requester for changes.
        /// </summary>
        /// <returns>The request or a failure.</returns>
        Task<GenericResult<PurchaseRequestDetailDto>> ReturnAsync(int id, ReturnPurchaseRequestDto dto, CancellationToken ct = default);
        /// <summary>
        /// Lists the requests waiting for the given user to decide.
        /// </summary>
        /// <returns>One page.</returns>
        Task<PagedResult<ApprovalInboxItemDto>> GetInboxAsync(int userId, int page, int pageSize, CancellationToken ct = default);
    }
}

