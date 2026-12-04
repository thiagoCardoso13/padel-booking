using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Padel.Infrastructure.Persistence;

namespace Padel.Api.Tests;

[Collection(PostgresTestGroup.Name)]
public class MatchApiTests(PostgresFixture postgres)
{
    // Wednesday 2027-02-17 09:00 in Madrid (08:00Z). The fake clock starts a week earlier.
    private static readonly DateTimeOffset Morning = new(2027, 2, 17, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid Court1 = DemoSeed.Courts[0].Id;

    private static async Task<JsonElement> Json(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<string> Code(HttpResponseMessage response) => (await Json(response)).GetProperty("code").GetString()!;

    /// <summary>Lucia (level 4.0) books and confirms the morning slot.</summary>
    private static async Task<Guid> ConfirmedBooking(HttpClient owner, DateTimeOffset? start = null)
    {
        var id = (await Json(await owner.PostAsJsonAsync("/bookings", new { courtId = Court1, slotStart = start ?? Morning }))).GetProperty("id").GetGuid();
        (await owner.PostAsync($"/bookings/{id}/confirm", null)).EnsureSuccessStatusCode();
        return id;
    }

    private static Task<HttpResponseMessage> Publish(HttpClient client, Guid bookingId, double from = 3.0, double to = 5.0) =>
        client.PostAsJsonAsync($"/bookings/{bookingId}/match", new { levelFrom = from, levelTo = to });

    private static async Task<Guid> PublishedMatch(HttpClient organizer, Guid bookingId) =>
        (await Json(await Publish(organizer, bookingId))).GetProperty("id").GetGuid();

    private static async Task<bool> SlotIsFree(TestApi api, DateTimeOffset start)
    {
        var day = await Json(await api.Client.GetAsync($"/availability?date={start.UtcDateTime:yyyy-MM-dd}"));
        return day.GetProperty("courts").EnumerateArray().First(c => c.GetProperty("courtId").GetGuid() == Court1)
            .GetProperty("slots").EnumerateArray().First(s => s.GetProperty("start").GetDateTimeOffset() == start)
            .GetProperty("available").GetBoolean();
    }

    [Fact]
    public async Task Publishing_on_a_confirmed_booking_creates_an_open_match_with_the_organizer_in_it()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var booking = await ConfirmedBooking(lucia);

        var response = await Publish(lucia, booking);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var match = await Json(response);
        Assert.Equal("Open", match.GetProperty("status").GetString());
        Assert.Equal(1, match.GetProperty("playersCount").GetInt32());
        Assert.Equal(4, match.GetProperty("capacity").GetInt32());
        Assert.Equal(500, match.GetProperty("pricePerPlayerCents").GetInt32()); // 20.00 / 4
        Assert.True(match.GetProperty("joined").GetBoolean());
        Assert.True(match.GetProperty("organizedByMe").GetBoolean());
        Assert.Equal("Court 1", match.GetProperty("courtName").GetString());
        Assert.True(match.GetProperty("players")[0].GetProperty("isOrganizer").GetBoolean());
        Assert.Equal(booking, match.GetProperty("bookingId").GetGuid());
    }

    [Fact]
    public async Task Publishing_has_to_follow_the_rules()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var marc = await api.AsAsync("marc@example.com");
        var pablo = await api.AsAsync("pablo@example.com"); // level 2.5
        var held = (await Json(await lucia.PostAsJsonAsync("/bookings", new { courtId = Court1, slotStart = Morning }))).GetProperty("id").GetGuid();

        Assert.Equal("InvalidState", await Code(await Publish(lucia, held))); // not confirmed yet
        await lucia.PostAsync($"/bookings/{held}/confirm", null);
        Assert.Equal(HttpStatusCode.NotFound, (await Publish(marc, held)).StatusCode); // not his booking
        Assert.Equal(HttpStatusCode.BadRequest, (await Publish(lucia, held, 3.0, 8.0)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Publish(lucia, held, 5.0, 3.0)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Publish(lucia, held)).StatusCode);
        Assert.Equal("MatchAlreadyPublished", await Code(await Publish(lucia, held))); // one match per booking

        var pabloBooking = await ConfirmedBooking(pablo, Morning.AddDays(1));
        Assert.Equal("LevelOutOfRange", await Code(await Publish(pablo, pabloBooking))); // 2.5 is not inside 3.0 to 5.0
    }

    [Fact]
    public async Task Players_inside_the_level_range_can_join_and_others_cannot()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var marc = await api.AsAsync("marc@example.com"); // 3.5
        var pablo = await api.AsAsync("pablo@example.com"); // 2.5
        var match = await PublishedMatch(lucia, await ConfirmedBooking(lucia));

        var joined = await marc.PostAsync($"/matches/{match}/join", null);
        var tooLow = await pablo.PostAsync($"/matches/{match}/join", null);
        var again = await marc.PostAsync($"/matches/{match}/join", null);

        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        var joinedBody = await Json(joined);
        Assert.Equal(2, joinedBody.GetProperty("playersCount").GetInt32());
        Assert.False(joinedBody.GetProperty("organizedByMe").GetBoolean());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooLow.StatusCode);
        Assert.Equal("LevelOutOfRange", await Code(tooLow));
        Assert.Equal("AlreadyJoined", await Code(again));
    }

    [Fact]
    public async Task The_fourth_player_fills_the_match_and_a_fifth_is_refused_until_someone_leaves()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var marc = await api.AsAsync("marc@example.com");
        var irene = await api.AsAsync("irene@example.com");
        var owner = await api.AsAsync("owner@example.com"); // 4.0
        var extra = await api.RegisterAsync("extra@example.com", 4.0);
        var match = await PublishedMatch(lucia, await ConfirmedBooking(lucia));
        await marc.PostAsync($"/matches/{match}/join", null);
        await irene.PostAsync($"/matches/{match}/join", null);

        var fourth = await Json(await owner.PostAsync($"/matches/{match}/join", null));
        var fifth = await extra.PostAsync($"/matches/{match}/join", null);

        Assert.Equal("Full", fourth.GetProperty("status").GetString());
        Assert.Equal("MatchFull", await Code(fifth));

        var left = await Json(await marc.PostAsync($"/matches/{match}/leave", null));
        Assert.Equal("Open", left.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.OK, (await extra.PostAsync($"/matches/{match}/join", null)).StatusCode);
    }

    [Fact]
    public async Task Leaving_follows_the_rules()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var marc = await api.AsAsync("marc@example.com");
        var match = await PublishedMatch(lucia, await ConfirmedBooking(lucia));

        Assert.Equal("OrganizerCannotLeave", await Code(await lucia.PostAsync($"/matches/{match}/leave", null)));
        Assert.Equal("NotInMatch", await Code(await marc.PostAsync($"/matches/{match}/leave", null)));
        Assert.Equal(HttpStatusCode.NotFound, (await marc.PostAsync($"/matches/{Guid.NewGuid()}/leave", null)).StatusCode);
    }

    [Fact]
    public async Task The_board_lists_open_matches_and_can_filter_by_level()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var marc = await api.AsAsync("marc@example.com");
        await PublishedMatch(lucia, await ConfirmedBooking(lucia));

        var all = await Json(await marc.GetAsync("/matches"));
        var fits = await Json(await marc.GetAsync("/matches?level=4.5"));
        var tooLow = await Json(await marc.GetAsync("/matches?level=2"));
        var nonsense = await marc.GetAsync("/matches?level=9");

        Assert.Equal(1, all.GetArrayLength());
        Assert.False(all[0].GetProperty("joined").GetBoolean());
        Assert.Equal(1, fits.GetArrayLength());
        Assert.Equal(0, tooLow.GetArrayLength());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, nonsense.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Client.GetAsync("/matches")).StatusCode);
    }

    [Fact]
    public async Task A_full_match_leaves_the_board_and_my_matches_lists_the_ones_i_am_in()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var marc = await api.AsAsync("marc@example.com");
        var irene = await api.AsAsync("irene@example.com");
        var owner = await api.AsAsync("owner@example.com");
        var match = await PublishedMatch(lucia, await ConfirmedBooking(lucia));
        foreach (var player in new[] { marc, irene, owner })
        {
            await player.PostAsync($"/matches/{match}/join", null);
        }

        Assert.Equal(0, (await Json(await marc.GetAsync("/matches"))).GetArrayLength());
        var mine = await Json(await marc.GetAsync("/me/matches"));
        Assert.Equal(1, mine.GetArrayLength());
        Assert.Equal("Full", mine[0].GetProperty("status").GetString());
        var pablo = await api.AsAsync("pablo@example.com");
        Assert.Equal(0, (await Json(await pablo.GetAsync("/me/matches"))).GetArrayLength());
    }

    [Fact]
    public async Task Only_the_organizer_can_withdraw_a_match_and_the_court_stays_booked()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var marc = await api.AsAsync("marc@example.com");
        var booking = await ConfirmedBooking(lucia);
        var match = await PublishedMatch(lucia, booking);

        var stranger = await marc.PostAsync($"/matches/{match}/cancel", null);
        var cancelled = await lucia.PostAsync($"/matches/{match}/cancel", null);
        var join = await marc.PostAsync($"/matches/{match}/join", null);

        Assert.Equal(HttpStatusCode.NotFound, stranger.StatusCode);
        Assert.Equal("Cancelled", (await Json(cancelled)).GetProperty("status").GetString());
        Assert.Equal("MatchClosed", await Code(join));
        Assert.Equal("Confirmed", (await Json(await lucia.GetAsync($"/bookings/{booking}"))).GetProperty("status").GetString());
        Assert.False(await SlotIsFree(api, Morning));
    }

    [Fact]
    public async Task Cancelling_the_booking_cancels_its_match()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var marc = await api.AsAsync("marc@example.com");
        var booking = await ConfirmedBooking(lucia);
        var match = await PublishedMatch(lucia, booking);
        await marc.PostAsync($"/matches/{match}/join", null);

        var cancel = await lucia.PostAsync($"/bookings/{booking}/cancel", null);

        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.Equal("Cancelled", (await Json(await marc.GetAsync($"/matches/{match}"))).GetProperty("status").GetString());
        Assert.True(await SlotIsFree(api, Morning));
    }

    [Fact]
    public async Task A_match_that_is_not_full_twelve_hours_before_is_released_and_frees_the_court()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var booking = await ConfirmedBooking(lucia);
        var match = await PublishedMatch(lucia, booking);

        api.Clock.SetUtcNow(Morning - TimeSpan.FromHours(12) - TimeSpan.FromMinutes(1));
        Assert.False(await SlotIsFree(api, Morning)); // not yet

        api.Clock.SetUtcNow(Morning - TimeSpan.FromHours(12));
        Assert.True(await SlotIsFree(api, Morning)); // read-time release: no background job is running here

        lucia = await api.AsAsync("lucia@example.com"); // earlier token expired with the clock jump
        var released = await Json(await lucia.GetAsync($"/matches/{match}"));
        Assert.Equal("Released", released.GetProperty("status").GetString());
        Assert.Equal("Cancelled", (await Json(await lucia.GetAsync($"/bookings/{booking}"))).GetProperty("status").GetString());

        var marc = await api.AsAsync("marc@example.com");
        Assert.Equal("MatchClosed", await Code(await marc.PostAsync($"/matches/{match}/join", null)));
        Assert.Equal(HttpStatusCode.Created, (await marc.PostAsJsonAsync("/bookings", new { courtId = Court1, slotStart = Morning })).StatusCode);
    }

    [Fact]
    public async Task A_full_match_is_not_released()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var marc = await api.AsAsync("marc@example.com");
        var irene = await api.AsAsync("irene@example.com");
        var owner = await api.AsAsync("owner@example.com");
        var booking = await ConfirmedBooking(lucia);
        var match = await PublishedMatch(lucia, booking);
        foreach (var player in new[] { marc, irene, owner })
        {
            await player.PostAsync($"/matches/{match}/join", null);
        }

        api.Clock.SetUtcNow(Morning - TimeSpan.FromHours(2));

        Assert.False(await SlotIsFree(api, Morning));
        lucia = await api.AsAsync("lucia@example.com");
        Assert.Equal("Full", (await Json(await lucia.GetAsync($"/matches/{match}"))).GetProperty("status").GetString());
        Assert.Equal("Confirmed", (await Json(await lucia.GetAsync($"/bookings/{booking}"))).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Ten_players_racing_for_three_seats_fill_the_match_exactly()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var match = await PublishedMatch(lucia, await ConfirmedBooking(lucia));
        var racers = await Task.WhenAll(Enumerable.Range(0, 10).Select(i => api.RegisterAsync($"racer{i}@example.com", 4.0)));

        var responses = await Task.WhenAll(racers.Select(r => r.PostAsync($"/matches/{match}/join", null)));

        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        var refused = responses.Where(r => r.StatusCode != HttpStatusCode.OK).ToList();
        Assert.Equal(7, refused.Count);
        foreach (var response in refused)
        {
            Assert.Equal("MatchFull", await Code(response));
        }

        var final = await Json(await lucia.GetAsync($"/matches/{match}"));
        Assert.Equal(4, final.GetProperty("playersCount").GetInt32());
        Assert.Equal("Full", final.GetProperty("status").GetString());
        Assert.Equal(4, final.GetProperty("players").GetArrayLength());
    }

    [Fact]
    public async Task Matches_need_a_sign_in()
    {
        await using var api = await postgres.StartApiAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Client.PostAsync($"/matches/{Guid.NewGuid()}/join", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Client.PostAsJsonAsync($"/bookings/{Guid.NewGuid()}/match", new { levelFrom = 3.0, levelTo = 5.0 })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Client.GetAsync("/me/matches")).StatusCode);
    }
}
