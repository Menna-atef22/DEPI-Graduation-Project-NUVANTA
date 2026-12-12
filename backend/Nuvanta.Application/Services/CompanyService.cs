using Nuvanta.Application.Common.Security;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Services;

/// <summary>Company queries and creation.</summary>
public class CompanyService : ICompanyService
{
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    /// <summary>Creates the service with the dependencies it needs.</summary>
    public CompanyService(IUnitOfWork uow, ICurrentUserService currentUser) { _uow = uow; _currentUser = currentUser; }

    /// <summary>Only the caller's own company: one company must never read another's details.</summary>
    public async Task<IReadOnlyList<CompanyDto>> GetAllAsync(CancellationToken ct = default)
    {
        var companyId = _currentUser.CompanyId;
        if (companyId is null) return Array.Empty<CompanyDto>();
        var companies = await _uow.Repository<Company>().FindAsync(c => c.CompanyID == companyId.Value, ct);
        return companies.Select(ToDto).ToList();
    }

    /// <inheritdoc />
    public async Task<CompanyDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInCompany(id)) return null;   // another company's id looks exactly like a missing one
        var company = await _uow.Repository<Company>().FirstOrDefaultAsync(c => c.CompanyID == id, ct);
        return company is null ? null : ToDto(company);
    }

    /// <inheritdoc />
    public async Task<CompanyDto> CreateAsync(CreateCompanyDto dto, CancellationToken ct = default)
    {
        var company = new Company
        {
            CompanyName = dto.CompanyName,
            CurrencyCode = dto.CurrencyCode,
            TaxNumber = dto.TaxNumber,
            Email = dto.Email,
            Phone = dto.Phone,
            Street = dto.Street,
            City = dto.City,
            Country = dto.Country
        };

        await _uow.Repository<Company>().AddAsync(company, ct);
        await _uow.SaveChangesAsync(ct);
        return ToDto(company);
    }

    private static CompanyDto ToDto(Company c) => new(
        c.CompanyID, c.CompanyName, c.TaxNumber, c.Email, c.Phone,
        c.Street, c.City, c.Country, c.CurrencyCode, c.IsActive, c.CreatedAt);
}
