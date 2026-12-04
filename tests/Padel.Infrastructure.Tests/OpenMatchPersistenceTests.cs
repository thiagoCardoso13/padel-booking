using Microsoft.EntityFrameworkCore;
using Padel.Domain;
using Padel.Infrastructure.Persistence;

namespace Padel.Infrastructure.Tests;

[Collection(PostgresTestGroup.Name)]
public class OpenMatchPersistenceTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Now = new(2027, 2, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly Slot Saturday = new(new DateTimeOffset(2027, 2, 20, 8, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 2, 20, 9, 30, 0, TimeSpan.Zero));
    private static readonly Guid Lucia = DemoSeed.Players[0].Id;
    private static readonly Guid Marc = DemoSeed.Players[1].Id;
    private static readonly Guid Irene = DemoSeed.Players[2].Id;

    private static OpenMatch NewMatch() => OpenMatch.Publish(Saturday, Lucia, 4.0m, 3.0m, 5.0m, Now).Value;

    [Fact]
    public async Task A_match_with_players_survives_a_round_trip()
    {
        var database = await postgres.CreateDatabaseAsync();
        var match = NewMatch();
        match.Join(Marc, 3.5m, Now);
        match.Join(Irene, 5.0m, Now);
        await using (var db = database.NewContext())
        {
            db.OpenMatches.Add(match);
            await db.SaveChangesAsync();
        }

        await using var read = database.NewContext();
        var loaded = await read.OpenMatches.SingleAsync(m => m.Id == match.Id);

        Assert.Equal([Lucia, Marc, Irene], loaded.Players);
        Assert.Equal(MatchStatus.Open, loaded.Status);
        Assert.Equal(Saturday, loaded.Slot);
        Assert.Equal((3.0m, 5.0m), (loaded.LevelFrom, loaded.LevelTo));
    }

    [Fact]
    public async Task A_loaded_match_keeps_enforcing_its_rules_and_saves_the_change()
    {
        var database = await postgres.CreateDatabaseAsync();
        var match = NewMatch();
        await using (var db = database.NewContext())
        {
            db.OpenMatches.Add(match);
            await db.SaveChangesAsync();
        }

        await using (var db = database.NewContext())
        {
            var loaded = await db.OpenMatches.SingleAsync(m => m.Id == match.Id);
            Assert.Equal(DomainError.LevelOutOfRange, loaded.Join(Marc, 2.0m, Now).Error);
            Assert.True(loaded.Join(Marc, 4.0m, Now).IsSuccess);
            await db.SaveChangesAsync();
        }

        await using var read = database.NewContext();
        Assert.Equal([Lucia, Marc], (await read.OpenMatches.SingleAsync(m => m.Id == match.Id)).Players);
    }

    [Fact]
    public async Task Two_players_joining_at_the_same_moment_cannot_overwrite_each_other()
    {
        var database = await postgres.CreateDatabaseAsync();
        var match = NewMatch();
        await using (var db = database.NewContext())
        {
            db.OpenMatches.Add(match);
            await db.SaveChangesAsync();
        }

        await using var a = database.NewContext();
        await using var b = database.NewContext();
        var matchA = await a.OpenMatches.SingleAsync(m => m.Id == match.Id);
        var matchB = await b.OpenMatches.SingleAsync(m => m.Id == match.Id);
        matchA.Join(Marc, 4.0m, Now);
        matchB.Join(Irene, 4.0m, Now);

        await a.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => b.SaveChangesAsync());

        await using var read = database.NewContext();
        Assert.Equal([Lucia, Marc], (await read.OpenMatches.SingleAsync(m => m.Id == match.Id)).Players);
    }
}
