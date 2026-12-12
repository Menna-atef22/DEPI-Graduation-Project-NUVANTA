#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>A slice of a <see cref="Budget"/> assigned to a department, cost center and expense category. It tracks how much is allocated, committed (reserved) and spent.</summary>
public class BudgetAllocation
{
    public int AllocationID { get; set; }
    public int BudgetID { get; set; }
    public int? DepartmentID { get; set; }
    public int? CostCenterID { get; set; }
    public int? CategoryID { get; set; }
    public decimal AllocatedAmount { get; set; }
    public DateTime? CreatedAt { get; set; }
    /// <summary>Touched whenever money is reserved from this allocation, so concurrent reservations collide on RowVersion.</summary>
    public DateTime? LastCommitmentAt { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public Budget Budget { get; set; } = null!;
    public Department? Department { get; set; }
    public CostCenter? CostCenter { get; set; }
    public ExpenseCategory? Category { get; set; }

    public ICollection<BudgetTransfer> BudgetTransfersFromAllocation { get; set; } = new List<BudgetTransfer>();
    public ICollection<BudgetTransfer> BudgetTransfersToAllocation { get; set; } = new List<BudgetTransfer>();
    public ICollection<BudgetReservation> BudgetReservations { get; set; } = new List<BudgetReservation>();
}
