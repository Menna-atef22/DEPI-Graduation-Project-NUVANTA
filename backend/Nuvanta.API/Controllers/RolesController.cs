using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers;

[ApiController]
[Route("api/v1")]
public class RolesController : ControllerBase
{
    private readonly IRoleManagementService _roles;

    public RolesController(IRoleManagementService roles)
    {
        _roles = roles;
    }

    [HasPermission("Roles.View")]
    [HttpGet("roles")]
    public async Task<ActionResult<IReadOnlyList<RoleDetailDto>>> GetRoles(
        [FromQuery] int? companyId = null,
        CancellationToken ct = default)
        => Ok(await _roles.GetRolesAsync(companyId, ct));

    [HasPermission("Roles.View")]
    [HttpGet("roles/hierarchy")]
    public async Task<ActionResult<IReadOnlyList<RoleHierarchyNodeDto>>> GetRoleHierarchy(
        [FromQuery] int? companyId = null,
        CancellationToken ct = default)
        => Ok(await _roles.GetRoleHierarchyAsync(companyId, ct));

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
        var result = await _roles.CreateRoleAsync(dto, ct);
        if (!result.IsSuccess)
            return ToProblem(result.ErrorCode!, result.Error!);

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

    private ActionResult<T> Respond<T>(GenericResult<T> result)
    {
        if (!result.IsSuccess)
            return ToProblem(result.ErrorCode!, result.Error!);

        return Ok(result.Value);
    }

    private ObjectResult ToProblem(string code, string detail)
    {
        var status = code switch
        {
            "NOT_FOUND" => StatusCodes.Status404NotFound,
            "FORBIDDEN" => StatusCodes.Status403Forbidden,
            "CONFLICT" or "HIERARCHY_CYCLE" => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };

        var problem = new ProblemDetails
        {
            Status = status,
            Title = status switch
            {
                403 => "Forbidden",
                404 => "Not Found",
                409 => "Conflict",
                _ => "Bad Request"
            },
            Detail = detail
        };
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return StatusCode(status, problem);
    }
}
