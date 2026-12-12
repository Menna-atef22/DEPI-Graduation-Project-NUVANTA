using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Services;

/// <summary>Departments, members and cost centers of the company.</summary>
public class DepartmentService : IDepartmentService
{
    private readonly IUnitOfWork _uow;
        private readonly Nuvanta.Application.Interfaces.ICurrentUserService _currentUser;
    /// <summary>Creates the service with the dependencies it needs.</summary>
    public DepartmentService(IUnitOfWork uow, Nuvanta.Application.Interfaces.ICurrentUserService currentUser) { _uow = uow; _currentUser = currentUser; }

    /// <inheritdoc />
    public async Task<DepartmentDto> CreateAsync(CreateDepartmentDto dto, CancellationToken ct = default)
    {
        var department = new Department
        {
            CompanyID = dto.CompanyID,
            BranchID = dto.BranchID,
            ParentDepartmentID = dto.ParentDepartmentID,
            DepartmentName = dto.DepartmentName.Trim(),
            Description = dto.Description
        };
        await _uow.Repository<Department>().AddAsync(department, ct);
        await _uow.SaveChangesAsync(ct);
        return ToDto(department);
    }

    // Multi-tenant rule: every query is filtered by CompanyID.
    /// <inheritdoc />
    public async Task<IReadOnlyList<DepartmentDto>> GetByCompanyAsync(int companyId, CancellationToken ct = default)
    {
        var departments = await _uow.Repository<Department>().FindAsync(d => d.CompanyID == companyId, ct);
        return departments
            .Select(d => new DepartmentDto(d.DepartmentID, d.CompanyID, d.BranchID, d.ParentDepartmentID, d.DepartmentName, d.Description))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<PagedResult<DepartmentDto>> GetByCompanyPagedAsync(int companyId, int page, int pageSize, CancellationToken ct = default)
    {
        var result = await _uow.Repository<Department>().GetPageAsync(
            d => d.CompanyID == companyId, q => q.OrderBy(d => d.DepartmentName).ThenBy(d => d.DepartmentID), page, pageSize, ct);
        return new PagedResult<DepartmentDto>(page, pageSize, result.TotalCount, result.Items.Select(ToDto).ToList());
    }

    /// <inheritdoc />
    public async Task<DepartmentDto?> GetByIdAsync(int departmentId, CancellationToken ct = default)
    {
        var depatrment =await _uow.Repository<Department>().GetByIdAsync(departmentId, ct);
        return depatrment is null || !Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, depatrment.CompanyID) ? null : ToDto(depatrment);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CostCenterDto>> GetCostCentersAsync(int companyId, CancellationToken ct = default)
    {
        var centers = await _uow.Repository<CostCenter>().FindAsync(c => c.CompanyID == companyId, ct);
        return centers.Select(c => new CostCenterDto(c.CostCenterID, c.CompanyID, c.DepartmentID, c.CostCenterName, c.Description)).ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DepatrtmentMemberDto>?> GetMembersAsync(int departmentId, CancellationToken ct = default)
    {
        var  exsits = await _uow.Repository<Department>().AnyAsync(d => d.DepartmentID == departmentId && d.CompanyID == _currentUser.CompanyId, ct);
        if (!exsits) return null;

        var users = await _uow.Repository<User>().FindAsync(u => u.DepartmentID == departmentId, ct);
        return users.Select(u => new DepatrtmentMemberDto(u.UserID, u.FirstName, u.LastName, u.Email, u.IsActive)).ToList();
    }

    /// <inheritdoc />
    public async Task<bool> NameExistsAsync(int companyId, string name, int? excludeId, CancellationToken ct = default)
    {
        var query = _uow.Repository<Department>().AnyAsync(d => d.CompanyID == companyId && d.DepartmentName == name && (!excludeId.HasValue || d.DepartmentID != excludeId.Value), ct);
        return await query;
    }

    /// <inheritdoc />
    public async Task<DepartmentDto?> UpdateAsync(int id, UpdateDepartmentDto dto, CancellationToken ct = default)
    {
        var department = await  _uow.Repository<Department>().GetByIdAsync(id, ct);
        if (department is null) return null;
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, department.CompanyID)) return null;

        department.BranchID = dto.BranchID;
        department.ParentDepartmentID = dto.ParentDepartmentID;
        department.DepartmentName = dto.DepartmentName.Trim();
        department.Description = dto.Description;

        await _uow.SaveChangesAsync(ct);
        return ToDto(department);
    }

    private static DepartmentDto ToDto(Department d) => new(
        d.DepartmentID, d.CompanyID, d.BranchID, d.ParentDepartmentID, d.DepartmentName, d.Description);
}

