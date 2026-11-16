using API.SignalR;

namespace API.Tests;

// PresenceTracker's store is static, so every test uses fresh user IDs to stay isolated.
public class PresenceTrackerTests
{
    private readonly PresenceTracker tracker = new();

    private static string NewId() => Guid.NewGuid().ToString();

    [Fact]
    public async Task First_connection_reports_came_online()
    {
        var user = NewId();

        Assert.True(await tracker.UserConnected(user, NewId()));
        Assert.Contains(user, await tracker.GetOnlineUsers());
    }

    [Fact]
    public async Task Second_tab_does_not_report_came_online_again()
    {
        var user = NewId();
        await tracker.UserConnected(user, NewId());

        Assert.False(await tracker.UserConnected(user, NewId()));
    }

    [Fact]
    public async Task Closing_one_of_two_tabs_keeps_user_online()
    {
        var user = NewId();
        var tab1 = NewId();
        var tab2 = NewId();
        await tracker.UserConnected(user, tab1);
        await tracker.UserConnected(user, tab2);

        Assert.False(await tracker.UserDisconnected(user, tab1));
        Assert.Contains(user, await tracker.GetOnlineUsers());
        Assert.Equal([tab2], await PresenceTracker.GetConnectionsForUser(user));
    }

    [Fact]
    public async Task Closing_last_tab_reports_went_offline()
    {
        var user = NewId();
        var tab1 = NewId();
        var tab2 = NewId();
        await tracker.UserConnected(user, tab1);
        await tracker.UserConnected(user, tab2);
        await tracker.UserDisconnected(user, tab1);

        Assert.True(await tracker.UserDisconnected(user, tab2));
        Assert.DoesNotContain(user, await tracker.GetOnlineUsers());
        Assert.Empty(await PresenceTracker.GetConnectionsForUser(user));
    }

    [Fact]
    public async Task Disconnect_for_unknown_user_reports_nothing()
    {
        Assert.False(await tracker.UserDisconnected(NewId(), NewId()));
    }

    [Fact]
    public async Task Many_tabs_opening_and_closing_at_once_announce_exactly_once_each_way()
    {
        var user = NewId();
        var tabs = Enumerable.Range(0, 50).Select(_ => NewId()).ToList();

        var connects = await Task.WhenAll(tabs.Select(t => Task.Run(() => tracker.UserConnected(user, t))));
        Assert.Equal(1, connects.Count(x => x));

        var disconnects = await Task.WhenAll(tabs.Select(t => Task.Run(() => tracker.UserDisconnected(user, t))));
        Assert.Equal(1, disconnects.Count(x => x));
        Assert.DoesNotContain(user, await tracker.GetOnlineUsers());
    }
}
