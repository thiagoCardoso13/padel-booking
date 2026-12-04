using Padel.Domain;

namespace Padel.Application;

public interface IBookingRepository
{
    /// <summary>
    /// Stores a new hold. Fails with <see cref="DomainError.SlotTaken"/> when another booking
    /// already blocks an overlapping time on the same court. A hold whose time ran out no longer blocks.
    /// </summary>
    Task<Result> TryAddHoldAsync(Booking booking, DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>Bookings that block the court at <paramref name="now"/> and overlap the window.</summary>
    Task<IReadOnlyList<Booking>> GetBlockingAsync(Guid courtId, Slot window, DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>Bookings of every court that block at <paramref name="now"/> and overlap the window, by start time.</summary>
    Task<IReadOnlyList<Booking>> ListBlockingAsync(Slot window, DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>All bookings of one player, newest slot first.</summary>
    Task<IReadOnlyList<Booking>> ListForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Booking>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>Marks holds whose time ran out as Expired. Returns how many. Reads already treat them as expired; this tidies the stored status.</summary>
    Task<int> ExpireLapsedHoldsAsync(DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>Confirmed bookings that start after <paramref name="after"/> and no later than <paramref name="until"/>.</summary>
    Task<IReadOnlyList<Booking>> ListConfirmedStartingAsync(DateTimeOffset after, DateTimeOffset until, CancellationToken cancellationToken = default);

    Task<Booking?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves changes made to loaded bookings (confirm, cancel, expire). Fails with
    /// <see cref="DomainError.ConcurrentUpdate"/> when someone else changed the same booking first.
    /// </summary>
    Task<Result> SaveChangesAsync(CancellationToken cancellationToken = default);
}
