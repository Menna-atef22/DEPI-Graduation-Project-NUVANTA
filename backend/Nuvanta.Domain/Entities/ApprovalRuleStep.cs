#pragma warning disable CS1591 // property names are self-describing; the types are documented
namespace Nuvanta.Domain.Entities;

/// <summary>One level of an approval rule's chain. StepType is "DirectManager" (requester's manager) or "Role".</summary>
public class ApprovalRuleStep
{
    public int ApprovalRuleStepID { get; set; }
    public int ApprovalRuleID { get; set; }
    public int StepNumber { get; set; }
    public string StepType { get; set; } = "Role";
    public int? RequiredRoleID { get; set; }
    public bool IsRequired { get; set; } = true;

    public ApprovalRule ApprovalRule { get; set; } = null!;
    public Role? RequiredRole { get; set; }
}
