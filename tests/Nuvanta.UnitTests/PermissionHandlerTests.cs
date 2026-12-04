using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Nuvanta.API.Authorization;

namespace Nuvanta.UnitTests;

public class PermissionHandlerTests
{
    private static async Task<bool> Evaluate(ClaimsPrincipal user, params string[] required)
    {
        var requirement = new PermissionRequirement(required);
        var ctx = new AuthorizationHandlerContext(new[] { requirement }, user, null);
        await new PermissionHandler().HandleAsync(ctx);
        return ctx.HasSucceeded;
    }

    private static ClaimsPrincipal UserWith(params string[] permissions) =>
        new(new ClaimsIdentity(permissions.Select(p => new Claim("permission", p)), "test"));

    [Fact]
    public async Task Succeeds_when_user_has_the_permission() =>
        Assert.True(await Evaluate(UserWith("Budget.View"), "Budget.View"));

    [Fact]
    public async Task Fails_when_user_lacks_the_permission() =>
        Assert.False(await Evaluate(UserWith("Request.View"), "Budget.Approve"));

    [Fact]
    public async Task Succeeds_when_any_of_several_permissions_matches() =>
        Assert.True(await Evaluate(UserWith("Approval.View"), "Request.View", "Approval.View"));

    [Fact]
    public async Task Permission_match_ignores_case() =>
        Assert.True(await Evaluate(UserWith("budget.view"), "Budget.View"));

    [Fact]
    public async Task Fails_for_user_without_any_permission_claims() =>
        Assert.False(await Evaluate(UserWith(), "Budget.View"));

    [Fact]
    public async Task Policy_provider_builds_policy_from_attribute_name()
    {
        var provider = new PermissionPolicyProvider(Microsoft.Extensions.Options.Options.Create(new AuthorizationOptions()));
        var policy = await provider.GetPolicyAsync(new HasPermissionAttribute("A.One", "B.Two").Policy!);
        var requirement = Assert.Single(policy!.Requirements.OfType<PermissionRequirement>());
        Assert.Equal(new[] { "A.One", "B.Two" }, requirement.AnyOf);
    }
}
