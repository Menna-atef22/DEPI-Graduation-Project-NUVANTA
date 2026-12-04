using Nuvanta.Application.DTOs;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    public interface IInventoryService
    {
        Task<IReadOnlyList<WarehouseDto>> GetWarehousesAsync(int companyId, CancellationToken ct = default);

        Task<PagedResult<InventoryItemDto>> GetItemsAsync(
        int companyId, string? search, int? categoryId, bool? isActive, int page, int pageSize, CancellationToken ct = default);

        Task<PagedResult<StockDto>> GetStockAsync(
            int companyId, int? warehouseId, int? itemId, int page, int pageSize, CancellationToken ct = default);

        Task<PagedResult<StockMovementDto>?> GetMovementsAsync(
            int itemId, int? warehouseId, DateTime? fromDate, DateTime? toDate, int page, int pageSize, CancellationToken ct = default);

        Task<IReadOnlyList<LowStockAlertDto>> GetLowStockAsync(int companyId, int? warehouseId, CancellationToken ct = default);
    }
}
