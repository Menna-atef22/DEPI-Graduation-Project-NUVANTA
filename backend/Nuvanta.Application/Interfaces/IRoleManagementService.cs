using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

/// <summary>Roles, their place in the hierarchy and their permissions. A user can never grant a role or permission above their own.</summary>
public interface IRoleManagementService
{
    /// <summary>
    /// Lists the roles with their permissions.
    /// </summary>
    /// <returns>The roles.</returns>
    Task<IReadOnlyList<RoleDetailDto>> GetRolesAsync(int? companyId, CancellationToken ct = default);

    /// <summary>
    /// Gets one role.
    /// </summary>
    /// <returns>The role, or <c>null</c>.</returns>
    Task<RoleDetailDto?> GetRoleByIdAsync(int roleId, CancellationToken ct = default);

    /// <summary>
    /// Gets the roles as a tree following who reports to whom.
    /// </summary>
    /// <returns>The tree.</returns>
    Task<IReadOnlyList<RoleHierarchyNodeDto>> GetRoleHierarchyAsync(int? companyId, CancellationToken ct = default);

    /// <summary>
    /// Creates a role below the creator own level.
    /// </summary>
    /// <returns>The role or a failure.</returns>
    Task<GenericResult<RoleDetailDto>> CreateRoleAsync(CreateRoleDto dto, CancellationToken ct = default);

    /// <summary>
    /// Changes a role.
    /// </summary>
    /// <returns>The role or a failure.</returns>
    Task<GenericResult<RoleDetailDto>> UpdateRoleAsync(int roleId, UpdateRoleDto dto, CancellationToken ct = default);

    /// <summary>
    /// Replaces the permissions of a role. Permissions the caller does not hold cannot be granted.
    /// </summary>
    /// <returns>The role or a failure.</returns>
    Task<GenericResult<RoleDetailDto>> ReplaceRolePermissionsAsync(int roleId, ReplaceRolePermissionsDto dto, CancellationToken ct = default);

    /// <summary>
    /// Lists every permission that exists.
    /// </summary>
    /// <returns>The permissions.</returns>
    Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(CancellationToken ct = default);
}
