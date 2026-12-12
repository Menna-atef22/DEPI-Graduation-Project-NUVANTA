using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers
{
    /// <summary>Departments, their members and cost centers.</summary>
    [Route("api/v1")]
    [ApiController]
    public class DepartmentsController : ApiControllerBase
    {
        /// <summary>The department service used by this controller.</summary>
        public readonly IDepartmentService _departmentService;

        /// <summary>Creates the controller with the services it uses.</summary>
        public DepartmentsController(IDepartmentService departmentService) => _departmentService = departmentService;

        /// <summary>Lists the departments of the company.</summary>
        /// <remarks>Route: <c>GET /api/v1/departments</c>. Requires permission <c>Organization.View</c>.</remarks>
        [HasPermission("Organization.View")]
        [HttpGet("departments")]
        public async Task<ActionResult<IReadOnlyList<DepartmentDto>>> GetAll([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        {
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");
            return Ok(await _departmentService.GetByCompanyPagedAsync(CurrentCompanyId, page, pageSize, ct));
        }

        /// <summary>Gets one department.</summary>
        /// <remarks>Route: <c>GET /api/v1/departments/{id:int}</c>. Requires permission <c>Organization.View</c>.</remarks>
        [HasPermission("Organization.View")]
        [HttpGet("departments/{id:int}")]
        public async Task<ActionResult<DepartmentDto>> GetById(int id, CancellationToken ct = default)
        {
            var department = await _departmentService.GetByIdAsync(id, ct);
            return department is null ? NotFound() : Ok(department);
        }

        /// <summary>Creates a department.</summary>
        /// <remarks>Route: <c>POST /api/v1/departments</c>. Requires permission <c>Organization.Manage</c>.</remarks>
        [HasPermission("Organization.Manage")]
        [HttpPost("departments")]
        public async Task<ActionResult<DepartmentDto>> Create([FromBody] CreateDepartmentDto dto, CancellationToken ct = default)
        {
            dto = dto with { CompanyID = CurrentCompanyId };
            if (string.IsNullOrWhiteSpace(dto.DepartmentName))
                return BadRequest("DepartmentName is required.");

            if (await _departmentService.NameExistsAsync(dto.CompanyID, dto.DepartmentName, null, ct))
                return Conflict($"A department with the name '{dto.DepartmentName}' already exists in the company.");

            var created = await _departmentService.CreateAsync(dto, ct);
            return CreatedAtAction(nameof(GetById), new { id = created.DepartmentID }, created);
        }

        /// <summary>Changes a department.</summary>
        /// <remarks>Route: <c>PUT /api/v1/departments/{id:int}</c>. Requires permission <c>Organization.Manage</c>.</remarks>
        [HasPermission("Organization.Manage")]
        [HttpPut("departments/{id:int}")]
        public async Task<ActionResult<DepartmentDto>> Update(int id, [FromBody] UpdateDepartmentDto dto, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(dto.DepartmentName))
                return BadRequest("DepartmentName is required.");

            var exsiting = await _departmentService.GetByIdAsync(id, ct);
            if (exsiting is null) return NotFound();

            if (await _departmentService.NameExistsAsync(exsiting.CompanyID, dto.DepartmentName, id, ct))
                return Conflict($"A department with the name '{dto.DepartmentName}' already exists in the company.");

            var updated = await _departmentService.UpdateAsync(id, dto, ct);
            return Ok(updated);
        }

        /// <summary>Lists the users of a department.</summary>
        /// <remarks>Route: <c>GET /api/v1/departments/{id:int}/members</c>. Requires permission <c>Organization.View</c>.</remarks>
        [HasPermission("Organization.View")]
        [HttpGet("departments/{id:int}/members")]
        public async Task<ActionResult<IReadOnlyList<DepatrtmentMemberDto>>> GetMembers(int id, CancellationToken ct = default)
        {
            var members = await _departmentService.GetMembersAsync(id, ct);
            return members is null ? NotFound() : Ok(members);
        }

        /// <summary>Lists the cost centers of the company.</summary>
        /// <remarks>Route: <c>GET /api/v1/cost-centers</c>. Requires permission <c>Organization.View</c>.</remarks>
        [HasPermission("Organization.View")]
        [HttpGet("cost-centers")]
        public async Task<ActionResult<IReadOnlyList<CostCenterDto>>> GetCostCenters(CancellationToken ct = default)
        {
            var centers = await _departmentService.GetCostCentersAsync(CurrentCompanyId, ct);
            return Ok(centers);
        }

    }
}