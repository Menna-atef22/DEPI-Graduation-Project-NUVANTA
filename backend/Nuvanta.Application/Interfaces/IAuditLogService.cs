using Nuvanta.Application.DTOs;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    /// <summary>Reads the audit trail. The log can only be read, never changed, through this service.</summary>
    public interface IAuditLogService
    {
        /// <summary>
        /// Searches the audit log of a company by entity, user, action and date range.
        /// </summary>
        /// <returns>One page of entries.</returns>
        Task<PagedResult<AuditLogDto>> SearchAsync(int companyId, string? entityType, int? entityId, int? uderId, string? actionType,
            DateTime? fromDate, DateTime? toDate, int page, int pageSize, CancellationToken ct = default);
        /// <summary>
        /// Gets one audit entry.
        /// </summary>
        /// <returns>The entry, or <c>null</c> if it is not in the company.</returns>
        Task<AuditLogDto?> GetByIdAsync(int id, int companyId, CancellationToken ct = default);
    }
}
