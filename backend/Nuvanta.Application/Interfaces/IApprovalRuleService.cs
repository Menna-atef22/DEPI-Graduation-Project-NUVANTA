using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

public interface IApprovalRuleService
{
    Task<IReadOnlyList<ApprovalRuleDto>> GetAllAsync(string? entityType, CancellationToken ct = default);
    Task<ApprovalRuleDto?> GetAsync(int id, CancellationToken ct = default);
    Task<GenericResult<ApprovalRuleDto>> CreateAsync(UpsertApprovalRuleDto dto, CancellationToken ct = default);
    Task<GenericResult<ApprovalRuleDto>> UpdateAsync(int id, UpsertApprovalRuleDto dto, CancellationToken ct = default);
    Task<GenericResult<ApprovalRuleDto>> SetActiveAsync(int id, bool isActive, CancellationToken ct = default);
}
