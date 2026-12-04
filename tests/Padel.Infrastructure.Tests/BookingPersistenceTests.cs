using Microsoft.EntityFrameworkCore;
using Npgsql;
using Padel.Domain;
using Padel.Infrastructure.Persistence;

namespace Padel.Infrastructure.Tests;

[Collection(PostgresTestGroup.Name)]
public class BookingPersistenceTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Now = new(2027, 2, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly Slot Slot = new(new DateTimeOffset(2027, 2, 17, 8, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 2, 17, 9, 30, 0, TimeSpan.Zero));
    private static readonly Guid Court1 = DemoSeed.Courts[0].Id;
    private static readonly Guid Court2 = DemoSeed.Courts[1].Id;
    private static readonly Guid Lucia = DemoSeed.Players[0].Id;
    private static readonly Guid Marc = DemoSeed.Players[1].Id;

    private static Booking Hold(Guid court, Guid player, Slot slot, DateTimeOffset? now = null) =>
        Booking.Hold(court, player, slot, Money.FromEuros(32), now ?? Now).Value;

    private static Slot Shift(Slot slot, TimeSpan by) => new(slot.Start + by, slot.End + by);

    [Fact]
    public async Task The_model_and_the_migration_agree()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();

        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task The_demo_seed_is_idempotent()
    {
        var database = await postgres.CreateDatabaseAsync(); // seeds once
        await using var db = database.NewContext();

        await DemoSeed.RunAsync(db, new IdentityPasswordHasher(), "test-password-123");

        Assert.Equal(4, await db.Courts.CountAsync());
        Assert.Equal(5, await db.Players.CountAsync());
    }

    [Fact]
    public async Task A_booking_survives_a_round_trip()
    {
        var database = await postgres.CreateDatabaseAsync();
        var booking = Hold(Court1, Lucia, Slot);
        await using (var db = database.NewContext())
        {
            Assert.True((await new BookingRepository(db).TryAddHoldAsync(booking, Now)).IsSuccess);
        }

        await using var read = database.NewContext();
        var loaded = await new BookingRepository(read).FindAsync(booking.Id);

        Assert.NotNull(loaded);
        Assert.Equal(Slot, loaded.Slot);
        Assert.Equal(3200, loaded.Price.Cents);
        Assert.Equal(BookingStatus.Held, loaded.Status);
        Assert.Equal(Now + TimeSpan.FromMinutes(10), loaded.HeldUntil);
        Assert.Equal(Lucia, loaded.PlayerId);
    }

    [Fact]
    public async Task Confirming_is_saved()
    {
        var database = await postgres.CreateDatabaseAsync();
        var booking = Hold(Court1, Lucia, Slot);
        await using (var db = database.NewContext())
        {
            await new BookingRepository(db).TryAddHoldAsync(booking, Now);
        }

        await using (var db = database.NewContext())
        {
            var repo = new BookingRepository(db);
            var loaded = (await repo.FindAsync(booking.Id))!;
            Assert.True(loaded.Confirm(Now + TimeSpan.FromMinutes(2)).IsSuccess);
            await repo.SaveChangesAsync();
        }

        await using var read = database.NewContext();
        Assert.Equal(BookingStatus.Confirmed, (await new BookingRepository(read).FindAsync(booking.Id))!.Status);
    }

    [Fact]
    public async Task A_second_booking_on_the_same_court_and_time_is_refused()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db1 = database.NewContext();
        await using var db2 = database.NewContext();

        var first = await new BookingRepository(db1).TryAddHoldAsync(Hold(Court1, Lucia, Slot), Now);
        var second = await new BookingRepository(db2).TryAddHoldAsync(Hold(Court1, Marc, Slot), Now);

        Assert.True(first.IsSuccess);
        Assert.Equal(DomainError.SlotTaken, second.Error);
    }

    [Fact]
    public async Task A_partly_overlapping_time_is_refused_but_back_to_back_and_other_courts_are_fine()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var repo = new BookingRepository(db);
        await repo.TryAddHoldAsync(Hold(Court1, Lucia, Slot), Now);

        var overlapping = await repo.TryAddHoldAsync(Hold(Court1, Marc, Shift(Slot, TimeSpan.FromMinutes(30))), Now);
        var backToBack = await repo.TryAddHoldAsync(Hold(Court1, Marc, Shift(Slot, TimeSpan.FromMinutes(90))), Now);
        var otherCourt = await repo.TryAddHoldAsync(Hold(Court2, Marc, Slot), Now);

        Assert.Equal(DomainError.SlotTaken, overlapping.Error);
        Assert.True(backToBack.IsSuccess);
        Assert.True(otherCourt.IsSuccess);
    }

    [Fact]
    public async Task A_cancelled_booking_frees_the_slot()
    {
        var database = await postgres.CreateDatabaseAsync();
        var booking = Hold(Court1, Lucia, Slot);
        await using (var db = database.NewContext())
        {
            var repo = new BookingRepository(db);
            await repo.TryAddHoldAsync(booking, Now);
            booking.Cancel(Now, CancellationPolicy.Default);
            await repo.SaveChangesAsync();
        }

        await using var db2 = database.NewContext();
        var again = await new BookingRepository(db2).TryAddHoldAsync(Hold(Court1, Marc, Slot), Now);

        Assert.True(again.IsSuccess);
    }

    [Fact]
    public async Task A_hold_that_ran_out_stops_blocking_without_any_background_job()
    {
        var database = await postgres.CreateDatabaseAsync();
        var lapsed = Hold(Court1, Lucia, Slot);
        await using (var db = database.NewContext())
        {
            await new BookingRepository(db).TryAddHoldAsync(lapsed, Now);
        }

        var later = lapsed.HeldUntil; // exactly when the hold ends

        await using var db2 = database.NewContext();
        var repo = new BookingRepository(db2);
        Assert.Empty(await repo.GetBlockingAsync(Court1, Slot, later));
        var retry = await repo.TryAddHoldAsync(Hold(Court1, Marc, Slot, later), later);

        Assert.True(retry.IsSuccess);
        await using var read = database.NewContext();
        Assert.Equal(BookingStatus.Expired, (await new BookingRepository(read).FindAsync(lapsed.Id))!.Status);
    }

    [Fact]
    public async Task A_hold_still_inside_its_time_keeps_blocking()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var repo = new BookingRepository(db);
        var held = Hold(Court1, Lucia, Slot);
        await repo.TryAddHoldAsync(held, Now);
        var almost = held.HeldUntil - TimeSpan.FromSeconds(1);

        Assert.Single(await repo.GetBlockingAsync(Court1, Slot, almost));
        Assert.Equal(DomainError.SlotTaken, (await repo.TryAddHoldAsync(Hold(Court1, Marc, Slot, almost), almost)).Error);
    }

    [Fact]
    public async Task Thirty_players_racing_for_one_slot_get_exactly_one_winner()
    {
        var database = await postgres.CreateDatabaseAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 30).Select(async i =>
        {
            await using var db = database.NewContext();
            var player = DemoSeed.Players[i % DemoSeed.Players.Count].Id;
            return await new BookingRepository(db).TryAddHoldAsync(Hold(Court1, player, Slot), Now);
        }));

        Assert.Equal(1, results.Count(r => r.IsSuccess));
        Assert.Equal(29, results.Count(r => r.Error == DomainError.SlotTaken));
        Assert.All(results.Where(r => !r.IsSuccess), r => Assert.Equal(DomainError.SlotTaken, r.Error));
        await using var read = database.NewContext();
        Assert.Equal(1, await read.Bookings.CountAsync());
    }

    [Fact]
    public async Task The_database_itself_refuses_overlapping_blocking_rows_even_without_the_repository()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        db.Bookings.Add(Hold(Court1, Lucia, Slot));
        db.Bookings.Add(Hold(Court1, Marc, Slot));

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        Assert.Equal("23P01", ((PostgresException)ex.InnerException!).SqlState);
    }

    [Fact]
    public async Task A_booking_needs_a_real_court_and_player()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        db.Bookings.Add(Hold(Guid.NewGuid(), Lucia, Slot));

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        Assert.Equal("23503", ((PostgresException)ex.InnerException!).SqlState);
    }
}
