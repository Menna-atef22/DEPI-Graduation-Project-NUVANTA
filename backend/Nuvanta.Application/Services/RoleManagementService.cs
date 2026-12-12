using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Services;

/// <summary>Roles, hierarchy and permissions with the no-escalation check.</summary>
public sealed class RoleManagementService : IRoleManagementService
{
    private static readonly HashSet<string> AllowedScopes = new(StringComparer.OrdinalIgnoreCase)
    {
        "All", "Company", "Department", "Warehouse", "Own"
    };

    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;

    /// <summary>Creates the service with the dependencies it needs.</summary>
    public RoleManagementService(IUnitOfWork uow, ICurrentUserService currentUser)
    {
        _uow = uow;
        _currentUser = currentUser;
    }

    private sealed record Caller(byte BestLevel, bool IsTechnicalAdmin);

    private async Task<Caller> GetCallerAsync(CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var roleNames = _currentUser.Roles.ToList();
        var roles = await _uow.Repository<Role>().FindAsync(
            r => roleNames.Contains(r.RoleName) && (r.CompanyID == null || r.CompanyID == companyId), ct);
        var best = roles.Min(r => r.HierarchyLevel) ?? byte.MaxValue;
        return new Caller(best, roles.Any(r => r.HierarchyLevel == 0 || r.IsTechnicalOnly));
    }

    /// <summary>Only roles of the caller's own company, at or below the caller's own level, may be changed.</summary>
    private static bool CanModify(Role role, Caller caller, int? companyId) =>
        role.CompanyID.HasValue && role.CompanyID == companyId &&
        (caller.IsTechnicalAdmin || (role.HierarchyLevel ?? byte.MaxValue) >= caller.BestLevel);

    private static GenericResult<RoleDetailDto>? CheckLevel(byte? level, bool technicalOnly, Caller caller)
    {
        if (caller.IsTechnicalAdmin) return null;
        if (technicalOnly)
            return GenericResult<RoleDetailDto>.Failure("FORBIDDEN", "Only a platform administrator can create technical-only roles.");
        if (level.HasValue && level.Value < caller.BestLevel)
            return GenericResult<RoleDetailDto>.Failure("FORBIDDEN", "Cannot define a role with higher privileges than your own.");
        return null;
    }

    /// <summary>A caller can only grant permissions they hold themselves.</summary>
    private async Task<GenericResult<RoleDetailDto>?> CheckGrantableAsync(IReadOnlyCollection<int> permissionIds, CancellationToken ct)
    {
        if (permissionIds.Count == 0) return null;
        var perms = await _uow.Repository<Permission>().FindAsync(p => permissionIds.Contains(p.PermissionID), ct);
        var held = new HashSet<string>(_currentUser.Permissions, StringComparer.OrdinalIgnoreCase);
        var denied = perms.Where(p => !held.Contains(p.PermissionName)).Select(p => p.PermissionName).ToList();
        return denied.Count == 0 ? null : GenericResult<RoleDetailDto>.Failure(
            "FORBIDDEN", "Cannot grant permissions you do not hold: " + string.Join(", ", denied));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RoleDetailDto>> GetRolesAsync(int? companyId, CancellationToken ct = default)
    {
        var roles = await _uow.Repository<Role>().FindAsync(
            r => companyId == null || r.CompanyID == null || r.CompanyID == companyId,
            ct,
            r => r.ReportsToRole);

        var roleIds = roles.Select(r => r.RoleID).ToList();
        var rolePerms = roleIds.Count == 0
            ? Array.Empty<RolePermission>()
            : await _uow.Repository<RolePermission>().FindAsync(rp => roleIds.Contains(rp.RoleID), ct, rp => rp.Permission);

        var permsByRole = rolePerms
            .Where(rp => rp.Permission is not null)
            .GroupBy(rp => rp.RoleID)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(rp => rp.Permission.PermissionName).Distinct().OrderBy(x => x).ToList());

        return roles
            .OrderBy(r => r.HierarchyLevel ?? 99)
            .ThenBy(r => r.RoleID)
            .Select(r => ToDetailDto(r, permsByRole.GetValueOrDefault(r.RoleID) ?? Array.Empty<string>()))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<RoleDetailDto?> GetRoleByIdAsync(int roleId, CancellationToken ct = default)
    {
        var role = await _uow.Repository<Role>().FirstOrDefaultAsync(r => r.RoleID == roleId, ct, r => r.ReportsToRole);
        if (role is null || (role.CompanyID.HasValue && role.CompanyID != _currentUser.CompanyId))
            return null;

        var rolePerms = await _uow.Repository<RolePermission>().FindAsync(rp => rp.RoleID == roleId, ct, rp => rp.Permission);
        var permNames = rolePerms
            .Where(rp => rp.Permission is not null)
            .Select(rp => rp.Permission.PermissionName)
            .Distinct()
            .OrderBy(p => p)
            .ToList();

        return ToDetailDto(role, permNames);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RoleHierarchyNodeDto>> GetRoleHierarchyAsync(int? companyId, CancellationToken ct = default)
    {
        var roles = await _uow.Repository<Role>().FindAsync(
            r => companyId == null || r.CompanyID == null || r.CompanyID == companyId,
            ct);

        var roleIds = roles.Select(r => r.RoleID).ToHashSet();
        var childrenMap = roles
            .Where(r => r.ReportsToRoleID.HasValue && roleIds.Contains(r.ReportsToRoleID.Value))
            .GroupBy(r => r.ReportsToRoleID!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        var roots = roles
            .Where(r => !r.ReportsToRoleID.HasValue || !roleIds.Contains(r.ReportsToRoleID.Value))
            .OrderBy(r => r.HierarchyLevel ?? 99)
            .ThenBy(r => r.RoleID)
            .ToList();

        var visited = new HashSet<int>();
        return roots.Select(r => BuildRoleNode(r, childrenMap, visited)).ToList();
    }

    /// <inheritdoc />
    public async Task<GenericResult<RoleDetailDto>> CreateRoleAsync(CreateRoleDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.RoleName))
            return GenericResult<RoleDetailDto>.Failure("VALIDATION_ERROR", "RoleName is required.");

        if (dto.HierarchyLevel.HasValue && dto.HierarchyLevel.Value > 5)
            return GenericResult<RoleDetailDto>.Failure("VALIDATION_ERROR", "HierarchyLevel must be between 0 (L0) and 5 (L5).");

        if (!string.IsNullOrWhiteSpace(dto.DataScope) && !AllowedScopes.Contains(dto.DataScope.Trim()))
            return GenericResult<RoleDetailDto>.Failure("VALIDATION_ERROR", "DataScope must be one of: All, Company, Department, Warehouse, Own.");

        var caller = await GetCallerAsync(ct);
        var levelError = CheckLevel(dto.HierarchyLevel, dto.IsTechnicalOnly, caller);
        if (levelError is not null) return levelError;

        var normalizedName = dto.RoleName.Trim();
        var duplicate = await _uow.Repository<Role>().AnyAsync(
            r => r.CompanyID == dto.CompanyID && r.RoleName.ToLower() == normalizedName.ToLower(),
            ct);
        if (duplicate)
            return GenericResult<RoleDetailDto>.Failure("CONFLICT", $"Role '{normalizedName}' already exists.");

        if (dto.CompanyID.HasValue &&
            !await _uow.Repository<Company>().AnyAsync(c => c.CompanyID == dto.CompanyID.Value && c.IsActive, ct))
        {
            return GenericResult<RoleDetailDto>.Failure("VALIDATION_ERROR", "Target company was not found or is inactive.");
        }

        if (dto.ReportsToRoleID.HasValue)
        {
            var parentError = await ValidateReportsToRoleAsync(null, dto.CompanyID, dto.ReportsToRoleID.Value, ct);
            if (parentError is not null)
                return GenericResult<RoleDetailDto>.Failure(parentError.Value.Code, parentError.Value.Message);
        }

        var permissionIds = dto.PermissionIds?.Distinct().ToList() ?? new List<int>();
        var grantError = await CheckGrantableAsync(permissionIds, ct);
        if (grantError is not null) return grantError;
        if (permissionIds.Count > 0)
        {
            var foundPerms = await _uow.Repository<Permission>().FindAsync(p => permissionIds.Contains(p.PermissionID), ct);
            if (foundPerms.Count != permissionIds.Count)
                return GenericResult<RoleDetailDto>.Failure("VALIDATION_ERROR", "One or more permissionIds were not found.");
        }

        var role = new Role
        {
            CompanyID = dto.CompanyID,
            RoleName = normalizedName,
            Description = dto.Description?.Trim(),
            HierarchyLevel = dto.HierarchyLevel,
            ReportsToRoleID = dto.ReportsToRoleID,
            IsTechnicalOnly = dto.IsTechnicalOnly,
            DataScope = NormalizeScope(dto.DataScope)
        };

        await _uow.ExecuteInTransactionAsync(async () =>
        {
            await _uow.Repository<Role>().AddAsync(role, ct);
            await _uow.SaveChangesAsync(ct);

            foreach (var permId in permissionIds)
            {
                await _uow.Repository<RolePermission>().AddAsync(new RolePermission
                {
                    RoleID = role.RoleID,
                    PermissionID = permId
                }, ct);
            }

            await _uow.SaveChangesAsync(ct);
            return true;
        }, ct);

        var created = await GetRoleByIdAsync(role.RoleID, ct);
        return GenericResult<RoleDetailDto>.Success(created!);
    }

    /// <inheritdoc />
    public async Task<GenericResult<RoleDetailDto>> UpdateRoleAsync(int roleId, UpdateRoleDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.RoleName))
            return GenericResult<RoleDetailDto>.Failure("VALIDATION_ERROR", "RoleName is required.");

        if (dto.HierarchyLevel.HasValue && dto.HierarchyLevel.Value > 5)
            return GenericResult<RoleDetailDto>.Failure("VALIDATION_ERROR", "HierarchyLevel must be between 0 (L0) and 5 (L5).");

        if (!string.IsNullOrWhiteSpace(dto.DataScope) && !AllowedScopes.Contains(dto.DataScope.Trim()))
            return GenericResult<RoleDetailDto>.Failure("VALIDATION_ERROR", "DataScope must be one of: All, Company, Department, Warehouse, Own.");

        var role = await _uow.Repository<Role>().GetByIdAsync(roleId, ct);
        if (role is null || (role.CompanyID.HasValue && role.CompanyID != _currentUser.CompanyId))
            return GenericResult<RoleDetailDto>.Failure("NOT_FOUND", "Role not found.");

        var caller = await GetCallerAsync(ct);
        if (!CanModify(role, caller, _currentUser.CompanyId))
            return GenericResult<RoleDetailDto>.Failure("FORBIDDEN", "You cannot modify this role.");
        var levelError = CheckLevel(dto.HierarchyLevel, dto.IsTechnicalOnly, caller);
        if (levelError is not null) return levelError;

        var normalizedName = dto.RoleName.Trim();
        var duplicate = await _uow.Repository<Role>().AnyAsync(
            r => r.RoleID != roleId && r.CompanyID == role.CompanyID && r.RoleName.ToLower() == normalizedName.ToLower(),
            ct);
        if (duplicate)
            return GenericResult<RoleDetailDto>.Failure("CONFLICT", $"Role '{normalizedName}' already exists.");

        if (dto.ReportsToRoleID.HasValue)
        {
            var parentError = await ValidateReportsToRoleAsync(roleId, role.CompanyID, dto.ReportsToRoleID.Value, ct);
            if (parentError is not null)
                return GenericResult<RoleDetailDto>.Failure(parentError.Value.Code, parentError.Value.Message);
        }

        role.RoleName = normalizedName;
        role.Description = dto.Description?.Trim();
        role.HierarchyLevel = dto.HierarchyLevel;
        role.ReportsToRoleID = dto.ReportsToRoleID;
        role.IsTechnicalOnly = dto.IsTechnicalOnly;
        role.DataScope = NormalizeScope(dto.DataScope);

        await _uow.SaveChangesAsync(ct);

        var updated = await GetRoleByIdAsync(roleId, ct);
        return GenericResult<RoleDetailDto>.Success(updated!);
    }

    /// <inheritdoc />
    public async Task<GenericResult<RoleDetailDto>> ReplaceRolePermissionsAsync(int roleId, ReplaceRolePermissionsDto dto, CancellationToken ct = default)
    {
        if (dto.PermissionIds is null)
            return GenericResult<RoleDetailDto>.Failure("VALIDATION_ERROR", "PermissionIds cannot be null.");

        var role = await _uow.Repository<Role>().FirstOrDefaultAsync(r => r.RoleID == roleId, ct);
        if (role is null || (role.CompanyID.HasValue && role.CompanyID != _currentUser.CompanyId))
            return GenericResult<RoleDetailDto>.Failure("NOT_FOUND", "Role not found.");

        var caller = await GetCallerAsync(ct);
        if (!CanModify(role, caller, _currentUser.CompanyId))
            return GenericResult<RoleDetailDto>.Failure("FORBIDDEN", "You cannot modify this role.");

        var distinctPermIds = dto.PermissionIds.Distinct().ToList();
        var alreadyGranted = (await _uow.Repository<RolePermission>().FindAsync(rp => rp.RoleID == roleId, ct))
            .Select(rp => rp.PermissionID).ToHashSet();
        var grantError = await CheckGrantableAsync(distinctPermIds.Where(id => !alreadyGranted.Contains(id)).ToList(), ct);
        if (grantError is not null) return grantError;
        if (distinctPermIds.Count > 0)
        {
            var foundPerms = await _uow.Repository<Permission>().FindAsync(p => distinctPermIds.Contains(p.PermissionID), ct);
            if (foundPerms.Count != distinctPermIds.Count)
                return GenericResult<RoleDetailDto>.Failure("VALIDATION_ERROR", "One or more permissionIds were not found.");
        }

        var existing = await _uow.Repository<RolePermission>().FindAsync(rp => rp.RoleID == roleId, ct);

        await _uow.ExecuteInTransactionAsync(async () =>
        {
            foreach (var oldPerm in existing)
            {
                var tracked = await _uow.Repository<RolePermission>().GetByKeysAsync(new object[] { oldPerm.RoleID, oldPerm.PermissionID }, ct);
                if (tracked is not null)
                    _uow.Repository<RolePermission>().Remove(tracked);
            }

            foreach (var permId in distinctPermIds)
            {
                await _uow.Repository<RolePermission>().AddAsync(new RolePermission
                {
                    RoleID = roleId,
                    PermissionID = permId
                }, ct);
            }

            await _uow.SaveChangesAsync(ct);
            return true;
        }, ct);

        var updated = await GetRoleByIdAsync(roleId, ct);
        return GenericResult<RoleDetailDto>.Success(updated!);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(CancellationToken ct = default)
    {
        var perms = await _uow.Repository<Permission>().GetAllAsync(ct);
        return perms
            .OrderBy(p => p.PermissionName)
            .Select(p => new PermissionDto(p.PermissionID, p.PermissionName, p.Description))
            .ToList();
    }

    private RoleHierarchyNodeDto BuildRoleNode(
        Role role,
        Dictionary<int, List<Role>> childrenMap,
        HashSet<int> visited)
    {
        if (!visited.Add(role.RoleID))
        {
            return new RoleHierarchyNodeDto(
                role.RoleID, role.RoleName, role.HierarchyLevel, role.DataScope, role.IsTechnicalOnly,
                role.ReportsToRoleID, Array.Empty<RoleHierarchyNodeDto>());
        }

        var children = childrenMap.TryGetValue(role.RoleID, out var list)
            ? list.OrderBy(r => r.HierarchyLevel ?? 99).ThenBy(r => r.RoleID)
                .Select(c => BuildRoleNode(c, childrenMap, visited))
                .ToList()
            : new List<RoleHierarchyNodeDto>();

        return new RoleHierarchyNodeDto(
            role.RoleID, role.RoleName, role.HierarchyLevel, role.DataScope, role.IsTechnicalOnly,
            role.ReportsToRoleID, children);
    }

    private async Task<(string Code, string Message)?> ValidateReportsToRoleAsync(
        int? roleId,
        int? companyId,
        int reportsToRoleId,
        CancellationToken ct)
    {
        if (roleId.HasValue && roleId.Value == reportsToRoleId)
            return ("HIERARCHY_CYCLE", "A role cannot report to itself.");

        var parentRole = await _uow.Repository<Role>().FirstOrDefaultAsync(r => r.RoleID == reportsToRoleId, ct);
        if (parentRole is null)
            return ("VALIDATION_ERROR", "ReportsToRoleID was not found.");

        if (parentRole.CompanyID.HasValue && companyId.HasValue && parentRole.CompanyID.Value != companyId.Value)
            return ("VALIDATION_ERROR", "ReportsToRoleID belongs to a different company.");

        if (!roleId.HasValue)
            return null;

        var allRoles = await _uow.Repository<Role>().FindAsync(
            r => companyId == null || r.CompanyID == null || r.CompanyID == companyId,
            ct);
        var lookup = allRoles.ToDictionary(r => r.RoleID, r => r.ReportsToRoleID);

        var visited = new HashSet<int> { roleId.Value };
        int? cursor = reportsToRoleId;
        while (cursor.HasValue)
        {
            if (!visited.Add(cursor.Value))
                return ("HIERARCHY_CYCLE", "Setting ReportsToRoleID would create a circular role hierarchy.");

            cursor = lookup.TryGetValue(cursor.Value, out var next) ? next : null;
        }

        return null;
    }

    private static RoleDetailDto ToDetailDto(Role r, IReadOnlyList<string> permissions) => new(
        r.RoleID,
        r.CompanyID,
        r.RoleName,
        r.Description,
        r.HierarchyLevel,
        r.ReportsToRoleID,
        r.ReportsToRole?.RoleName,
        r.IsTechnicalOnly,
        r.DataScope,
        permissions);

    private static string? NormalizeScope(string? scope)
    {
        if (string.IsNullOrWhiteSpace(scope))
            return null;

        var match = AllowedScopes.FirstOrDefault(s => s.Equals(scope.Trim(), StringComparison.OrdinalIgnoreCase));
        return match ?? scope.Trim();
    }
}
