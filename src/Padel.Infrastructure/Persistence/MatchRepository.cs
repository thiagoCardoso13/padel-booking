using Microsoft.EntityFrameworkCore;
using Npgsql;
using Padel.Application;
using Padel.Domain;

namespace Padel.Infrastructure.Persistence;

public sealed class MatchRepository(PadelDbContext db) : IMatchRepository
{
    private const string UniqueViolation = "23505";
    private const string PlayersColumn = "_players";
    private const int PageSize = 50;

    public async Task<Result> AddAsync(OpenMatch match, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(match);
        var entry = db.OpenMatches.Add(match);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Result.Ok;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            entry.State = EntityState.Detached;
            return Result.Fail(DomainError.MatchAlreadyPublished);
        }
    }

    public Task<OpenMatch?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.OpenMatches.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public Task<OpenMatch?> FindByBookingAsync(Guid bookingId, CancellationToken cancellationToken = default) =>
        db.OpenMatches.FirstOrDefaultAsync(m => m.BookingId == bookingId, cancellationToken);

    public async Task<IReadOnlyList<OpenMatch>> ListOpenAsync(DateTimeOffset now, decimal? level, CancellationToken cancellationToken = default)
    {
        var nowUtc = now.ToUniversalTime();
        return await db.OpenMatches.AsNoTracking()
            .Where(m => m.Status == MatchStatus.Open
                && m.Slot.Start > nowUtc
                && (level == null || (m.LevelFrom <= level && m.LevelTo >= level)))
            .OrderBy(m => m.Slot.Start)
            .Take(PageSize)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OpenMatch>> ListForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        await db.OpenMatches.AsNoTracking()
            .Where(m => EF.Property<List<Guid>>(m, PlayersColumn).Contains(playerId))
            .OrderByDescending(m => m.Slot.Start)
            .Take(PageSize)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<OpenMatch>> ListDueForReleaseAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        var cutoff = (now + OpenMatch.ReleaseBefore).ToUniversalTime();
        return await db.OpenMatches
            .Where(m => m.Status == MatchStatus.Open && m.Slot.Start <= cutoff)
            .ToListAsync(cancellationToken);
    }

    public async Task<Result> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Result.Ok;
        }
        catch (DbUpdateConcurrencyException)
        {
            // Drop what was loaded so the caller's next read sees the other writer's version.
            db.ChangeTracker.Clear();
            return Result.Fail(DomainError.ConcurrentUpdate);
        }
    }
}
