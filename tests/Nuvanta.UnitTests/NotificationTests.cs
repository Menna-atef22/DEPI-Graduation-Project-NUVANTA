using Microsoft.Extensions.Logging.Abstractions;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

public class NotificationTests
{
    private static NotificationService For(InMemoryUnitOfWork uow, int userId)
        => new(uow, new FakeUser { UserId = userId, CompanyId = 1 }, NullLogger<NotificationService>.Instance);

    [Fact]
    public async Task Actor_is_never_notified_about_their_own_action_and_duplicates_collapse()
    {
        var uow = new InMemoryUnitOfWork();
        await For(uow, userId: 5).NotifyAsync(1, new[] { 5, 6, 6, 7 }, "X", "t", "m", "PurchaseRequest", 9);

        Assert.Equal(new[] { 6, 7 }, uow.Set<Notification>().Select(n => n.UserID).OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task Users_see_only_their_own_notifications_and_can_only_mark_their_own_as_read()
    {
        var uow = new InMemoryUnitOfWork();
        await For(uow, 5).NotifyAsync(1, new[] { 6, 7 }, "X", "t", "m", null, null);
        var forSix = uow.Set<Notification>().Single(n => n.UserID == 6);

        var six = For(uow, 6);
        Assert.Equal(1, (await six.GetMineAsync(false, 1, 20)).TotalCount);
        Assert.Equal(1, await six.CountUnreadAsync());

        var stolen = await For(uow, 7).MarkReadAsync(forSix.NotificationID);
        Assert.Equal("NOT_FOUND", stolen.ErrorCode);
        Assert.False(forSix.IsRead);

        Assert.True((await six.MarkReadAsync(forSix.NotificationID)).IsSuccess);
        Assert.True(forSix.IsRead);
        Assert.NotNull(forSix.ReadAt);
        Assert.Equal(0, await six.CountUnreadAsync());
    }
}
