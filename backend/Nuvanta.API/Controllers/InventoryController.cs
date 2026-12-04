using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers
{
    [ApiController]
    [Route("api/v1/inventory")]
    public class InventoryController : ControllerBase
    {
        private readonly IInventoryService _inventory;

        public InventoryController(IInventoryService inventory) => _inventory = inventory;

        [HasPermission("Inventory.View")]
        [HttpGet("items")]
        public async Task<ActionResult<PagedResult<InventoryItemDto>>> GetItems(
            [FromQuery] int companyId, [FromQuery] string? search, [FromQuery] int? categoryId, [FromQuery] bool? isActive,
            [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        {
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");

            return Ok(await _inventory.GetItemsAsync(companyId, search, categoryId, isActive, page, pageSize, ct));
        }

        [HasPermission("Inventory.View")]
        [HttpGet("stock")]
        public async Task<ActionResult<PagedResult<StockDto>>> GetStock(
            [FromQuery] int companyId, [FromQuery] int? warehouseId, [FromQuery] int? itemId,
            [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        {
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");

            return Ok(await _inventory.GetStockAsync(companyId, warehouseId, itemId, page, pageSize, ct));
        }

        [HasPermission("Inventory.View")]
        [HttpGet("stock/{itemId:int}/movements")]
        public async Task<ActionResult<PagedResult<StockMovementDto>>> GetMovements(
            int itemId, [FromQuery] int? warehouseId, [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate,
            [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        {
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");

            var movements = await _inventory.GetMovementsAsync(itemId, warehouseId, fromDate, toDate, page, pageSize, ct);
            return movements is null ? NotFound() : Ok(movements);
        }

        [HasPermission("Inventory.View")]
        [HttpGet("alerts/low-stock")]
        public async Task<ActionResult<IReadOnlyList<LowStockAlertDto>>> GetLowStock(
            [FromQuery] int companyId, [FromQuery] int? warehouseId, CancellationToken ct)
            => Ok(await _inventory.GetLowStockAsync(companyId, warehouseId, ct));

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
