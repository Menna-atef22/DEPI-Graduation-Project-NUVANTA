using Microsoft.AspNetCore.Authorization;

namespace Nuvanta.API.Authorization;

/// <summary>Requires the caller's JWT to carry at least one of the listed <c>permission</c> claims.</summary>
public sealed class PermissionRequirement : IAuthorizationRequirement
{
    /// <summary>
    /// Creates a requirement.
    /// </summary>
    /// <param name="anyOf">The accepted permissions.</param>
    public PermissionRequirement(IReadOnlyList<string> anyOf) => AnyOf = anyOf;
    /// <summary>The permissions of which the user needs at least one.</summary>
    public IReadOnlyList<string> AnyOf { get; }
}
