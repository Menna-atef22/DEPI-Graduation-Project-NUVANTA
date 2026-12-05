using Azure.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;


namespace Nuvanta.API.Controllers
{
    [Route("api/v1/purchase-requests")]
    public class PurchaseRequestsController : ApiControllerBase
    {
        private readonly IPurchaseRequestService _purchaseRequestService;

        public PurchaseRequestsController(IPurchaseRequestService purchaseRequestService) => _purchaseRequestService = purchaseRequestService;


        [HasPermission("Request.View")]
        [HttpGet]
        public async Task<ActionResult<PagedResult<PurchaseRequestDtos>>> GetAll(
        [FromQuery] string? status,
        [FromQuery] int? requestedBy,
        [FromQuery] int? departmentId,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
        {
            if(page<1||pageSize<1||pageSize>100)
                return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");

            return Ok(await _purchaseRequestService.GetPagedAsync(CurrentCompanyId, status, requestedBy, departmentId, fromDate, toDate, page, pageSize, ct));
        }

        [HasPermission("Request.View")]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<PurchaseRequestDetailDto>> GetById(int id, CancellationToken ct)
        {
            var detail = await _purchaseRequestService.GetDetailAsync(id, ct);
            return detail is null ? NotFound() : Ok(detail);
        }

        [HasPermission("Request.Create")]
        [HttpPost]
        public async Task<ActionResult<PurchaseRequestDetailDto>> Create([FromBody] CreatePurchaseRequestDto dto, CancellationToken ct)
        {
            var result = await _purchaseRequestService.CreateAsync(dto with { CompanyID = CurrentCompanyId, RequestedBy = CurrentUserId }, ct);
            if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);

            return CreatedAtAction(nameof(GetById), new { id = result.Value!.Request.PurchaseRequestID }, result.Value);
        }

        [HasPermission("Request.Create")]
        [HttpPut("{id:int}")]
        public async Task<ActionResult<PurchaseRequestDetailDto>> Update(int id, [FromBody] UpdatePurchaseRequestDto dto, CancellationToken ct)
        {
            var result = await _purchaseRequestService.UpdateAsync(id, dto with { UserID = CurrentUserId }, ct);
            if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);

            return Ok(result.Value);
        }

        [HasPermission("Request.Create")]
        [HttpPost("{id:int}/submit")]
        public async Task<ActionResult<PurchaseRequestDetailDto>> Submit(int id, CancellationToken ct)
            => Respond(await _purchaseRequestService.SubmitAsync(id, new SubmitPurchaseRequestDto(CurrentUserId), ct));

        /// <summary>The requester withdraws their request; an approved request's budget commitment is released.</summary>
        [HasPermission("Request.Create")]
        [HttpPost("{id:int}/cancel")]
        public async Task<ActionResult<PurchaseRequestDetailDto>> Cancel(int id, CancellationToken ct)
            => Respond(await _purchaseRequestService.CancelAsync(id, new CancelPurchaseRequestDto(CurrentUserId), ct));

        [HasPermission("Approval.Decide")]
        [HttpPost("{id:int}/approve")]
        public async Task<ActionResult<PurchaseRequestDetailDto>> Approve(int id, [FromBody] ApprovePurchaseRequestDto dto, CancellationToken ct)
            => Respond(await _purchaseRequestService.ApproveAsync(id, dto with { UserID = CurrentUserId }, ct));

        [HasPermission("Approval.Decide")]
        [HttpPost("{id:int}/reject")]
        public async Task<ActionResult<PurchaseRequestDetailDto>> Reject(int id, [FromBody] RejectPurchaseRequestDto dto, CancellationToken ct)
            => Respond(await _purchaseRequestService.RejectAsync(id, dto with { UserID = CurrentUserId }, ct));

        [HasPermission("Approval.Decide")]
        [HttpPost("{id:int}/return")]
        public async Task<ActionResult<PurchaseRequestDetailDto>> ReturnToRequester(int id, [FromBody] ReturnPurchaseRequestDto dto, CancellationToken ct)
            => Respond(await _purchaseRequestService.ReturnAsync(id, dto with { UserID = CurrentUserId }, ct));

        [HasPermission("Approval.View")]
        [HttpGet("/api/v1/approvals/inbox")]
        public async Task<ActionResult<PagedResult<ApprovalInboxItemDto>>> GetInbox(
               [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        {
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");

            return Ok(await _purchaseRequestService.GetInboxAsync(CurrentUserId, page, pageSize, ct));
        }


    }

}

