using Nuvanta.Application.DTOs;

namespace Nuvanta.Application.Interfaces;

/// <summary>Checks that the database is reachable and that the expected schema objects exist.</summary>
public interface IDatabaseDiagnosticsService
{
    /// <summary>
    /// Runs the checks.
    /// </summary>
    /// <returns>The result of each check.</returns>
    Task<DatabaseHealthDto> CheckAsync(CancellationToken ct = default);
}
