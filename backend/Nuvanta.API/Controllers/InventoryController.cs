using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers
{
    [Route("api/v1/inventory")]
    public class InventoryController : ApiControllerBase
    {
        private readonly IInventoryService _inventory;

        public InventoryController(IInventoryService inventory) => _inventory = inventory;

        [HasPermission("Inventory.View", "Receipt.Record")]
        [HttpGet("warehouses")]
        public async Task<ActionResult<IReadOnlyList<WarehouseDto>>> GetWarehouses(CancellationToken ct)
            => Ok(await _inventory.GetWarehousesAsync(CurrentCompanyId, ct));

        [HasPermission("Inventory.View")]
        [HttpGet("items")]
        public async Task<ActionResult<PagedResult<InventoryItemDto>>> GetItems(
            [FromQuery] string? search, [FromQuery] int? categoryId, [FromQuery] bool? isActive,
            [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        {
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");

            return Ok(await _inventory.GetItemsAsync(CurrentCompanyId, search, categoryId, isActive, page, pageSize, ct));
        }

        [HasPermission("Inventory.View")]
        [HttpGet("stock")]
        public async Task<ActionResult<PagedResult<StockDto>>> GetStock(
            [FromQuery] int? warehouseId, [FromQuery] int? itemId,
            [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        {
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");

            return Ok(await _inventory.GetStockAsync(CurrentCompanyId, warehouseId, itemId, page, pageSize, ct));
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
            [FromQuery] int? warehouseId, CancellationToken ct)
            => Ok(await _inventory.GetLowStockAsync(CurrentCompanyId, warehouseId, ct));

    }
}
