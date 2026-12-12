#pragma warning disable CS1591 // property names are self-describing; the types are documented
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Reports;

/// <summary>Financial reports (budget vs. actual, expenses, ledger and others) with the data the CSV export uses.</summary>
public interface IReportService
{
    IReadOnlyList<ReportInfo> Catalogue { get; }

    /// <summary>Runs a report for the signed-in user's company. NOT_FOUND for an unknown id, VALIDATION for bad parameters.</summary>
    Task<GenericResult<ReportResult>> RunAsync(string id, ReportQuery query, CancellationToken ct = default);
}
