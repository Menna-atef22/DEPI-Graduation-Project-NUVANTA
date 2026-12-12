#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>One decision (approve or reject, with an optional comment) that a user recorded on an <see cref="ApprovalStep"/>.</summary>
public class ApprovalAction
{
    public int ApprovalActionID { get; set; }
    public int ApprovalStepID { get; set; }
    public int ActionBy { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public DateTime? ActionDate { get; set; }
    public string? Comments { get; set; }

    public ApprovalStep ApprovalStep { get; set; } = null!;
    public User ActionByUser { get; set; } = null!;
}
