using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers;

/// <summary>Liveness and database health checks.</summary>
[ApiController]
[Route("api/v1/health")]
[Route("api/health")]
public class HealthController : ControllerBase
{
    private readonly IDatabaseDiagnosticsService _diagnostics;
    /// <summary>Creates the controller with the services it uses.</summary>
    public HealthController(IDatabaseDiagnosticsService diagnostics) => _diagnostics = diagnostics;

    /// <summary>API is up.</summary>
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Get() => Ok(new { status = "Healthy", service = "Nuvanta.API", utc = DateTime.UtcNow });

    /// <summary>Connects to SQL Server and reads all 41 tables through EF Core.</summary>
    [HasPermission("System.Health")]
    [HttpGet("database")]
    public async Task<IActionResult> Database(CancellationToken ct)
    {
        var result = await _diagnostics.CheckAsync(ct);
        return result.CanConnect && result.TablesFailed == 0 ? Ok(result) : StatusCode(503, result);
    }
}
