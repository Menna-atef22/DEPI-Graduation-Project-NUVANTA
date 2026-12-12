#pragma warning disable CS1591 // property names are self-describing; the types are documented
using Nuvanta.Application.Common.Security;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Services;

/// <summary>Amount-based approval chains. Active rules of one entity type may not overlap, so routing is never ambiguous.</summary>
public sealed class ApprovalRuleService : IApprovalRuleService
{
    public static readonly string[] SupportedEntityTypes = { "PurchaseRequest" };
    private static readonly string[] StepTypes = { "DirectManager", "Role" };

    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;

    /// <summary>Creates the service with the dependencies it needs.</summary>
    public ApprovalRuleService(IUnitOfWork uow, ICurrentUserService currentUser)
    {
        _uow = uow;
        _currentUser = currentUser;
    }

    private int CompanyId => _currentUser.CompanyId ?? throw new InvalidOperationException("No company in token.");

    /// <inheritdoc />
    public async Task<IReadOnlyList<ApprovalRuleDto>> GetAllAsync(string? entityType, CancellationToken ct = default)
    {
        var companyId = CompanyId;
        var rules = await _uow.Repository<ApprovalRule>().FindAsync(r => r.CompanyID == companyId && (entityType == null || r.EntityType == entityType), ct);
        var result = new List<ApprovalRuleDto>();
        foreach (var rule in rules.OrderBy(r => r.EntityType).ThenBy(r => r.MinAmount))
            result.Add(await ToDtoAsync(rule, ct));
        return result;
    }

    /// <inheritdoc />
    public async Task<ApprovalRuleDto?> GetAsync(int id, CancellationToken ct = default)
    {
        var rule = await _uow.Repository<ApprovalRule>().GetByIdAsync(id, ct);
        return rule is null || !_currentUser.IsInCompany(rule.CompanyID) ? null : await ToDtoAsync(rule, ct);
    }

    /// <inheritdoc />
    public async Task<GenericResult<ApprovalRuleDto>> CreateAsync(UpsertApprovalRuleDto dto, CancellationToken ct = default)
    {
        var invalid = await ValidateAsync(dto, null, ct);
        if (invalid is not null) return invalid;

        var rule = new ApprovalRule
        {
            CompanyID = CompanyId, RuleName = dto.RuleName.Trim(), EntityType = dto.EntityType,
            MinAmount = dto.MinAmount, MaxAmount = dto.MaxAmount, Priority = dto.Priority, IsActive = dto.IsActive
        };
        await _uow.ExecuteInTransactionAsync(async () =>
        {
            await _uow.Repository<ApprovalRule>().AddAsync(rule, ct);
            await _uow.SaveChangesAsync(ct);
            await AddStepsAsync(rule.ApprovalRuleID, dto.Steps, ct);
            await _uow.SaveChangesAsync(ct);
            return true;
        }, ct);
        return GenericResult<ApprovalRuleDto>.Success(await ToDtoAsync(rule, ct));
    }

    /// <inheritdoc />
    public async Task<GenericResult<ApprovalRuleDto>> UpdateAsync(int id, UpsertApprovalRuleDto dto, CancellationToken ct = default)
    {
        var rule = await _uow.Repository<ApprovalRule>().GetByIdAsync(id, ct);
        if (rule is null || !_currentUser.IsInCompany(rule.CompanyID))
            return GenericResult<ApprovalRuleDto>.Failure("NOT_FOUND", "Approval rule not found.");

        var invalid = await ValidateAsync(dto, id, ct);
        if (invalid is not null) return invalid;

        await _uow.ExecuteInTransactionAsync(async () =>
        {
            rule.RuleName = dto.RuleName.Trim();
            rule.EntityType = dto.EntityType;
            rule.MinAmount = dto.MinAmount;
            rule.MaxAmount = dto.MaxAmount;
            rule.Priority = dto.Priority;
            rule.IsActive = dto.IsActive;

            // requests already routed keep their own copied steps; only future submissions use the new chain
            foreach (var old in await _uow.Repository<ApprovalRuleStep>().FindAsync(s => s.ApprovalRuleID == id, ct))
                _uow.Repository<ApprovalRuleStep>().Remove(old);
            await _uow.SaveChangesAsync(ct);
            await AddStepsAsync(id, dto.Steps, ct);
            await _uow.SaveChangesAsync(ct);
            return true;
        }, ct);
        return GenericResult<ApprovalRuleDto>.Success(await ToDtoAsync(rule, ct));
    }

    /// <inheritdoc />
    public async Task<GenericResult<ApprovalRuleDto>> SetActiveAsync(int id, bool isActive, CancellationToken ct = default)
    {
        var rule = await _uow.Repository<ApprovalRule>().GetByIdAsync(id, ct);
        if (rule is null || !_currentUser.IsInCompany(rule.CompanyID))
            return GenericResult<ApprovalRuleDto>.Failure("NOT_FOUND", "Approval rule not found.");

        if (isActive && await OverlapsAsync(rule.CompanyID, rule.EntityType, rule.MinAmount, rule.MaxAmount, id, ct))
            return GenericResult<ApprovalRuleDto>.Failure("CONFLICT", "Another active rule already covers part of this amount range.");

        rule.IsActive = isActive;
        await _uow.SaveChangesAsync(ct);
        return GenericResult<ApprovalRuleDto>.Success(await ToDtoAsync(rule, ct));
    }

    private async Task<GenericResult<ApprovalRuleDto>?> ValidateAsync(UpsertApprovalRuleDto dto, int? excludeId, CancellationToken ct)
    {
        static GenericResult<ApprovalRuleDto> Fail(string code, string message) => GenericResult<ApprovalRuleDto>.Failure(code, message);

        if (string.IsNullOrWhiteSpace(dto.RuleName)) return Fail("VALIDATION", "RuleName is required.");
        if (!SupportedEntityTypes.Contains(dto.EntityType)) return Fail("VALIDATION", $"EntityType must be one of: {string.Join(", ", SupportedEntityTypes)}.");
        if (dto.MinAmount < 0) return Fail("VALIDATION", "MinAmount cannot be negative.");
        if (dto.MaxAmount is not null && dto.MaxAmount <= dto.MinAmount) return Fail("VALIDATION", "MaxAmount must be greater than MinAmount.");
        if (dto.Steps is null || dto.Steps.Count == 0) return Fail("VALIDATION", "At least one approval step is required.");

        var numbers = dto.Steps.Select(s => s.StepNumber).OrderBy(n => n).ToList();
        if (!numbers.SequenceEqual(Enumerable.Range(1, dto.Steps.Count))) return Fail("VALIDATION", "Step numbers must be 1..n without gaps or duplicates.");
        if (!dto.Steps.Any(s => s.IsRequired)) return Fail("VALIDATION", "At least one step must be required.");

        var companyId = CompanyId;
        foreach (var step in dto.Steps)
        {
            if (!StepTypes.Contains(step.StepType)) return Fail("VALIDATION", $"StepType must be one of: {string.Join(", ", StepTypes)}.");
            if (step.StepType == "Role")
            {
                if (step.RequiredRoleID is null) return Fail("VALIDATION", "A Role step needs a RequiredRoleID.");
                var role = await _uow.Repository<Role>().GetByIdAsync(step.RequiredRoleID.Value, ct);
                if (role is null || (role.CompanyID.HasValue && role.CompanyID != companyId))
                    return Fail("VALIDATION", "The required role does not exist in this company.");
            }
            else if (step.RequiredRoleID is not null) return Fail("VALIDATION", "A DirectManager step must not set a RequiredRoleID.");
        }

        if (dto.IsActive && await OverlapsAsync(companyId, dto.EntityType, dto.MinAmount, dto.MaxAmount, excludeId, ct))
            return Fail("CONFLICT", "Another active rule already covers part of this amount range.");
        return null;
    }

    private async Task<bool> OverlapsAsync(int companyId, string entityType, decimal min, decimal? max, int? excludeId, CancellationToken ct)
    {
        var others = await _uow.Repository<ApprovalRule>().FindAsync(
            r => r.CompanyID == companyId && r.EntityType == entityType && r.IsActive && (excludeId == null || r.ApprovalRuleID != excludeId), ct);
        // inclusive bounds (the router uses Min <= total <= Max), so touching ranges also overlap
        return others.Any(o => min <= (o.MaxAmount ?? decimal.MaxValue) && o.MinAmount <= (max ?? decimal.MaxValue));
    }

    private async Task AddStepsAsync(int ruleId, IReadOnlyList<ApprovalRuleStepInputDto> steps, CancellationToken ct)
    {
        foreach (var s in steps.OrderBy(x => x.StepNumber))
            await _uow.Repository<ApprovalRuleStep>().AddAsync(new ApprovalRuleStep
            {
                ApprovalRuleID = ruleId, StepNumber = s.StepNumber, StepType = s.StepType,
                RequiredRoleID = s.StepType == "Role" ? s.RequiredRoleID : null, IsRequired = s.IsRequired
            }, ct);
    }

    private async Task<ApprovalRuleDto> ToDtoAsync(ApprovalRule rule, CancellationToken ct)
    {
        var steps = (await _uow.Repository<ApprovalRuleStep>().FindAsync(s => s.ApprovalRuleID == rule.ApprovalRuleID, ct)).OrderBy(s => s.StepNumber).ToList();
        var roleIds = steps.Where(s => s.RequiredRoleID != null).Select(s => s.RequiredRoleID!.Value).ToList();
        var roles = (await _uow.Repository<Role>().FindAsync(r => roleIds.Contains(r.RoleID), ct)).ToDictionary(r => r.RoleID, r => r.RoleName);
        return new ApprovalRuleDto(rule.ApprovalRuleID, rule.CompanyID, rule.RuleName, rule.EntityType, rule.MinAmount, rule.MaxAmount,
            rule.Priority, rule.IsActive,
            steps.Select(s => new ApprovalRuleStepDto(s.ApprovalRuleStepID, s.StepNumber, s.StepType, s.RequiredRoleID,
                s.RequiredRoleID is int rid ? roles.GetValueOrDefault(rid) : null, s.IsRequired)).ToList());
    }
}
