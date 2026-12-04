using Microsoft.AspNetCore.Authorization;
using Nuvanta.Application.Common.Security;

namespace Nuvanta.API.Authorization;

public sealed class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var granted = context.User.FindAll(NuvantaClaimTypes.Permission).Select(c => c.Value);
        if (granted.Intersect(requirement.AnyOf, StringComparer.OrdinalIgnoreCase).Any())
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
