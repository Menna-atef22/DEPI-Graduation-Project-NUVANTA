using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers;

/// <summary>Companies (tenants). A user only ever sees their own company.</summary>
[Route("api/v1/companies")]
public class CompaniesController : ApiControllerBase
{
    private readonly ICompanyService _companies;
    private readonly IDepartmentService _departments;

    /// <summary>Creates the controller with the services it uses.</summary>
    public CompaniesController(ICompanyService companies, IDepartmentService departments)
    {
        _companies = companies;
        _departments = departments;
    }

    /// <summary>Lists the companies the user may see (their own).</summary>
    /// <remarks>Route: <c>GET /api/v1/companies</c>. Requires permission <c>Company.View</c>.</remarks>
    [HasPermission("Company.View")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CompanyDto>>> GetAll(CancellationToken ct)
        => Ok(await _companies.GetAllAsync(ct));

    /// <summary>Gets the user own company.</summary>
    /// <remarks>Route: <c>GET /api/v1/companies/{id:int}</c>. Requires permission <c>Company.View</c>.</remarks>
    [HasPermission("Company.View")]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<CompanyDto>> GetById(int id, CancellationToken ct)
    {
        var company = await _companies.GetByIdAsync(id, ct);
        return company is null ? NotFound() : Ok(company);
    }

    /// <summary>Lists the departments of a company.</summary>
    /// <remarks>Route: <c>GET /api/v1/companies/{id:int}/departments</c>. Requires permission <c>Company.View</c>.</remarks>
    [HasPermission("Company.View")]
    [HttpGet("{id:int}/departments")]
    public async Task<ActionResult<IReadOnlyList<DepartmentDto>>> GetDepartments(int id, CancellationToken ct)
        => id != CurrentCompanyId ? NotFound() : Ok(await _departments.GetByCompanyAsync(id, ct));

    /// <summary>Creates a company.</summary>
    /// <remarks>Route: <c>POST /api/v1/companies</c>. Requires permission <c>Company.Manage</c>.</remarks>
    [HasPermission("Company.Manage")]
    [HttpPost]
    public async Task<ActionResult<CompanyDto>> Create([FromBody] CreateCompanyDto dto, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.CompanyName) || string.IsNullOrWhiteSpace(dto.CurrencyCode))
            return BadRequest("CompanyName and CurrencyCode are required.");

        var created = await _companies.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.CompanyID }, created);
    }
}
