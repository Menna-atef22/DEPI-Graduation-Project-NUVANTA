namespace Nuvanta.Application.Interfaces;

/// <summary>What to write to the audit log: the action, the entity it touched and optional before/after values.</summary>
public sealed record AuditEntry(
    string ActionType,
    string EntityType,
    int? EntityId,
    string? OldValues = null,
    string? NewValues = null);

/// <summary>Writes an immutable audit row for the authenticated actor. Secrets are redacted before storage.</summary>
public interface IAuditWriter
{
    /// <summary>
    /// Writes one audit row for the current user.
    /// </summary>
    Task WriteAsync(AuditEntry entry, CancellationToken ct = default);
}
