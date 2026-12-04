namespace Nuvanta.Application.DTOs;

public record ApprovalRuleStepInputDto(int StepNumber, string StepType, int? RequiredRoleID, bool IsRequired = true);

public record UpsertApprovalRuleDto(
    string RuleName, string EntityType, decimal MinAmount, decimal? MaxAmount, int Priority, bool IsActive,
    IReadOnlyList<ApprovalRuleStepInputDto> Steps);

public record ApprovalRuleStepDto(int ApprovalRuleStepID, int StepNumber, string StepType, int? RequiredRoleID, string? RequiredRoleName, bool IsRequired);

public record ApprovalRuleDto(
    int ApprovalRuleID, int CompanyID, string RuleName, string EntityType, decimal MinAmount, decimal? MaxAmount,
    int Priority, bool IsActive, IReadOnlyList<ApprovalRuleStepDto> Steps);
