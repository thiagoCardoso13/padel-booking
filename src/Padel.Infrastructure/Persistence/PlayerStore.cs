using Microsoft.EntityFrameworkCore;
using Npgsql;
using Padel.Application;
using Padel.Domain;

namespace Padel.Infrastructure.Persistence;

public sealed class PlayerStore(PadelDbContext db) : IPlayerStore
{
    private const string UniqueViolation = "23505";

    public async Task<PlayerCredentials?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var row = await db.Players.AsNoTracking()
            .Where(p => p.Email == email)
            .Select(p => new { Player = p, Hash = EF.Property<string?>(p, PadelDbContext.PasswordHash) })
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : new PlayerCredentials(row.Player, row.Hash);
    }

    public Task<Player?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Player>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default) =>
        await db.Players.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync(cancellationToken);

    public async Task<Result> AddAsync(Player player, string passwordHash, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(player);
        var entry = db.Players.Add(player);
        entry.Property(PadelDbContext.PasswordHash).CurrentValue = passwordHash;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Result.Ok;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            entry.State = EntityState.Detached;
            return Result.Fail(DomainError.EmailTaken);
        }
    }
}
