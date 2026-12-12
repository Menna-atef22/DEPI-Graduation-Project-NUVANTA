using Microsoft.AspNetCore.Authorization;

namespace Nuvanta.API.Authorization;

/// <summary>
/// Usage: <c>[HasPermission("Budget.View")]</c>, or several names (any one is enough):
/// <c>[HasPermission("Request.View", "Approval.View")]</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HasPermissionAttribute : AuthorizeAttribute
{
    /// <summary>The prefix of the policy names this attribute creates.</summary>
    public const string PolicyPrefix = "perm:";

    /// <summary>
    /// Requires the signed-in user to hold at least one of the given permissions.
    /// </summary>
    /// <param name="permissions">The accepted permission names (any one is enough).</param>
    public HasPermissionAttribute(params string[] permissions)
    {
        Policy = PolicyPrefix + string.Join('|', permissions);
    }
}
