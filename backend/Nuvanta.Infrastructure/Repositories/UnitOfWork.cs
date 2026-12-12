using Nuvanta.Domain.Interfaces;
using Nuvanta.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace Nuvanta.Infrastructure.Repositories;

/// <summary>The unit of work over the EF Core context. It hands out repositories and runs transactions.</summary>
public class UnitOfWork : IUnitOfWork
{
    private readonly NuvantaDbContext _db;
    private readonly Dictionary<Type, object> _repositories = new();

    /// <summary>
    /// Creates the unit of work.
    /// </summary>
    /// <param name="db">The database context.</param>
    public UnitOfWork(NuvantaDbContext db) => _db = db;

    /// <inheritdoc />
    public async Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action, CancellationToken ct = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(ct);
            var result = await action();
            await transaction.CommitAsync(ct);
            return result;
        });
    }

    /// <inheritdoc />
    public IGenericRepository<T> Repository<T>() where T : class
    {
        if (!_repositories.TryGetValue(typeof(T), out var repo))
        {
            repo = new GenericRepository<T>(_db);
            _repositories[typeof(T)] = repo;
        }
        return (IGenericRepository<T>)repo;
    }

    /// <inheritdoc />
    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            return await _db.SaveChangesAsync(ct);
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException ex)
        {
            // someone else changed the same row first (rowversion mismatch): surface it as a domain conflict
            throw new Nuvanta.Domain.Exceptions.ConcurrencyConflictException(ex);
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            // a unique index or constraint refused the row (2601 / 2627)
            throw new Nuvanta.Domain.Exceptions.UniqueViolationException(ex);
        }
    }
}
