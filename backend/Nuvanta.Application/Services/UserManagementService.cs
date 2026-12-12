using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Services;

/// <summary>Users, roles and reporting lines.</summary>
public sealed class UserManagementService : IUserManagementService
{
    private readonly IUnitOfWork _uow;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly ICurrentUserService _currentUser;
    private readonly Nuvanta.Application.Common.Security.IDataScopeService _scope;

    /// <summary>Creates the service with the dependencies it needs.</summary>
    public UserManagementService(
        IUnitOfWork uow,
        IPasswordHasher<User> passwordHasher,
        ICurrentUserService currentUser,
        Nuvanta.Application.Common.Security.IDataScopeService scope)
    {
        _uow = uow;
        _passwordHasher = passwordHasher;
        _currentUser = currentUser;
        _scope = scope;
    }

    /// <inheritdoc />
    public async Task<PagedResult<UserListItemDto>> GetPagedAsync(
        int companyId,
        int? departmentId,
        int? roleId,
        bool? isActive,
        string? search,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var users = await _uow.Repository<User>().FindAsync(
            u => u.CompanyID == companyId
                 && (departmentId == null || u.DepartmentID == departmentId)
                 && (isActive == null || u.IsActive == isActive),
            ct,
            u => u.Department,
            u => u.ManagerUser);

        // data scope: Own sees only themselves, Department the users of their department(s), Company / All everyone
        var scope = await _scope.GetAsync(ct);
        users = users.Where(u => scope.Allows(u.UserID, u.DepartmentID)).ToList();

        var userIds = users.Select(u => u.UserID).ToList();
        var userRoles = userIds.Count == 0
            ? Array.Empty<UserRole>()
            : await _uow.Repository<UserRole>().FindAsync(ur => userIds.Contains(ur.UserID), ct, ur => ur.Role);

        var rolesByUser = userRoles
            .Where(ur => ur.Role is not null)
            .GroupBy(ur => ur.UserID)
            .ToDictionary(g => g.Key, g => g.Select(ur => ToRoleSummary(ur.Role)).OrderBy(r => r.HierarchyLevel ?? 99).ToList());

        IEnumerable<User> filtered = users;

        if (roleId.HasValue)
        {
            var matchingUserIds = userRoles
                .Where(ur => ur.RoleID == roleId.Value)
                .Select(ur => ur.UserID)
                .ToHashSet();
            filtered = filtered.Where(u => matchingUserIds.Contains(u.UserID));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            filtered = filtered.Where(u =>
                u.FirstName.ToLowerInvariant().Contains(term) ||
                u.LastName.ToLowerInvariant().Contains(term) ||
                u.Email.ToLowerInvariant().Contains(term));
        }

        var ordered = filtered.OrderBy(u => u.UserID).ToList();
        var pageItems = ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => ToListItem(u, rolesByUser.GetValueOrDefault(u.UserID) ?? new List<RoleSummaryDto>()))
            .ToList();

        return new PagedResult<UserListItemDto>(page, pageSize, ordered.Count, pageItems);
    }

    /// <summary>Reading a user: company isolation plus the caller's data scope (outside it looks like a missing user).</summary>
    public async Task<UserDetailDto?> GetByIdAsync(int userId, CancellationToken ct = default)
    {
        var detail = await LoadDetailAsync(userId, ct);
        if (detail is null) return null;
        var scope = await _scope.GetAsync(ct);
        return scope.Allows(userId, detail.DepartmentID) ? detail : null;
    }

    // company isolation only: used to answer an administrator's own change, which was already authorised
    private async Task<UserDetailDto?> LoadDetailAsync(int userId, CancellationToken ct)
    {
        var user = await _uow.Repository<User>().FirstOrDefaultAsync(
            u => u.UserID == userId,
            ct,
            u => u.Department,
            u => u.ManagerUser);

        if (user is null)
            return null;
        if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, user.CompanyID)) return null;

        return await BuildUserDetailAsync(user, ct);
    }

    /// <inheritdoc />
    public async Task<GenericResult<UserDetailDto>> CreateAsync(CreateUserDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.FirstName) ||
            string.IsNullOrWhiteSpace(dto.LastName) ||
            string.IsNullOrWhiteSpace(dto.Email) ||
            string.IsNullOrWhiteSpace(dto.Password))
        {
            return GenericResult<UserDetailDto>.Failure("VALIDATION_ERROR", "FirstName, LastName, Email, and Password are required.");
        }

        var normalizedEmail = dto.Email.Trim().ToLowerInvariant();
        if (!IsValidEmail(normalizedEmail))
            return GenericResult<UserDetailDto>.Failure("VALIDATION_ERROR", "Please provide a valid email address.");

        if (!IsStrongPassword(dto.Password))
            return GenericResult<UserDetailDto>.Failure("WEAK_PASSWORD", "Password must be at least 8 characters and include uppercase, lowercase, digit, and special character.");

        if (dto.RoleIds is null || dto.RoleIds.Count == 0)
            return GenericResult<UserDetailDto>.Failure("VALIDATION_ERROR", "At least one roleId is required.");

        if (!await _uow.Repository<Company>().AnyAsync(c => c.CompanyID == dto.CompanyID && c.IsActive, ct))
            return GenericResult<UserDetailDto>.Failure("VALIDATION_ERROR", "Target company was not found or is inactive.");

        if (await _uow.Repository<User>().AnyAsync(u => u.Email.ToLower() == normalizedEmail, ct))
            return GenericResult<UserDetailDto>.Failure("EMAIL_IN_USE", "An account with this email already exists.");

        var scopeError = await ValidateOrgLinksAsync(dto.CompanyID, dto.BranchID, dto.DepartmentID, ct);
        if (scopeError is not null)
            return GenericResult<UserDetailDto>.Failure("VALIDATION_ERROR", scopeError);

        if (dto.ManagerUserID.HasValue)
        {
            var mgrError = await ValidateManagerAsync(null, dto.CompanyID, dto.ManagerUserID.Value, ct);
            if (mgrError is not null)
                return GenericResult<UserDetailDto>.Failure(mgrError.Value.Code, mgrError.Value.Message);
        }

        var roleValidation = await ValidateAssignableRolesAsync(dto.CompanyID, dto.RoleIds, ct);
        if (!roleValidation.IsSuccess)
            return GenericResult<UserDetailDto>.Failure(roleValidation.ErrorCode!, roleValidation.Error!);

        var now = DateTime.UtcNow;
        var user = new User
        {
            CompanyID = dto.CompanyID,
            BranchID = dto.BranchID,
            DepartmentID = dto.DepartmentID,
            ManagerUserID = dto.ManagerUserID,
            FirstName = dto.FirstName.Trim(),
            LastName = dto.LastName.Trim(),
            Email = normalizedEmail,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, dto.Password);

        await _uow.ExecuteInTransactionAsync(async () =>
        {
            await _uow.Repository<User>().AddAsync(user, ct);
            await _uow.SaveChangesAsync(ct);

            foreach (var roleId in dto.RoleIds.Distinct())
            {
                await _uow.Repository<UserRole>().AddAsync(new UserRole
                {
                    UserID = user.UserID,
                    RoleID = roleId,
                    AssignedAt = now
                }, ct);
            }

            await _uow.SaveChangesAsync(ct);
            return true;
        }, ct);

        var created = await LoadDetailAsync(user.UserID, ct);
        return GenericResult<UserDetailDto>.Success(created!);
    }

    /// <inheritdoc />
    public async Task<GenericResult<UserDetailDto>> UpdateAsync(int userId, UpdateUserDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.FirstName) ||
            string.IsNullOrWhiteSpace(dto.LastName) ||
            string.IsNullOrWhiteSpace(dto.Email))
        {
            return GenericResult<UserDetailDto>.Failure("VALIDATION_ERROR", "FirstName, LastName, and Email are required.");
        }

        var normalizedEmail = dto.Email.Trim().ToLowerInvariant();
        if (!IsValidEmail(normalizedEmail))
            return GenericResult<UserDetailDto>.Failure("VALIDATION_ERROR", "Please provide a valid email address.");

        var user = await _uow.Repository<User>().GetByIdAsync(userId, ct);
        if (user is null)
            return GenericResult<UserDetailDto>.Failure("NOT_FOUND", "User not found.");
        if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, user.CompanyID)) return GenericResult<UserDetailDto>.Failure("NOT_FOUND", "User not found.");
        var allowed = await EnsureCanManageAsync(user, ct);
        if (!allowed.IsSuccess) return GenericResult<UserDetailDto>.Failure(allowed.ErrorCode!, allowed.Error!);

        if (await _uow.Repository<User>().AnyAsync(u => u.UserID != userId && u.Email.ToLower() == normalizedEmail, ct))
            return GenericResult<UserDetailDto>.Failure("EMAIL_IN_USE", "An account with this email already exists.");

        var scopeError = await ValidateOrgLinksAsync(user.CompanyID, dto.BranchID, dto.DepartmentID, ct);
        if (scopeError is not null)
            return GenericResult<UserDetailDto>.Failure("VALIDATION_ERROR", scopeError);

        if (dto.ManagerUserID.HasValue)
        {
            var mgrError = await ValidateManagerAsync(userId, user.CompanyID, dto.ManagerUserID.Value, ct);
            if (mgrError is not null)
                return GenericResult<UserDetailDto>.Failure(mgrError.Value.Code, mgrError.Value.Message);
        }

        user.BranchID = dto.BranchID;
        user.DepartmentID = dto.DepartmentID;
        user.ManagerUserID = dto.ManagerUserID;
        user.FirstName = dto.FirstName.Trim();
        user.LastName = dto.LastName.Trim();
        user.Email = normalizedEmail;
        user.UpdatedAt = DateTime.UtcNow;

        await _uow.SaveChangesAsync(ct);

        var updated = await LoadDetailAsync(userId, ct);
        return GenericResult<UserDetailDto>.Success(updated!);
    }

    /// <inheritdoc />
    public async Task<GenericResult<UserDetailDto>> SetActiveAsync(int userId, bool isActive, CancellationToken ct = default)
    {
        var user = await _uow.Repository<User>().GetByIdAsync(userId, ct);
        if (user is null)
            return GenericResult<UserDetailDto>.Failure("NOT_FOUND", "User not found.");
        if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, user.CompanyID)) return GenericResult<UserDetailDto>.Failure("NOT_FOUND", "User not found.");

        if (!isActive && _currentUser.UserId == userId)
            return GenericResult<UserDetailDto>.Failure("VALIDATION_ERROR", "You cannot deactivate your own account.");
        var allowed = await EnsureCanManageAsync(user, ct);
        if (!allowed.IsSuccess) return GenericResult<UserDetailDto>.Failure(allowed.ErrorCode!, allowed.Error!);

        user.IsActive = isActive;
        if (isActive) { user.FailedLoginCount = 0; user.LockoutEndUtc = null; }   // reactivating also unlocks
        user.UpdatedAt = DateTime.UtcNow;
        await _uow.SaveChangesAsync(ct);

        var updated = await LoadDetailAsync(userId, ct);
        return GenericResult<UserDetailDto>.Success(updated!);
    }

    /// <inheritdoc />
    public async Task<GenericResult<UserDetailDto>> ReplaceRolesAsync(int userId, ReplaceUserRolesDto dto, CancellationToken ct = default)
    {
        if (dto.RoleIds is null || dto.RoleIds.Count == 0)
            return GenericResult<UserDetailDto>.Failure("VALIDATION_ERROR", "At least one roleId is required.");

        var user = await _uow.Repository<User>().FirstOrDefaultAsync(u => u.UserID == userId, ct);
        if (user is null)
            return GenericResult<UserDetailDto>.Failure("NOT_FOUND", "User not found.");
        if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, user.CompanyID)) return GenericResult<UserDetailDto>.Failure("NOT_FOUND", "User not found.");

        if (_currentUser.UserId == userId)
            return GenericResult<UserDetailDto>.Failure("FORBIDDEN", "You cannot change your own roles.");
        var allowed = await EnsureCanManageAsync(user, ct);
        if (!allowed.IsSuccess) return GenericResult<UserDetailDto>.Failure(allowed.ErrorCode!, allowed.Error!);

        var roleValidation = await ValidateAssignableRolesAsync(user.CompanyID, dto.RoleIds, ct);
        if (!roleValidation.IsSuccess)
            return GenericResult<UserDetailDto>.Failure(roleValidation.ErrorCode!, roleValidation.Error!);

        var existingRoles = await _uow.Repository<UserRole>().FindAsync(ur => ur.UserID == userId, ct);
        var now = DateTime.UtcNow;

        await _uow.ExecuteInTransactionAsync(async () =>
        {
            foreach (var oldRole in existingRoles)
            {
                var tracked = await _uow.Repository<UserRole>().GetByKeysAsync(new object[] { oldRole.UserID, oldRole.RoleID }, ct);
                if (tracked is not null)
                    _uow.Repository<UserRole>().Remove(tracked);
            }

            foreach (var roleId in dto.RoleIds.Distinct())
            {
                await _uow.Repository<UserRole>().AddAsync(new UserRole
                {
                    UserID = userId,
                    RoleID = roleId,
                    AssignedAt = now
                }, ct);
            }

            await _uow.SaveChangesAsync(ct);
            return true;
        }, ct);

        var updated = await LoadDetailAsync(userId, ct);
        return GenericResult<UserDetailDto>.Success(updated!);
    }

    /// <inheritdoc />
    public async Task<GenericResult<UserDetailDto>> AssignManagerAsync(int userId, AssignManagerDto dto, CancellationToken ct = default)
    {
        var user = await _uow.Repository<User>().GetByIdAsync(userId, ct);
        if (user is null)
            return GenericResult<UserDetailDto>.Failure("NOT_FOUND", "User not found.");
        if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, user.CompanyID)) return GenericResult<UserDetailDto>.Failure("NOT_FOUND", "User not found.");

        var allowed = await EnsureCanManageAsync(user, ct);
        if (!allowed.IsSuccess) return GenericResult<UserDetailDto>.Failure(allowed.ErrorCode!, allowed.Error!);

        if (dto.ManagerUserID.HasValue)
        {
            var mgrError = await ValidateManagerAsync(userId, user.CompanyID, dto.ManagerUserID.Value, ct);
            if (mgrError is not null)
                return GenericResult<UserDetailDto>.Failure(mgrError.Value.Code, mgrError.Value.Message);
        }

        user.ManagerUserID = dto.ManagerUserID;
        user.UpdatedAt = DateTime.UtcNow;
        await _uow.SaveChangesAsync(ct);

        var updated = await LoadDetailAsync(userId, ct);
        return GenericResult<UserDetailDto>.Success(updated!);
    }

    /// <inheritdoc />
    public async Task<GenericResult<IReadOnlyList<UserListItemDto>>> GetSubordinatesAsync(
        int userId,
        bool includeIndirect = false,
        CancellationToken ct = default)
    {
        var target = await _uow.Repository<User>().FirstOrDefaultAsync(u => u.UserID == userId, ct);
        if (target is null)
            return GenericResult<IReadOnlyList<UserListItemDto>>.Failure("NOT_FOUND", "User not found.");
        if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, target.CompanyID)) return GenericResult<IReadOnlyList<UserListItemDto>>.Failure("NOT_FOUND", "User not found.");

        var companyUsers = await _uow.Repository<User>().FindAsync(
            u => u.CompanyID == target.CompanyID,
            ct,
            u => u.Department,
            u => u.ManagerUser);

        List<User> matched;
        if (!includeIndirect)
        {
            matched = companyUsers.Where(u => u.ManagerUserID == userId).ToList();
        }
        else
        {
            var byManager = companyUsers
                .Where(u => u.ManagerUserID.HasValue)
                .GroupBy(u => u.ManagerUserID!.Value)
                .ToDictionary(g => g.Key, g => g.ToList());

            matched = new List<User>();
            var visited = new HashSet<int> { userId };
            var queue = new Queue<int>();
            queue.Enqueue(userId);

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                if (!byManager.TryGetValue(current, out var children))
                    continue;

                foreach (var child in children)
                {
                    if (visited.Add(child.UserID))
                    {
                        matched.Add(child);
                        queue.Enqueue(child.UserID);
                    }
                }
            }
        }

        var matchedIds = matched.Select(u => u.UserID).ToList();
        var userRoles = matchedIds.Count == 0
            ? Array.Empty<UserRole>()
            : await _uow.Repository<UserRole>().FindAsync(ur => matchedIds.Contains(ur.UserID), ct, ur => ur.Role);

        var rolesByUser = userRoles
            .Where(ur => ur.Role is not null)
            .GroupBy(ur => ur.UserID)
            .ToDictionary(g => g.Key, g => g.Select(ur => ToRoleSummary(ur.Role)).OrderBy(r => r.HierarchyLevel ?? 99).ToList());

        var result = matched
            .OrderBy(u => u.UserID)
            .Select(u => ToListItem(u, rolesByUser.GetValueOrDefault(u.UserID) ?? new List<RoleSummaryDto>()))
            .ToList();

        return GenericResult<IReadOnlyList<UserListItemDto>>.Success(result);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OrgHierarchyNodeDto>> GetOrgHierarchyAsync(int companyId, CancellationToken ct = default)
    {
        var users = await _uow.Repository<User>().FindAsync(
            u => u.CompanyID == companyId,
            ct,
            u => u.Department);

        var userIds = users.Select(u => u.UserID).ToHashSet();
        var userRoles = userIds.Count == 0
            ? Array.Empty<UserRole>()
            : await _uow.Repository<UserRole>().FindAsync(ur => userIds.Contains(ur.UserID), ct, ur => ur.Role);

        var rolesByUser = userRoles
            .Where(ur => ur.Role is not null)
            .GroupBy(ur => ur.UserID)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<RoleSummaryDto>)g.Select(ur => ToRoleSummary(ur.Role)).OrderBy(r => r.HierarchyLevel ?? 99).ToList());

        var childrenMap = users
            .Where(u => u.ManagerUserID.HasValue && userIds.Contains(u.ManagerUserID.Value))
            .GroupBy(u => u.ManagerUserID!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        var roots = users
            .Where(u => !u.ManagerUserID.HasValue || !userIds.Contains(u.ManagerUserID.Value))
            .OrderBy(u => MinLevel(rolesByUser.GetValueOrDefault(u.UserID)))
            .ThenBy(u => u.UserID)
            .ToList();

        var visited = new HashSet<int>();
        return roots.Select(r => BuildOrgNode(r, childrenMap, rolesByUser, visited)).ToList();
    }

    private OrgHierarchyNodeDto BuildOrgNode(
        User user,
        Dictionary<int, List<User>> childrenMap,
        Dictionary<int, IReadOnlyList<RoleSummaryDto>> rolesByUser,
        HashSet<int> visited)
    {
        if (!visited.Add(user.UserID))
        {
            return new OrgHierarchyNodeDto(
                user.UserID,
                $"{user.FirstName} {user.LastName}".Trim(),
                user.Email,
                user.DepartmentID,
                user.Department?.DepartmentName,
                user.ManagerUserID,
                user.IsActive,
                rolesByUser.GetValueOrDefault(user.UserID) ?? Array.Empty<RoleSummaryDto>(),
                Array.Empty<OrgHierarchyNodeDto>());
        }

        var directReports = childrenMap.TryGetValue(user.UserID, out var children)
            ? children
                .OrderBy(c => MinLevel(rolesByUser.GetValueOrDefault(c.UserID)))
                .ThenBy(c => c.UserID)
                .Select(c => BuildOrgNode(c, childrenMap, rolesByUser, visited))
                .ToList()
            : new List<OrgHierarchyNodeDto>();

        return new OrgHierarchyNodeDto(
            user.UserID,
            $"{user.FirstName} {user.LastName}".Trim(),
            user.Email,
            user.DepartmentID,
            user.Department?.DepartmentName,
            user.ManagerUserID,
            user.IsActive,
            rolesByUser.GetValueOrDefault(user.UserID) ?? Array.Empty<RoleSummaryDto>(),
            directReports);
    }

    private async Task<UserDetailDto> BuildUserDetailAsync(User user, CancellationToken ct)
    {
        var userRoles = await _uow.Repository<UserRole>().FindAsync(ur => ur.UserID == user.UserID, ct, ur => ur.Role);
        var roleEntities = userRoles
            .Where(ur => ur.Role is not null)
            .Select(ur => ur.Role)
            .OrderBy(r => r.HierarchyLevel ?? 99)
            .ToList();

        var roleSummaries = roleEntities.Select(ToRoleSummary).ToList();
        var roleIds = roleEntities.Select(r => r.RoleID).Distinct().ToList();

        var permissions = roleIds.Count == 0
            ? new List<string>()
            : (await _uow.Repository<RolePermission>().FindAsync(rp => roleIds.Contains(rp.RoleID), ct, rp => rp.Permission))
                .Where(rp => rp.Permission is not null)
                .Select(rp => rp.Permission.PermissionName)
                .Distinct()
                .OrderBy(p => p)
                .ToList();

        return new UserDetailDto(
            user.UserID,
            user.CompanyID,
            user.BranchID,
            user.DepartmentID,
            user.Department?.DepartmentName,
            user.ManagerUserID,
            user.ManagerUser is null ? null : $"{user.ManagerUser.FirstName} {user.ManagerUser.LastName}".Trim(),
            user.FirstName,
            user.LastName,
            user.Email,
            user.IsActive,
            user.CreatedAt,
            user.UpdatedAt,
            user.LastLoginAt,
            roleSummaries,
            permissions);
    }

    private async Task<string?> ValidateOrgLinksAsync(int companyId, int? branchId, int? departmentId, CancellationToken ct)
    {
        if (branchId.HasValue &&
            !await _uow.Repository<Branch>().AnyAsync(b => b.BranchID == branchId.Value && b.CompanyID == companyId, ct))
        {
            return "Branch does not belong to the selected company.";
        }

        if (departmentId.HasValue &&
            !await _uow.Repository<Department>().AnyAsync(d => d.DepartmentID == departmentId.Value && d.CompanyID == companyId, ct))
        {
            return "Department does not belong to the selected company.";
        }

        return null;
    }

    private async Task<(string Code, string Message)?> ValidateManagerAsync(
        int? userId,
        int companyId,
        int managerUserId,
        CancellationToken ct)
    {
        if (userId.HasValue && userId.Value == managerUserId)
            return ("SELF_MANAGER", "A user cannot report to themselves.");

        var manager = await _uow.Repository<User>().FirstOrDefaultAsync(u => u.UserID == managerUserId, ct);
        if (manager is null || manager.CompanyID != companyId || !manager.IsActive)
            return ("INVALID_MANAGER", "Manager must be an active user in the same company.");

        if (!userId.HasValue)
            return null;

        // Walk upward from the proposed manager to ensure userId is not an ancestor (prevent cycle)
        var companyUsers = await _uow.Repository<User>().FindAsync(u => u.CompanyID == companyId, ct);
        var managerLookup = companyUsers.ToDictionary(u => u.UserID, u => u.ManagerUserID);

        var visited = new HashSet<int> { userId.Value };
        int? cursor = managerUserId;
        while (cursor.HasValue)
        {
            if (!visited.Add(cursor.Value))
                return ("HIERARCHY_CYCLE", "Assigning this manager would create a circular reporting chain.");

            cursor = managerLookup.TryGetValue(cursor.Value, out var nextManager) ? nextManager : null;
        }

        return null;
    }

    private async Task<Result> ValidateAssignableRolesAsync(
        int companyId,
        IReadOnlyList<int> roleIds,
        CancellationToken ct)
    {
        var distinctIds = roleIds.Distinct().ToList();
        var roles = await _uow.Repository<Role>().FindAsync(r => distinctIds.Contains(r.RoleID), ct);

        if (roles.Count != distinctIds.Count)
            return new Result(false, "One or more specified roles were not found.", "VALIDATION_ERROR");

        if (roles.Any(r => r.CompanyID.HasValue && r.CompanyID.Value != companyId))
            return new Result(false, "Cannot assign a role belonging to another company.", "FORBIDDEN");

        // Privilege escalation guard when an authenticated caller performs role assignment
        if (_currentUser.IsAuthenticated)
        {
            var callerRoles = await _uow.Repository<Role>().FindAsync(
                r => _currentUser.Roles.Contains(r.RoleName) && (r.CompanyID == null || r.CompanyID == companyId),
                ct);

            var callerIsAdmin = callerRoles.Any(r => r.HierarchyLevel == 0 || r.IsTechnicalOnly);
            if (!callerIsAdmin)
            {
                var callerBestLevel = callerRoles.Min(r => r.HierarchyLevel) ?? byte.MaxValue;
                if (roles.Any(r => r.IsTechnicalOnly || (r.HierarchyLevel ?? byte.MaxValue) < callerBestLevel))
                {
                    return new Result(false, "Cannot assign a role with higher privileges than your own.", "FORBIDDEN");
                }
            }
        }

        return new Result(true, null, null);
    }

    /// <summary>
    /// Nobody changes (edits, deactivates, re-roles, re-points the manager of) a user who outranks them: a lower hierarchy
    /// number is a higher rank. Peers are allowed. Technical administrators (level 0) manage everyone; they still cannot
    /// change their own roles (checked by the caller).
    /// </summary>
    private async Task<Result> EnsureCanManageAsync(User target, CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated) return new Result(true, null, null);   // internal use (seeding, tests): there is no caller to outrank

        var companyId = target.CompanyID;
        var callerRoles = await _uow.Repository<Role>().FindAsync(
            r => _currentUser.Roles.Contains(r.RoleName) && (r.CompanyID == null || r.CompanyID == companyId), ct);
        if (callerRoles.Any(r => r.HierarchyLevel == 0 || r.IsTechnicalOnly)) return new Result(true, null, null);
        var callerLevel = callerRoles.Min(r => r.HierarchyLevel) ?? byte.MaxValue;

        var targetRoleIds = (await _uow.Repository<UserRole>().FindAsync(ur => ur.UserID == target.UserID, ct)).Select(ur => ur.RoleID).ToList();
        if (targetRoleIds.Count == 0) return new Result(true, null, null);
        var targetRoles = await _uow.Repository<Role>().FindAsync(r => targetRoleIds.Contains(r.RoleID), ct);
        var targetLevel = targetRoles.Any(r => r.IsTechnicalOnly) ? (byte)0 : (targetRoles.Min(r => r.HierarchyLevel) ?? byte.MaxValue);

        return targetLevel < callerLevel
            ? new Result(false, "You cannot change a user who ranks above you.", "FORBIDDEN")
            : new Result(true, null, null);
    }

    private static RoleSummaryDto ToRoleSummary(Role r) => new(
        r.RoleID,
        r.RoleName,
        r.HierarchyLevel,
        r.DataScope,
        r.IsTechnicalOnly);

    private static UserListItemDto ToListItem(User u, IReadOnlyList<RoleSummaryDto> roles) => new(
        u.UserID,
        u.CompanyID,
        u.BranchID,
        u.DepartmentID,
        u.Department?.DepartmentName,
        u.ManagerUserID,
        u.ManagerUser is null ? null : $"{u.ManagerUser.FirstName} {u.ManagerUser.LastName}".Trim(),
        u.FirstName,
        u.LastName,
        u.Email,
        u.IsActive,
        u.LastLoginAt,
        roles);

    private static byte MinLevel(IReadOnlyList<RoleSummaryDto>? roles)
        => roles is null || roles.Count == 0 ? (byte)99 : roles.Min(r => r.HierarchyLevel ?? (byte)99);

    private static bool IsValidEmail(string email)
        => Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant);

    private static bool IsStrongPassword(string password)
        => password.Length >= 8 &&
           password.Any(char.IsUpper) &&
           password.Any(char.IsLower) &&
           password.Any(char.IsDigit) &&
           password.Any(ch => !char.IsLetterOrDigit(ch));
}
