using Microsoft.AspNetCore.Authorization;

namespace Nuvanta.API.Authorization;

/// <summary>Requires the caller's JWT to carry at least one of the listed <c>permission</c> claims.</summary>
public sealed class PermissionRequirement : IAuthorizationRequirement
{
    public PermissionRequirement(IReadOnlyList<string> anyOf) => AnyOf = anyOf;
    public IReadOnlyList<string> AnyOf { get; }
}
