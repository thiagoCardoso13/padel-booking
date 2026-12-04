using Microsoft.EntityFrameworkCore;
using Padel.Application;
using Padel.Domain;

namespace Padel.Infrastructure.Persistence;

public sealed class ClubCatalog(PadelDbContext db) : IClubCatalog
{
    public async Task<IReadOnlyList<Court>> ListCourtsAsync(CancellationToken cancellationToken = default) =>
        await db.Courts.AsNoTracking().OrderBy(c => c.Name).ToListAsync(cancellationToken);

    public Task<bool> PlayerExistsAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        db.Players.AnyAsync(p => p.Id == playerId, cancellationToken);
}
