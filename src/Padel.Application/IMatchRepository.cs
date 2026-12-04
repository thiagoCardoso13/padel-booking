using Padel.Domain;

namespace Padel.Application;

public interface IMatchRepository
{
    /// <summary>Fails with <see cref="DomainError.MatchAlreadyPublished"/> when the booking already has a match.</summary>
    Task<Result> AddAsync(OpenMatch match, CancellationToken cancellationToken = default);

    Task<OpenMatch?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    Task<OpenMatch?> FindByBookingAsync(Guid bookingId, CancellationToken cancellationToken = default);

    /// <summary>Open matches that have not started, soonest first. With a level, only those that accept it.</summary>
    Task<IReadOnlyList<OpenMatch>> ListOpenAsync(DateTimeOffset now, decimal? level, CancellationToken cancellationToken = default);

    /// <summary>Matches a player is in (any status), newest first.</summary>
    Task<IReadOnlyList<OpenMatch>> ListForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default);

    /// <summary>Open matches whose release moment has come (12 hours before the start).</summary>
    Task<IReadOnlyList<OpenMatch>> ListDueForReleaseAsync(DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves changes. Fails with <see cref="DomainError.ConcurrentUpdate"/> when someone changed the
    /// same match first; in that case loaded matches are dropped so the next read is fresh.
    /// </summary>
    Task<Result> SaveChangesAsync(CancellationToken cancellationToken = default);
}
