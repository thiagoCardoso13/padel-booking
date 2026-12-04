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

    private static readonly Guid Court1 = DemoSeed.Courts[0].Id;

    /// <summary>Stores a confirmed booking for Lucia (the match needs one) and builds a match on it.</summary>
    private static async Task<OpenMatch> NewMatchAsync(TestDatabase database, Slot? slot = null, Guid? court = null)
    {
        var booking = Booking.Hold(court ?? Court1, Lucia, slot ?? Saturday, Money.FromEuros(32), Now).Value;
        await using var db = database.NewContext();
        Assert.True((await new BookingRepository(db).TryAddHoldAsync(booking, Now)).IsSuccess);
        booking.Confirm(Now);
        await db.SaveChangesAsync();
        return OpenMatch.Publish(booking, 4.0m, 3.0m, 5.0m, Now).Value;
    }

    [Fact]
    public async Task A_match_with_players_survives_a_round_trip()
    {
        var database = await postgres.CreateDatabaseAsync();
        var match = await NewMatchAsync(database);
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
        var match = await NewMatchAsync(database);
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
        var match = await NewMatchAsync(database);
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

[Collection(PostgresTestGroup.Name)]
public class MatchRepositoryTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Now = new(2027, 2, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Lucia = DemoSeed.Players[0].Id;
    private static readonly Guid Marc = DemoSeed.Players[1].Id;

    private static Slot Day(int day, int hour = 8) =>
        new(new DateTimeOffset(2027, 2, day, hour, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 2, day, hour, 0, 0, TimeSpan.Zero).AddMinutes(90));

    /// <summary>Stores a confirmed booking and a match on it. Level range 3.0 to 5.0.</summary>
    private static async Task<OpenMatch> Stored(TestDatabase database, Slot slot, int courtIndex = 0)
    {
        var booking = Booking.Hold(DemoSeed.Courts[courtIndex].Id, Lucia, slot, Money.FromEuros(32), Now).Value;
        await using var db = database.NewContext();
        Assert.True((await new BookingRepository(db).TryAddHoldAsync(booking, Now)).IsSuccess);
        booking.Confirm(Now);
        await db.SaveChangesAsync();
        var match = OpenMatch.Publish(booking, 4.0m, 3.0m, 5.0m, Now).Value;
        Assert.True((await new MatchRepository(db).AddAsync(match)).IsSuccess);
        return match;
    }

    [Fact]
    public async Task A_booking_can_carry_only_one_match()
    {
        var database = await postgres.CreateDatabaseAsync();
        var first = await Stored(database, Day(20));
        await using var db = database.NewContext();
        var booking = (await new BookingRepository(db).FindAsync(first.BookingId))!;

        var second = await new MatchRepository(db).AddAsync(OpenMatch.Publish(booking, 4.0m, 3.0m, 5.0m, Now).Value);

        Assert.Equal(DomainError.MatchAlreadyPublished, second.Error);
    }

    [Fact]
    public async Task The_board_has_open_future_matches_soonest_first_and_honors_the_level()
    {
        var database = await postgres.CreateDatabaseAsync();
        var later = await Stored(database, Day(22), courtIndex: 0);
        var sooner = await Stored(database, Day(20), courtIndex: 1);
        var cancelled = await Stored(database, Day(21), courtIndex: 2);
        await using (var db = database.NewContext())
        {
            var loaded = await new MatchRepository(db).FindAsync(cancelled.Id);
            loaded!.Cancel(Now);
            await db.SaveChangesAsync();
        }

        await using var read = database.NewContext();
        var repo = new MatchRepository(read);

        Assert.Equal([sooner.Id, later.Id], (await repo.ListOpenAsync(Now, null)).Select(m => m.Id));
        Assert.Equal(2, (await repo.ListOpenAsync(Now, 4.0m)).Count);
        Assert.Equal(2, (await repo.ListOpenAsync(Now, 3.0m)).Count); // limits are inside
        Assert.Empty(await repo.ListOpenAsync(Now, 2.5m));
        Assert.Empty(await repo.ListOpenAsync(new DateTimeOffset(2027, 3, 1, 0, 0, 0, TimeSpan.Zero), null)); // already started
    }

    [Fact]
    public async Task A_player_finds_the_matches_they_are_in()
    {
        var database = await postgres.CreateDatabaseAsync();
        var match = await Stored(database, Day(20));
        await using (var db = database.NewContext())
        {
            var loaded = await new MatchRepository(db).FindAsync(match.Id);
            loaded!.Join(Marc, 3.5m, Now);
            await db.SaveChangesAsync();
        }

        await using var read = database.NewContext();
        var repo = new MatchRepository(read);

        Assert.Single(await repo.ListForPlayerAsync(Marc));
        Assert.Single(await repo.ListForPlayerAsync(Lucia));
        Assert.Empty(await repo.ListForPlayerAsync(DemoSeed.Players[2].Id));
    }

    [Fact]
    public async Task Only_open_matches_inside_the_twelve_hour_window_are_due()
    {
        var database = await postgres.CreateDatabaseAsync();
        var soon = await Stored(database, Day(11, 3), courtIndex: 0); // starts 15 hours after Now
        var far = await Stored(database, Day(20), courtIndex: 1);
        await using var read = database.NewContext();
        var repo = new MatchRepository(read);

        Assert.Empty(await repo.ListDueForReleaseAsync(Now));
        Assert.Equal([soon.Id], (await repo.ListDueForReleaseAsync(soon.Slot.Start - TimeSpan.FromHours(12))).Select(m => m.Id));
        Assert.Equal(2, (await repo.ListDueForReleaseAsync(far.Slot.Start - TimeSpan.FromHours(12))).Count);
    }

    [Fact]
    public async Task A_stale_save_is_refused_and_the_loaded_state_is_dropped()
    {
        var database = await postgres.CreateDatabaseAsync();
        var match = await Stored(database, Day(20));
        await using var a = database.NewContext();
        await using var b = database.NewContext();
        var repoA = new MatchRepository(a);
        var repoB = new MatchRepository(b);
        (await repoA.FindAsync(match.Id))!.Join(Marc, 3.5m, Now);
        (await repoB.FindAsync(match.Id))!.Join(DemoSeed.Players[2].Id, 5.0m, Now);

        Assert.True((await repoA.SaveChangesAsync()).IsSuccess);
        Assert.Equal(DomainError.ConcurrentUpdate, (await repoB.SaveChangesAsync()).Error);

        var fresh = await repoB.FindAsync(match.Id); // read again after the refusal: sees Marc, not Irene
        Assert.Equal([Lucia, Marc], fresh!.Players);
    }
}
