using Nuvanta.Application.Services;

namespace Nuvanta.Application.Reports;

public interface IReportService
{
    IReadOnlyList<ReportInfo> Catalogue { get; }

    /// <summary>Runs a report for the signed-in user's company. NOT_FOUND for an unknown id, VALIDATION for bad parameters.</summary>
    Task<GenericResult<ReportResult>> RunAsync(string id, ReportQuery query, CancellationToken ct = default);
}
