using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

/// <summary>Users, their roles and their manager. Role changes and manager changes follow the no-escalation rule.</summary>
public interface IUserManagementService
{
    /// <summary>
    /// Lists users with search and filters, limited to the data scope of the caller.
    /// </summary>
    /// <returns>One page.</returns>
    Task<PagedResult<UserListItemDto>> GetPagedAsync(
        int companyId,
        int? departmentId,
        int? roleId,
        bool? isActive,
        string? search,
        int page,
        int pageSize,
        CancellationToken ct = default);

    /// <summary>
    /// Gets one user.
    /// </summary>
    /// <returns>The user, or <c>null</c> if not visible.</returns>
    Task<UserDetailDto?> GetByIdAsync(int userId, CancellationToken ct = default);

    /// <summary>
    /// Creates a user with roles.
    /// </summary>
    /// <returns>The user or a failure.</returns>
    Task<GenericResult<UserDetailDto>> CreateAsync(CreateUserDto dto, CancellationToken ct = default);

    /// <summary>
    /// Changes the details of a user.
    /// </summary>
    /// <returns>The user or a failure.</returns>
    Task<GenericResult<UserDetailDto>> UpdateAsync(int userId, UpdateUserDto dto, CancellationToken ct = default);

    /// <summary>
    /// Activates or deactivates a user.
    /// </summary>
    /// <returns>The user or a failure.</returns>
    Task<GenericResult<UserDetailDto>> SetActiveAsync(int userId, bool isActive, CancellationToken ct = default);

    /// <summary>
    /// Replaces the roles of a user.
    /// </summary>
    /// <returns>The user or a failure.</returns>
    Task<GenericResult<UserDetailDto>> ReplaceRolesAsync(int userId, ReplaceUserRolesDto dto, CancellationToken ct = default);

    /// <summary>
    /// Sets the manager a user reports to. Cycles are rejected.
    /// </summary>
    /// <returns>The user or a failure.</returns>
    Task<GenericResult<UserDetailDto>> AssignManagerAsync(int userId, AssignManagerDto dto, CancellationToken ct = default);

    /// <summary>
    /// Lists the people below a user in the reporting chain.
    /// </summary>
    /// <returns>The subordinates or a failure.</returns>
    Task<GenericResult<IReadOnlyList<UserListItemDto>>> GetSubordinatesAsync(
        int userId,
        bool includeIndirect = false,
        CancellationToken ct = default);

    /// <summary>
    /// Gets the reporting tree of the company.
    /// </summary>
    /// <returns>The tree.</returns>
    Task<IReadOnlyList<OrgHierarchyNodeDto>> GetOrgHierarchyAsync(int companyId, CancellationToken ct = default);
}
