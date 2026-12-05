using System.Linq.Expressions;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.UnitTests;

public class AuditTests
{
    [Fact]
    public void Redactor_masks_secret_values_but_keeps_the_rest()
    {
        var json = "{\"email\":\"a@b.com\",\"password\":\"P@ssw0rd!\",\"refreshToken\":\"abc\",\"amount\":10}";
        var redacted = AuditRedactor.Redact(json)!;

        Assert.DoesNotContain("P@ssw0rd!", redacted);
        Assert.DoesNotContain("abc", redacted);
        Assert.Contains("a@b.com", redacted);
        Assert.Contains("\"amount\":10", redacted);
    }

    [Fact]
    public async Task Writer_stores_actor_company_and_redacted_values()
    {
        var uow = new CaptureUow();
        var writer = new AuditWriter(uow, new Caller { CompanyId = 7, UserId = 42, CorrelationId = "trace-1" });

        await writer.WriteAsync(new AuditEntry("Users.Create", "Users", 5, null, "{\"password\":\"secret\",\"name\":\"x\"}"));

        var row = Assert.Single(uow.Rows);
        Assert.Equal(7, row.CompanyID);
        Assert.Equal(42, row.UserID);
        Assert.Equal(5, row.EntityID);
        Assert.Equal("trace-1", row.CorrelationID);
        Assert.DoesNotContain("secret", row.NewValues);
        Assert.NotNull(row.CreatedAt);
        Assert.Equal(1, uow.Saves);
    }

    [Fact]
    public async Task Writer_skips_anonymous_callers_without_a_company()
    {
        var uow = new CaptureUow();
        await new AuditWriter(uow, new Caller()).WriteAsync(new AuditEntry("Auth.Login", "Auth", null));
        Assert.Empty(uow.Rows);
    }

    private sealed class Caller : ICurrentUserService
    {
        public int? UserId { get; set; }
        public int? CompanyId { get; set; }
        public int? BranchId => null;
        public int? DepartmentId => null;
        public string? Email => null;
        public IReadOnlyList<string> Roles => Array.Empty<string>();
        public IReadOnlyList<string> Permissions => Array.Empty<string>();
        public bool IsAuthenticated => UserId.HasValue;
        public string? IpAddress => "127.0.0.1";
        public string? CorrelationId { get; set; }
    }

    private sealed class CaptureUow : IUnitOfWork
    {
        public List<AuditLog> Rows { get; } = new();
        public int Saves { get; private set; }
        public IGenericRepository<T> Repository<T>() where T : class => new Repo<T>(this);
        public Task<int> SaveChangesAsync(CancellationToken ct = default) { Saves++; return Task.FromResult(1); }
        public Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action, CancellationToken ct = default) => action();

        private sealed class Repo<T> : IGenericRepository<T> where T : class
        {
            private readonly CaptureUow _owner;
            public Repo(CaptureUow owner) => _owner = owner;
            public Task AddAsync(T entity, CancellationToken ct = default)
            {
                if (entity is AuditLog log) _owner.Rows.Add(log);
                return Task.CompletedTask;
            }
            public Task<T?> GetByIdAsync(int id, CancellationToken ct = default) => throw new NotSupportedException();
            public Task<T?> GetByKeysAsync(object[] keyValues, CancellationToken ct = default) => throw new NotSupportedException();
            public Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default) => throw new NotSupportedException();
            public Task<IReadOnlyList<T>> FindAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default, params Expression<Func<T, object?>>[] includes) => throw new NotSupportedException();
            public Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default, params Expression<Func<T, object?>>[] includes) => throw new NotSupportedException();
            public Task<PageOf<T>> GetPageAsync(Expression<Func<T, bool>> predicate, Func<IQueryable<T>, IOrderedQueryable<T>> order, int page, int pageSize, CancellationToken ct = default) => throw new NotSupportedException();
            public Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default) => throw new NotSupportedException();
            public Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default) => throw new NotSupportedException();
            public Task AddRangeAsync(IEnumerable<T> entities, CancellationToken ct = default) => throw new NotSupportedException();
            public void Update(T entity) => throw new NotSupportedException();
            public void Remove(T entity) => throw new NotSupportedException();
        }
    }
}
