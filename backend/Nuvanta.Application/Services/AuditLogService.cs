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
    public class AuditLogService : IAuditLogService
    {
        private static readonly Regex SensitiveJson = new(
            @"""(?<key>[^""]*(password|token|secret|apikey|api_key|credential|cardnumber|card_number|cvv|pin)[^""]*)""\s*:\s*(""[^""]*""|[^,}\]\s]+)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private readonly IUnitOfWork _uow;
        public AuditLogService(IUnitOfWork uow) => _uow = uow;

        public async Task<AuditLogDto?> GetByIdAsync(int id, int companyId, CancellationToken ct = default)
        {
            var log = await _uow.Repository<AuditLog>()
            .FirstOrDefaultAsync(l => l.AuditLogID == id && l.CompanyID == companyId, ct);
            return log is null ? null : ToDto(log);
        }

        public async Task<PagedResult<AuditLogDto>> SearchAsync(int companyId, string? entityType, int? entityId, int? userId, string? actionType, DateTime? fromDate, DateTime? toDate, int page, int pageSize, CancellationToken ct = default)
        {
            var toExclusive = toDate?.Date.AddDays(1);

            var logs = await _uow.Repository<AuditLog>().FindAsync(
                l => l.CompanyID == companyId
                 && (entityType == null || l.EntityType == entityType)
                 && (entityId == null || l.EntityID == entityId)
                 && (userId == null || l.UserID == userId)
                 && (actionType == null || l.ActionType == actionType)
                 && (fromDate == null || l.CreatedAt >= fromDate)
                 && (toExclusive == null || l.CreatedAt < toExclusive), ct);

            var items = logs
                .OrderByDescending(l => l.CreatedAt)
                .ThenByDescending(l => l.AuditLogID)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(ToDto)
                .ToList();

            return new PagedResult<AuditLogDto>(page, pageSize, logs.Count, items);
        }


        private static string? Redact(string? json)
             => json is null ? null : SensitiveJson.Replace(json, "\"${key}\":\"***\"");

        private static AuditLogDto ToDto(AuditLog l) => new(
            l.AuditLogID, l.CompanyID, l.UserID, l.ActionType, l.EntityType, l.EntityID,
            Redact(l.OldValues), Redact(l.NewValues), l.IPAddress, l.CorrelationID, l.CreatedAt);
    }
}
