using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Nuvanta.Infrastructure.Persistence;

namespace Nuvanta.IntegrationTests;

public class ChatTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public ChatTests(ApiFactory factory) => _factory = factory;

    private static async Task<JsonElement> Json(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;

    [Fact]
    public async Task Chat_requires_a_signed_in_user()
    {
        var response = await _factory.CreateClient().PostAsJsonAsync("/api/chat/messages", new { message = "hello" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Any_signed_in_user_gets_an_answer_from_the_help_content_on_both_routes()
    {
        var client = _factory.ClientFor(101, 1); // no permissions at all
        foreach (var url in new[] { "/api/chat/messages", "/api/v1/chat/messages" })
        {
            var response = await client.PostAsJsonAsync(url, new { message = "How do I submit a purchase request?", conversationId = (string?)null });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await Json(response);
            Assert.True(body.GetProperty("answered").GetBoolean());
            Assert.Contains("Your role does not include this area", body.GetProperty("reply").GetString()); // no Request.View
            Assert.False(string.IsNullOrEmpty(body.GetProperty("conversationId").GetString()));
        }
    }

    [Fact]
    public async Task An_unknown_question_gets_an_honest_dont_know()
    {
        var response = await _factory.ClientFor(102, 1).PostAsJsonAsync("/api/chat/messages", new { message = "What is the capital of Peru?" });
        var body = await Json(response);
        Assert.False(body.GetProperty("answered").GetBoolean());
        Assert.StartsWith("I don't have that information", body.GetProperty("reply").GetString());
    }

    [Fact]
    public async Task Too_long_or_empty_messages_are_rejected_with_field_errors()
    {
        var client = _factory.ClientFor(103, 1);
        var tooLong = await client.PostAsJsonAsync("/api/chat/messages", new { message = new string('x', 2001) });
        var empty = await client.PostAsJsonAsync("/api/chat/messages", new { message = "" });

        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal("VALIDATION_ERROR", (await Json(tooLong)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task The_message_text_is_never_written_to_the_audit_log()
    {
        await _factory.ClientFor(104, 1).PostAsJsonAsync("/api/chat/messages", new { message = "my secret question about invoices" });

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NuvantaDbContext>();
        Assert.DoesNotContain(db.AuditLogs.ToList(), a => (a.NewValues ?? "").Contains("secret question") || a.EntityType == "Chat");
    }

    [Fact]
    public async Task Chat_is_rate_limited_per_user()
    {
        var spammer = _factory.ClientFor(105, 1);
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 12; i++)
            statuses.Add((await spammer.PostAsJsonAsync("/api/chat/messages", new { message = "how do I sign in" })).StatusCode);

        Assert.Equal(10, statuses.Count(s => s == HttpStatusCode.OK));
        Assert.Contains(HttpStatusCode.TooManyRequests, statuses);

        // another user is not affected by the first one's limit
        var other = await _factory.ClientFor(106, 1).PostAsJsonAsync("/api/chat/messages", new { message = "how do I sign in" });
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
    }
}
