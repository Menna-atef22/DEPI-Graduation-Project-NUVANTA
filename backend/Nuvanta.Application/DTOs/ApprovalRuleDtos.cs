namespace Nuvanta.Application.DTOs;

/// <summary>One approver step in a rule being created or changed: its order, type and the role that must approve.</summary>
public record ApprovalRuleStepInputDto(int StepNumber, string StepType, int? RequiredRoleID, bool IsRequired = true);

/// <summary>The data needed to create or change an approval rule: the document type, the amount range and the ordered steps.</summary>
public record UpsertApprovalRuleDto(
    string RuleName, string EntityType, decimal MinAmount, decimal? MaxAmount, int Priority, bool IsActive,
    IReadOnlyList<ApprovalRuleStepInputDto> Steps);

/// <summary>One approver step of an approval rule as returned by the API.</summary>
public record ApprovalRuleStepDto(int ApprovalRuleStepID, int StepNumber, string StepType, int? RequiredRoleID, string? RequiredRoleName, bool IsRequired);

/// <summary>An approval rule with its amount range and ordered steps.</summary>
public record ApprovalRuleDto(
    int ApprovalRuleID, int CompanyID, string RuleName, string EntityType, decimal MinAmount, decimal? MaxAmount,
    int Priority, bool IsActive, IReadOnlyList<ApprovalRuleStepDto> Steps);
