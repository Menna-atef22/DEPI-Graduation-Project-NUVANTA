#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>A configurable approval chain: the amount range it applies to for a document type, and the ordered <see cref="ApprovalRuleStep"/> list that becomes the approvers.</summary>
public class ApprovalRule
{
    public int ApprovalRuleID { get; set; }
    public int CompanyID { get; set; }
    public string RuleName { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public decimal MinAmount { get; set; }
    public decimal? MaxAmount { get; set; }
    public int Priority { get; set; }
    public bool IsActive { get; set; } = true;

    public Company Company { get; set; } = null!;

    public ICollection<ApprovalRuleStep> Steps { get; set; } = new List<ApprovalRuleStep>();
    public ICollection<ApprovalRequest> ApprovalRequests { get; set; } = new List<ApprovalRequest>();
}
