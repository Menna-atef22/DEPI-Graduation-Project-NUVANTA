using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Nuvanta.IntegrationTests;

/// <summary>
/// NFR-SEC-01 / Stage 8: every endpoint is tested for "no token" and "a signed-in user without the permission".
/// The endpoint list comes from the running application itself, so a new endpoint without a guard fails here.
/// </summary>
public class EveryEndpointIsGuardedTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public EveryEndpointIsGuardedTests(ApiFactory factory) => _factory = factory;

    private sealed record Operation(string Method, string Path, bool Anonymous, bool NeedsPermission);

    private IReadOnlyList<Operation> Operations()
    {
        var source = _factory.Services.GetRequiredService<EndpointDataSource>();
        var list = new List<Operation>();
        foreach (var endpoint in source.Endpoints.OfType<RouteEndpoint>())
        {
            var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods;
            var path = endpoint.RoutePattern.RawText;
            if (methods is null || path is null || !path.StartsWith("api/", StringComparison.OrdinalIgnoreCase)) continue;
            var anonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
            var needsPermission = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(a => a.Policy is not null);
            foreach (var method in methods) list.Add(new Operation(method, "/" + Regex.Replace(path, @"\{[^}]+\}", "1"), anonymous, needsPermission));
        }
        return list;
    }

    [Fact]
    public void The_application_exposes_the_endpoints_the_tests_will_check()
        => Assert.True(Operations().Count >= 120, $"only {Operations().Count} endpoints found");

    [Fact]
    public async Task Every_endpoint_that_is_not_public_refuses_a_request_without_a_token()
    {
        var client = _factory.CreateClient();
        var leaks = new List<string>();
        foreach (var op in Operations().Where(o => !o.Anonymous))
        {
            var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(op.Method), op.Path));
            if (response.StatusCode != HttpStatusCode.Unauthorized) leaks.Add($"{op.Method} {op.Path} -> {(int)response.StatusCode}");
        }
        Assert.True(leaks.Count == 0, "Reachable without a token:\n" + string.Join("\n", leaks));
    }

    [Fact]
    public async Task Every_endpoint_that_needs_a_permission_refuses_a_signed_in_user_who_has_none()
    {
        var client = _factory.ClientFor(7, 1);   // a valid token, company 1, no permission claims at all
        var open = new List<string>();
        foreach (var op in Operations().Where(o => o.NeedsPermission))
        {
            var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(op.Method), op.Path));
            if (response.StatusCode != HttpStatusCode.Forbidden) open.Add($"{op.Method} {op.Path} -> {(int)response.StatusCode}");
        }
        Assert.True(open.Count == 0, "Answered a user with no permission:\n" + string.Join("\n", open));
    }

    [Fact]
    public async Task Every_signed_in_only_endpoint_is_deliberate_and_limited_to_the_users_own_data()
    {
        // Endpoints with no permission attribute must be on this list: each one only ever returns the caller's own information.
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "POST /api/v1/auth/change-password", "GET /api/v1/auth/me", "POST /api/auth/change-password", "GET /api/auth/me",
            "POST /api/v1/auth/logout", "POST /api/auth/logout",
            "GET /api/v1/dashboard/overview",                                  // follows the caller's data scope and view permissions
            "GET /api/v1/notifications", "GET /api/v1/notifications/unread-count", "POST /api/v1/notifications/1/read", "POST /api/v1/notifications/read-all",
            "POST /api/chat/messages", "POST /api/v1/chat/messages",                                         // help text only, rate limited
        };
        var unexpected = Operations().Where(o => !o.Anonymous && !o.NeedsPermission)
            .Select(o => $"{o.Method} {o.Path}").Where(s => !allowed.Contains(s)).ToList();
        Assert.True(unexpected.Count == 0, "Signed-in-only endpoints that are not on the reviewed list:\n" + string.Join("\n", unexpected));
        await Task.CompletedTask;
    }
}
