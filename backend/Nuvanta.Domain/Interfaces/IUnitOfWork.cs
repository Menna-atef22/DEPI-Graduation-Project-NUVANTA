namespace Nuvanta.Domain.Interfaces;

/// <summary>Groups repository work into one saved, optionally transactional, unit. Services use it so that multi-record financial operations succeed or fail together.</summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Gets the repository of an entity type.
    /// </summary>
    /// <typeparam name="T">The entity type.</typeparam>
    /// <returns>The repository for <typeparamref name="T"/>.</returns>
    IGenericRepository<T> Repository<T>() where T : class;
    /// <summary>
    /// Writes all tracked changes to the database.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The number of rows written.</returns>
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    /// <summary>
    /// Runs an action inside one database transaction, retrying safely, and commits only if it finishes without an exception.
    /// </summary>
    /// <param name="action">The work to run.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <typeparam name="T">The result type of the action.</typeparam>
    /// <returns>The value returned by the action.</returns>
    Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action, CancellationToken ct = default);
}
