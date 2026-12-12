#pragma warning disable CS1591 // property names are self-describing; the types are documented
namespace Nuvanta.Domain.Entities;

/// <summary>
/// The human decision on an anomaly alert. Alerts themselves are computed on demand from the data; only the review
/// (confirm / dismiss) is stored, keyed by rule + source record.
/// </summary>
public class AnomalyReview
{
    public int AnomalyReviewID { get; set; }
    public int CompanyID { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public int SourceID { get; set; }
    public string Decision { get; set; } = string.Empty;   // Confirmed | Dismissed
    public string? Note { get; set; }
    public int ReviewedBy { get; set; }
    public DateTime ReviewedAt { get; set; }

    public Company Company { get; set; } = null!;
    public User ReviewedByUser { get; set; } = null!;
}
