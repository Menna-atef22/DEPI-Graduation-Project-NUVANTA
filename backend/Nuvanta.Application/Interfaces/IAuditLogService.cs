using Nuvanta.Application.DTOs;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    public interface IAuditLogService
    {
        Task<PagedResult<AuditLogDto>> SearchAsync(int companyId, string? entityType, int? entityId, int? uderId, string? actionType,
            DateTime? fromDate, DateTime? toDate, int page, int pageSize, CancellationToken ct = default);
        Task<AuditLogDto?> GetByIdAsync(int id, int companyId, CancellationToken ct = default);
    }
}
