using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers
{
    /// <summary>Read access to warehouses, items, stock levels, movements and low-stock alerts.</summary>
    [Route("api/v1/inventory")]
    public class InventoryController : ApiControllerBase
    {
        private readonly IInventoryService _inventory;

        /// <summary>Creates the controller with the services it uses.</summary>
        public InventoryController(IInventoryService inventory) => _inventory = inventory;

        /// <summary>Lists the warehouses the user may see.</summary>
        /// <remarks>Route: <c>GET /api/v1/inventory/warehouses</c>. Requires permission <c>Inventory.View</c> or <c>Receipt.Record</c>.</remarks>
        [HasPermission("Inventory.View", "Receipt.Record")]
        [HttpGet("warehouses")]
        public async Task<ActionResult<IReadOnlyList<WarehouseDto>>> GetWarehouses(CancellationToken ct)
            => Ok(await _inventory.GetWarehousesAsync(CurrentCompanyId, ct));

        /// <summary>Lists inventory items with search and filters.</summary>
        /// <remarks>Route: <c>GET /api/v1/inventory/items</c>. Requires permission <c>Inventory.View</c>.</remarks>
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

        /// <summary>Lists the stock balance per item and warehouse.</summary>
        /// <remarks>Route: <c>GET /api/v1/inventory/stock</c>. Requires permission <c>Inventory.View</c>.</remarks>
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

        /// <summary>Lists the stock movements of one item.</summary>
        /// <remarks>Route: <c>GET /api/v1/inventory/stock/{itemId:int}/movements</c>. Requires permission <c>Inventory.View</c>.</remarks>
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

        /// <summary>Lists items at or below their minimum level.</summary>
        /// <remarks>Route: <c>GET /api/v1/inventory/alerts/low-stock</c>. Requires permission <c>Inventory.View</c>.</remarks>
        [HasPermission("Inventory.View")]
        [HttpGet("alerts/low-stock")]
        public async Task<ActionResult<IReadOnlyList<LowStockAlertDto>>> GetLowStock(
            [FromQuery] int? warehouseId, CancellationToken ct)
            => Ok(await _inventory.GetLowStockAsync(CurrentCompanyId, warehouseId, ct));

    }
}
