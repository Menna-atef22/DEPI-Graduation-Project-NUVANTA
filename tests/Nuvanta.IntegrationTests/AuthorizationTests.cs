using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Nuvanta.Domain.Entities;

namespace Nuvanta.IntegrationTests;

public class AuthorizationTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public AuthorizationTests(ApiFactory factory) => _factory = factory;

    private static async Task<JsonElement> Json(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;

    // ---------- 401: every business endpoint needs a token ----------
    [Theory]
    [InlineData("/api/v1/budgets")]
    [InlineData("/api/v1/purchase-requests")]
    [InlineData("/api/v1/suppliers")]
    [InlineData("/api/v1/supplier-invoices")]
    [InlineData("/api/v1/payments")]
    [InlineData("/api/v1/ledger/journal-entries")]
    [InlineData("/api/v1/users")]
    [InlineData("/api/v1/audit-logs")]
    [InlineData("/api/v1/notifications")]
    [InlineData("/api/v1/dashboard/overview")]
    [InlineData("/api/v1/health/database")]
    public async Task Endpoints_reject_requests_without_a_token(string url)
    {
        var response = await _factory.CreateClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("UNAUTHORIZED", (await Json(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Health_is_public()
    {
        Assert.Equal(HttpStatusCode.OK, (await _factory.CreateClient().GetAsync("/api/health")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _factory.CreateClient().GetAsync("/api/v1/health")).StatusCode);
    }

    [Fact]
    public async Task A_forged_or_expired_token_is_rejected()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", ApiFactory.Token(1, 1, "Budget.View")[..^3] + "abc");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/budgets")).StatusCode);
    }

    // ---------- 403: authenticated but missing the permission ----------
    [Theory]
    [InlineData("/api/v1/budgets", "Request.View")]
    [InlineData("/api/v1/users", "Budget.View")]
    [InlineData("/api/v1/payments", "Invoice.View")]
    [InlineData("/api/v1/ledger/journal-entries", "Payment.View")]
    [InlineData("/api/v1/audit-logs", "Ledger.View")]
    public async Task Endpoints_reject_users_without_the_permission(string url, string unrelatedPermission)
    {
        var response = await _factory.ClientFor(7, 1, unrelatedPermission).GetAsync(url);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("FORBIDDEN", (await Json(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Write_endpoints_check_their_own_permission_not_the_read_permission()
    {
        var viewer = _factory.ClientFor(7, 1, "Budget.View", "Payment.View", "Invoice.View");

        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync("/api/v1/budgets/1/approve", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsync("/api/v1/budgets/1/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync("/api/v1/payments/1/confirm", new { cashAccountID = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsync("/api/v1/supplier-invoices/1/validate", null)).StatusCode);
    }

    [Fact]
    public async Task A_user_with_the_permission_gets_through()
    {
        var response = await _factory.ClientFor(7, 1, "Budget.View").GetAsync("/api/v1/budgets");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, (await Json(response)).GetProperty("totalCount").GetInt32());
    }

    // ---------- data scope ----------
    [Fact]
    public async Task A_user_cannot_read_another_companys_record_even_with_its_id()
    {
        _factory.Seed(db =>
        {
            db.Companies.Add(new Company { CompanyID = 1, CompanyName = "A", CurrencyCode = "EGP", IsActive = true });
            db.Companies.Add(new Company { CompanyID = 2, CompanyName = "B", CurrencyCode = "EGP", IsActive = true });
            db.Suppliers.Add(new Supplier { SupplierID = 501, CompanyID = 1, SupplierName = "Mine", Status = "Active" });
            db.Suppliers.Add(new Supplier { SupplierID = 502, CompanyID = 2, SupplierName = "Theirs", Status = "Active" });
        });
        var companyA = _factory.ClientFor(7, 1, "Supplier.View");

        Assert.Equal(HttpStatusCode.OK, (await companyA.GetAsync("/api/v1/suppliers/501")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await companyA.GetAsync("/api/v1/suppliers/502")).StatusCode);

        var list = await Json(await companyA.GetAsync("/api/v1/suppliers"));
        var names = list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("supplierName").GetString()).ToList();
        Assert.Equal(new[] { "Mine" }, names);
    }

    [Fact]
    public async Task Identity_in_the_query_string_is_ignored_the_token_decides()
    {
        // company 2's data exists; a company 1 user asking for companyId=2 still only sees company 1
        var response = await _factory.ClientFor(7, 1, "Supplier.View").GetAsync("/api/v1/suppliers?companyId=2");
        var names = (await Json(response)).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("supplierName").GetString()).ToList();
        Assert.DoesNotContain("Theirs", names);
    }

    // ---------- error contract ----------
    [Fact]
    public async Task Invalid_input_returns_400_with_field_errors_and_a_trace_id()
    {
        var response = await _factory.ClientFor(7, 1, "Payment.Record").PostAsJsonAsync("/api/v1/payments",
            new { supplierId = 1, paymentMethod = "Sandbox", paymentReference = "", allocations = new[] { new { supplierInvoiceID = 1, amount = 0 } } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("VALIDATION_ERROR", body.GetProperty("code").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("traceId").GetString()));
        Assert.True(body.GetProperty("errors").TryGetProperty("paymentReference", out _));
        Assert.True(body.GetProperty("errors").TryGetProperty("allocations[0].amount", out _));
    }

    [Fact]
    public async Task Malformed_json_returns_400_not_500()
    {
        var content = new StringContent("{bad", System.Text.Encoding.UTF8, "application/json");
        var response = await _factory.ClientFor(7, 1, "Payment.Record").PostAsync("/api/v1/payments", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Notifications_need_only_a_signed_in_user_and_show_only_own_rows()
    {
        _factory.Seed(db =>
        {
            db.Notifications.Add(new Notification { CompanyID = 1, UserID = 7, NotificationType = "X", Title = "Mine", Message = "m", CreatedAt = DateTime.UtcNow });
            db.Notifications.Add(new Notification { CompanyID = 1, UserID = 8, NotificationType = "X", Title = "Not mine", Message = "m", CreatedAt = DateTime.UtcNow });
        });

        var response = await _factory.ClientFor(7, 1).GetAsync("/api/v1/notifications");
        var titles = (await Json(response)).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString()).ToList();
        Assert.Equal(new[] { "Mine" }, titles);
    }

    // ---------- public self-registration is closed by default ----------
    [Fact]
    public async Task Anonymous_self_registration_is_disabled_by_default()
    {
        var response = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register", new
        {
            firstName = "Eve", lastName = "Intruder", email = "eve@example.com", password = "Str0ng!Passw0rd", companyId = 1
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("REGISTRATION_DISABLED", (await Json(response)).GetProperty("code").GetString());
    }

    // ---------- database diagnostics are for technical administrators only ----------
    [Fact]
    public async Task Database_diagnostics_need_the_System_Health_permission()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await _factory.ClientFor(7, 1, "Budget.View", "Audit.View").GetAsync("/api/v1/health/database")).StatusCode);
        var allowed = await _factory.ClientFor(7, 1, "System.Health").GetAsync("/api/v1/health/database");
        Assert.NotEqual(HttpStatusCode.Forbidden, allowed.StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, allowed.StatusCode);
    }
}
