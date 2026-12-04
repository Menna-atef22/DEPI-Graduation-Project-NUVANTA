using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

public interface ISupplierInvoiceService
{
    Task<GenericResult<SupplierInvoiceDetailDto>> CreateAsync(CreateSupplierInvoiceDto dto, CancellationToken ct = default);
    Task<PagedResult<SupplierInvoiceDto>> GetPagedAsync(int? supplierId, string? status, DateOnly? dueBefore, int page, int pageSize, CancellationToken ct = default);
    Task<SupplierInvoiceDetailDto?> GetDetailAsync(int id, CancellationToken ct = default);
    Task<GenericResult<SupplierInvoiceDetailDto>> ValidateAsync(int id, CancellationToken ct = default);
}
