using Padel.Domain;

namespace Padel.Application;

public sealed record SlotAvailability(Slot Slot, Money Price, bool Available);

public sealed record CourtAvailability(Court Court, IReadOnlyList<SlotAvailability> Slots);

public sealed record AgendaEntry(Booking Booking, string CourtName, string PlayerName);

public sealed class BookingService(IBookingRepository bookings, IClubCatalog catalog, IPlayerStore players, ClubSettings club, TimeProvider clock, MatchService matches)
{
    public async Task<IReadOnlyList<Court>> ListCourtsAsync(CancellationToken cancellationToken = default) =>
        await catalog.ListCourtsAsync(cancellationToken);

    /// <summary>Every court's slots for one local day, each marked free or not. Past slots are not free.</summary>
    public async Task<Result<IReadOnlyList<CourtAvailability>>> GetAvailabilityAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        await matches.ReleaseDueAsync(cancellationToken);
        var now = clock.GetUtcNow();
        if (!IsBookableDate(date, now))
        {
            return Result<IReadOnlyList<CourtAvailability>>.Fail(DomainError.InvalidSlot);
        }

        var slots = club.Schedule.SlotsFor(date);
        var courts = await catalog.ListCourtsAsync(cancellationToken);
        var result = new List<CourtAvailability>();
        if (slots.Count == 0)
        {
            result.AddRange(courts.Select(c => new CourtAvailability(c, [])));
            return Result<IReadOnlyList<CourtAvailability>>.Ok(result);
        }

        var window = new Slot(slots[0].Start, slots[^1].End);
        foreach (var court in courts)
        {
            var blocking = await bookings.GetBlockingAsync(court.Id, window, now, cancellationToken);
            var items = slots
                .Select(s => new SlotAvailability(
                    s,
                    club.Prices.PriceFor(s, club.Schedule.TimeZone),
                    s.Start > now && !blocking.Any(b => b.Slot.Overlaps(s))))
                .ToList();
            result.Add(new CourtAvailability(court, items));
        }

        return Result<IReadOnlyList<CourtAvailability>>.Ok(result);
    }

    /// <summary>What occupies the courts on one local day, for the club owner. Past days are allowed.</summary>
    public async Task<IReadOnlyList<AgendaEntry>> GetAgendaAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        await matches.ReleaseDueAsync(cancellationToken);
        var slots = club.Schedule.SlotsFor(date);
        if (slots.Count == 0)
        {
            return [];
        }

        var found = await bookings.ListBlockingAsync(new Slot(slots[0].Start, slots[^1].End), clock.GetUtcNow(), cancellationToken);
        var courts = (await catalog.ListCourtsAsync(cancellationToken)).ToDictionary(c => c.Id, c => c.Name);
        var names = (await players.FindManyAsync(found.Select(b => b.PlayerId).Distinct().ToList(), cancellationToken)).ToDictionary(p => p.Id, p => p.Name);
        return found
            .Select(b => new AgendaEntry(b, courts.GetValueOrDefault(b.CourtId, "Court"), names.GetValueOrDefault(b.PlayerId, "Former member")))
            .OrderBy(e => e.Booking.Slot.Start)
            .ThenBy(e => e.CourtName, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Holds a slot for ten minutes. The start must be one of the club's real slots.</summary>
    public async Task<Result<Booking>> HoldAsync(Guid courtId, Guid playerId, DateTimeOffset slotStart, CancellationToken cancellationToken = default)
    {
        await matches.ReleaseDueAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var courts = await catalog.ListCourtsAsync(cancellationToken);
        if (courts.All(c => c.Id != courtId))
        {
            return Result<Booking>.Fail(DomainError.CourtNotFound);
        }

        if (!await catalog.PlayerExistsAsync(playerId, cancellationToken))
        {
            return Result<Booking>.Fail(DomainError.PlayerNotFound);
        }

        var start = slotStart.ToUniversalTime();
        var localDate = DateOnly.FromDateTime(ClubTime.ToLocal(club.Schedule.TimeZone, start).DateTime);
        if (!IsBookableDate(localDate, now) || club.Schedule.SlotsFor(localDate).All(s => s.Start != start))
        {
            return Result<Booking>.Fail(DomainError.InvalidSlot);
        }

        var slot = club.Schedule.SlotsFor(localDate).First(s => s.Start == start);
        var hold = Booking.Hold(courtId, playerId, slot, club.Prices.PriceFor(slot, club.Schedule.TimeZone), now);
        if (!hold.IsSuccess)
        {
            return hold;
        }

        var stored = await bookings.TryAddHoldAsync(hold.Value, now, cancellationToken);
        return stored.IsSuccess ? hold : Result<Booking>.Fail(stored.Error!.Value);
    }

    public Task<Result<Booking>> ConfirmAsync(Actor actor, Guid bookingId, CancellationToken cancellationToken = default) =>
        ChangeAsync(actor, bookingId, (booking, now, _) => Task.FromResult(booking.Confirm(now)), cancellationToken);

    public Task<Result<Booking>> CancelAsync(Actor actor, Guid bookingId, CancellationToken cancellationToken = default) =>
        ChangeAsync(
            actor,
            bookingId,
            async (booking, now, ct) =>
            {
                // The club owner may free a court at any time (maintenance, no-show); players follow the notice period.
                var cancelled = booking.Cancel(now, actor.IsOwner ? CancellationPolicy.Unrestricted : club.Cancellation);
                if (cancelled.IsSuccess)
                {
                    // A match on this booking goes with it; both are saved together below.
                    await matches.CancelForBookingAsync(booking.Id, actor.PlayerId, ct);
                }

                return cancelled;
            },
            cancellationToken);

    public async Task<Result<Booking>> GetAsync(Actor actor, Guid bookingId, CancellationToken cancellationToken = default)
    {
        var booking = await bookings.FindAsync(bookingId, cancellationToken);
        return CanSee(actor, booking) ? Result<Booking>.Ok(booking!) : Result<Booking>.Fail(DomainError.BookingNotFound);
    }

    public Task<IReadOnlyList<Booking>> ListForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        bookings.ListForPlayerAsync(playerId, cancellationToken);

    public BookingStatus StatusOf(Booking booking)
    {
        ArgumentNullException.ThrowIfNull(booking);
        return booking.StatusAt(clock.GetUtcNow());
    }

    // Someone else's booking looks exactly like a missing one, so ids cannot be probed.
    private static bool CanSee(Actor actor, Booking? booking)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return booking is not null && (actor.IsOwner || booking.PlayerId == actor.PlayerId);
    }

    private async Task<Result<Booking>> ChangeAsync(Actor actor, Guid bookingId, Func<Booking, DateTimeOffset, CancellationToken, Task<Result>> change, CancellationToken cancellationToken)
    {
        var booking = await bookings.FindAsync(bookingId, cancellationToken);
        if (!CanSee(actor, booking))
        {
            return Result<Booking>.Fail(DomainError.BookingNotFound);
        }

        var outcome = await change(booking!, clock.GetUtcNow(), cancellationToken);

        // Saved even when the change failed: a confirm that finds the hold lapsed marks it Expired.
        var saved = await bookings.SaveChangesAsync(cancellationToken);
        if (!saved.IsSuccess)
        {
            return Result<Booking>.Fail(saved.Error!.Value);
        }

        return outcome.IsSuccess ? Result<Booking>.Ok(booking!) : Result<Booking>.Fail(outcome.Error!.Value);
    }

    private bool IsBookableDate(DateOnly date, DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(ClubTime.ToLocal(club.Schedule.TimeZone, now).DateTime);
        return date >= today && date <= today.AddDays(club.BookingHorizonDays);
    }
}
