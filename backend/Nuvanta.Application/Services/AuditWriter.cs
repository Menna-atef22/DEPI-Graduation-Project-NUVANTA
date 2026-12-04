using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Services;

public sealed class AuditWriter : IAuditWriter
{
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;

    public AuditWriter(IUnitOfWork uow, ICurrentUserService currentUser)
    {
        _uow = uow;
        _currentUser = currentUser;
    }

    public async Task WriteAsync(AuditEntry entry, CancellationToken ct = default)
    {
        // Audit rows are company-scoped; anonymous callers (login, forgot-password) have no company.
        if (_currentUser.CompanyId is not int companyId) return;

        await _uow.Repository<AuditLog>().AddAsync(new AuditLog
        {
            CompanyID = companyId,
            UserID = _currentUser.UserId,
            ActionType = Trim(entry.ActionType, 100),
            EntityType = Trim(entry.EntityType, 100),
            EntityID = entry.EntityId,
            OldValues = AuditRedactor.Redact(entry.OldValues),
            NewValues = AuditRedactor.Redact(entry.NewValues),
            IPAddress = _currentUser.IpAddress,
            CorrelationID = _currentUser.CorrelationId,
            CreatedAt = DateTime.UtcNow
        }, ct);
        await _uow.SaveChangesAsync(ct);
    }

    private static string Trim(string value, int max) => value.Length <= max ? value : value[..max];
}
