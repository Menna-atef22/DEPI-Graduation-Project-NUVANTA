using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Services
{
    /// <summary>Reads warehouses, items, balances and movements.</summary>
    public class InventoryService : IInventoryService
    {
        private readonly IUnitOfWork _uow;
        private readonly Nuvanta.Application.Interfaces.ICurrentUserService _currentUser;
        /// <summary>Creates the service with the dependencies it needs.</summary>
        public InventoryService(IUnitOfWork uow, Nuvanta.Application.Interfaces.ICurrentUserService currentUser) { _uow = uow; _currentUser = currentUser; }

        /// <inheritdoc />
        public async Task<IReadOnlyList<WarehouseDto>> GetWarehousesAsync(int companyId, CancellationToken ct = default)
        {
            var warehouses = await _uow.Repository<Warehouse>().FindAsync(w => w.CompanyID == companyId, ct);
            return warehouses.OrderBy(w => w.WarehouseName).Select(w => new WarehouseDto(w.WarehouseID, w.WarehouseName, w.Location, w.Status)).ToList();
        }

        /// <inheritdoc />
        public async Task<PagedResult<InventoryItemDto>> GetItemsAsync(int companyId, string? search, int? categoryId, bool? isActive, int page, int pageSize, CancellationToken ct = default)
        {
            var result = await _uow.Repository<InventoryItem>().GetPageAsync(
            i => i.CompanyID == companyId
                 && (search == null || i.ItemName.Contains(search) || i.SKU.Contains(search))
                 && (categoryId == null || i.InventoryCategoryID == categoryId)
                 && (isActive == null || i.IsActive == isActive),
            q => q.OrderBy(i => i.ItemName).ThenBy(i => i.ItemID), page, pageSize, ct);
            var pageItems = result.Items;
            var onHand = await GetOnHandAsync(pageItems.Select(i => i.ItemID).ToList(), null, ct);

            var dtos = pageItems.Select(i => new InventoryItemDto(
                i.ItemID, i.CompanyID, i.InventoryCategoryID, i.ItemName, i.SKU, i.Description,
                i.UnitOfMeasure, i.MinimumStockLevel, i.IsActive, onHand.GetValueOrDefault(i.ItemID))).ToList();

            return new PagedResult<InventoryItemDto>(page, pageSize, result.TotalCount, dtos);
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<LowStockAlertDto>> GetLowStockAsync(int companyId, int? warehouseId, CancellationToken ct = default)
        {
            var items = await _uow.Repository<InventoryItem>()
            .FindAsync(i => i.CompanyID == companyId && i.IsActive, ct);
            var watched = items.Where(i => i.MinimumStockLevel > 0).ToList();

            var onHand = await GetOnHandAsync(watched.Select(i => i.ItemID).ToList(), warehouseId, ct);

            string? warehouseName = null;
            if (warehouseId is not null)
            {
                var warehouse = await _uow.Repository<Warehouse>()
                    .FirstOrDefaultAsync(w => w.WarehouseID == warehouseId && w.CompanyID == companyId, ct);
                warehouseName = warehouse?.WarehouseName;
            }

            return watched
                .Where(i => onHand.GetValueOrDefault(i.ItemID) <= i.MinimumStockLevel)
                .Select(i => new LowStockAlertDto(
                    i.ItemID, i.ItemName, i.SKU, i.UnitOfMeasure, i.MinimumStockLevel,
                    onHand.GetValueOrDefault(i.ItemID), warehouseId, warehouseName))
                .OrderBy(a => a.QuantityOnHand)
                .ToList();
        }

        /// <inheritdoc />
        public async Task<PagedResult<StockMovementDto>?> GetMovementsAsync(int itemId, int? warehouseId, DateTime? fromDate, DateTime? toDate, int page, int pageSize, CancellationToken ct = default)
        {
            if (!await _uow.Repository<InventoryItem>().AnyAsync(i => i.ItemID == itemId && i.CompanyID == _currentUser.CompanyId, ct))
                return null;

            var toExclusive = toDate?.Date.AddDays(1);

            var result = await _uow.Repository<StockMovement>().GetPageAsync(
                m => m.ItemID == itemId
                     && (warehouseId == null || m.WarehouseID == warehouseId)
                     && (fromDate == null || m.MovementDate >= fromDate)
                     && (toExclusive == null || m.MovementDate < toExclusive),
                q => q.OrderByDescending(m => m.MovementDate).ThenByDescending(m => m.StockMovementID), page, pageSize, ct);

            var items = result.Items
                .Select(m => new StockMovementDto(
                    m.StockMovementID, m.ItemID, m.WarehouseID, m.GoodsReceiptItemID, m.MovementType, m.Quantity,
                    m.UnitCost, m.MovementDate, m.ReferenceType, m.ReferenceID, m.CreatedBy, m.Notes))
                .ToList();

            return new PagedResult<StockMovementDto>(page, pageSize, result.TotalCount, items);
        }

        /// <inheritdoc />
        public async Task<PagedResult<StockDto>> GetStockAsync(int companyId, int? warehouseId, int? itemId, int page, int pageSize, CancellationToken ct = default)
        {
            var items = await _uow.Repository<InventoryItem>()
            .FindAsync(i => i.CompanyID == companyId && (itemId == null || i.ItemID == itemId), ct);
            var itemById = items.ToDictionary(i => i.ItemID);
            var itemIds = itemById.Keys.ToList();

            var warehouses = (await _uow.Repository<Warehouse>().FindAsync(w => w.CompanyID == companyId, ct))
                .ToDictionary(w => w.WarehouseID);

            var balances = await _uow.Repository<InventoryBalance>().FindAsync(
                b => itemIds.Contains(b.ItemID) && (warehouseId == null || b.WarehouseID == warehouseId), ct);

            var rows = balances
                .Where(b => warehouses.ContainsKey(b.WarehouseID))
                .Select(b => new StockDto(
                    b.ItemID, itemById[b.ItemID].ItemName, itemById[b.ItemID].SKU, itemById[b.ItemID].UnitOfMeasure,
                    b.WarehouseID, warehouses[b.WarehouseID].WarehouseName, b.QuantityOnHand, b.LastUpdatedAt))
                .OrderBy(r => r.ItemName)
                .ThenBy(r => r.WarehouseName)
                .ToList();

            var pageRows = rows.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return new PagedResult<StockDto>(page, pageSize, rows.Count, pageRows);
        }

        //helpers

        private async Task<Dictionary<int, decimal>> GetOnHandAsync(List<int> itemIds, int? warehouseId, CancellationToken ct)
        {
            if (itemIds.Count == 0) return new Dictionary<int, decimal>();

            var balances = await _uow.Repository<InventoryBalance>().FindAsync(
                b => itemIds.Contains(b.ItemID) && (warehouseId == null || b.WarehouseID == warehouseId), ct);

            return balances
                .GroupBy(b => b.ItemID)
                .ToDictionary(g => g.Key, g => g.Sum(b => b.QuantityOnHand));
        }
    }
}
