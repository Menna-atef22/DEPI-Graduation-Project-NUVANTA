using Microsoft.AspNetCore.Authorization;

namespace Nuvanta.API.Authorization;

/// <summary>
/// Usage: <c>[HasPermission("Budget.View")]</c>, or several names (any one is enough):
/// <c>[HasPermission("Request.View", "Approval.View")]</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HasPermissionAttribute : AuthorizeAttribute
{
    public const string PolicyPrefix = "perm:";

    public HasPermissionAttribute(params string[] permissions)
    {
        Policy = PolicyPrefix + string.Join('|', permissions);
    }
}
