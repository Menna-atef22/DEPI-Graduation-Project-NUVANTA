using System.Linq.Expressions;

namespace Nuvanta.Domain.Interfaces;

/// <summary>
/// Generic repository. Read methods (GetAll / Find / FirstOrDefault) return NO-TRACKING results.
/// To update an entity: load it with GetByIdAsync (tracked), change it, then call IUnitOfWork.SaveChangesAsync.
/// </summary>
public interface IGenericRepository<T> where T : class
{
    Task<T?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<T?> GetByKeysAsync(object[] keyValues, CancellationToken ct = default);

    Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default);

    Task<IReadOnlyList<T>> FindAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken ct = default,
        params Expression<Func<T, object?>>[] includes);

    Task<T?> FirstOrDefaultAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken ct = default,
        params Expression<Func<T, object?>>[] includes);

    /// <summary>
    /// One page, counted and cut in the database (no tracking): the filter, the ordering, Skip and Take all run in SQL, so a
    /// list with a million rows still reads only one page. <paramref name="page"/> starts at 1.
    /// </summary>
    Task<PageOf<T>> GetPageAsync(
        Expression<Func<T, bool>> predicate,
        Func<IQueryable<T>, IOrderedQueryable<T>> order,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);
    Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default);

    Task AddAsync(T entity, CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<T> entities, CancellationToken ct = default);
    void Update(T entity);
    void Remove(T entity);
}

/// <summary>A page of rows plus how many rows matched in total.</summary>
public sealed record PageOf<T>(IReadOnlyList<T> Items, int TotalCount);
