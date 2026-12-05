namespace Nuvanta.Application.Reports;

/// <param name="Type">text | money | number | date: tells the UI how to align/format and the CSV how to write it.</param>
public sealed record ReportColumn(string Key, string Label, string Type = "text");

public sealed record ReportParameter(string Key, string Label, string Type);

public sealed record ReportInfo(string Id, string Title, string Description, IReadOnlyList<ReportParameter> Parameters);

public sealed record ReportQuery(DateOnly? FromDate, DateOnly? ToDate, DateOnly? AsOf, int? FinancialPeriodId);

/// <summary>A report as plain data: the same result feeds the screen (JSON) and the CSV export.</summary>
public sealed record ReportResult(
    string Id,
    string Title,
    DateTime GeneratedAtUtc,
    string Parameters,
    IReadOnlyList<ReportColumn> Columns,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows,
    IReadOnlyDictionary<string, object?> Totals,
    string? Note = null);
