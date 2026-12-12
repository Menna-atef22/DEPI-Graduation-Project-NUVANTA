namespace Nuvanta.Domain.Exceptions;

/// <summary>
/// A unique index refused the save: the record (or one it conflicts with) already exists, usually because two people did
/// the same thing at once. The API answers 409 Conflict.
/// </summary>
public sealed class UniqueViolationException : Exception
{
    /// <summary>Wraps the persistence error raised when a unique index or key would be duplicated.</summary>
    /// <param name="inner">The original database exception.</param>
    public UniqueViolationException(Exception inner)
        : base("This record already exists or conflicts with another one that was just created. Reload and check.", inner) { }
}
