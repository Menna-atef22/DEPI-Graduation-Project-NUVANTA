using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

public interface IUserManagementService
{
    Task<PagedResult<UserListItemDto>> GetPagedAsync(
        int companyId,
        int? departmentId,
        int? roleId,
        bool? isActive,
        string? search,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<UserDetailDto?> GetByIdAsync(int userId, CancellationToken ct = default);

    Task<GenericResult<UserDetailDto>> CreateAsync(CreateUserDto dto, CancellationToken ct = default);

    Task<GenericResult<UserDetailDto>> UpdateAsync(int userId, UpdateUserDto dto, CancellationToken ct = default);

    Task<GenericResult<UserDetailDto>> SetActiveAsync(int userId, bool isActive, CancellationToken ct = default);

    Task<GenericResult<UserDetailDto>> ReplaceRolesAsync(int userId, ReplaceUserRolesDto dto, CancellationToken ct = default);

    Task<GenericResult<UserDetailDto>> AssignManagerAsync(int userId, AssignManagerDto dto, CancellationToken ct = default);

    Task<GenericResult<IReadOnlyList<UserListItemDto>>> GetSubordinatesAsync(
        int userId,
        bool includeIndirect = false,
        CancellationToken ct = default);

    Task<IReadOnlyList<OrgHierarchyNodeDto>> GetOrgHierarchyAsync(int companyId, CancellationToken ct = default);
}
