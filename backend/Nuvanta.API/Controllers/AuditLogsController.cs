using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers
{
    [ApiController]
    [Route("api/v1/audit-logs")]
    public class AuditLogsController : ControllerBase
    {
        private readonly IAuditLogService _auditLogs;

        public AuditLogsController(IAuditLogService auditLogs) => _auditLogs = auditLogs;

        [HasPermission("Audit.View")]
        [HttpGet]
        public async Task<ActionResult<PagedResult<AuditLogDto>>> GetAll(
            [FromQuery] int companyId,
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

            return Ok(await _auditLogs.SearchAsync(companyId, entityType, entityId, userId, actionType, fromDate, toDate, page, pageSize, ct));
        }

        [HasPermission("Audit.View")]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<AuditLogDto>> GetById(int id, [FromQuery] int companyId, CancellationToken ct)
        {
            var log = await _auditLogs.GetByIdAsync(id, companyId, ct);
            return log is null ? NotFound() : Ok(log);
        }
    }
}
