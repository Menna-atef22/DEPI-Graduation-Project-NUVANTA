using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Services;

public class DepartmentService : IDepartmentService
{
    private readonly IUnitOfWork _uow;
        private readonly Nuvanta.Application.Interfaces.ICurrentUserService _currentUser;
    public DepartmentService(IUnitOfWork uow, Nuvanta.Application.Interfaces.ICurrentUserService currentUser) { _uow = uow; _currentUser = currentUser; }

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
    public async Task<IReadOnlyList<DepartmentDto>> GetByCompanyAsync(int companyId, CancellationToken ct = default)
    {
        var departments = await _uow.Repository<Department>().FindAsync(d => d.CompanyID == companyId, ct);
        return departments
            .Select(d => new DepartmentDto(d.DepartmentID, d.CompanyID, d.BranchID, d.ParentDepartmentID, d.DepartmentName, d.Description))
            .ToList();
    }

    public async Task<PagedResult<DepartmentDto>> GetByCompanyPagedAsync(int companyId, int page, int pageSize, CancellationToken ct = default)
    {
        var all = await _uow.Repository<Department>().FindAsync(d => d.CompanyID == companyId, ct);
        var items = all.OrderBy(d=>d.DepartmentName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(ToDto)
            .ToList();
        return new PagedResult<DepartmentDto>(page, pageSize, all.Count(), items);
    }

    public async Task<DepartmentDto?> GetByIdAsync(int departmentId, CancellationToken ct = default)
    {
        var depatrment =await _uow.Repository<Department>().GetByIdAsync(departmentId, ct);
        return depatrment is null || !Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, depatrment.CompanyID) ? null : ToDto(depatrment);
    }

    public async Task<IReadOnlyList<CostCenterDto>> GetCostCentersAsync(int companyId, CancellationToken ct = default)
    {
        var centers = await _uow.Repository<CostCenter>().FindAsync(c => c.CompanyID == companyId, ct);
        return centers.Select(c => new CostCenterDto(c.CostCenterID, c.CompanyID, c.CostCenterName, c.Description)).ToList();
    }

    public async Task<IReadOnlyList<DepatrtmentMemberDto>?> GetMembersAsync(int departmentId, CancellationToken ct = default)
    {
        var  exsits = await _uow.Repository<Department>().AnyAsync(d => d.DepartmentID == departmentId && d.CompanyID == _currentUser.CompanyId, ct);
        if (!exsits) return null;

        var users = await _uow.Repository<User>().FindAsync(u => u.DepartmentID == departmentId, ct);
        return users.Select(u => new DepatrtmentMemberDto(u.UserID, u.FirstName, u.LastName, u.Email, u.IsActive)).ToList();
    }

    public async Task<bool> NameExistsAsync(int companyId, string name, int? excludeId, CancellationToken ct = default)
    {
        var query = _uow.Repository<Department>().AnyAsync(d => d.CompanyID == companyId && d.DepartmentName == name && (!excludeId.HasValue || d.DepartmentID != excludeId.Value), ct);
        return await query;
    }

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

