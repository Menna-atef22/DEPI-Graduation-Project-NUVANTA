using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

/// <summary>Lists are filtered, ordered, counted and cut by the repository (in SQL for the real one).</summary>
public class PagingTests
{
    private static AuditLogService Logs(int count)
    {
        var uow = new InMemoryUnitOfWork();
        for (var i = 1; i <= count; i++)
            uow.Set<AuditLog>().Add(new AuditLog { AuditLogID = i, CompanyID = 1, UserID = 1, ActionType = i % 2 == 0 ? "UPDATE" : "CREATE", EntityType = "X", CreatedAt = new DateTime(2026, 1, 1).AddMinutes(i) });
        uow.Set<AuditLog>().Add(new AuditLog { AuditLogID = 99, CompanyID = 2, UserID = 1, ActionType = "CREATE", EntityType = "X", CreatedAt = DateTime.UtcNow });   // another company
        return new AuditLogService(uow);
    }

    [Fact]
    public async Task A_page_has_the_requested_slice_newest_first_and_the_total_counts_every_match()
    {
        var service = Logs(5);

        var second = await service.SearchAsync(1, null, null, null, null, null, null, page: 2, pageSize: 2);

        Assert.Equal(5, second.TotalCount);                                   // the other company's row is not counted
        Assert.Equal(new[] { 3, 2 }, second.Items.Select(l => l.AuditLogID)); // 5,4 | 3,2 | 1
        Assert.Equal(2, second.Page);
    }

    [Fact]
    public async Task The_last_page_is_short_and_a_page_past_the_end_is_empty_but_still_reports_the_total()
    {
        var service = Logs(5);

        Assert.Equal(new[] { 1 }, (await service.SearchAsync(1, null, null, null, null, null, null, 3, 2)).Items.Select(l => l.AuditLogID));

        var beyond = await service.SearchAsync(1, null, null, null, null, null, null, 9, 2);
        Assert.Empty(beyond.Items);
        Assert.Equal(5, beyond.TotalCount);
    }

    [Fact]
    public async Task Filters_apply_before_the_count_and_the_cut()
    {
        var service = Logs(6);

        var updates = await service.SearchAsync(1, null, null, null, "UPDATE", null, null, 1, 2);

        Assert.Equal(3, updates.TotalCount);                                  // ids 2, 4, 6
        Assert.Equal(new[] { 6, 4 }, updates.Items.Select(l => l.AuditLogID));
    }
}
