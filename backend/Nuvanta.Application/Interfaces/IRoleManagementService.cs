using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

public interface IRoleManagementService
{
    Task<IReadOnlyList<RoleDetailDto>> GetRolesAsync(int? companyId, CancellationToken ct = default);

    Task<RoleDetailDto?> GetRoleByIdAsync(int roleId, CancellationToken ct = default);

    Task<IReadOnlyList<RoleHierarchyNodeDto>> GetRoleHierarchyAsync(int? companyId, CancellationToken ct = default);

    Task<GenericResult<RoleDetailDto>> CreateRoleAsync(CreateRoleDto dto, CancellationToken ct = default);

    Task<GenericResult<RoleDetailDto>> UpdateRoleAsync(int roleId, UpdateRoleDto dto, CancellationToken ct = default);

    Task<GenericResult<RoleDetailDto>> ReplaceRolePermissionsAsync(int roleId, ReplaceRolePermissionsDto dto, CancellationToken ct = default);

    Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(CancellationToken ct = default);
}
