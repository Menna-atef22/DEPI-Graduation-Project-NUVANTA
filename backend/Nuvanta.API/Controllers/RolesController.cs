using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers;

[ApiController]
[Route("api/v1")]
public class RolesController : ApiControllerBase
{
    private readonly IRoleManagementService _roles;

    public RolesController(IRoleManagementService roles)
    {
        _roles = roles;
    }

    [HasPermission("Roles.View")]
    [HttpGet("roles")]
    public async Task<ActionResult<IReadOnlyList<RoleDetailDto>>> GetRoles(
        CancellationToken ct = default)
        => Ok(await _roles.GetRolesAsync(CurrentCompanyId, ct));

    [HasPermission("Roles.View")]
    [HttpGet("roles/hierarchy")]
    public async Task<ActionResult<IReadOnlyList<RoleHierarchyNodeDto>>> GetRoleHierarchy(
        CancellationToken ct = default)
        => Ok(await _roles.GetRoleHierarchyAsync(CurrentCompanyId, ct));

    [HasPermission("Roles.View")]
    [HttpGet("roles/{id:int}")]
    public async Task<ActionResult<RoleDetailDto>> GetRoleById(int id, CancellationToken ct = default)
    {
        var role = await _roles.GetRoleByIdAsync(id, ct);
        return role is null ? NotFound() : Ok(role);
    }

    [HasPermission("Roles.Manage")]
    [HttpPost("roles")]
    public async Task<ActionResult<RoleDetailDto>> CreateRole([FromBody] CreateRoleDto dto, CancellationToken ct = default)
    {
        var result = await _roles.CreateRoleAsync(dto with { CompanyID = CurrentCompanyId }, ct);
        if (!result.IsSuccess)
            return ToError(result.ErrorCode!, result.Error!);

        return CreatedAtAction(nameof(GetRoleById), new { id = result.Value!.RoleID }, result.Value);
    }

    [HasPermission("Roles.Manage")]
    [HttpPut("roles/{id:int}")]
    public async Task<ActionResult<RoleDetailDto>> UpdateRole(int id, [FromBody] UpdateRoleDto dto, CancellationToken ct = default)
        => Respond(await _roles.UpdateRoleAsync(id, dto, ct));

    [HasPermission("Roles.Manage")]
    [HttpPut("roles/{id:int}/permissions")]
    public async Task<ActionResult<RoleDetailDto>> ReplacePermissions(int id, [FromBody] ReplaceRolePermissionsDto dto, CancellationToken ct = default)
        => Respond(await _roles.ReplaceRolePermissionsAsync(id, dto, ct));

    [HasPermission("Roles.View")]
    [HttpGet("permissions")]
    public async Task<ActionResult<IReadOnlyList<PermissionDto>>> GetPermissions(CancellationToken ct = default)
        => Ok(await _roles.GetPermissionsAsync(ct));

}
