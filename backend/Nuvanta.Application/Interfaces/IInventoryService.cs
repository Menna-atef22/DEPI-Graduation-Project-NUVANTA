using Nuvanta.Application.DTOs;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    /// <summary>Read access to warehouses, items, stock levels and stock movements. Stock changes only through goods receipts and adjustments, never through this service.</summary>
    public interface IInventoryService
    {
        /// <summary>
        /// Lists the warehouses the user may see.
        /// </summary>
        /// <returns>The warehouses.</returns>
        Task<IReadOnlyList<WarehouseDto>> GetWarehousesAsync(int companyId, CancellationToken ct = default);

        /// <summary>
        /// Lists inventory items with search and filters.
        /// </summary>
        /// <returns>One page of items.</returns>
        Task<PagedResult<InventoryItemDto>> GetItemsAsync(
        int companyId, string? search, int? categoryId, bool? isActive, int page, int pageSize, CancellationToken ct = default);

        /// <summary>
        /// Lists the stock balance per item and warehouse.
        /// </summary>
        /// <returns>One page of balances.</returns>
        Task<PagedResult<StockDto>> GetStockAsync(
            int companyId, int? warehouseId, int? itemId, int page, int pageSize, CancellationToken ct = default);

        /// <summary>
        /// Lists the stock movements of one item.
        /// </summary>
        /// <returns>One page, or <c>null</c> if the item is not found.</returns>
        Task<PagedResult<StockMovementDto>?> GetMovementsAsync(
            int itemId, int? warehouseId, DateTime? fromDate, DateTime? toDate, int page, int pageSize, CancellationToken ct = default);

        /// <summary>
        /// Lists the items whose quantity is at or below their minimum level.
        /// </summary>
        /// <returns>The alerts.</returns>
        Task<IReadOnlyList<LowStockAlertDto>> GetLowStockAsync(int companyId, int? warehouseId, CancellationToken ct = default);
    }
}
