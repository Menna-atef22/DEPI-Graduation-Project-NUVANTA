#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>A grouping of inventory items.</summary>
public class InventoryCategory
{
    public int InventoryCategoryID { get; set; }
    public int CompanyID { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public Company Company { get; set; } = null!;

    public ICollection<InventoryItem> InventoryItems { get; set; } = new List<InventoryItem>();
}
