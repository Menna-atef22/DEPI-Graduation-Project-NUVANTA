using System.Net;
using System.Net.Http.Json;

namespace Nuvanta.IntegrationTests;

/// <summary>Behind nginx the API must rate-limit per real client, not per proxy address (and only when told to trust the proxy).</summary>
public class ForwardedHeadersTests
{
    private static async Task<List<HttpStatusCode>> Logins(HttpClient client, IEnumerable<string> forwardedFor)
    {
        var results = new List<HttpStatusCode>();
        foreach (var ip in forwardedFor)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login") { Content = JsonContent.Create(new { email = "nobody@example.com", password = "wrong" }) };
            request.Headers.Add("X-Forwarded-For", ip);
            results.Add((await client.SendAsync(request)).StatusCode);
        }
        return results;
    }

    [Fact]
    public async Task By_default_the_forwarded_address_is_ignored_so_a_forged_header_cannot_dodge_the_limit()
    {
        await using var factory = new ApiFactory();
        var results = await Logins(factory.CreateClient(), Enumerable.Range(1, 12).Select(i => $"10.0.0.{i}"));

        Assert.Contains(HttpStatusCode.TooManyRequests, results);   // everybody shares one address, the 11th attempt is refused
    }

    [Fact]
    public async Task When_the_proxy_is_trusted_each_client_has_its_own_limit_and_one_client_cannot_lock_out_the_rest()
    {
        await using var factory = new ApiFactory().WithWebHostBuilder(b => b.UseSetting("ForwardedHeaders:Enabled", "true"));
        var client = factory.CreateClient();

        // twelve different clients, one attempt each: nobody is limited
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, await Logins(client, Enumerable.Range(1, 12).Select(i => $"203.0.113.{i}")));

        // one client hammering is limited, and a different client is still served
        Assert.Contains(HttpStatusCode.TooManyRequests, await Logins(client, Enumerable.Repeat("198.51.100.7", 12)));
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, await Logins(client, new[] { "198.51.100.8" }));
    }
}
