using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers
{
    [Route("api/v1")]
    [ApiController]
    public class DepartmentsController : ApiControllerBase
    {
        public readonly IDepartmentService _departmentService;

        public DepartmentsController(IDepartmentService departmentService) => _departmentService = departmentService;

        [HasPermission("Organization.View")]
        [HttpGet("departments")]
        public async Task<ActionResult<IReadOnlyList<DepartmentDto>>> GetAll([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        {
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");
            return Ok(await _departmentService.GetByCompanyPagedAsync(CurrentCompanyId, page, pageSize, ct));
        }

        [HasPermission("Organization.View")]
        [HttpGet("departments/{id:int}")]
        public async Task<ActionResult<DepartmentDto>> GetById(int id, CancellationToken ct = default)
        {
            var department = await _departmentService.GetByIdAsync(id, ct);
            return department is null ? NotFound() : Ok(department);
        }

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

        [HasPermission("Organization.View")]
        [HttpGet("departments/{id:int}/members")]
        public async Task<ActionResult<IReadOnlyList<DepatrtmentMemberDto>>> GetMembers(int id, CancellationToken ct = default)
        {
            var members = await _departmentService.GetMembersAsync(id, ct);
            return members is null ? NotFound() : Ok(members);
        }

        [HasPermission("Organization.View")]
        [HttpGet("cost-centers")]
        public async Task<ActionResult<IReadOnlyList<CostCenterDto>>> GetCostCenters(CancellationToken ct = default)
        {
            var centers = await _departmentService.GetCostCentersAsync(CurrentCompanyId, ct);
            return Ok(centers);
        }

    }
}