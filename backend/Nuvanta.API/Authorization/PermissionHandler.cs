using Microsoft.AspNetCore.Authorization;
using Nuvanta.Application.Common.Security;

namespace Nuvanta.API.Authorization;

/// <summary>Succeeds when the user has at least one permission claim that the endpoint asks for. This is the server-side check behind every <c>[HasPermission]</c> attribute.</summary>
public sealed class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    /// <inheritdoc />
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var granted = context.User.FindAll(NuvantaClaimTypes.Permission).Select(c => c.Value);
        if (granted.Intersect(requirement.AnyOf, StringComparer.OrdinalIgnoreCase).Any())
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
