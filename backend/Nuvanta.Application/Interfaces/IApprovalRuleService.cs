using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

/// <summary>Manages the approval chains: the amount ranges and the ordered approver steps that a request must pass.</summary>
public interface IApprovalRuleService
{
    /// <summary>
    /// Lists the approval rules of the company, optionally for one document type.
    /// </summary>
    /// <returns>The rules with their steps.</returns>
    Task<IReadOnlyList<ApprovalRuleDto>> GetAllAsync(string? entityType, CancellationToken ct = default);
    /// <summary>
    /// Gets one approval rule.
    /// </summary>
    /// <returns>The rule, or <c>null</c> if it is not found in the company.</returns>
    Task<ApprovalRuleDto?> GetAsync(int id, CancellationToken ct = default);
    /// <summary>
    /// Creates an approval rule. Ranges of the same document type must not overlap.
    /// </summary>
    /// <returns>The created rule or a failure.</returns>
    Task<GenericResult<ApprovalRuleDto>> CreateAsync(UpsertApprovalRuleDto dto, CancellationToken ct = default);
    /// <summary>
    /// Replaces the range and steps of a rule.
    /// </summary>
    /// <returns>The updated rule or a failure.</returns>
    Task<GenericResult<ApprovalRuleDto>> UpdateAsync(int id, UpsertApprovalRuleDto dto, CancellationToken ct = default);
    /// <summary>
    /// Turns a rule on or off. A rule that is off is ignored when a new approval starts.
    /// </summary>
    /// <returns>The updated rule or a failure.</returns>
    Task<GenericResult<ApprovalRuleDto>> SetActiveAsync(int id, bool isActive, CancellationToken ct = default);
}
