namespace Nuvanta.Application.Reports;

/// <summary>A column of a report: its key, label and value type.</summary>
/// <param name="Key">The field name in each row.</param>
/// <param name="Label">The heading shown to the user.</param>
/// <param name="Type">text | money | number | date: tells the UI how to align/format and the CSV how to write it.</param>
public sealed record ReportColumn(string Key, string Label, string Type = "text");

/// <summary>An input a report accepts.</summary>
public sealed record ReportParameter(string Key, string Label, string Type);

/// <summary>The description of one available report.</summary>
public sealed record ReportInfo(string Id, string Title, string Description, IReadOnlyList<ReportParameter> Parameters);

/// <summary>The inputs of a report run: date range, as-of date and period.</summary>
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
