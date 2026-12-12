using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers
{
    /// <summary>Read-only access to the audit trail of the company.</summary>
    [Route("api/v1/audit-logs")]
    public class AuditLogsController : ApiControllerBase
    {
        private readonly IAuditLogService _auditLogs;

        /// <summary>Creates the controller with the services it uses.</summary>
        public AuditLogsController(IAuditLogService auditLogs) => _auditLogs = auditLogs;

        /// <summary>Searches the audit log by entity, user, action and date range.</summary>
        /// <remarks>Route: <c>GET /api/v1/audit-logs</c>. Requires permission <c>Audit.View</c>.</remarks>
        [HasPermission("Audit.View")]
        [HttpGet]
        public async Task<ActionResult<PagedResult<AuditLogDto>>> GetAll(
            [FromQuery] string? entityType,
            [FromQuery] int? entityId,
            [FromQuery] int? userId,
            [FromQuery] string? actionType,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            CancellationToken ct = default)
        {
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");

            if (fromDate is not null && toDate is not null && fromDate > toDate)
                return BadRequest("fromDate must be before or equal to toDate.");

            return Ok(await _auditLogs.SearchAsync(CurrentCompanyId, entityType, entityId, userId, actionType, fromDate, toDate, page, pageSize, ct));
        }

        /// <summary>Gets one audit entry.</summary>
        /// <remarks>Route: <c>GET /api/v1/audit-logs/{id:int}</c>. Requires permission <c>Audit.View</c>.</remarks>
        [HasPermission("Audit.View")]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<AuditLogDto>> GetById(int id, CancellationToken ct)
        {
            var log = await _auditLogs.GetByIdAsync(id, CurrentCompanyId, ct);
            return log is null ? NotFound() : Ok(log);
        }
    }
}
