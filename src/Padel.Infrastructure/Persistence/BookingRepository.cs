using Microsoft.EntityFrameworkCore;
using Npgsql;
using Padel.Application;
using Padel.Domain;

namespace Padel.Infrastructure.Persistence;

public sealed class BookingRepository(PadelDbContext db) : IBookingRepository
{
    private const string ExclusionViolation = "23P01";

    public async Task<Result> TryAddHoldAsync(Booking booking, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(booking);

        // Holds that ran out are marked first, so they free the slot. The database constraint
        // only knows about stored status; time-based expiry is settled here, in the same
        // transaction as the insert.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // One writer per court at a time. Without this, two inserts that overlap can each wait for
        // the other's exclusion check and PostgreSQL aborts one with a deadlock (40P01). The lock is
        // released when the transaction ends; the constraint below stays as the final guard.
        var lockKey = booking.CourtId.ToString();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", cancellationToken);

        var start = booking.Slot.Start;
        var end = booking.Slot.End;
        var courtId = booking.CourtId;
        var nowUtc = now.ToUniversalTime();
        await db.Bookings
            .Where(b => b.CourtId == courtId
                && b.Status == BookingStatus.Held
                && b.HeldUntil <= nowUtc
                && b.Slot.Start < end
                && start < b.Slot.End)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, BookingStatus.Expired), cancellationToken);

        db.Bookings.Add(booking);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Result.Ok;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: ExclusionViolation })
        {
            db.Entry(booking).State = EntityState.Detached;
            return Result.Fail(DomainError.SlotTaken);
        }
    }

    public async Task<int> ExpireLapsedHoldsAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        var nowUtc = now.ToUniversalTime();
        return await db.Bookings
            .Where(b => b.Status == BookingStatus.Held && b.HeldUntil <= nowUtc)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, BookingStatus.Expired), cancellationToken);
    }

    public async Task<IReadOnlyList<Booking>> ListConfirmedStartingAsync(DateTimeOffset after, DateTimeOffset until, CancellationToken cancellationToken = default)
    {
        var fromUtc = after.ToUniversalTime();
        var toUtc = until.ToUniversalTime();
        return await db.Bookings.AsNoTracking()
            .Where(b => b.Status == BookingStatus.Confirmed && b.Slot.Start > fromUtc && b.Slot.Start <= toUtc)
            .OrderBy(b => b.Slot.Start)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Booking>> GetBlockingAsync(Guid courtId, Slot window, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        var start = window.Start;
        var end = window.End;
        var nowUtc = now.ToUniversalTime();
        return await db.Bookings
            .AsNoTracking()
            .Where(b => b.CourtId == courtId
                && (b.Status == BookingStatus.Confirmed || (b.Status == BookingStatus.Held && b.HeldUntil > nowUtc))
                && b.Slot.Start < end
                && start < b.Slot.End)
            .OrderBy(b => b.Slot.Start)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Booking>> ListBlockingAsync(Slot window, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        var start = window.Start;
        var end = window.End;
        var nowUtc = now.ToUniversalTime();
        return await db.Bookings
            .AsNoTracking()
            .Where(b => (b.Status == BookingStatus.Confirmed || (b.Status == BookingStatus.Held && b.HeldUntil > nowUtc))
                && b.Slot.Start < end
                && start < b.Slot.End)
            .OrderBy(b => b.Slot.Start)
            .ThenBy(b => b.CourtId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Booking>> ListForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        await db.Bookings.AsNoTracking()
            .Where(b => b.PlayerId == playerId)
            .OrderByDescending(b => b.Slot.Start)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Booking>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default) =>
        await db.Bookings.AsNoTracking().Where(b => ids.Contains(b.Id)).ToListAsync(cancellationToken);

    public Task<Booking?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Bookings.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public async Task<Result> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Result.Ok;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Fail(DomainError.ConcurrentUpdate);
        }
    }
}
