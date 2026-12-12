using System.Globalization;
using System.Text;

namespace Nuvanta.Application.Reports;

/// <summary>Writes a report as CSV that Excel opens correctly (UTF-8 with BOM, CRLF) and that cannot run formulas.</summary>
public static class CsvExporter
{
    /// <summary>
    /// Turns a report into UTF-8 CSV bytes. Cells that start with a formula character are neutralised so a spreadsheet does not run them.
    /// </summary>
    /// <param name="report">The report.</param>
    /// <returns>The CSV file content.</returns>
    public static byte[] ToCsv(ReportResult report)
    {
        var sb = new StringBuilder();
        sb.Append(Line(report.Columns.Select(c => c.Label)));

        foreach (var row in report.Rows)
            sb.Append(Line(report.Columns.Select(c => Format(row.GetValueOrDefault(c.Key), c.Type))));

        if (report.Totals.Count > 0)
            sb.Append(Line(report.Columns.Select((c, i) => i == 0 ? "Total" : Format(report.Totals.GetValueOrDefault(c.Key), c.Type))));

        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    private static string Format(object? value, string type) => value switch
    {
        null => "",
        decimal d => d.ToString(type == "money" ? "0.00" : "0.####", CultureInfo.InvariantCulture),
        int or long or short or byte => Convert.ToString(value, CultureInfo.InvariantCulture)!,
        double d => d.ToString("0.####", CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        bool b => b ? "Yes" : "No",
        _ => value.ToString() ?? "",
    };

    private static string Line(IEnumerable<string> cells) => string.Join(',', cells.Select(Escape)) + "\r\n";

    private static string Escape(string cell)
    {
        // a text cell that starts with = + - @ (or a control character) would be run as a formula by Excel: neutralise it
        if (cell.Length > 0 && (cell[0] is '=' or '+' or '-' or '@' or '\t' or '\r') && !IsPlainNumber(cell))
            cell = "'" + cell;

        return cell.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 ? "\"" + cell.Replace("\"", "\"\"") + "\"" : cell;
    }

    // negative amounts like -12.50 are numbers, not formulas
    private static bool IsPlainNumber(string s) => decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out _);
}
