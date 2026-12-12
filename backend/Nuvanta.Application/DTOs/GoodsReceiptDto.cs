using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.DTOs
{
    /// <summary>A goods receipt as shown in lists.</summary>
    public record GoodsReceiptDto(
        int GoodsReceiptID, int PurchaseOrderID, int WarehouseID, int ReceivedBy,
        string ReceiptNumber, DateOnly ReceiptDate, string Status, string? Notes);

    /// <summary>One received line of a goods receipt.</summary>
    public record GoodsReceiptLineDto(
        int GoodsReceiptItemID, int PurchaseOrderItemID, int ItemID, string? ItemName,
        decimal ReceivedQuantity, decimal AcceptedQuantity, decimal RejectedQuantity, string? Notes);

    /// <summary>A goods receipt with its lines.</summary>
    public record GoodsReceiptDetailDto(GoodsReceiptDto Receipt, IReadOnlyList<GoodsReceiptLineDto> Lines);

    /// <summary>One received line in a request to record a goods receipt.</summary>
    public record GoodsReceiptLineInputDto(
        int PurchaseOrderItemID, decimal ReceivedQuantity, decimal AcceptedQuantity, decimal RejectedQuantity, string? Notes);

    /// <summary>The data needed to record a goods receipt.</summary>
    public record CreateGoodsReceiptDto(
        int PurchaseOrderID, int WarehouseID, [property: System.Text.Json.Serialization.JsonIgnore] int ReceivedBy, DateOnly? ReceiptDate, string? Notes,
        IReadOnlyList<GoodsReceiptLineInputDto> Lines);

    /// <summary>An inventory item as returned by the API.</summary>
    public record InventoryItemDto(
        int ItemID, int CompanyID, int? InventoryCategoryID, string ItemName, string SKU, string? Description,
        string UnitOfMeasure, decimal? MinimumStockLevel, bool IsActive, decimal QuantityOnHand);

    /// <summary>A warehouse as returned by the API.</summary>
    public record WarehouseDto(int WarehouseID, string WarehouseName, string? Location, string Status);

    /// <summary>The quantity of one item in one warehouse.</summary>
    public record StockDto(
        int ItemID, string ItemName, string SKU, string UnitOfMeasure,
        int WarehouseID, string WarehouseName, decimal QuantityOnHand, DateTime? LastUpdatedAt);

    /// <summary>One stock movement of an item.</summary>
    public record StockMovementDto(
        int StockMovementID, int ItemID, int WarehouseID, int? GoodsReceiptItemID, string MovementType,
        decimal Quantity, decimal? UnitCost, DateTime? MovementDate, string? ReferenceType, int? ReferenceID,
        int CreatedBy, string? Notes);

    /// <summary>An item whose quantity is at or below its minimum level.</summary>
    public record LowStockAlertDto(
        int ItemID, string ItemName, string SKU, string UnitOfMeasure, decimal? MinimumStockLevel,
        decimal QuantityOnHand, int? WarehouseID, string? WarehouseName);
    
    }
