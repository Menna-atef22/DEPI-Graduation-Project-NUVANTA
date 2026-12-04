namespace Nuvanta.Application.Interfaces;

public sealed record AuditEntry(
    string ActionType,
    string EntityType,
    int? EntityId,
    string? OldValues = null,
    string? NewValues = null);

/// <summary>Writes an immutable audit row for the authenticated actor. Secrets are redacted before storage.</summary>
public interface IAuditWriter
{
    Task WriteAsync(AuditEntry entry, CancellationToken ct = default);
}
