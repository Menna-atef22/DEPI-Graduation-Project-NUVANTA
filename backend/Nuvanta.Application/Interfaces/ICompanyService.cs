using Nuvanta.Application.DTOs;

namespace Nuvanta.Application.Interfaces;

/// <summary>Companies (the tenants). A user only ever sees their own company.</summary>
public interface ICompanyService
{
    /// <summary>
    /// Lists the companies the current user may see (their own).
    /// </summary>
    /// <returns>The companies.</returns>
    Task<IReadOnlyList<CompanyDto>> GetAllAsync(CancellationToken ct = default);
    /// <summary>
    /// Gets a company, but only the user own company.
    /// </summary>
    /// <returns>The company, or <c>null</c>.</returns>
    Task<CompanyDto?> GetByIdAsync(int id, CancellationToken ct = default);
    /// <summary>
    /// Creates a company.
    /// </summary>
    /// <returns>The created company.</returns>
    Task<CompanyDto> CreateAsync(CreateCompanyDto dto, CancellationToken ct = default);
}
