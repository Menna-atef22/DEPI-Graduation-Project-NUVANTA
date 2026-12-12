namespace Nuvanta.Domain.Exceptions;

/// <summary>
/// Two people changed the same record at the same time and this change lost the race (optimistic concurrency).
/// The caller should reload and try again; the API answers 409 Conflict.
/// </summary>
public sealed class ConcurrencyConflictException : Exception
{
    /// <summary>Wraps the persistence error raised when two users changed the same row at once.</summary>
    /// <param name="inner">The original concurrency exception.</param>
    public ConcurrencyConflictException(Exception inner)
        : base("The record was changed by someone else at the same time. Reload and try again.", inner) { }
}
