using Nuvanta.Application.DTOs;

namespace Nuvanta.Application.Interfaces;

public interface IDepartmentService
{
    Task<IReadOnlyList<DepartmentDto>> GetByCompanyAsync(int companyId, CancellationToken ct = default);
    Task<PagedResult<DepartmentDto>> GetByCompanyPagedAsync(int companyId, int page, int pageSize, CancellationToken ct = default);
    Task<DepartmentDto?> GetByIdAsync(int departmentId, CancellationToken ct = default);
    Task<bool> NameExistsAsync(int companyId, string name, int? excludeId, CancellationToken ct = default);
    Task<DepartmentDto> CreateAsync(CreateDepartmentDto dto, CancellationToken ct = default);
    Task<DepartmentDto?> UpdateAsync(int id, UpdateDepartmentDto dto, CancellationToken ct = default);
    Task<IReadOnlyList<DepatrtmentMemberDto>?> GetMembersAsync(int departmentId, CancellationToken ct = default);
    Task<IReadOnlyList<CostCenterDto>> GetCostCentersAsync(int companyId, CancellationToken ct = default);
}
