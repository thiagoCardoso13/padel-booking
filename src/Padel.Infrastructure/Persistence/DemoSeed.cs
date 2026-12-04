using Microsoft.EntityFrameworkCore;
using Padel.Application;
using Padel.Domain;

namespace Padel.Infrastructure.Persistence;

/// <summary>Demo club with four courts, four players and an owner. Safe to run more than once.</summary>
public static class DemoSeed
{
    public static readonly IReadOnlyList<Court> Courts =
    [
        new(Guid.Parse("a0000000-0000-0000-0000-000000000001"), "Court 1"),
        new(Guid.Parse("a0000000-0000-0000-0000-000000000002"), "Court 2"),
        new(Guid.Parse("a0000000-0000-0000-0000-000000000003"), "Court 3"),
        new(Guid.Parse("a0000000-0000-0000-0000-000000000004"), "Court 4"),
    ];

    public static readonly IReadOnlyList<Player> Players =
    [
        new(Guid.Parse("b0000000-0000-0000-0000-000000000001"), "Lucia Ferrer", "lucia@example.com", 4.0m),
        new(Guid.Parse("b0000000-0000-0000-0000-000000000002"), "Marc Soler", "marc@example.com", 3.5m),
        new(Guid.Parse("b0000000-0000-0000-0000-000000000003"), "Irene Vidal", "irene@example.com", 5.0m),
        new(Guid.Parse("b0000000-0000-0000-0000-000000000004"), "Pablo Ruiz", "pablo@example.com", 2.5m),
    ];

    public static readonly Player Owner =
        new(Guid.Parse("b0000000-0000-0000-0000-0000000000f1"), "Club Owner", "owner@example.com", 4.0m, PlayerRole.Owner);

    /// <summary>All demo accounts share one password, chosen by the caller (never stored in code).</summary>
    public static async Task RunAsync(PadelDbContext db, IPasswordHasher hasher, string demoPassword, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(hasher);
        ArgumentException.ThrowIfNullOrWhiteSpace(demoPassword);

        var knownCourts = await db.Courts.Select(c => c.Id).ToListAsync(cancellationToken);
        db.Courts.AddRange(Courts.Where(c => !knownCourts.Contains(c.Id)));

        var knownPlayers = await db.Players.Select(p => p.Id).ToListAsync(cancellationToken);
        foreach (var player in Players.Append(Owner).Where(p => !knownPlayers.Contains(p.Id)))
        {
            db.Players.Add(player).Property(PadelDbContext.PasswordHash).CurrentValue = hasher.Hash(demoPassword);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
