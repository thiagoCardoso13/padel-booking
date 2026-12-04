namespace Padel.Domain.Tests;

public class OpenMatchTests
{
    private static readonly DateTimeOffset Now = TestClub.Utc(2027, 2, 10, 12);
    private static readonly Slot Saturday = TestClub.SlotAt(TestClub.Utc(2027, 2, 20, 9));
    private static readonly Guid Organizer = Guid.NewGuid();

    private static readonly Guid Court = Guid.NewGuid();

    private static Booking ConfirmedBooking(DateTimeOffset? at = null)
    {
        var booking = Booking.Hold(Court, Organizer, Saturday, Money.FromEuros(32), at ?? Now).Value;
        booking.Confirm(at ?? Now);
        return booking;
    }

    private static OpenMatch Publish(decimal from = 3.0m, decimal to = 5.0m) =>
        OpenMatch.Publish(ConfirmedBooking(), 4.0m, from, to, Now).Value;

    private static void FillWithThree(OpenMatch match)
    {
        for (var i = 0; i < 3; i++)
        {
            Assert.True(match.Join(Guid.NewGuid(), 4.0m, Now).IsSuccess);
        }
    }

    [Fact]
    public void Publishing_puts_the_organizer_in_the_match()
    {
        var match = Publish();

        Assert.Equal(MatchStatus.Open, match.Status);
        Assert.Equal([Organizer], match.Players);
    }

    [Theory]
    [InlineData(0.5, 5.0)]
    [InlineData(3.0, 7.5)]
    [InlineData(5.0, 3.0)]
    public void An_invalid_level_range_is_rejected(double from, double to)
    {
        var result = OpenMatch.Publish(ConfirmedBooking(), 4.0m, (decimal)from, (decimal)to, Now);

        Assert.Equal(DomainError.InvalidLevelRange, result.Error);
    }

    [Fact]
    public void The_organizer_must_be_inside_their_own_range()
    {
        var result = OpenMatch.Publish(ConfirmedBooking(), 6.0m, 3.0m, 5.0m, Now);

        Assert.Equal(DomainError.LevelOutOfRange, result.Error);
    }

    [Fact]
    public void A_match_too_close_to_the_start_cannot_be_published()
    {
        var tooClose = Saturday.Start - TimeSpan.FromHours(12);
        var result = OpenMatch.Publish(ConfirmedBooking(tooClose), 4.0m, 3.0m, 5.0m, tooClose);

        Assert.Equal(DomainError.MatchClosed, result.Error);
    }

    [Fact]
    public void A_match_is_tied_to_the_booking_it_was_published_on()
    {
        var booking = ConfirmedBooking();

        var match = OpenMatch.Publish(booking, 4.0m, 3.0m, 5.0m, Now).Value;

        Assert.Equal(booking.Id, match.BookingId);
        Assert.Equal(Court, match.CourtId);
        Assert.Equal(booking.Slot, match.Slot);
        Assert.Equal(booking.PlayerId, match.OrganizerId);
    }

    [Fact]
    public void Only_a_confirmed_booking_can_carry_a_match()
    {
        var held = Booking.Hold(Court, Organizer, Saturday, Money.FromEuros(32), Now).Value;
        var cancelled = ConfirmedBooking();
        cancelled.Cancel(Now, CancellationPolicy.Default);

        Assert.Equal(DomainError.InvalidState, OpenMatch.Publish(held, 4.0m, 3.0m, 5.0m, Now).Error);
        Assert.Equal(DomainError.InvalidState, OpenMatch.Publish(cancelled, 4.0m, 3.0m, 5.0m, Now).Error);
    }

    [Fact]
    public void Cancelling_a_match_closes_it_to_joining_and_leaving()
    {
        var match = Publish();
        var player = Guid.NewGuid();
        match.Join(player, 4.0m, Now);

        Assert.True(match.Cancel(Now).IsSuccess);

        Assert.Equal(MatchStatus.Cancelled, match.Status);
        Assert.Equal(DomainError.MatchClosed, match.Join(Guid.NewGuid(), 4.0m, Now).Error);
        Assert.Equal(DomainError.MatchClosed, match.Leave(player, Now).Error);
        Assert.False(match.ShouldRelease(Saturday.Start - TimeSpan.FromHours(1)));
    }

    [Fact]
    public void A_full_match_can_be_cancelled_but_a_released_or_started_one_cannot()
    {
        var full = Publish();
        FillWithThree(full);
        var released = Publish();
        released.Release(Saturday.Start - TimeSpan.FromHours(12));
        var started = Publish();

        Assert.True(full.Cancel(Now).IsSuccess);
        Assert.Equal(DomainError.InvalidState, released.Cancel(Now).Error);
        Assert.Equal(DomainError.InvalidState, started.Cancel(Saturday.Start).Error);
    }

    [Fact]
    public void The_fourth_player_fills_the_match()
    {
        var match = Publish();

        FillWithThree(match);

        Assert.Equal(MatchStatus.Full, match.Status);
        Assert.Equal(4, match.Players.Count);
    }

    [Fact]
    public void A_fifth_player_is_refused()
    {
        var match = Publish();
        FillWithThree(match);

        Assert.Equal(DomainError.MatchFull, match.Join(Guid.NewGuid(), 4.0m, Now).Error);
        Assert.Equal(4, match.Players.Count);
    }

    [Fact]
    public void The_same_player_cannot_join_twice()
    {
        var match = Publish();
        var player = Guid.NewGuid();
        match.Join(player, 4.0m, Now);

        Assert.Equal(DomainError.AlreadyJoined, match.Join(player, 4.0m, Now).Error);
        Assert.Equal(DomainError.AlreadyJoined, match.Join(Organizer, 4.0m, Now).Error);
    }

    [Theory]
    [InlineData(2.5)]
    [InlineData(5.5)]
    public void A_player_outside_the_level_range_is_refused(double level)
    {
        var match = Publish();

        Assert.Equal(DomainError.LevelOutOfRange, match.Join(Guid.NewGuid(), (decimal)level, Now).Error);
    }

    [Fact]
    public void The_range_limits_themselves_are_allowed()
    {
        var match = Publish();

        Assert.True(match.Join(Guid.NewGuid(), 3.0m, Now).IsSuccess);
        Assert.True(match.Join(Guid.NewGuid(), 5.0m, Now).IsSuccess);
    }

    [Fact]
    public void Leaving_a_full_match_reopens_it()
    {
        var match = Publish();
        var leaver = Guid.NewGuid();
        match.Join(leaver, 4.0m, Now);
        match.Join(Guid.NewGuid(), 4.0m, Now);
        match.Join(Guid.NewGuid(), 4.0m, Now);
        Assert.Equal(MatchStatus.Full, match.Status);

        Assert.True(match.Leave(leaver, Now).IsSuccess);

        Assert.Equal(MatchStatus.Open, match.Status);
        Assert.Equal(3, match.Players.Count);
    }

    [Fact]
    public void The_organizer_cannot_leave_and_strangers_are_not_in_the_match()
    {
        var match = Publish();

        Assert.Equal(DomainError.OrganizerCannotLeave, match.Leave(Organizer, Now).Error);
        Assert.Equal(DomainError.NotInMatch, match.Leave(Guid.NewGuid(), Now).Error);
    }

    [Fact]
    public void An_open_match_is_released_exactly_12_hours_before_the_start()
    {
        var match = Publish();

        Assert.False(match.ShouldRelease(Saturday.Start - TimeSpan.FromHours(12) - TimeSpan.FromSeconds(1)));
        Assert.True(match.ShouldRelease(Saturday.Start - TimeSpan.FromHours(12)));
    }

    [Fact]
    public void A_full_match_is_never_released()
    {
        var match = Publish();
        FillWithThree(match);

        Assert.False(match.ShouldRelease(Saturday.Start - TimeSpan.FromHours(1)));
        Assert.Equal(DomainError.InvalidState, match.Release(Saturday.Start - TimeSpan.FromHours(1)).Error);
    }

    [Fact]
    public void Nobody_can_join_once_the_release_moment_has_passed_even_if_the_job_is_late()
    {
        var match = Publish();
        var late = Saturday.Start - TimeSpan.FromHours(11);

        Assert.Equal(MatchStatus.Open, match.Status); // the job has not run
        Assert.Equal(DomainError.MatchClosed, match.Join(Guid.NewGuid(), 4.0m, late).Error);
    }

    [Fact]
    public void A_released_match_accepts_no_one_and_nobody_can_leave()
    {
        var match = Publish();
        var player = Guid.NewGuid();
        match.Join(player, 4.0m, Now);
        Assert.True(match.Release(Saturday.Start - TimeSpan.FromHours(12)).IsSuccess);

        Assert.Equal(MatchStatus.Released, match.Status);
        Assert.Equal(DomainError.MatchClosed, match.Join(Guid.NewGuid(), 4.0m, Now).Error);
        Assert.Equal(DomainError.MatchClosed, match.Leave(player, Now).Error);
    }
}
