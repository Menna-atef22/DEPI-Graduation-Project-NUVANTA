using System.Net;

namespace Nuvanta.IntegrationTests;

public class CacheHeadersTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public CacheHeadersTests(ApiFactory factory) => _factory = factory;

    [Theory]
    [InlineData("/api/v1/health", HttpStatusCode.OK)]            // public answer
    [InlineData("/api/v1/budgets", HttpStatusCode.Unauthorized)] // a refusal is not cached either
    public async Task Api_answers_are_never_cached(string path, HttpStatusCode expected)
    {
        var response = await _factory.CreateClient().GetAsync(path);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Contains("no-cache", response.Headers.Pragma.ToString());
    }

    [Fact]
    public async Task A_signed_in_answer_with_private_data_is_not_cached()
    {
        var response = await _factory.ClientFor(7, 1, "Budget.View").GetAsync("/api/v1/budgets");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }
}
