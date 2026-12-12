using Nuvanta.Domain.Authentication;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;

namespace Nuvanta.Infrastructure.Persistence;

/// <summary>
/// Audit trail with the OLD and NEW value of every change (FR-SYS-003, FR-BUD-006): after each successful save, one
/// <see cref="AuditLog"/> row per added / changed / deleted business record is written in the same database transaction
/// as the change itself, holding only the properties that changed. Secrets (password hashes, tokens) are masked, and
/// noise that is not a business change (last login time, row versions, ...) is ignored.
/// </summary>
public sealed class AuditSaveChangesInterceptor : SaveChangesInterceptor
{
    // not audited: the log itself, notifications, tokens, derived balances and the immutable line / child tables
    private static readonly HashSet<string> Skipped = new(StringComparer.Ordinal)
    {
        nameof(AuditLog), nameof(Notification), nameof(RefreshToken), nameof(PasswordResetToken), nameof(InventoryBalance),
        nameof(AttachmentContent), nameof(LedgerEntryLine), nameof(SupplierInvoiceItem), nameof(PurchaseOrderItem), nameof(GoodsReceiptItem), nameof(PaymentAllocation),
    };
    // changes to these columns alone are not a business event
    private static readonly HashSet<string> Noise = new(StringComparer.Ordinal) { "RowVersion", "LastLoginAt", "FailedLoginCount", "UpdatedAt", "LastCommitmentAt", "LastUpdatedAt" };
    private static readonly Regex Secret = new("password|token|secret|hash", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    private sealed record Pending(EntityEntry Entry, string Action, int CompanyId, int? EntityId, string? Old, string? New);

    private readonly ICurrentUserService _user;
    private readonly ILogger<AuditSaveChangesInterceptor> _logger;
    private List<Pending> _pending = new();
    private bool _writing;

    /// <summary>
    /// Creates the interceptor.
    /// </summary>
    /// <param name="user">The current user.</param>
    /// <param name="logger">The logger.</param>
    public AuditSaveChangesInterceptor(ICurrentUserService user, ILogger<AuditSaveChangesInterceptor> logger)
    {
        _user = user;
        _logger = logger;
    }

    /// <inheritdoc />
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return result;
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Capture(eventData.Context);
        return ValueTask.FromResult(result);
    }

    /// <inheritdoc />
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Write(eventData.Context);
        return result;
    }

    /// <inheritdoc />
    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        await WriteAsync(eventData.Context, cancellationToken);
        return result;
    }

    /// <inheritdoc />
    public override void SaveChangesFailed(DbContextErrorEventData eventData) => _pending = new();
    /// <inheritdoc />
    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _pending = new();
        return Task.CompletedTask;
    }

    private void Capture(DbContext? context)
    {
        if (context is null || _writing) return;
        _pending = new();
        context.ChangeTracker.DetectChanges();

        foreach (var entry in context.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToList())
        {
            var type = entry.Metadata.ClrType;
            if (Skipped.Contains(type.Name)) continue;

            string? oldJson = null, newJson = null;
            switch (entry.State)
            {
                case EntityState.Added:
                    newJson = Serialize(entry.Properties.Where(p => !Noise.Contains(p.Metadata.Name)), p => p.CurrentValue);
                    break;
                case EntityState.Deleted:
                    oldJson = Serialize(entry.Properties.Where(p => !Noise.Contains(p.Metadata.Name)), p => p.OriginalValue);
                    break;
                case EntityState.Modified:
                    var changed = entry.Properties.Where(p => p.IsModified && !Noise.Contains(p.Metadata.Name)
                                                              && !Equals(p.OriginalValue, p.CurrentValue)).ToList();
                    if (changed.Count == 0) continue;   // only noise changed
                    oldJson = Serialize(changed, p => p.OriginalValue);
                    newJson = Serialize(changed, p => p.CurrentValue);
                    break;
            }

            var companyId = (entry.Properties.FirstOrDefault(p => p.Metadata.Name == "CompanyID")?.CurrentValue as int?) ?? _user.CompanyId;
            if (companyId is null) continue;   // an audit row always belongs to a company

            _pending.Add(new Pending(entry, entry.State switch { EntityState.Added => "CREATE", EntityState.Deleted => "DELETE", _ => "UPDATE" },
                companyId.Value, entry.State == EntityState.Added ? null : KeyOf(entry), oldJson, newJson));
        }
    }

    private void Write(DbContext? context)
    {
        if (!TryTake(context, out var logs)) return;
        _writing = true;
        try { context!.Set<AuditLog>().AddRange(logs); context.SaveChanges(); }
        catch (Exception ex) { _logger.LogError(ex, "The audit rows of a save could not be written."); }
        finally { _writing = false; }
    }

    private async Task WriteAsync(DbContext? context, CancellationToken ct)
    {
        if (!TryTake(context, out var logs)) return;
        _writing = true;
        try { context!.Set<AuditLog>().AddRange(logs); await context.SaveChangesAsync(ct); }
        catch (Exception ex) { _logger.LogError(ex, "The audit rows of a save could not be written."); }
        finally { _writing = false; }
    }

    private bool TryTake(DbContext? context, out List<AuditLog> logs)
    {
        logs = new();
        if (context is null || _writing || _pending.Count == 0) return false;
        var now = DateTime.UtcNow;
        foreach (var p in _pending)
        {
            logs.Add(new AuditLog
            {
                CompanyID = p.CompanyId,
                UserID = _user.UserId,
                ActionType = p.Action,
                EntityType = p.Entry.Metadata.ClrType.Name,
                EntityID = p.EntityId ?? KeyOf(p.Entry),   // an inserted row has its identity key only after the save
                OldValues = AuditRedactor.Redact(p.Old),
                NewValues = AuditRedactor.Redact(p.New),
                IPAddress = _user.IpAddress,
                CorrelationID = _user.CorrelationId,
                CreatedAt = now,
            });
        }
        _pending = new();
        return true;
    }

    private static int? KeyOf(EntityEntry entry)
    {
        var key = entry.Metadata.FindPrimaryKey();
        if (key is null || key.Properties.Count != 1) return null;
        return entry.Property(key.Properties[0].Name).CurrentValue as int?;
    }

    private static string Serialize(IEnumerable<PropertyEntry> properties, Func<PropertyEntry, object?> pick)
        => JsonSerializer.Serialize(properties.ToDictionary(p => p.Metadata.Name,
            p => Secret.IsMatch(p.Metadata.Name) ? "***" : Clean(pick(p))), Json);

    // byte[] (row versions) and similar are not readable in a log
    private static object? Clean(object? value) => value is byte[] ? "(binary)" : value;
}
