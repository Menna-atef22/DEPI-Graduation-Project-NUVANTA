#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>The approval workflow of one business document, such as a purchase request. It owns the ordered <see cref="ApprovalStep"/> rows created from the matching <see cref="ApprovalRule"/>.</summary>
public class ApprovalRequest
{
    public int ApprovalRequestID { get; set; }
    public int ApprovalRuleID { get; set; }
    public int RequestedBy { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public int EntityID { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public string Status { get; set; } = string.Empty;

    public ApprovalRule ApprovalRule { get; set; } = null!;
    public User RequestedByUser { get; set; } = null!;

    public ICollection<ApprovalStep> ApprovalSteps { get; set; } = new List<ApprovalStep>();
}
