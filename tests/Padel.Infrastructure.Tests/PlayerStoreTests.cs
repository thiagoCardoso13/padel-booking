using Microsoft.EntityFrameworkCore;
using Padel.Domain;
using Padel.Infrastructure.Persistence;

namespace Padel.Infrastructure.Tests;

[Collection(PostgresTestGroup.Name)]
public class PlayerStoreTests(PostgresFixture postgres)
{
    private static Player NewPlayer(string email = "new@example.com") => new(Guid.NewGuid(), "New Player", email, 3.5m);

    [Fact]
    public async Task A_stored_player_comes_back_with_the_hash_kept_apart_from_the_domain_record()
    {
        var database = await postgres.CreateDatabaseAsync();
        var player = NewPlayer();
        await using (var db = database.NewContext())
        {
            Assert.True((await new PlayerStore(db).AddAsync(player, "hash-123")).IsSuccess);
        }

        await using var read = database.NewContext();
        var found = await new PlayerStore(read).FindByEmailAsync("new@example.com");

        Assert.NotNull(found);
        Assert.Equal(player, found.Player);
        Assert.Equal("hash-123", found.PasswordHash);
        Assert.Equal(PlayerRole.Player, found.Player.Role);
    }

    [Fact]
    public async Task The_same_email_cannot_be_registered_twice()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var store = new PlayerStore(db);
        await store.AddAsync(NewPlayer(), "h1");

        var second = await store.AddAsync(NewPlayer(), "h2");

        Assert.Equal(DomainError.EmailTaken, second.Error);
        Assert.Equal(6, await db.Players.CountAsync()); // 5 seeded + the first
    }

    [Fact]
    public async Task The_seeded_owner_has_the_owner_role_and_a_working_password()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();

        var owner = await new PlayerStore(db).FindByEmailAsync("owner@example.com");

        Assert.Equal(PlayerRole.Owner, owner!.Player.Role);
        Assert.True(new IdentityPasswordHasher().Verify(owner.PasswordHash, "test-password-123"));
        Assert.False(new IdentityPasswordHasher().Verify(owner.PasswordHash, "wrong-password"));
    }

    [Fact]
    public async Task An_unknown_email_finds_nothing()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();

        Assert.Null(await new PlayerStore(db).FindByEmailAsync("ghost@example.com"));
    }

    [Fact]
    public void The_hasher_salts_every_hash_and_rejects_a_missing_hash()
    {
        var hasher = new IdentityPasswordHasher();

        var a = hasher.Hash("same-password-1");
        var b = hasher.Hash("same-password-1");

        Assert.NotEqual(a, b);
        Assert.True(hasher.Verify(a, "same-password-1"));
        Assert.False(hasher.Verify(null, "same-password-1"));
        Assert.DoesNotContain("same-password-1", a, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_player_can_list_only_their_own_bookings_newest_first()
    {
        var database = await postgres.CreateDatabaseAsync();
        var lucia = DemoSeed.Players[0].Id;
        var marc = DemoSeed.Players[1].Id;
        var court = DemoSeed.Courts[0].Id;
        var now = new DateTimeOffset(2027, 2, 10, 12, 0, 0, TimeSpan.Zero);
        Slot At(int day) => new(new DateTimeOffset(2027, 2, day, 8, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 2, day, 9, 30, 0, TimeSpan.Zero));
        await using (var db = database.NewContext())
        {
            var repo = new BookingRepository(db);
            await repo.TryAddHoldAsync(Booking.Hold(court, lucia, At(15), Money.FromEuros(20), now).Value, now);
            await repo.TryAddHoldAsync(Booking.Hold(court, lucia, At(17), Money.FromEuros(20), now).Value, now);
            await repo.TryAddHoldAsync(Booking.Hold(court, marc, At(16), Money.FromEuros(20), now).Value, now);
        }

        await using var read = database.NewContext();
        var mine = await new BookingRepository(read).ListForPlayerAsync(lucia);

        Assert.Equal([17, 15], mine.Select(b => b.Slot.Start.Day));
    }
}
