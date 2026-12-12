using System.Linq.Expressions;

namespace Nuvanta.Domain.Interfaces;

/// <summary>
/// Generic repository. Read methods (GetAll / Find / FirstOrDefault) return NO-TRACKING results.
/// To update an entity: load it with GetByIdAsync (tracked), change it, then call IUnitOfWork.SaveChangesAsync.
/// </summary>
public interface IGenericRepository<T> where T : class
{
    /// <summary>
    /// Finds an entity by its integer primary key.
    /// </summary>
    /// <param name="id">The primary key value.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The entity, or <c>null</c> when there is none.</returns>
    Task<T?> GetByIdAsync(int id, CancellationToken ct = default);
    /// <summary>
    /// Finds an entity by a composite primary key.
    /// </summary>
    /// <param name="keyValues">The key values in key order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The entity, or <c>null</c> when there is none.</returns>
    Task<T?> GetByKeysAsync(object[] keyValues, CancellationToken ct = default);

    /// <summary>
    /// Loads every entity of the type.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>All rows, read-only.</returns>
    Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Loads the entities that match a filter, with optional related data, ordering and paging.</summary>
    Task<IReadOnlyList<T>> FindAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken ct = default,
        params Expression<Func<T, object?>>[] includes);

    /// <summary>Returns the first entity that matches a filter, optionally including related data.</summary>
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

    /// <summary>
    /// Checks whether at least one entity matches.
    /// </summary>
    /// <param name="predicate">The filter.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>true</c> when a match exists.</returns>
    Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);
    /// <summary>
    /// Counts the entities that match a filter (all of them when no filter is given).
    /// </summary>
    /// <param name="predicate">Optional filter.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The number of matching rows.</returns>
    Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default);

    /// <summary>
    /// Starts tracking a new entity. It is written when the unit of work saves.
    /// </summary>
    /// <param name="entity">The entity to add.</param>
    /// <param name="ct">Cancellation token.</param>
    Task AddAsync(T entity, CancellationToken ct = default);
    /// <summary>
    /// Starts tracking several new entities.
    /// </summary>
    /// <param name="entities">The entities to add.</param>
    /// <param name="ct">Cancellation token.</param>
    Task AddRangeAsync(IEnumerable<T> entities, CancellationToken ct = default);
    /// <summary>
    /// Marks an entity as modified.
    /// </summary>
    /// <param name="entity">The entity to update.</param>
    void Update(T entity);
    /// <summary>
    /// Marks an entity for deletion.
    /// </summary>
    /// <param name="entity">The entity to remove.</param>
    void Remove(T entity);
}

/// <summary>A page of rows plus how many rows matched in total.</summary>
public sealed record PageOf<T>(IReadOnlyList<T> Items, int TotalCount);
