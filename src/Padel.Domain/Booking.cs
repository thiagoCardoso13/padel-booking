namespace Padel.Domain;

public enum BookingStatus
{
    Held,
    Confirmed,
    Cancelled,
    Expired,
}

/// <summary>
/// A court reservation. It starts as a hold that blocks the slot for a few minutes and
/// must be confirmed in time. An unconfirmed hold stops blocking at HeldUntil even if no
/// background job has marked it Expired yet, so correctness never depends on the job.
/// </summary>
public sealed class Booking
{
    public static readonly TimeSpan DefaultHoldDuration = TimeSpan.FromMinutes(10);

    // Used by the ORM when it loads a row; the state comes from the stored columns.
    private Booking()
    {
    }

    private Booking(Guid id, Guid courtId, Guid playerId, Slot slot, Money price, DateTimeOffset createdAt, DateTimeOffset heldUntil)
    {
        Id = id;
        CourtId = courtId;
        PlayerId = playerId;
        Slot = slot;
        Price = price;
        CreatedAt = createdAt;
        HeldUntil = heldUntil;
        Status = BookingStatus.Held;
    }

    public Guid Id { get; }

    public Guid CourtId { get; }

    public Guid PlayerId { get; }

    public Slot Slot { get; }

    public Money Price { get; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset HeldUntil { get; }

    public BookingStatus Status { get; private set; }

    public static Result<Booking> Hold(Guid courtId, Guid playerId, Slot slot, Money price, DateTimeOffset now, TimeSpan? holdDuration = null)
    {
        if (slot.Start <= now)
        {
            return Result<Booking>.Fail(DomainError.SlotInPast);
        }

        var booking = new Booking(Guid.NewGuid(), courtId, playerId, slot, price, now, now + (holdDuration ?? DefaultHoldDuration));
        return Result<Booking>.Ok(booking);
    }

    /// <summary>What the booking is at this instant, counting a lapsed hold as expired.</summary>
    public BookingStatus StatusAt(DateTimeOffset now) =>
        Status == BookingStatus.Held && now >= HeldUntil ? BookingStatus.Expired : Status;

    /// <summary>True when the slot is unavailable to others at this instant.</summary>
    public bool BlocksSlot(DateTimeOffset now) => StatusAt(now) is BookingStatus.Held or BookingStatus.Confirmed;

    public Result Confirm(DateTimeOffset now)
    {
        if (StatusAt(now) == BookingStatus.Expired)
        {
            Status = BookingStatus.Expired;
            return Result.Fail(DomainError.HoldExpired);
        }

        if (Status != BookingStatus.Held)
        {
            return Result.Fail(DomainError.InvalidState);
        }

        Status = BookingStatus.Confirmed;
        return Result.Ok;
    }

    /// <summary>Releasing a hold is always allowed; a confirmed booking follows the cancellation policy.</summary>
    public Result Cancel(DateTimeOffset now, CancellationPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        switch (StatusAt(now))
        {
            case BookingStatus.Held:
                Status = BookingStatus.Cancelled;
                return Result.Ok;
            case BookingStatus.Confirmed:
                if (!policy.CanCancel(Slot.Start, now))
                {
                    return Result.Fail(DomainError.TooLateToCancel);
                }

                Status = BookingStatus.Cancelled;
                return Result.Ok;
            default:
                return Result.Fail(DomainError.InvalidState);
        }
    }

    /// <summary>Called by the background job. Safe to call at any time.</summary>
    public bool MarkExpiredIfLapsed(DateTimeOffset now)
    {
        if (StatusAt(now) != BookingStatus.Expired || Status == BookingStatus.Expired)
        {
            return false;
        }

        Status = BookingStatus.Expired;
        return true;
    }
}
