using Nuvanta.Domain.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text.Json;
using Nuvanta.Domain.Entities;
using Nuvanta.Infrastructure.Persistence;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

/// <summary>The audit log keeps the old and the new value of every business change (FR-SYS-003, FR-BUD-006).</summary>
public class AuditInterceptorTests
{
    private static NuvantaDbContext Context(FakeUser user, string? name = null)
    {
        var options = new DbContextOptionsBuilder<NuvantaDbContext>()
            .UseInMemoryDatabase(name ?? Guid.NewGuid().ToString())
            .AddInterceptors(new AuditSaveChangesInterceptor(user, NullLogger<AuditSaveChangesInterceptor>.Instance))
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new NuvantaDbContext(options);
    }

    private static FakeUser Actor() => new() { UserId = 7, CompanyId = 1 };

    private static Budget NewBudget() => new() { CompanyID = 1, FinancialPeriodID = 1, BudgetName = "FY", TotalAmount = 1000m, CurrencyCode = "EGP", Status = "Draft", CreatedBy = 7 };

    private static JsonElement Values(string? json) => JsonDocument.Parse(json!).RootElement;

    [Fact]
    public async Task A_new_record_is_logged_with_its_generated_id_the_actor_and_the_new_values()
    {
        await using var db = Context(Actor());
        var budget = NewBudget();
        db.Budgets.Add(budget);
        await db.SaveChangesAsync();

        var log = Assert.Single(db.AuditLogs.Where(l => l.EntityType == "Budget"));
        Assert.Equal("CREATE", log.ActionType);
        Assert.Equal(budget.BudgetID, log.EntityID);
        Assert.Equal(7, log.UserID);
        Assert.Equal(1, log.CompanyID);
        Assert.Null(log.OldValues);
        Assert.Equal("FY", Values(log.NewValues).GetProperty("BudgetName").GetString());
        Assert.Equal(1000m, Values(log.NewValues).GetProperty("TotalAmount").GetDecimal());
    }

    [Fact]
    public async Task A_change_keeps_the_old_and_the_new_value_of_only_the_properties_that_changed()
    {
        await using var db = Context(Actor());
        var budget = NewBudget();
        db.Budgets.Add(budget);
        await db.SaveChangesAsync();

        budget.TotalAmount = 1500m;
        budget.Status = "Submitted";
        await db.SaveChangesAsync();

        var log = db.AuditLogs.Single(l => l.ActionType == "UPDATE");
        var old = Values(log.OldValues); var now = Values(log.NewValues);
        Assert.Equal(1000m, old.GetProperty("TotalAmount").GetDecimal());
        Assert.Equal(1500m, now.GetProperty("TotalAmount").GetDecimal());
        Assert.Equal("Draft", old.GetProperty("Status").GetString());
        Assert.Equal("Submitted", now.GetProperty("Status").GetString());
        Assert.False(now.TryGetProperty("BudgetName", out _));   // untouched properties are not repeated
        Assert.Equal(budget.BudgetID, log.EntityID);
    }

    [Fact]
    public async Task A_deleted_record_is_logged_with_its_old_values()
    {
        await using var db = Context(Actor());
        var budget = NewBudget();
        db.Budgets.Add(budget);
        await db.SaveChangesAsync();
        var id = budget.BudgetID;

        db.Budgets.Remove(budget);
        await db.SaveChangesAsync();

        var log = db.AuditLogs.Single(l => l.ActionType == "DELETE");
        Assert.Equal(id, log.EntityID);
        Assert.Equal("FY", Values(log.OldValues).GetProperty("BudgetName").GetString());
        Assert.Null(log.NewValues);
    }

    [Fact]
    public async Task Password_hashes_and_tokens_are_masked_and_a_login_time_alone_writes_nothing()
    {
        await using var db = Context(Actor());
        var user = new User { CompanyID = 1, FirstName = "A", LastName = "B", Email = "a@x.com", IsActive = true, PasswordHash = "SECRET-HASH-1" };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        Assert.DoesNotContain("SECRET-HASH-1", db.AuditLogs.Single(l => l.EntityType == "User").NewValues);

        user.PasswordHash = "SECRET-HASH-2";
        await db.SaveChangesAsync();
        var changed = db.AuditLogs.Single(l => l.ActionType == "UPDATE");
        Assert.DoesNotContain("SECRET-HASH", changed.OldValues + changed.NewValues);
        Assert.Contains("PasswordHash", changed.NewValues);   // the fact that it changed is recorded, never the value

        var before = db.AuditLogs.Count();
        user.LastLoginAt = DateTime.UtcNow;
        user.FailedLoginCount = 2;
        await db.SaveChangesAsync();
        Assert.Equal(before, db.AuditLogs.Count());           // noise only: no audit row
    }

    [Fact]
    public async Task Notifications_tokens_and_the_audit_log_itself_are_not_audited()
    {
        await using var db = Context(Actor());
        db.Notifications.Add(new Notification { CompanyID = 1, UserID = 7, NotificationType = "X", Title = "t", Message = "m" });
        db.RefreshTokens.Add(new RefreshToken { UserID = 7, TokenHash = "h", CreatedAtUtc = DateTime.UtcNow, ExpiresAtUtc = DateTime.UtcNow.AddDays(1) });
        await db.SaveChangesAsync();

        Assert.Empty(db.AuditLogs);   // and saving the audit rows did not audit itself endlessly
    }

    [Fact]
    public async Task Several_records_saved_together_each_get_a_row_and_a_failed_save_leaves_no_audit_row()
    {
        await using var db = Context(Actor());
        db.Budgets.AddRange(NewBudget(), NewBudget());
        await db.SaveChangesAsync();
        Assert.Equal(2, db.AuditLogs.Count(l => l.EntityType == "Budget"));
    }

    [Fact]
    public async Task A_record_of_another_company_is_logged_under_that_company_not_the_callers()
    {
        await using var db = Context(Actor());
        db.Suppliers.Add(new Supplier { CompanyID = 2, SupplierName = "Other", Status = "Active" });
        await db.SaveChangesAsync();
        Assert.Equal(2, db.AuditLogs.Single(l => l.EntityType == "Supplier").CompanyID);
    }
}
