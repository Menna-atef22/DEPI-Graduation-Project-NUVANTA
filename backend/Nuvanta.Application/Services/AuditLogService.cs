using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Nuvanta.Application.Services
{
    /// <summary>Reads the audit log of the company.</summary>
    public class AuditLogService : IAuditLogService
    {
        private readonly IUnitOfWork _uow;
        /// <summary>Creates the service with the dependencies it needs.</summary>
        public AuditLogService(IUnitOfWork uow) => _uow = uow;

        /// <inheritdoc />
        public async Task<AuditLogDto?> GetByIdAsync(int id, int companyId, CancellationToken ct = default)
        {
            var log = await _uow.Repository<AuditLog>()
            .FirstOrDefaultAsync(l => l.AuditLogID == id && l.CompanyID == companyId, ct);
            return log is null ? null : ToDto(log);
        }

        /// <inheritdoc />
        public async Task<PagedResult<AuditLogDto>> SearchAsync(int companyId, string? entityType, int? entityId, int? userId, string? actionType, DateTime? fromDate, DateTime? toDate, int page, int pageSize, CancellationToken ct = default)
        {
            var toExclusive = toDate?.Date.AddDays(1);

            var result = await _uow.Repository<AuditLog>().GetPageAsync(
                l => l.CompanyID == companyId
                 && (entityType == null || l.EntityType == entityType)
                 && (entityId == null || l.EntityID == entityId)
                 && (userId == null || l.UserID == userId)
                 && (actionType == null || l.ActionType == actionType)
                 && (fromDate == null || l.CreatedAt >= fromDate)
                 && (toExclusive == null || l.CreatedAt < toExclusive),
                q => q.OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.AuditLogID), page, pageSize, ct);

            return new PagedResult<AuditLogDto>(page, pageSize, result.TotalCount, result.Items.Select(ToDto).ToList());
        }



        private static AuditLogDto ToDto(AuditLog l) => new(
            l.AuditLogID, l.CompanyID, l.UserID, l.ActionType, l.EntityType, l.EntityID,
            AuditRedactor.Redact(l.OldValues), AuditRedactor.Redact(l.NewValues), l.IPAddress, l.CorrelationID, l.CreatedAt);
    }
}
