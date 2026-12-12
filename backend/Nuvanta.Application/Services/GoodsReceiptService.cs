using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Services
{
    /// <summary>Records goods receipts and updates stock and stock movements in one transaction.</summary>
    public class GoodsReceiptService : IGoodsReceiptService
    {
        private readonly IUnitOfWork _uow;
        private readonly Nuvanta.Application.Interfaces.ICurrentUserService _currentUser;
        private readonly Nuvanta.Application.Interfaces.INotificationService _notifications;
        private readonly Nuvanta.Application.Common.Security.IRecordScope? _recordScope;
        private static readonly string[] FullView = { "Receipt.Record", "PO.Manage", "Invoice.Manage" };
        /// <summary>Creates the service with the dependencies it needs.</summary>
        public GoodsReceiptService(IUnitOfWork uow, Nuvanta.Application.Interfaces.ICurrentUserService currentUser, Nuvanta.Application.Interfaces.INotificationService notifications, Nuvanta.Application.Common.Security.IRecordScope? recordScope = null) { _uow = uow; _currentUser = currentUser; _notifications = notifications; _recordScope = recordScope; }

        /// <inheritdoc />
        public async Task<GenericResult<GoodsReceiptDetailDto>> CreateAsync(CreateGoodsReceiptDto dto, CancellationToken ct = default)
        {
            var order = await _uow.Repository<PurchaseOrder>().GetByIdAsync(dto.PurchaseOrderID, ct);
            if (order is null)
                return GenericResult<GoodsReceiptDetailDto>.Failure("NOT_FOUND", "Purchase order not found.");
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, order.CompanyID)) return GenericResult<GoodsReceiptDetailDto>.Failure("NOT_FOUND", "Purchase order not found.");

            if (order.Status != "Issued" && order.Status != "PartiallyReceived")
                return GenericResult<GoodsReceiptDetailDto>.Failure("INVALID_STATE", "Goods can only be received against an Issued purchase order.");

            if (dto.Lines is null || dto.Lines.Count == 0)
                return GenericResult<GoodsReceiptDetailDto>.Failure("VALIDATION", "At least one receipt line is required.");

            var warehouse = await _uow.Repository<Warehouse>()
                .FirstOrDefaultAsync(w => w.WarehouseID == dto.WarehouseID && w.CompanyID == order.CompanyID, ct);
            if (warehouse is null || warehouse.Status != "Active")
                return GenericResult<GoodsReceiptDetailDto>.Failure("VALIDATION", "The warehouse was not found in this company or is not active.");

            if (!await _uow.Repository<User>().AnyAsync(u => u.UserID == dto.ReceivedBy && u.IsActive && u.CompanyID == order.CompanyID, ct))
                return GenericResult<GoodsReceiptDetailDto>.Failure("VALIDATION", "The receiving user is not valid for this company.");

            var orderItems = await _uow.Repository<PurchaseOrderItem>().FindAsync(i => i.PurchaseOrderID == order.PurchaseOrderID, ct);
            var lineIds = orderItems.Select(i => i.PurchaseOrderItemID).ToList();
            var alreadyReceived = await GetReceivedByLineAsync(lineIds, ct);

            if (dto.Lines.GroupBy(l => l.PurchaseOrderItemID).Any(g => g.Count() > 1))
                return GenericResult<GoodsReceiptDetailDto>.Failure("VALIDATION", "Each purchase order line can appear only once in a receipt.");

            foreach (var line in dto.Lines)
            {
                var orderItem = orderItems.FirstOrDefault(i => i.PurchaseOrderItemID == line.PurchaseOrderItemID);
                if (orderItem is null)
                    return GenericResult<GoodsReceiptDetailDto>.Failure("VALIDATION", $"Line {line.PurchaseOrderItemID} does not belong to this purchase order.");

                if (line.ReceivedQuantity <= 0)
                    return GenericResult<GoodsReceiptDetailDto>.Failure("VALIDATION", "Received quantity must be greater than zero.");

                if (line.AcceptedQuantity < 0 || line.RejectedQuantity < 0)
                    return GenericResult<GoodsReceiptDetailDto>.Failure("VALIDATION", "Accepted and rejected quantities cannot be negative.");

                if (line.AcceptedQuantity + line.RejectedQuantity != line.ReceivedQuantity)
                    return GenericResult<GoodsReceiptDetailDto>.Failure("VALIDATION", "Accepted + rejected must equal the received quantity.");

                var outstanding = orderItem.Quantity - alreadyReceived.GetValueOrDefault(orderItem.PurchaseOrderItemID);
                if (line.ReceivedQuantity > outstanding)
                    return GenericResult<GoodsReceiptDetailDto>.Failure("VALIDATION", $"Line {line.PurchaseOrderItemID}: received quantity is more than the outstanding quantity ({outstanding}).");
            }

            var receipt = new GoodsReceipt
            {
                PurchaseOrderID = order.PurchaseOrderID,
                WarehouseID = warehouse.WarehouseID,
                ReceivedBy = dto.ReceivedBy,
                ReceiptNumber = await NextReceiptNumberAsync(ct),
                ReceiptDate = dto.ReceiptDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
                Status = "Completed",
                Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim()
            };

            // after this receipt, is every line fully received?
            var thisReceipt = dto.Lines.ToDictionary(l => l.PurchaseOrderItemID, l => l.ReceivedQuantity);
            var fullyReceived = orderItems.All(i =>
                alreadyReceived.GetValueOrDefault(i.PurchaseOrderItemID) + thisReceipt.GetValueOrDefault(i.PurchaseOrderItemID) >= i.Quantity);

            // everything below is saved together or not at all
            await _uow.ExecuteInTransactionAsync(async () =>
            {
                await _uow.Repository<GoodsReceipt>().AddAsync(receipt, ct);
                await _uow.SaveChangesAsync(ct);   // receipt id

                var created = new List<(GoodsReceiptItem Entity, PurchaseOrderItem OrderItem)>();
                foreach (var line in dto.Lines)
                {
                    var entity = new GoodsReceiptItem
                    {
                        GoodsReceiptID = receipt.GoodsReceiptID,
                        PurchaseOrderItemID = line.PurchaseOrderItemID,
                        ReceivedQuantity = line.ReceivedQuantity,
                        AcceptedQuantity = line.AcceptedQuantity,
                        RejectedQuantity = line.RejectedQuantity,
                        Notes = string.IsNullOrWhiteSpace(line.Notes) ? null : line.Notes.Trim()
                    };
                    await _uow.Repository<GoodsReceiptItem>().AddAsync(entity, ct);
                    created.Add((entity, orderItems.First(i => i.PurchaseOrderItemID == line.PurchaseOrderItemID)));
                }
                await _uow.SaveChangesAsync(ct);   // receipt item ids

                // stock goes up ONLY through movements, and only for the accepted quantity
                foreach (var (entity, orderItem) in created.Where(c => c.Entity.AcceptedQuantity > 0))
                {
                    await _uow.Repository<StockMovement>().AddAsync(new StockMovement
                    {
                        ItemID = orderItem.ItemID,
                        WarehouseID = warehouse.WarehouseID,
                        GoodsReceiptItemID = entity.GoodsReceiptItemID,
                        MovementType = "IN",
                        Quantity = entity.AcceptedQuantity,
                        UnitCost = orderItem.UnitPrice,
                        ReferenceType = "GoodsReceipt",
                        ReferenceID = receipt.GoodsReceiptID,
                        CreatedBy = dto.ReceivedBy,
                        Notes = $"Goods receipt {receipt.ReceiptNumber}"
                    }, ct);
                }

                // the balance mirrors the movements of this receipt (one update per item)
                var acceptedByItem = created
                    .Where(c => c.Entity.AcceptedQuantity > 0)
                    .GroupBy(c => c.OrderItem.ItemID)
                    .ToDictionary(g => g.Key, g => g.Sum(c => c.Entity.AcceptedQuantity));

                foreach (var (itemId, quantity) in acceptedByItem)
                {
                    var balance = await _uow.Repository<InventoryBalance>()
                        .FirstOrDefaultAsync(b => b.ItemID == itemId && b.WarehouseID == warehouse.WarehouseID, ct);

                    if (balance is null)
                    {
                        await _uow.Repository<InventoryBalance>().AddAsync(new InventoryBalance
                        {
                            ItemID = itemId,
                            WarehouseID = warehouse.WarehouseID,
                            QuantityOnHand = quantity
                        }, ct);
                    }
                    else
                    {
                        balance.QuantityOnHand += quantity;
                        _uow.Repository<InventoryBalance>().Update(balance);
                    }
                }

                order.Status = fullyReceived ? "Received" : "PartiallyReceived";
                await _uow.SaveChangesAsync(ct);
                return true;
            }, ct);

            await _notifications.NotifyAsync(order.CompanyID, new[] { order.CreatedBy }, "GoodsReceived", "Goods received",
                $"Goods were received against purchase order #{order.PurchaseOrderID} (receipt {receipt.ReceiptNumber}).", "GoodsReceipt", receipt.GoodsReceiptID, ct);

            var detail = await GetDetailAsync(receipt.GoodsReceiptID, ct);
            return GenericResult<GoodsReceiptDetailDto>.Success(detail!);
        }

        /// <inheritdoc />
        public async Task<GoodsReceiptDetailDto?> GetDetailAsync(int id, CancellationToken ct = default)
        {
            var receipt = await _uow.Repository<GoodsReceipt>().FirstOrDefaultAsync(g => g.GoodsReceiptID == id, ct);
            if (receipt is null) return null;
            var receiptOrder = await _uow.Repository<PurchaseOrder>().GetByIdAsync(receipt.PurchaseOrderID, ct);
            if (receiptOrder is null || !Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, receiptOrder.CompanyID)) return null;
            if (_recordScope is not null && await _recordScope.VisibleOrderIdsAsync(receiptOrder.CompanyID, FullView, ct) is { } visibleOrders && !visibleOrders.Contains(receiptOrder.PurchaseOrderID)) return null;

            var items = await _uow.Repository<GoodsReceiptItem>().FindAsync(i => i.GoodsReceiptID == id, ct);
            var orderItemIds = items.Select(i => i.PurchaseOrderItemID).ToList();
            var orderItems = (await _uow.Repository<PurchaseOrderItem>()
                    .FindAsync(p => orderItemIds.Contains(p.PurchaseOrderItemID), ct))
                .ToDictionary(p => p.PurchaseOrderItemID);

            var itemIds = orderItems.Values.Select(p => p.ItemID).Distinct().ToList();
            var names = (await _uow.Repository<InventoryItem>().FindAsync(i => itemIds.Contains(i.ItemID), ct))
                .ToDictionary(i => i.ItemID, i => i.ItemName);

            var lines = items.Select(i =>
            {
                var orderItem = orderItems[i.PurchaseOrderItemID];
                return new GoodsReceiptLineDto(
                    i.GoodsReceiptItemID, i.PurchaseOrderItemID, orderItem.ItemID, names.GetValueOrDefault(orderItem.ItemID),
                    i.ReceivedQuantity, i.AcceptedQuantity, i.RejectedQuantity, i.Notes);
            }).ToList();

            var receiptDto = new GoodsReceiptDto(
                receipt.GoodsReceiptID, receipt.PurchaseOrderID, receipt.WarehouseID, receipt.ReceivedBy,
                receipt.ReceiptNumber, receipt.ReceiptDate, receipt.Status, receipt.Notes);

            return new GoodsReceiptDetailDto(receiptDto, lines);
        }

        //helpers
        private async Task<Dictionary<int, decimal>> GetReceivedByLineAsync(List<int> lineIds, CancellationToken ct)
        {
            if (lineIds.Count == 0) return new Dictionary<int, decimal>();

            var receiptItems = await _uow.Repository<GoodsReceiptItem>()
                .FindAsync(g => lineIds.Contains(g.PurchaseOrderItemID), ct);

            return receiptItems
                .GroupBy(g => g.PurchaseOrderItemID)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.ReceivedQuantity));
        }

        // GR-2026-001, GR-2026-002, ...
        private async Task<string> NextReceiptNumberAsync(CancellationToken ct)
        {
            var prefix = $"GR-{DateTime.UtcNow.Year}-";
            var count = await _uow.Repository<GoodsReceipt>().CountAsync(g => g.ReceiptNumber.StartsWith(prefix), ct);
            return $"{prefix}{count + 1:000}";
        }
    }
}
