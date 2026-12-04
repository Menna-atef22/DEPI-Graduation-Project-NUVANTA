using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers;

[ApiController]
[Route("api/v1/users")]
public class UsersController : ControllerBase
{
    private readonly IUserManagementService _users;

    public UsersController(IUserManagementService users)
    {
        _users = users;
    }

    [HasPermission("Users.View")]
    [HttpGet]
    public async Task<ActionResult<PagedResult<UserListItemDto>>> GetAll(
        [FromQuery] int companyId = 1,
        [FromQuery] int? departmentId = null,
        [FromQuery] int? roleId = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");

        return Ok(await _users.GetPagedAsync(companyId, departmentId, roleId, isActive, search, page, pageSize, ct));
    }

    [HasPermission("Users.View")]
    [HttpGet("hierarchy")]
    public async Task<ActionResult<IReadOnlyList<OrgHierarchyNodeDto>>> GetHierarchy(
        [FromQuery] int companyId = 1,
        CancellationToken ct = default)
        => Ok(await _users.GetOrgHierarchyAsync(companyId, ct));

    [HasPermission("Users.View")]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<UserDetailDto>> GetById(int id, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(id, ct);
        return user is null ? NotFound() : Ok(user);
    }

    [HasPermission("Users.View")]
    [HttpGet("{id:int}/subordinates")]
    public async Task<ActionResult<IReadOnlyList<UserListItemDto>>> GetSubordinates(
        int id,
        [FromQuery] bool includeIndirect = false,
        CancellationToken ct = default)
        => Respond(await _users.GetSubordinatesAsync(id, includeIndirect, ct));

    [HasPermission("Users.Manage")]
    [HttpPost]
    public async Task<ActionResult<UserDetailDto>> Create([FromBody] CreateUserDto dto, CancellationToken ct = default)
    {
        var result = await _users.CreateAsync(dto, ct);
        if (!result.IsSuccess)
            return ToProblem(result.ErrorCode!, result.Error!);

        return CreatedAtAction(nameof(GetById), new { id = result.Value!.UserID }, result.Value);
    }

    [HasPermission("Users.Manage")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<UserDetailDto>> Update(int id, [FromBody] UpdateUserDto dto, CancellationToken ct = default)
        => Respond(await _users.UpdateAsync(id, dto, ct));

    [HasPermission("Users.Manage")]
    [HttpPost("{id:int}/activate")]
    public async Task<ActionResult<UserDetailDto>> Activate(int id, CancellationToken ct = default)
        => Respond(await _users.SetActiveAsync(id, true, ct));

    [HasPermission("Users.Manage")]
    [HttpPost("{id:int}/deactivate")]
    public async Task<ActionResult<UserDetailDto>> Deactivate(int id, CancellationToken ct = default)
        => Respond(await _users.SetActiveAsync(id, false, ct));

    [HasPermission("Users.Manage")]
    [HttpPut("{id:int}/roles")]
    public async Task<ActionResult<UserDetailDto>> ReplaceRoles(int id, [FromBody] ReplaceUserRolesDto dto, CancellationToken ct = default)
        => Respond(await _users.ReplaceRolesAsync(id, dto, ct));

    [HasPermission("Users.Manage")]
    [HttpPut("{id:int}/manager")]
    public async Task<ActionResult<UserDetailDto>> AssignManager(int id, [FromBody] AssignManagerDto dto, CancellationToken ct = default)
        => Respond(await _users.AssignManagerAsync(id, dto, ct));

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
            "EMAIL_IN_USE" or "CONFLICT" or "HIERARCHY_CYCLE" => StatusCodes.Status409Conflict,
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
