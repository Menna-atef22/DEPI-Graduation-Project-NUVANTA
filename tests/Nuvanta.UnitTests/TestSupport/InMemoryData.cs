using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.Extensions.Options;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.UnitTests.TestSupport;

/// <summary>Generic in-memory unit of work for service tests: one list per entity type, auto identity on Add.</summary>
public sealed class InMemoryUnitOfWork : IUnitOfWork
{
    private readonly Dictionary<Type, IList> _lists = new();
    public int TransactionsRun { get; private set; }

    public List<T> Set<T>() where T : class
    {
        if (!_lists.TryGetValue(typeof(T), out var list)) _lists[typeof(T)] = list = new List<T>();
        return (List<T>)list;
    }

    public IGenericRepository<T> Repository<T>() where T : class => new Repo<T>(Set<T>());
    public Task<int> SaveChangesAsync(CancellationToken ct = default) => Task.FromResult(1);

    public Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action, CancellationToken ct = default)
    {
        TransactionsRun++;
        return action();
    }

    private sealed class Repo<T> : IGenericRepository<T> where T : class
    {
        private readonly List<T> _list;
        // the key is "<TypeName>ID" (BudgetID) or, when the table names it differently, the first int property ending in ID (AllocationID)
        private static readonly PropertyInfo? Key = typeof(T).GetProperty(typeof(T).Name + "ID")
            ?? typeof(T).GetProperties().FirstOrDefault(p => p.PropertyType == typeof(int) && p.Name.EndsWith("ID", StringComparison.Ordinal));
        public Repo(List<T> list) => _list = list;

        public Task<T?> GetByIdAsync(int id, CancellationToken ct = default)
            => Task.FromResult(_list.FirstOrDefault(e => Key != null && (int)Key.GetValue(e)! == id));
        // composite keys (UserRole): the int properties ending in ID, in declaration order, are the key
        public Task<T?> GetByKeysAsync(object[] keyValues, CancellationToken ct = default)
        {
            var props = typeof(T).GetProperties().Where(p => p.PropertyType == typeof(int) && p.Name.EndsWith("ID", StringComparison.Ordinal)).Take(keyValues.Length).ToArray();
            return Task.FromResult(props.Length != keyValues.Length ? default
                : _list.FirstOrDefault(e => props.Select((p, i) => (int)p.GetValue(e)! == Convert.ToInt32(keyValues[i])).All(match => match)));
        }
        public Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<T>>(_list.ToList());
        public Task<IReadOnlyList<T>> FindAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default, params Expression<Func<T, object?>>[] includes)
            => Task.FromResult<IReadOnlyList<T>>(_list.Where(predicate.Compile()).ToList());
        public Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default, params Expression<Func<T, object?>>[] includes)
            => Task.FromResult(_list.FirstOrDefault(predicate.Compile()));
        public Task<PageOf<T>> GetPageAsync(Expression<Func<T, bool>> predicate, Func<IQueryable<T>, IOrderedQueryable<T>> order, int page, int pageSize, CancellationToken ct = default)
        {
            var filtered = _list.Where(predicate.Compile()).AsQueryable();
            var items = order(filtered).Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return Task.FromResult(new PageOf<T>(items, filtered.Count()));
        }
        public Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default) => Task.FromResult(_list.Any(predicate.Compile()));
        public Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default)
            => Task.FromResult(predicate is null ? _list.Count : _list.Count(predicate.Compile()));

        public Task AddAsync(T entity, CancellationToken ct = default)
        {
            if (Key is not null && (int)Key.GetValue(entity)! == 0)
                Key.SetValue(entity, _list.Count == 0 ? 1 : _list.Max(e => (int)Key.GetValue(e)!) + 1);
            _list.Add(entity);
            return Task.CompletedTask;
        }
        public Task AddRangeAsync(IEnumerable<T> entities, CancellationToken ct = default)
        {
            foreach (var e in entities) AddAsync(e, ct);
            return Task.CompletedTask;
        }
        public void Update(T entity) { }
        public void Remove(T entity) => _list.Remove(entity);
    }
}

public sealed class FakeUser : ICurrentUserService
{
    public int? UserId { get; set; }
    public int? CompanyId { get; set; } = 1;
    public int? BranchId => null;
    public int? DepartmentId { get; set; }
    public string? Email => null;
    public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
    public IReadOnlyList<string> Permissions { get; set; } = Array.Empty<string>();
    public bool IsAuthenticated => UserId.HasValue;
    public string? IpAddress => null;
    public string? CorrelationId => null;
}

public static class Opts
{
    public static IOptions<T> Of<T>(T value) where T : class => Microsoft.Extensions.Options.Options.Create(value);
}

public sealed class RecordingNotifications : INotificationService
{
    public List<(int CompanyId, int[] UserIds, string Type, string? EntityType, int? EntityId)> Sent { get; } = new();

    public Task NotifyAsync(int companyId, IEnumerable<int> userIds, string type, string title, string message,
        string? entityType, int? entityId, CancellationToken ct = default)
    {
        Sent.Add((companyId, userIds.ToArray(), type, entityType, entityId));
        return Task.CompletedTask;
    }

    public Task<Nuvanta.Application.DTOs.PagedResult<NotificationDto>> GetMineAsync(bool unreadOnly, int page, int pageSize, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<int> CountUnreadAsync(CancellationToken ct = default) => throw new NotSupportedException();
    public Task<Nuvanta.Application.Services.Result> MarkReadAsync(int id, CancellationToken ct = default) => throw new NotSupportedException();
}

/// <summary>A data scope fixed by the test (the real one reads roles from the database).</summary>
public sealed class FixedScope : Nuvanta.Application.Common.Security.IDataScopeService
{
    private readonly Nuvanta.Application.Common.Security.DataScope _scope;
    public FixedScope(Nuvanta.Application.Common.Security.DataScope scope) => _scope = scope;
    public Task<Nuvanta.Application.Common.Security.DataScope> GetAsync(CancellationToken ct = default) => Task.FromResult(_scope);
}

public static class Scopes
{
    public static FixedScope At(Nuvanta.Application.Common.Security.DataScopeLevel level, int userId, IEnumerable<int>? departments = null, params string[] permissions)
        => new(new Nuvanta.Application.Common.Security.DataScope(level, userId, new HashSet<int>(departments ?? Array.Empty<int>()), permissions));

    /// <summary>Company scope: sees every record of the company (what the older service tests assume).</summary>
    public static FixedScope WholeCompany(int userId = 1, params string[] permissions)
        => At(Nuvanta.Application.Common.Security.DataScopeLevel.Company, userId, null, permissions);
}
