using Padel.Domain;

namespace Padel.Application;

public sealed record MatchPlayerView(Guid Id, string Name, decimal Level, bool IsOrganizer);

public sealed record MatchView(OpenMatch Match, string CourtName, Money BookingPrice, IReadOnlyList<MatchPlayerView> Players)
{
    /// <summary>The court price split four ways, rounded up to the cent.</summary>
    public int PricePerPlayerCents => (BookingPrice.Cents + OpenMatch.Capacity - 1) / OpenMatch.Capacity;
}

public sealed class MatchService(
    IMatchRepository matches,
    IBookingRepository bookings,
    IPlayerStore players,
    IClubCatalog catalog,
    INotificationOutbox outbox,
    Messages messages,
    TimeProvider clock)
{
    private const int JoinAttempts = 4;

    /// <summary>Publishes a match on one of the organizer's confirmed bookings.</summary>
    public async Task<Result<MatchView>> PublishAsync(Actor actor, Guid bookingId, decimal levelFrom, decimal levelTo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var booking = await bookings.FindAsync(bookingId, cancellationToken);
        if (booking is null || booking.PlayerId != actor.PlayerId)
        {
            return Result<MatchView>.Fail(DomainError.BookingNotFound);
        }

        var organizer = await players.FindAsync(actor.PlayerId, cancellationToken);
        if (organizer is null)
        {
            return Result<MatchView>.Fail(DomainError.PlayerNotFound);
        }

        var match = OpenMatch.Publish(booking, organizer.Level, levelFrom, levelTo, clock.GetUtcNow());
        if (!match.IsSuccess)
        {
            return Result<MatchView>.Fail(match.Error!.Value);
        }

        var stored = await matches.AddAsync(match.Value, cancellationToken);
        return stored.IsSuccess ? Result<MatchView>.Ok(await ViewAsync(match.Value, cancellationToken)) : Result<MatchView>.Fail(stored.Error!.Value);
    }

    public async Task<IReadOnlyList<MatchView>> ListOpenAsync(decimal? level, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        await ReleaseDueAsync(cancellationToken);
        return await ViewsAsync(await matches.ListOpenAsync(now, level, cancellationToken), cancellationToken);
    }

    public async Task<IReadOnlyList<MatchView>> ListForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        await ViewsAsync(await matches.ListForPlayerAsync(playerId, cancellationToken), cancellationToken);

    public async Task<Result<MatchView>> GetAsync(Guid matchId, CancellationToken cancellationToken = default)
    {
        await ReleaseDueAsync(cancellationToken);
        var match = await matches.FindAsync(matchId, cancellationToken);
        return match is null ? Result<MatchView>.Fail(DomainError.MatchNotFound) : Result<MatchView>.Ok(await ViewAsync(match, cancellationToken));
    }

    /// <summary>
    /// Adds the player. Two people taking the last seat at once cannot both get it: the second save
    /// is refused by the database, the match is read again, and the rules are applied to the new state.
    /// </summary>
    public async Task<Result<MatchView>> JoinAsync(Actor actor, Guid matchId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var player = await players.FindAsync(actor.PlayerId, cancellationToken);
        if (player is null)
        {
            return Result<MatchView>.Fail(DomainError.PlayerNotFound);
        }

        // The fourth player tells everyone the match is on.
        return await ChangeAsync(
            matchId,
            (match, now) => match.Join(player.Id, player.Level, now),
            (match, court, now) => match.Status == MatchStatus.Full ? match.Players.Select(id => messages.MatchFull(id, match, court, now)) : [],
            cancellationToken);
    }

    public Task<Result<MatchView>> LeaveAsync(Actor actor, Guid matchId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return ChangeAsync(matchId, (match, now) => match.Leave(actor.PlayerId, now), (_, _, _) => [], cancellationToken);
    }

    /// <summary>The organizer (or the owner) withdraws the match. The booking stays with the organizer.</summary>
    public async Task<Result<MatchView>> CancelAsync(Actor actor, Guid matchId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var match = await matches.FindAsync(matchId, cancellationToken);
        if (match is null)
        {
            return Result<MatchView>.Fail(DomainError.MatchNotFound);
        }

        if (match.OrganizerId != actor.PlayerId && !actor.IsOwner)
        {
            return Result<MatchView>.Fail(DomainError.MatchNotFound);
        }

        return await ChangeAsync(
            matchId,
            (m, now) => m.Cancel(now),
            (m, court, now) => m.Players.Where(id => id != actor.PlayerId).Select(id => messages.MatchCancelled(id, m, court, now)),
            cancellationToken);
    }

    /// <summary>
    /// Cancels the match of a booking that is being cancelled. Changes are tracked, not saved:
    /// the caller saves them together with the booking.
    /// </summary>
    public async Task CancelForBookingAsync(Guid bookingId, Guid cancelledBy, CancellationToken cancellationToken = default)
    {
        var match = await matches.FindByBookingAsync(bookingId, cancellationToken);
        var now = clock.GetUtcNow();
        if (match is null || !match.Cancel(now).IsSuccess)
        {
            return;
        }

        var court = await CourtNameAsync(match.CourtId, cancellationToken);
        foreach (var id in match.Players.Where(id => id != cancelledBy))
        {
            outbox.Queue(messages.MatchCancelled(id, match, court, now));
        }
    }

    /// <summary>
    /// Releases matches that are still not full 12 hours before they start and frees their courts.
    /// Safe to call at any time and from many places: reads call it so a late background job never
    /// leaves a stale court booked. Returns how many matches were released.
    /// </summary>
    public async Task<int> ReleaseDueAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var due = await matches.ListDueForReleaseAsync(now, cancellationToken);
        if (due.Count == 0)
        {
            return 0;
        }

        var released = 0;
        foreach (var match in due)
        {
            if (!match.Release(now).IsSuccess)
            {
                continue;
            }

            var booking = await bookings.FindAsync(match.BookingId, cancellationToken);
            booking?.Cancel(now, CancellationPolicy.Unrestricted);
            var court = await CourtNameAsync(match.CourtId, cancellationToken);
            foreach (var id in match.Players)
            {
                outbox.Queue(messages.MatchReleased(id, match, court, now));
            }

            released++;
        }

        // Matches and bookings share one unit of work, so a match never ends up released with its court still taken.
        var saved = await matches.SaveChangesAsync(cancellationToken);
        return saved.IsSuccess ? released : 0;
    }

    private async Task<string> CourtNameAsync(Guid courtId, CancellationToken cancellationToken) =>
        (await catalog.ListCourtsAsync(cancellationToken)).FirstOrDefault(c => c.Id == courtId)?.Name ?? "the court";

    private async Task<Result<MatchView>> ChangeAsync(
        Guid matchId,
        Func<OpenMatch, DateTimeOffset, Result> change,
        Func<OpenMatch, string, DateTimeOffset, IEnumerable<Notification>> notify,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < JoinAttempts; attempt++)
        {
            await ReleaseDueAsync(cancellationToken);
            var match = await matches.FindAsync(matchId, cancellationToken);
            if (match is null)
            {
                return Result<MatchView>.Fail(DomainError.MatchNotFound);
            }

            var now = clock.GetUtcNow();
            var outcome = change(match, now);
            if (!outcome.IsSuccess)
            {
                return Result<MatchView>.Fail(outcome.Error!.Value);
            }

            // Queued before the save so the message is stored in the same transaction as the change.
            var court = await CourtNameAsync(match.CourtId, cancellationToken);
            foreach (var message in notify(match, court, now).ToList())
            {
                outbox.Queue(message);
            }

            var saved = await matches.SaveChangesAsync(cancellationToken);
            if (saved.IsSuccess)
            {
                return Result<MatchView>.Ok(await ViewAsync(match, cancellationToken));
            }

            if (saved.Error != DomainError.ConcurrentUpdate)
            {
                return Result<MatchView>.Fail(saved.Error!.Value);
            }
        }

        return Result<MatchView>.Fail(DomainError.ConcurrentUpdate);
    }

    private async Task<MatchView> ViewAsync(OpenMatch match, CancellationToken cancellationToken) =>
        (await ViewsAsync([match], cancellationToken))[0];

    private async Task<IReadOnlyList<MatchView>> ViewsAsync(IReadOnlyList<OpenMatch> list, CancellationToken cancellationToken)
    {
        if (list.Count == 0)
        {
            return [];
        }

        var courts = (await catalog.ListCourtsAsync(cancellationToken)).ToDictionary(c => c.Id, c => c.Name);
        var prices = (await bookings.FindManyAsync(list.Select(m => m.BookingId).ToList(), cancellationToken)).ToDictionary(b => b.Id, b => b.Price);
        var people = (await players.FindManyAsync(list.SelectMany(m => m.Players).Distinct().ToList(), cancellationToken)).ToDictionary(p => p.Id);

        return list.Select(m => new MatchView(
            m,
            courts.GetValueOrDefault(m.CourtId, "Court"),
            prices.GetValueOrDefault(m.BookingId),
            m.Players.Select(id => people.TryGetValue(id, out var p)
                ? new MatchPlayerView(p.Id, p.Name, p.Level, id == m.OrganizerId)
                : new MatchPlayerView(id, "Former member", 0, id == m.OrganizerId)).ToList())).ToList();
    }
}
