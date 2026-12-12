#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>The current quantity of an <see cref="InventoryItem"/> in one <see cref="Warehouse"/>. It changes only together with a <see cref="StockMovement"/>.</summary>
public class InventoryBalance
{
    public int InventoryBalanceID { get; set; }
    public int ItemID { get; set; }
    public int WarehouseID { get; set; }
    public decimal QuantityOnHand { get; set; }
    public DateTime? LastUpdatedAt { get; set; }

    public InventoryItem Item { get; set; } = null!;
    public Warehouse Warehouse { get; set; } = null!;
}
