#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>The approved spending plan of a company for a financial period. It is split into <see cref="BudgetAllocation"/> rows by department, cost center and expense category.</summary>
public class Budget
{
    public int BudgetID { get; set; }
    public int CompanyID { get; set; }
    public int FinancialPeriodID { get; set; }
    public string BudgetName { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    /// <summary>Cash on hand at the start of the budget period (FR-BUD-001). Company-level: departments sharing the budget do not see it.</summary>
    public decimal OpeningCash { get; set; }
    public string CurrencyCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int CreatedBy { get; set; }
    public int? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public Company Company { get; set; } = null!;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public FinancialPeriod FinancialPeriod { get; set; } = null!;
    public User CreatedByUser { get; set; } = null!;
    public User? ApprovedByUser { get; set; }

    public ICollection<BudgetAllocation> BudgetAllocations { get; set; } = new List<BudgetAllocation>();
    public ICollection<PurchaseRequest> PurchaseRequests { get; set; } = new List<PurchaseRequest>();
}
