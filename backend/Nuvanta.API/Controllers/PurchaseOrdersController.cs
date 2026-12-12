using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers
{
    /// <summary>Purchase orders created from approved requests.</summary>
    [Route("api/v1/purchase-orders")]
    public class PurchaseOrdersController : ApiControllerBase
    {
        private readonly IPurchaseOrderService _orders;

        /// <summary>Creates the controller with the services it uses.</summary>
        public PurchaseOrdersController(IPurchaseOrderService orders) => _orders = orders;

        /// <summary>Lists purchase orders with filters, limited to the ones the user may see.</summary>
        /// <remarks>Route: <c>GET /api/v1/purchase-orders</c>. Requires permission <c>PO.View</c>.</remarks>
        [HasPermission("PO.View")]
        [HttpGet]
        public async Task<ActionResult<PagedResult<PurchaseOrderDto>>> GetAll(
        [FromQuery] string? status, [FromQuery] int? supplierId,
        [FromQuery] int? purchaseRequestId, [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        {
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");

            return Ok(await _orders.GetPagedAsync(CurrentCompanyId, status, supplierId, purchaseRequestId, fromDate, toDate, page, pageSize, ct));
        }

        /// <summary>Gets a purchase order with its lines.</summary>
        /// <remarks>Route: <c>GET /api/v1/purchase-orders/{id:int}</c>. Requires permission <c>PO.View</c>.</remarks>
        [HasPermission("PO.View")]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<PurchaseOrderDetailDto>> GetById(int id, CancellationToken ct)
        {
            var order = await _orders.GetDetailAsync(id, ct);
            return order is null ? NotFound() : Ok(order);
        }

        /// <summary>Creates an order from an approved purchase request.</summary>
        /// <remarks>Route: <c>POST /api/v1/purchase-orders</c>. Requires permission <c>PO.Manage</c>.</remarks>
        [HasPermission("PO.Manage")]
        [HttpPost]
        public async Task<ActionResult<PurchaseOrderDetailDto>> Create([FromBody] CreatePurchaseOrderDto dto, CancellationToken ct)
        {
            var result = await _orders.CreateAsync(dto with { CreatedBy = CurrentUserId }, ct);
            if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);

            return CreatedAtAction(nameof(GetById), new { id = result.Value!.Order.PurchaseOrderID }, result.Value);
        }

        /// <summary>Sends an order to the supplier.</summary>
        /// <remarks>Route: <c>POST /api/v1/purchase-orders/{id:int}/submit</c>. Requires permission <c>PO.Manage</c>.</remarks>
        [HasPermission("PO.Manage")]
        [HttpPost("{id:int}/submit")]
        public async Task<ActionResult<PurchaseOrderDetailDto>> Submit(int id, CancellationToken ct)
            => Respond(await _orders.SubmitAsync(id, new SubmitPurchaseOrderDto(CurrentUserId), ct));

        /// <summary>Cancels an order that has not been received.</summary>
        /// <remarks>Route: <c>POST /api/v1/purchase-orders/{id:int}/cancel</c>. Requires permission <c>PO.Manage</c>.</remarks>
        [HasPermission("PO.Manage")]
        [HttpPost("{id:int}/cancel")]
        public async Task<ActionResult<PurchaseOrderDetailDto>> Cancel(int id, [FromBody] CancelPurchaseOrderDto dto, CancellationToken ct)
            => Respond(await _orders.CancelAsync(id, dto with { UserID = CurrentUserId }, ct));

    }
}
