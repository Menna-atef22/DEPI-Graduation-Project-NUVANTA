#pragma warning disable CS1591 // property names are self-describing; the types are documented
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Nuvanta.Domain.Interfaces;
using Nuvanta.Infrastructure.Persistence;

namespace Nuvanta.Infrastructure.Repositories;

/// <summary>A repository over one entity type backed by the EF Core context.</summary>
/// <typeparam name="T">The entity type.</typeparam>
public class GenericRepository<T> : IGenericRepository<T> where T : class
{
    protected readonly NuvantaDbContext Db;
    protected readonly DbSet<T> Set;

    /// <summary>
    /// Creates the repository.
    /// </summary>
    /// <param name="db">The database context.</param>
    public GenericRepository(NuvantaDbContext db)
    {
        Db = db;
        Set = db.Set<T>();
    }

    /// <inheritdoc />
    public async Task<T?> GetByIdAsync(int id, CancellationToken ct = default)
        => await Set.FindAsync(new object[] { id }, ct);

    /// <inheritdoc />
    public async Task<T?> GetByKeysAsync(object[] keyValues, CancellationToken ct = default)
        => await Set.FindAsync(keyValues, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default)
        => await Set.AsNoTracking().ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<T>> FindAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken ct = default,
        params Expression<Func<T, object?>>[] includes)
        => await Apply(includes).Where(predicate).ToListAsync(ct);

    /// <inheritdoc />
    public async Task<T?> FirstOrDefaultAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken ct = default,
        params Expression<Func<T, object?>>[] includes)
        => await Apply(includes).FirstOrDefaultAsync(predicate, ct);

    /// <summary>Reads one page of entities, with the total count, using a filter, an ordering and optional related data.</summary>
    public async Task<PageOf<T>> GetPageAsync(
        Expression<Func<T, bool>> predicate,
        Func<IQueryable<T>, IOrderedQueryable<T>> order,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var filtered = Set.AsNoTracking().Where(predicate);
        var total = await filtered.CountAsync(ct);
        var items = await order(filtered).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PageOf<T>(items, total);
    }

    /// <inheritdoc />
    public Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
        => Set.AnyAsync(predicate, ct);

    /// <inheritdoc />
    public Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default)
        => predicate is null ? Set.CountAsync(ct) : Set.CountAsync(predicate, ct);

    /// <inheritdoc />
    public async Task AddAsync(T entity, CancellationToken ct = default) => await Set.AddAsync(entity, ct);
    /// <inheritdoc />
    public Task AddRangeAsync(IEnumerable<T> entities, CancellationToken ct = default) => Set.AddRangeAsync(entities, ct);
    /// <inheritdoc />
    public void Update(T entity) => Set.Update(entity);
    /// <inheritdoc />
    public void Remove(T entity) => Set.Remove(entity);

    private IQueryable<T> Apply(Expression<Func<T, object?>>[] includes)
    {
        IQueryable<T> q = Set.AsNoTracking();
        foreach (var include in includes) q = q.Include(include);
        return q;
    }
}
