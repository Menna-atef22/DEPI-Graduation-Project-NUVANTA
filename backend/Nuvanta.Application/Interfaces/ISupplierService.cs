using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    /// <summary>Suppliers of the company.</summary>
    public interface ISupplierService
    {
        /// <summary>
        /// Lists suppliers with search and status filters.
        /// </summary>
        /// <returns>One page.</returns>
        Task<PagedResult<SupplierDto>> GetPagedAsync(int companyId, string? search, string? status, int page, int pageSize, CancellationToken ct = default);
        /// <summary>
        /// Gets a supplier with its open amounts.
        /// </summary>
        /// <returns>The supplier, or <c>null</c>.</returns>
        Task<SupplierDetailDto?> GetDetailAsync(int id, CancellationToken ct = default);
        /// <summary>
        /// Creates a supplier.
        /// </summary>
        /// <returns>The supplier or a failure.</returns>
        Task<GenericResult<SupplierDto>> CreateAsync(CreateSupplierDto dto, CancellationToken ct = default);
        /// <summary>
        /// Changes a supplier.
        /// </summary>
        /// <returns>The supplier or a failure.</returns>
        Task<GenericResult<SupplierDto>> UpdateAsync(int id, UpdateSupplierDto dto, CancellationToken ct = default);
    }
}
