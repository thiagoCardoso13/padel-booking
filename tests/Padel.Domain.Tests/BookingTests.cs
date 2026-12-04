namespace Padel.Domain.Tests;

public class BookingTests
{
    private static readonly DateTimeOffset Now = TestClub.Utc(2027, 2, 10, 12);
    private static readonly Slot NextWeek = TestClub.SlotAt(TestClub.Utc(2027, 2, 17, 8));
    private static readonly Guid Court = Guid.NewGuid();
    private static readonly Guid Player = Guid.NewGuid();

    private static Booking NewHold() => Booking.Hold(Court, Player, NextWeek, Money.FromEuros(20), Now).Value;

    [Fact]
    public void A_new_hold_blocks_the_slot_for_ten_minutes()
    {
        var booking = NewHold();

        Assert.Equal(BookingStatus.Held, booking.Status);
        Assert.Equal(Now + TimeSpan.FromMinutes(10), booking.HeldUntil);
        Assert.True(booking.BlocksSlot(Now + TimeSpan.FromMinutes(9)));
    }

    [Fact]
    public void A_lapsed_hold_stops_blocking_even_if_no_job_ran()
    {
        var booking = NewHold();

        Assert.False(booking.BlocksSlot(booking.HeldUntil));
        Assert.Equal(BookingStatus.Expired, booking.StatusAt(booking.HeldUntil));
        Assert.Equal(BookingStatus.Held, booking.Status); // stored state is untouched
    }

    [Fact]
    public void A_slot_in_the_past_cannot_be_held()
    {
        var result = Booking.Hold(Court, Player, TestClub.SlotAt(Now - TimeSpan.FromHours(1)), Money.FromEuros(20), Now);

        Assert.Equal(DomainError.SlotInPast, result.Error);
    }

    [Fact]
    public void Confirming_in_time_confirms_and_keeps_blocking()
    {
        var booking = NewHold();

        Assert.True(booking.Confirm(Now + TimeSpan.FromMinutes(5)).IsSuccess);
        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        Assert.True(booking.BlocksSlot(Now + TimeSpan.FromDays(3)));
    }

    [Fact]
    public void Confirming_after_the_hold_lapsed_fails_and_marks_it_expired()
    {
        var booking = NewHold();

        var result = booking.Confirm(booking.HeldUntil);

        Assert.Equal(DomainError.HoldExpired, result.Error);
        Assert.Equal(BookingStatus.Expired, booking.Status);
    }

    [Fact]
    public void Confirming_twice_is_an_invalid_state()
    {
        var booking = NewHold();
        booking.Confirm(Now);

        Assert.Equal(DomainError.InvalidState, booking.Confirm(Now).Error);
    }

    [Fact]
    public void A_hold_can_be_released_at_any_time()
    {
        var booking = NewHold();

        Assert.True(booking.Cancel(Now, CancellationPolicy.Default).IsSuccess);
        Assert.False(booking.BlocksSlot(Now));
    }

    [Fact]
    public void A_confirmed_booking_can_be_cancelled_with_24_hours_notice()
    {
        var booking = NewHold();
        booking.Confirm(Now);

        var exactly24h = NextWeek.Start - TimeSpan.FromHours(24);
        Assert.True(booking.Cancel(exactly24h, CancellationPolicy.Default).IsSuccess);
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
    }

    [Fact]
    public void A_confirmed_booking_cannot_be_cancelled_later_than_that()
    {
        var booking = NewHold();
        booking.Confirm(Now);

        var result = booking.Cancel(NextWeek.Start - TimeSpan.FromHours(24) + TimeSpan.FromMinutes(1), CancellationPolicy.Default);

        Assert.Equal(DomainError.TooLateToCancel, result.Error);
        Assert.Equal(BookingStatus.Confirmed, booking.Status);
    }

    [Fact]
    public void The_system_can_free_a_confirmed_booking_inside_the_notice_period()
    {
        var booking = NewHold();
        booking.Confirm(Now);

        var result = booking.Cancel(NextWeek.Start - TimeSpan.FromHours(2), CancellationPolicy.Unrestricted);

        Assert.True(result.IsSuccess);
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
    }

    [Fact]
    public void A_cancelled_or_expired_booking_cannot_be_cancelled_again()
    {
        var cancelled = NewHold();
        cancelled.Cancel(Now, CancellationPolicy.Default);
        var expired = NewHold();

        Assert.Equal(DomainError.InvalidState, cancelled.Cancel(Now, CancellationPolicy.Default).Error);
        Assert.Equal(DomainError.InvalidState, expired.Cancel(expired.HeldUntil, CancellationPolicy.Default).Error);
    }

    [Fact]
    public void The_expiry_job_marks_a_lapsed_hold_once_and_never_touches_a_confirmed_booking()
    {
        var lapsed = NewHold();
        var confirmed = NewHold();
        confirmed.Confirm(Now);
        var later = Now + TimeSpan.FromHours(1);

        Assert.False(lapsed.MarkExpiredIfLapsed(Now));
        Assert.True(lapsed.MarkExpiredIfLapsed(later));
        Assert.False(lapsed.MarkExpiredIfLapsed(later));
        Assert.False(confirmed.MarkExpiredIfLapsed(later));
        Assert.Equal(BookingStatus.Confirmed, confirmed.Status);
    }
}
