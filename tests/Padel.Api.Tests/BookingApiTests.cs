using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Padel.Domain;
using Padel.Infrastructure.Persistence;

namespace Padel.Api.Tests;

[Collection(PostgresTestGroup.Name)]
public class BookingApiTests(PostgresFixture postgres)
{
    // Wednesday 2027-02-17, winter (UTC+1): 09:00 local = 08:00Z, 18:00 local = 17:00Z.
    private static readonly DateTimeOffset Morning = new(2027, 2, 17, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Evening = new(2027, 2, 17, 17, 0, 0, TimeSpan.Zero);
    private static readonly Guid Court1 = DemoSeed.Courts[0].Id;
    private static readonly Guid Court2 = DemoSeed.Courts[1].Id;

    private const string LuciaEmail = "lucia@example.com";
    private const string MarcEmail = "marc@example.com";

    private static Task<HttpResponseMessage> Hold(HttpClient client, Guid court, DateTimeOffset start) =>
        client.PostAsJsonAsync("/bookings", new { courtId = court, slotStart = start });

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>());

    private static async Task<string> Code(HttpResponseMessage response) => (await Json(response)).GetProperty("code").GetString()!;

    private static async Task<bool> IsAvailable(TestApi api, Guid court, DateTimeOffset start)
    {
        var day = await Json(await api.Client.GetAsync("/availability?date=2027-02-17"));
        var slots = day.GetProperty("courts").EnumerateArray().First(c => c.GetProperty("courtId").GetGuid() == court).GetProperty("slots");
        return slots.EnumerateArray().First(s => s.GetProperty("start").GetDateTimeOffset() == start).GetProperty("available").GetBoolean();
    }

    [Fact]
    public async Task Health_and_courts_answer()
    {
        await using var api = await postgres.StartApiAsync();

        Assert.Equal(HttpStatusCode.OK, (await api.Client.GetAsync("/health")).StatusCode);
        var courts = await Json(await api.Client.GetAsync("/courts"));
        Assert.Equal(4, courts.GetArrayLength());
    }

    [Fact]
    public async Task Availability_lists_nine_slots_per_court_with_peak_pricing()
    {
        await using var api = await postgres.StartApiAsync();

        var day = await Json(await api.Client.GetAsync("/availability?date=2027-02-17"));

        var courts = day.GetProperty("courts");
        Assert.Equal(4, courts.GetArrayLength());
        var slots = courts[0].GetProperty("slots");
        Assert.Equal(9, slots.GetArrayLength());
        Assert.All(slots.EnumerateArray(), s => Assert.True(s.GetProperty("available").GetBoolean()));
        Assert.Equal(2000, slots[0].GetProperty("priceCents").GetInt32()); // 09:00 off-peak
        Assert.Equal(3200, slots[6].GetProperty("priceCents").GetInt32()); // 18:00 peak
    }

    [Fact]
    public async Task Availability_rejects_dates_outside_the_booking_window_and_bad_input()
    {
        await using var api = await postgres.StartApiAsync();

        var past = await api.Client.GetAsync("/availability?date=2027-02-09");
        var far = await api.Client.GetAsync("/availability?date=2027-06-01");
        var missing = await api.Client.GetAsync("/availability");
        var garbage = await api.Client.GetAsync("/availability?date=tomorrow");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, past.StatusCode);
        Assert.Equal("InvalidSlot", await Code(past));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, far.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, garbage.StatusCode);
    }

    [Fact]
    public async Task A_sunday_has_eight_slots()
    {
        await using var api = await postgres.StartApiAsync();

        var sunday = await Json(await api.Client.GetAsync("/availability?date=2027-02-14"));

        Assert.Equal(8, sunday.GetProperty("courts")[0].GetProperty("slots").GetArrayLength());
    }

    [Fact]
    public async Task Holding_a_slot_returns_201_and_blocks_only_that_court()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync(LuciaEmail);

        var response = await Hold(lucia, Court1, Morning);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booking = await Json(response);
        Assert.Equal("Held", booking.GetProperty("status").GetString());
        Assert.Equal(2000, booking.GetProperty("priceCents").GetInt32());
        Assert.Equal(api.Clock.GetUtcNow().AddMinutes(10), booking.GetProperty("heldUntil").GetDateTimeOffset());
        Assert.Equal($"/bookings/{booking.GetProperty("id").GetGuid()}", response.Headers.Location!.OriginalString);
        Assert.False(await IsAvailable(api, Court1, Morning));
        Assert.True(await IsAvailable(api, Court2, Morning));
    }

    [Fact]
    public async Task A_second_player_for_the_same_slot_gets_409()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync(LuciaEmail);
        var marc = await api.AsAsync(MarcEmail);
        await Hold(lucia, Court1, Morning);

        var second = await Hold(marc, Court1, Morning);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("SlotTaken", await Code(second));
    }

    [Fact]
    public async Task Ten_simultaneous_requests_for_one_slot_produce_one_booking()
    {
        await using var api = await postgres.StartApiAsync();

        var players = await Task.WhenAll(DemoSeed.Players.Select(p => api.AsAsync(p.Email)));

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(i =>
            Hold(players[i % players.Length], Court1, Evening)));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Theory]
    [InlineData("2027-02-17T08:30:00Z")] // not a slot start
    [InlineData("2027-02-17T07:00:00Z")] // before opening
    [InlineData("2027-02-17T22:00:00Z")] // after closing
    [InlineData("2027-02-09T08:00:00Z")] // in the past
    [InlineData("2027-06-02T08:00:00Z")] // beyond the booking window
    public async Task Only_real_slots_inside_the_window_can_be_held(string start)
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync(LuciaEmail);

        var response = await Hold(lucia, Court1, DateTimeOffset.Parse(start, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("InvalidSlot", await Code(response));
    }

    [Fact]
    public async Task Unknown_court_gives_404_and_bad_bodies_give_400()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync(LuciaEmail);

        var court = await Hold(lucia, Guid.NewGuid(), Morning);
        var empty = await Hold(lucia, Guid.Empty, Morning);
        var noBody = await lucia.PostAsync("/bookings", null);

        Assert.Equal(HttpStatusCode.NotFound, court.StatusCode);
        Assert.Equal("CourtNotFound", await Code(court));
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.True((await Json(empty)).GetProperty("errors").TryGetProperty("CourtId", out _));
        Assert.True(noBody.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnsupportedMediaType);
    }

    [Fact]
    public async Task Confirming_in_time_confirms_the_booking()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync(LuciaEmail);
        var id = (await Json(await Hold(lucia, Court1, Morning))).GetProperty("id").GetGuid();
        api.Clock.Advance(TimeSpan.FromMinutes(5));

        var confirmed = await lucia.PostAsync($"/bookings/{id}/confirm", null);

        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        Assert.Equal("Confirmed", (await Json(confirmed)).GetProperty("status").GetString());
        api.Clock.Advance(TimeSpan.FromHours(1));
        Assert.False(await IsAvailable(api, Court1, Morning));
    }

    [Fact]
    public async Task Confirming_after_ten_minutes_fails_and_the_slot_is_free_again()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync(LuciaEmail);
        var id = (await Json(await Hold(lucia, Court1, Morning))).GetProperty("id").GetGuid();
        api.Clock.Advance(TimeSpan.FromMinutes(10));

        var late = await lucia.PostAsync($"/bookings/{id}/confirm", null);

        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);
        Assert.Equal("HoldExpired", await Code(late));
        Assert.Equal("Expired", (await Json(await lucia.GetAsync($"/bookings/{id}"))).GetProperty("status").GetString());
        Assert.True(await IsAvailable(api, Court1, Morning));

        // The failed confirm also stored the expiry, so the row itself says Expired.
        await using var scope = api.Services.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<PadelDbContext>().Bookings.AsNoTracking().SingleAsync(b => b.Id == id);
        Assert.Equal(BookingStatus.Expired, stored.Status);
    }

    [Fact]
    public async Task Slots_that_already_started_are_not_available()
    {
        await using var api = await postgres.StartApiAsync();
        api.Clock.SetUtcNow(new DateTimeOffset(2027, 2, 17, 10, 0, 0, TimeSpan.Zero)); // 11:00 in Madrid

        var day = await Json(await api.Client.GetAsync("/availability?date=2027-02-17"));

        var flags = day.GetProperty("courts")[0].GetProperty("slots").EnumerateArray()
            .Select(s => s.GetProperty("available").GetBoolean()).ToArray();
        // Slots start 09:00, 10:30, 12:00 ... : the first two have begun.
        Assert.Equal([false, false, true, true, true, true, true, true, true], flags);
    }

    [Fact]
    public async Task A_lapsed_hold_can_be_taken_by_someone_else_with_no_job_running()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync(LuciaEmail);
        var marc = await api.AsAsync(MarcEmail);
        var first = (await Json(await Hold(lucia, Court1, Morning))).GetProperty("id").GetGuid();
        api.Clock.Advance(TimeSpan.FromMinutes(11));

        var second = await Hold(marc, Court1, Morning);

        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal("Expired", (await Json(await lucia.GetAsync($"/bookings/{first}"))).GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_hold_can_be_released_and_a_confirmed_booking_cancelled_with_enough_notice()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync(LuciaEmail);
        var held = (await Json(await Hold(lucia, Court1, Morning))).GetProperty("id").GetGuid();
        var confirmed = (await Json(await Hold(lucia, Court1, Evening))).GetProperty("id").GetGuid();
        await lucia.PostAsync($"/bookings/{confirmed}/confirm", null);

        var releasedHold = await lucia.PostAsync($"/bookings/{held}/cancel", null);
        var cancelled = await lucia.PostAsync($"/bookings/{confirmed}/cancel", null);

        Assert.Equal("Cancelled", (await Json(releasedHold)).GetProperty("status").GetString());
        Assert.Equal("Cancelled", (await Json(cancelled)).GetProperty("status").GetString());
        Assert.True(await IsAvailable(api, Court1, Evening));
    }

    [Fact]
    public async Task A_confirmed_booking_cannot_be_cancelled_inside_24_hours()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync(LuciaEmail);
        var id = (await Json(await Hold(lucia, Court1, Morning))).GetProperty("id").GetGuid();
        await lucia.PostAsync($"/bookings/{id}/confirm", null);
        api.Clock.SetUtcNow(Morning - TimeSpan.FromHours(23));
        lucia = await api.AsAsync(LuciaEmail); // the earlier token has expired by now

        var late = await lucia.PostAsync($"/bookings/{id}/cancel", null);

        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);
        Assert.Equal("TooLateToCancel", await Code(late));
        Assert.Equal("Confirmed", (await Json(await lucia.GetAsync($"/bookings/{id}"))).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Unknown_booking_ids_give_404_and_repeating_an_action_gives_409()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync(LuciaEmail);
        var id = (await Json(await Hold(lucia, Court1, Morning))).GetProperty("id").GetGuid();
        await lucia.PostAsync($"/bookings/{id}/confirm", null);

        var missing = await lucia.GetAsync($"/bookings/{Guid.NewGuid()}");
        var again = await lucia.PostAsync($"/bookings/{id}/confirm", null);

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("BookingNotFound", await Code(missing));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("InvalidState", await Code(again));
    }

    [Fact]
    public async Task The_openapi_document_describes_the_booking_endpoints()
    {
        await using var api = await postgres.StartApiAsync();

        var document = await Json(await api.Client.GetAsync("/openapi/v1.json"));

        var paths = document.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/bookings", out _));
        Assert.True(paths.TryGetProperty("/bookings/{id}/confirm", out _));
        Assert.True(paths.TryGetProperty("/availability", out _));
    }
}
