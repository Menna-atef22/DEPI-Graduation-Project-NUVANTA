using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers;

/// <summary>Users, their roles and reporting lines.</summary>
[ApiController]
[Route("api/v1/users")]
public class UsersController : ApiControllerBase
{
    private readonly IUserManagementService _users;

    /// <summary>Creates the controller with the services it uses.</summary>
    public UsersController(IUserManagementService users)
    {
        _users = users;
    }

    /// <summary>Lists users with search and filters in the data scope of the caller.</summary>
    /// <remarks>Route: <c>GET /api/v1/users</c>. Requires permission <c>Users.View</c>.</remarks>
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

    /// <summary>Gets the reporting tree of the company.</summary>
    /// <remarks>Route: <c>GET /api/v1/users/hierarchy</c>. Requires permission <c>Users.View</c>.</remarks>
    [HasPermission("Users.View")]
    [HttpGet("hierarchy")]
    public async Task<ActionResult<IReadOnlyList<OrgHierarchyNodeDto>>> GetHierarchy(
        CancellationToken ct = default)
        => Ok(await _users.GetOrgHierarchyAsync(CurrentCompanyId, ct));

    /// <summary>Gets one user.</summary>
    /// <remarks>Route: <c>GET /api/v1/users/{id:int}</c>. Requires permission <c>Users.View</c>.</remarks>
    [HasPermission("Users.View")]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<UserDetailDto>> GetById(int id, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(id, ct);
        return user is null ? NotFound() : Ok(user);
    }

    /// <summary>Lists the people below a user.</summary>
    /// <remarks>Route: <c>GET /api/v1/users/{id:int}/subordinates</c>. Requires permission <c>Users.View</c>.</remarks>
    [HasPermission("Users.View")]
    [HttpGet("{id:int}/subordinates")]
    public async Task<ActionResult<IReadOnlyList<UserListItemDto>>> GetSubordinates(
        int id,
        [FromQuery] bool includeIndirect = false,
        CancellationToken ct = default)
        => Respond(await _users.GetSubordinatesAsync(id, includeIndirect, ct));

    /// <summary>Creates an user.</summary>
    /// <remarks>Route: <c>POST /api/v1/users</c>. Requires permission <c>Users.Manage</c>.</remarks>
    [HasPermission("Users.Manage")]
    [HttpPost]
    public async Task<ActionResult<UserDetailDto>> Create([FromBody] CreateUserDto dto, CancellationToken ct = default)
    {
        var result = await _users.CreateAsync(dto with { CompanyID = CurrentCompanyId }, ct);
        if (!result.IsSuccess)
            return ToError(result.ErrorCode!, result.Error!);

        return CreatedAtAction(nameof(GetById), new { id = result.Value!.UserID }, result.Value);
    }

    /// <summary>Changes the details of a user.</summary>
    /// <remarks>Route: <c>PUT /api/v1/users/{id:int}</c>. Requires permission <c>Users.Manage</c>.</remarks>
    [HasPermission("Users.Manage")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<UserDetailDto>> Update(int id, [FromBody] UpdateUserDto dto, CancellationToken ct = default)
        => Respond(await _users.UpdateAsync(id, dto, ct));

    /// <summary>Activates a user.</summary>
    /// <remarks>Route: <c>POST /api/v1/users/{id:int}/activate</c>. Requires permission <c>Users.Manage</c>.</remarks>
    [HasPermission("Users.Manage")]
    [HttpPost("{id:int}/activate")]
    public async Task<ActionResult<UserDetailDto>> Activate(int id, CancellationToken ct = default)
        => Respond(await _users.SetActiveAsync(id, true, ct));

    /// <summary>Deactivates a user so they can no longer sign in.</summary>
    /// <remarks>Route: <c>POST /api/v1/users/{id:int}/deactivate</c>. Requires permission <c>Users.Manage</c>.</remarks>
    [HasPermission("Users.Manage")]
    [HttpPost("{id:int}/deactivate")]
    public async Task<ActionResult<UserDetailDto>> Deactivate(int id, CancellationToken ct = default)
        => Respond(await _users.SetActiveAsync(id, false, ct));

    /// <summary>Replaces the roles of a user.</summary>
    /// <remarks>Route: <c>PUT /api/v1/users/{id:int}/roles</c>. Requires permission <c>Users.Manage</c>.</remarks>
    [HasPermission("Users.Manage")]
    [HttpPut("{id:int}/roles")]
    public async Task<ActionResult<UserDetailDto>> ReplaceRoles(int id, [FromBody] ReplaceUserRolesDto dto, CancellationToken ct = default)
        => Respond(await _users.ReplaceRolesAsync(id, dto, ct));

    /// <summary>Sets the manager a user reports to.</summary>
    /// <remarks>Route: <c>PUT /api/v1/users/{id:int}/manager</c>. Requires permission <c>Users.Manage</c>.</remarks>
    [HasPermission("Users.Manage")]
    [HttpPut("{id:int}/manager")]
    public async Task<ActionResult<UserDetailDto>> AssignManager(int id, [FromBody] AssignManagerDto dto, CancellationToken ct = default)
        => Respond(await _users.AssignManagerAsync(id, dto, ct));

}
