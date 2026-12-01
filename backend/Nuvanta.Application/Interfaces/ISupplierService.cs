using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    public interface ISupplierService
    {
        Task<PagedResult<SupplierDto>> GetPagedAsync(int companyId, string? search, string? status, int page, int pageSize, CancellationToken ct = default);
        Task<SupplierDetailDto?> GetDetailAsync(int id, CancellationToken ct = default);
        Task<GenericResult<SupplierDto>> CreateAsync(CreateSupplierDto dto, CancellationToken ct = default);
        Task<GenericResult<SupplierDto>> UpdateAsync(int id, UpdateSupplierDto dto, CancellationToken ct = default);
    }
}
