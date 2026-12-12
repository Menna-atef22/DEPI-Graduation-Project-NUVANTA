using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers;

/// <summary>Roles, the role hierarchy and permissions.</summary>
[ApiController]
[Route("api/v1")]
public class RolesController : ApiControllerBase
{
    private readonly IRoleManagementService _roles;

    /// <summary>Creates the controller with the services it uses.</summary>
    public RolesController(IRoleManagementService roles)
    {
        _roles = roles;
    }

    /// <summary>Lists the roles with their permissions.</summary>
    /// <remarks>Route: <c>GET /api/v1/roles</c>. Requires permission <c>Roles.View</c>.</remarks>
    [HasPermission("Roles.View")]
    [HttpGet("roles")]
    public async Task<ActionResult<IReadOnlyList<RoleDetailDto>>> GetRoles(
        CancellationToken ct = default)
        => Ok(await _roles.GetRolesAsync(CurrentCompanyId, ct));

    /// <summary>Gets the roles as a tree.</summary>
    /// <remarks>Route: <c>GET /api/v1/roles/hierarchy</c>. Requires permission <c>Roles.View</c>.</remarks>
    [HasPermission("Roles.View")]
    [HttpGet("roles/hierarchy")]
    public async Task<ActionResult<IReadOnlyList<RoleHierarchyNodeDto>>> GetRoleHierarchy(
        CancellationToken ct = default)
        => Ok(await _roles.GetRoleHierarchyAsync(CurrentCompanyId, ct));

    /// <summary>Gets one role.</summary>
    /// <remarks>Route: <c>GET /api/v1/roles/{id:int}</c>. Requires permission <c>Roles.View</c>.</remarks>
    [HasPermission("Roles.View")]
    [HttpGet("roles/{id:int}")]
    public async Task<ActionResult<RoleDetailDto>> GetRoleById(int id, CancellationToken ct = default)
    {
        var role = await _roles.GetRoleByIdAsync(id, ct);
        return role is null ? NotFound() : Ok(role);
    }

    /// <summary>Creates a role.</summary>
    /// <remarks>Route: <c>POST /api/v1/roles</c>. Requires permission <c>Roles.Manage</c>.</remarks>
    [HasPermission("Roles.Manage")]
    [HttpPost("roles")]
    public async Task<ActionResult<RoleDetailDto>> CreateRole([FromBody] CreateRoleDto dto, CancellationToken ct = default)
    {
        var result = await _roles.CreateRoleAsync(dto with { CompanyID = CurrentCompanyId }, ct);
        if (!result.IsSuccess)
            return ToError(result.ErrorCode!, result.Error!);

        return CreatedAtAction(nameof(GetRoleById), new { id = result.Value!.RoleID }, result.Value);
    }

    /// <summary>Changes a role.</summary>
    /// <remarks>Route: <c>PUT /api/v1/roles/{id:int}</c>. Requires permission <c>Roles.Manage</c>.</remarks>
    [HasPermission("Roles.Manage")]
    [HttpPut("roles/{id:int}")]
    public async Task<ActionResult<RoleDetailDto>> UpdateRole(int id, [FromBody] UpdateRoleDto dto, CancellationToken ct = default)
        => Respond(await _roles.UpdateRoleAsync(id, dto, ct));

    /// <summary>Replaces the permissions of a role. Permissions the caller does not hold cannot be granted.</summary>
    /// <remarks>Route: <c>PUT /api/v1/roles/{id:int}/permissions</c>. Requires permission <c>Roles.Manage</c>.</remarks>
    [HasPermission("Roles.Manage")]
    [HttpPut("roles/{id:int}/permissions")]
    public async Task<ActionResult<RoleDetailDto>> ReplacePermissions(int id, [FromBody] ReplaceRolePermissionsDto dto, CancellationToken ct = default)
        => Respond(await _roles.ReplaceRolePermissionsAsync(id, dto, ct));

    /// <summary>Lists every permission that exists.</summary>
    /// <remarks>Route: <c>GET /api/v1/permissions</c>. Requires permission <c>Roles.View</c>.</remarks>
    [HasPermission("Roles.View")]
    [HttpGet("permissions")]
    public async Task<ActionResult<IReadOnlyList<PermissionDto>>> GetPermissions(CancellationToken ct = default)
        => Ok(await _roles.GetPermissionsAsync(ct));

}
