using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers
{
    [ApiController]
    [Route("api/v1/purchase-orders")]
    public class PurchaseOrdersController : ControllerBase
    {
        private readonly IPurchaseOrderService _orders;

        public PurchaseOrdersController(IPurchaseOrderService orders) => _orders = orders;

        [HasPermission("PO.View")]
        [HttpGet]
        public async Task<ActionResult<PagedResult<PurchaseOrderDto>>> GetAll(
        [FromQuery] int companyId, [FromQuery] string? status, [FromQuery] int? supplierId,
        [FromQuery] int? purchaseRequestId, [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        {
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");

            return Ok(await _orders.GetPagedAsync(companyId, status, supplierId, purchaseRequestId, fromDate, toDate, page, pageSize, ct));
        }

        [HasPermission("PO.View")]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<PurchaseOrderDetailDto>> GetById(int id, CancellationToken ct)
        {
            var order = await _orders.GetDetailAsync(id, ct);
            return order is null ? NotFound() : Ok(order);
        }

        [HasPermission("PO.Manage")]
        [HttpPost]
        public async Task<ActionResult<PurchaseOrderDetailDto>> Create([FromBody] CreatePurchaseOrderDto dto, CancellationToken ct)
        {
            var result = await _orders.CreateAsync(dto, ct);
            if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);

            return CreatedAtAction(nameof(GetById), new { id = result.Value!.Order.PurchaseOrderID }, result.Value);
        }

        [HasPermission("PO.Manage")]
        [HttpPost("{id:int}/submit")]
        public async Task<ActionResult<PurchaseOrderDetailDto>> Submit(int id, [FromBody] SubmitPurchaseOrderDto dto, CancellationToken ct)
            => Respond(await _orders.SubmitAsync(id, dto, ct));

        [HasPermission("PO.Manage")]
        [HttpPost("{id:int}/cancel")]
        public async Task<ActionResult<PurchaseOrderDetailDto>> Cancel(int id, [FromBody] CancelPurchaseOrderDto dto, CancellationToken ct)
            => Respond(await _orders.CancelAsync(id, dto, ct));

        protected ObjectResult ToError(string code, string message)
        {
            var status = code switch
            {
                "NOT_FOUND" => 404,
                "FORBIDDEN" => 403,
                "MAKER_CANNOT_APPROVE" => 403,
                "INVALID_STATE" => 409,
                "BUDGET_EXCEEDED" => 409,
                "CONFLICT" => 409,
                _ => 400
            };

            var problem = new ProblemDetails { Status = status, Title = message };
            problem.Extensions["errorCode"] = code;
            return StatusCode(status, problem);
        }

        protected ActionResult<T> Respond<T>(GenericResult<T> result)
        {
            if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);
            return Ok(result.Value);
        }
    }
}
