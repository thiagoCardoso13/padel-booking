using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Padel.Infrastructure.Persistence;

namespace Padel.Api.Tests;

[Collection(PostgresTestGroup.Name)]
public class OwnerAndCorsTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Morning = new(2027, 2, 17, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid Court1 = DemoSeed.Courts[0].Id;
    private static readonly Guid Court2 = DemoSeed.Courts[1].Id;

    private static async Task<JsonElement> Json(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<Guid> Hold(HttpClient client, Guid court, DateTimeOffset start) =>
        (await Json(await client.PostAsJsonAsync("/bookings", new { courtId = court, slotStart = start }))).GetProperty("id").GetGuid();

    [Fact]
    public async Task The_owner_sees_the_day_with_court_and_player_names_in_time_order()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var marc = await api.AsAsync("marc@example.com");
        var owner = await api.AsAsync("owner@example.com");
        var later = await Hold(marc, Court2, Morning.AddHours(3));
        await marc.PostAsync($"/bookings/{later}/confirm", null);
        await Hold(lucia, Court1, Morning);

        var agenda = await Json(await owner.GetAsync("/owner/agenda?date=2027-02-17"));

        var entries = agenda.GetProperty("entries");
        Assert.Equal(2, entries.GetArrayLength());
        Assert.Equal("Lucia Ferrer", entries[0].GetProperty("playerName").GetString());
        Assert.Equal("Court 1", entries[0].GetProperty("courtName").GetString());
        Assert.Equal("Held", entries[0].GetProperty("status").GetString());
        Assert.Equal("Marc Soler", entries[1].GetProperty("playerName").GetString());
        Assert.Equal("Confirmed", entries[1].GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_hold_that_lapsed_and_other_days_are_not_in_the_agenda()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        await Hold(lucia, Court1, Morning);
        await Hold(lucia, Court1, Morning.AddDays(1));
        api.Clock.Advance(TimeSpan.FromMinutes(11));
        var owner = await api.AsAsync("owner@example.com");

        var day = await Json(await owner.GetAsync("/owner/agenda?date=2027-02-17"));

        Assert.Equal(0, day.GetProperty("entries").GetArrayLength());
        Assert.Equal(0, (await Json(await owner.GetAsync("/owner/agenda?date=2027-02-18"))).GetProperty("entries").GetArrayLength());
    }

    [Fact]
    public async Task Only_the_owner_can_open_the_agenda()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");

        Assert.Equal(HttpStatusCode.Forbidden, (await lucia.GetAsync("/owner/agenda?date=2027-02-17")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Client.GetAsync("/owner/agenda?date=2027-02-17")).StatusCode);
    }

    [Fact]
    public async Task The_owner_can_cancel_inside_the_notice_period_but_the_player_cannot()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var id = await Hold(lucia, Court1, Morning);
        await lucia.PostAsync($"/bookings/{id}/confirm", null);
        api.Clock.SetUtcNow(Morning - TimeSpan.FromHours(3));
        lucia = await api.AsAsync("lucia@example.com");
        var owner = await api.AsAsync("owner@example.com");

        var byPlayer = await lucia.PostAsync($"/bookings/{id}/cancel", null);
        var byOwner = await owner.PostAsync($"/bookings/{id}/cancel", null);

        Assert.Equal(HttpStatusCode.Conflict, byPlayer.StatusCode);
        Assert.Equal(HttpStatusCode.OK, byOwner.StatusCode);
        Assert.Equal("Cancelled", (await Json(byOwner)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_configured_web_origin_may_call_the_api_and_others_may_not()
    {
        await using var api = await postgres.StartApiAsync();

        var allowed = new HttpRequestMessage(HttpMethod.Get, "/courts");
        allowed.Headers.Add("Origin", "https://app.example");
        var other = new HttpRequestMessage(HttpMethod.Get, "/courts");
        other.Headers.Add("Origin", "https://evil.example");
        var preflight = new HttpRequestMessage(HttpMethod.Options, "/bookings");
        preflight.Headers.Add("Origin", "https://app.example");
        preflight.Headers.Add("Access-Control-Request-Method", "POST");
        preflight.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");

        var allowedResponse = await api.Client.SendAsync(allowed);
        var otherResponse = await api.Client.SendAsync(other);
        var preflightResponse = await api.Client.SendAsync(preflight);

        Assert.Equal("https://app.example", allowedResponse.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.False(otherResponse.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.Equal("https://app.example", preflightResponse.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Contains("authorization", string.Join(",", preflightResponse.Headers.GetValues("Access-Control-Allow-Headers")), StringComparison.OrdinalIgnoreCase);
    }
}
