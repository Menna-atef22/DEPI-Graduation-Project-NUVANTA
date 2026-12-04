using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers;

[ApiController]
[Route("api/v1/users")]
public class UsersController : ApiControllerBase
{
    private readonly IUserManagementService _users;

    public UsersController(IUserManagementService users)
    {
        _users = users;
    }

    [HasPermission("Users.View")]
    [HttpGet]
    public async Task<ActionResult<PagedResult<UserListItemDto>>> GetAll(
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

        return Ok(await _users.GetPagedAsync(CurrentCompanyId, departmentId, roleId, isActive, search, page, pageSize, ct));
    }

    [HasPermission("Users.View")]
    [HttpGet("hierarchy")]
    public async Task<ActionResult<IReadOnlyList<OrgHierarchyNodeDto>>> GetHierarchy(
        CancellationToken ct = default)
        => Ok(await _users.GetOrgHierarchyAsync(CurrentCompanyId, ct));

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
        var result = await _users.CreateAsync(dto with { CompanyID = CurrentCompanyId }, ct);
        if (!result.IsSuccess)
            return ToError(result.ErrorCode!, result.Error!);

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

}
