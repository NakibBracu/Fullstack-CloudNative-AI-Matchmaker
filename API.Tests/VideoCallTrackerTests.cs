using API.SignalR;

namespace API.Tests;

public class VideoCallTrackerTests
{
    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 11, 16, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly ManualClock clock = new();
    private readonly VideoCallTracker tracker;

    private const string Alice = "alice", Bob = "bob", Mallory = "mallory", Carol = "carol";

    public VideoCallTrackerTests() => tracker = new VideoCallTracker(clock);

    /// <summary>Alice calls Bob and the invitation is sent (Bob's screen is ringing).</summary>
    private ActiveVideoCall Ringing()
    {
        Assert.Equal(StartCallResult.Created, tracker.TryStart(Alice, "Alice", Bob, out var call));
        Assert.NotNull(tracker.MarkInvitationSent(call!.CallId, Alice));
        return call;
    }

    [Fact]
    public void Room_name_is_lowercase_letters_and_digits_only()
    {
        var call = Ringing();
        Assert.Matches("^matchmakingcall[0-9a-f]{32}$", call.RoomName);
    }

    [Fact]
    public void Only_the_caller_can_send_the_invitation_and_only_once()
    {
        tracker.TryStart(Alice, "Alice", Bob, out var call);

        Assert.Null(tracker.MarkInvitationSent(call!.CallId, Mallory));
        Assert.Null(tracker.MarkInvitationSent(call.CallId, Bob));
        Assert.NotNull(tracker.MarkInvitationSent(call.CallId, Alice));
        Assert.Null(tracker.MarkInvitationSent(call.CallId, Alice)); // no re-ringing spam
    }

    [Fact]
    public void A_stranger_cannot_accept_a_call_for_someone_else()
    {
        var call = Ringing();

        Assert.Null(tracker.Accept(call.CallId, Mallory));
        Assert.Null(tracker.Accept(call.CallId, Alice)); // the caller can't accept their own call
        Assert.Equal(VideoCallStatus.Ringing, tracker.Get(call.CallId)!.Status);
    }

    [Fact]
    public void A_made_up_call_id_cannot_be_accepted()
    {
        // The old bug: any callId sent to AcceptVideoCall pulled the other user into a room.
        Assert.Null(tracker.Accept("attacker-chosen-id", Bob));
    }

    [Fact]
    public void The_recipient_can_accept_once()
    {
        var call = Ringing();

        Assert.NotNull(tracker.Accept(call.CallId, Bob));
        Assert.Null(tracker.Accept(call.CallId, Bob));
        Assert.Equal(VideoCallStatus.Accepted, tracker.Get(call.CallId)!.Status);
    }

    [Fact]
    public void A_call_cannot_be_accepted_before_it_rang()
    {
        tracker.TryStart(Alice, "Alice", Bob, out var call);
        Assert.Null(tracker.Accept(call!.CallId, Bob));
    }

    [Fact]
    public void A_stranger_cannot_end_or_reject_someone_elses_call()
    {
        var call = Ringing();

        Assert.Null(tracker.End(call.CallId, Mallory));
        Assert.Null(tracker.Reject(call.CallId, Mallory));
        Assert.Null(tracker.Reject(call.CallId, Alice)); // only the recipient rejects
        Assert.NotNull(tracker.Get(call.CallId));
    }

    [Fact]
    public void Either_participant_can_end_and_ending_twice_is_harmless()
    {
        var call = Ringing();
        tracker.Accept(call.CallId, Bob);

        Assert.NotNull(tracker.End(call.CallId, Bob));
        Assert.Null(tracker.End(call.CallId, Alice));
        Assert.Null(tracker.Get(call.CallId));
    }

    [Fact]
    public void An_accepted_call_cannot_be_rejected()
    {
        var call = Ringing();
        tracker.Accept(call.CallId, Bob);

        Assert.Null(tracker.Reject(call.CallId, Bob));
    }

    [Fact]
    public void Busy_people_cannot_start_or_receive_another_call()
    {
        Ringing(); // Alice -> Bob

        Assert.Equal(StartCallResult.CallerBusy, tracker.TryStart(Alice, "Alice", Carol, out _));
        Assert.Equal(StartCallResult.RecipientBusy, tracker.TryStart(Carol, "Carol", Bob, out _));
        Assert.Equal(StartCallResult.RecipientBusy, tracker.TryStart(Carol, "Carol", Alice, out _));
    }

    [Fact]
    public void Unanswered_call_times_out_after_the_ring_timeout()
    {
        var call = Ringing();

        clock.Now += VideoCallTracker.RingTimeout - TimeSpan.FromSeconds(1);
        Assert.Empty(tracker.RemoveExpired());

        clock.Now += TimeSpan.FromSeconds(1);
        Assert.Equal(call.CallId, Assert.Single(tracker.RemoveExpired()).CallId);
        Assert.Null(tracker.Get(call.CallId));
    }

    [Fact]
    public void Accepted_call_does_not_time_out_like_a_ringing_one()
    {
        var call = Ringing();
        tracker.Accept(call.CallId, Bob);

        clock.Now += TimeSpan.FromHours(1);
        Assert.Empty(tracker.RemoveExpired());

        clock.Now += VideoCallTracker.MaxCallDuration;
        Assert.Single(tracker.RemoveExpired());
    }

    [Fact]
    public void Going_offline_removes_the_users_calls_so_they_are_not_stuck_busy()
    {
        var call = Ringing();

        Assert.Equal(call.CallId, Assert.Single(tracker.RemoveCallsFor(Alice)).CallId);
        Assert.Equal(StartCallResult.Created, tracker.TryStart(Carol, "Carol", Bob, out _));
    }

    [Fact]
    public async Task Fifty_simultaneous_accepts_succeed_exactly_once()
    {
        var call = Ringing();

        var results = await Task.WhenAll(Enumerable.Range(0, 50)
            .Select(_ => Task.Run(() => tracker.Accept(call.CallId, Bob))));

        Assert.Single(results, r => r != null);
    }
}
