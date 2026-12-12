using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Reports;

namespace Nuvanta.API.Controllers;

/// <summary>Financial reports, optionally exported as CSV.</summary>
[Route("api/v1/reports")]
public class ReportsController : ApiControllerBase
{
    private readonly IReportService _reports;
    private readonly IAuditWriter _audit;
    private readonly ICurrentUserService _user;

    /// <summary>Creates the controller with the services it uses.</summary>
    public ReportsController(IReportService reports, IAuditWriter audit, ICurrentUserService user)
    {
        _reports = reports;
        _audit = audit;
        _user = user;
    }

    /// <summary>The reports available and the parameters each one takes.</summary>
    [HasPermission("Report.View")]
    [HttpGet]
    public ActionResult<IReadOnlyList<ReportInfo>> List() => Ok(_reports.Catalogue);

    /// <summary>Runs a report as JSON, or as a CSV download with <c>?format=csv</c> (needs Report.Export).</summary>
    [HasPermission("Report.View")]
    [HttpGet("{id}")]
    public async Task<IActionResult> Run(
        string id, [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate, [FromQuery] DateOnly? asOf,
        [FromQuery] int? financialPeriodId, [FromQuery] string format = "json", CancellationToken ct = default)
    {
        var csv = format.Equals("csv", StringComparison.OrdinalIgnoreCase);
        if (!csv && !format.Equals("json", StringComparison.OrdinalIgnoreCase))
            return ToError("VALIDATION", "format must be json or csv.");
        if (csv && !_user.Permissions.Contains("Report.Export", StringComparer.OrdinalIgnoreCase))
            return ToError("FORBIDDEN", "You do not have permission to export reports.");

        var result = await _reports.RunAsync(id, new ReportQuery(fromDate, toDate, asOf, financialPeriodId), ct);
        if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);
        if (!csv) return Ok(result.Value);

        // exports take data out of the system, so they are always audited (who, which report, which parameters)
        await _audit.WriteAsync(new AuditEntry("Reports.Export", "Reports", null, null,
            System.Text.Json.JsonSerializer.Serialize(new { report = id, result.Value!.Parameters, rows = result.Value.Rows.Count })), ct);

        var file = $"nuvanta-{id}-{DateTime.UtcNow:yyyyMMdd-HHmm}.csv";
        return File(CsvExporter.ToCsv(result.Value!), "text/csv; charset=utf-8", file);
    }
}
