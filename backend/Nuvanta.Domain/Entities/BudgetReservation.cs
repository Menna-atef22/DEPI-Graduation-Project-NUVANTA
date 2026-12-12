#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>The amount of a budget allocation that a purchase request has reserved (committed). It is created once when the request is approved and released once when it is rejected or cancelled.</summary>
public class BudgetReservation
{
    public int ReservationID { get; set; }
    public int AllocationID { get; set; }
    public int PurchaseRequestID { get; set; }
    public decimal ReservedAmount { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? ReservedAt { get; set; }
    public DateTime? ReleasedAt { get; set; }

    public BudgetAllocation Allocation { get; set; } = null!;
    public PurchaseRequest PurchaseRequest { get; set; } = null!;
}
