using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.DTOs
{
    public record GoodsReceiptDto(
        int GoodsReceiptID, int PurchaseOrderID, int WarehouseID, int ReceivedBy,
        string ReceiptNumber, DateOnly ReceiptDate, string Status, string? Notes);

    public record GoodsReceiptLineDto(
        int GoodsReceiptItemID, int PurchaseOrderItemID, int ItemID, string? ItemName,
        decimal ReceivedQuantity, decimal AcceptedQuantity, decimal RejectedQuantity, string? Notes);

    public record GoodsReceiptDetailDto(GoodsReceiptDto Receipt, IReadOnlyList<GoodsReceiptLineDto> Lines);

    public record GoodsReceiptLineInputDto(
        int PurchaseOrderItemID, decimal ReceivedQuantity, decimal AcceptedQuantity, decimal RejectedQuantity, string? Notes);

    public record CreateGoodsReceiptDto(
        int PurchaseOrderID, int WarehouseID, [property: System.Text.Json.Serialization.JsonIgnore] int ReceivedBy, DateOnly? ReceiptDate, string? Notes,
        IReadOnlyList<GoodsReceiptLineInputDto> Lines);

    public record InventoryItemDto(
        int ItemID, int CompanyID, int? InventoryCategoryID, string ItemName, string SKU, string? Description,
        string UnitOfMeasure, decimal? MinimumStockLevel, bool IsActive, decimal QuantityOnHand);

    public record WarehouseDto(int WarehouseID, string WarehouseName, string? Location, string Status);

    public record StockDto(
        int ItemID, string ItemName, string SKU, string UnitOfMeasure,
        int WarehouseID, string WarehouseName, decimal QuantityOnHand, DateTime? LastUpdatedAt);

    public record StockMovementDto(
        int StockMovementID, int ItemID, int WarehouseID, int? GoodsReceiptItemID, string MovementType,
        decimal Quantity, decimal? UnitCost, DateTime? MovementDate, string? ReferenceType, int? ReferenceID,
        int CreatedBy, string? Notes);

    public record LowStockAlertDto(
        int ItemID, string ItemName, string SKU, string UnitOfMeasure, decimal? MinimumStockLevel,
        decimal QuantityOnHand, int? WarehouseID, string? WarehouseName);
    
    }
