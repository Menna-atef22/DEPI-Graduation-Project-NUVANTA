#pragma warning disable CS1591 // property names are self-describing; the types are documented
namespace Nuvanta.Application.DTOs;

/// <summary>The result of checking one database table.</summary>
public class TableProbeDto
{
    public string Table { get; set; } = string.Empty;
    public bool Ok { get; set; }
    public int RowCount { get; set; }
    public string? Error { get; set; }
}

/// <summary>The result of the database health check.</summary>
public class DatabaseHealthDto
{
    public bool CanConnect { get; set; }
    public int TablesChecked => Tables.Count;
    public int TablesOk => Tables.Count(t => t.Ok);
    public int TablesFailed => Tables.Count(t => !t.Ok);
    public List<TableProbeDto> Tables { get; set; } = new();
}
