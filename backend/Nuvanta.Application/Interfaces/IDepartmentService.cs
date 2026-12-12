using Nuvanta.Application.DTOs;

namespace Nuvanta.Application.Interfaces;

/// <summary>Departments, their members and cost centers.</summary>
public interface IDepartmentService
{
    /// <summary>
    /// Lists all departments of the company.
    /// </summary>
    /// <returns>The departments.</returns>
    Task<IReadOnlyList<DepartmentDto>> GetByCompanyAsync(int companyId, CancellationToken ct = default);
    /// <summary>
    /// Lists the departments of the company one page at a time.
    /// </summary>
    /// <returns>One page.</returns>
    Task<PagedResult<DepartmentDto>> GetByCompanyPagedAsync(int companyId, int page, int pageSize, CancellationToken ct = default);
    /// <summary>
    /// Gets a department of the company.
    /// </summary>
    /// <returns>The department, or <c>null</c>.</returns>
    Task<DepartmentDto?> GetByIdAsync(int departmentId, CancellationToken ct = default);
    /// <summary>
    /// Checks whether a department name is already used in the company.
    /// </summary>
    /// <returns><c>true</c> when the name is taken.</returns>
    Task<bool> NameExistsAsync(int companyId, string name, int? excludeId, CancellationToken ct = default);
    /// <summary>
    /// Creates a department.
    /// </summary>
    /// <returns>The created department.</returns>
    Task<DepartmentDto> CreateAsync(CreateDepartmentDto dto, CancellationToken ct = default);
    /// <summary>
    /// Changes a department.
    /// </summary>
    /// <returns>The updated department, or <c>null</c>.</returns>
    Task<DepartmentDto?> UpdateAsync(int id, UpdateDepartmentDto dto, CancellationToken ct = default);
    /// <summary>
    /// Lists the users of a department.
    /// </summary>
    /// <returns>The members, or <c>null</c> if the department is not found.</returns>
    Task<IReadOnlyList<DepatrtmentMemberDto>?> GetMembersAsync(int departmentId, CancellationToken ct = default);
    /// <summary>
    /// Lists the cost centers of the company.
    /// </summary>
    /// <returns>The cost centers.</returns>
    Task<IReadOnlyList<CostCenterDto>> GetCostCentersAsync(int companyId, CancellationToken ct = default);
}
