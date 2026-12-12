using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Nuvanta.API.Authorization;

/// <summary>Builds a policy on demand for every <c>perm:A|B</c> name so no policy needs to be pre-registered.</summary>
public sealed class PermissionPolicyProvider : DefaultAuthorizationPolicyProvider
{
    /// <summary>
    /// Creates the provider.
    /// </summary>
    /// <param name="options">The standard authorization options.</param>
    public PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : base(options) { }

    /// <inheritdoc />
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(HasPermissionAttribute.PolicyPrefix, StringComparison.Ordinal))
        {
            var names = policyName[HasPermissionAttribute.PolicyPrefix.Length..]
                .Split('|', StringSplitOptions.RemoveEmptyEntries);
            return new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(names))
                .Build();
        }
        return await base.GetPolicyAsync(policyName);
    }
}
