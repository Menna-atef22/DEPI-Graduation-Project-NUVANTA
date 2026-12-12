#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>A spending category (for example travel or equipment) used to split budgets and classify purchases.</summary>
public class ExpenseCategory
{
    public int CategoryID { get; set; }
    public int CompanyID { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string? Description { get; set; }

    public Company Company { get; set; } = null!;

    public ICollection<BudgetAllocation> BudgetAllocations { get; set; } = new List<BudgetAllocation>();
}
