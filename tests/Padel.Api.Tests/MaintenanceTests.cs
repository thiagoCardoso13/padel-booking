using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Padel.Domain;
using Padel.Infrastructure.Persistence;

namespace Padel.Api.Tests;

[Collection(PostgresTestGroup.Name)]
public class MaintenanceTests(PostgresFixture postgres)
{
    // Wednesday 2027-02-17 09:00 in Madrid. The fake clock starts a week earlier, at 12:00Z.
    private static readonly DateTimeOffset Morning = new(2027, 2, 17, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid Court1 = DemoSeed.Courts[0].Id;

    private static async Task<JsonElement> Json(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<Guid> ConfirmedBooking(HttpClient client, DateTimeOffset? start = null)
    {
        var id = (await Json(await client.PostAsJsonAsync("/bookings", new { courtId = Court1, slotStart = start ?? Morning }))).GetProperty("id").GetGuid();
        (await client.PostAsync($"/bookings/{id}/confirm", null)).EnsureSuccessStatusCode();
        return id;
    }

    private static async Task<Guid> Publish(HttpClient organizer, Guid booking) =>
        (await Json(await organizer.PostAsJsonAsync($"/bookings/{booking}/match", new { levelFrom = 1.0, levelTo = 7.0 }))).GetProperty("id").GetGuid();

    private static async Task Join(HttpClient client, Guid match) =>
        (await client.PostAsync($"/matches/{match}/join", null)).EnsureSuccessStatusCode();

    private static string[] Recipients(TestApi api, string subject) =>
        [.. api.Mail.Sent.Where(m => m.Subject == subject).Select(m => m.ToEmail).Order()];

    [Fact]
    public async Task The_fourth_player_makes_the_match_full_and_all_four_are_told_once()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var match = await Publish(lucia, await ConfirmedBooking(lucia));
        await Join(await api.AsAsync("marc@example.com"), match);
        await Join(await api.AsAsync("irene@example.com"), match);

        await api.RunMaintenanceAsync();
        Assert.Empty(api.Mail.Sent); // three of four: nothing to say yet

        await Join(await api.AsAsync("pablo@example.com"), match);
        var report = await api.RunMaintenanceAsync();
        await api.RunMaintenanceAsync();

        Assert.Equal(4, report.MailsSent);
        Assert.Equal(
            ["irene@example.com", "lucia@example.com", "marc@example.com", "pablo@example.com"],
            Recipients(api, "Your match is full"));
        Assert.Equal(4, api.Mail.Sent.Count); // the second round sent nothing more
    }

    [Fact]
    public async Task A_match_that_fills_again_after_someone_left_tells_everyone_again()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var match = await Publish(lucia, await ConfirmedBooking(lucia));
        var marc = await api.AsAsync("marc@example.com");
        await Join(marc, match);
        await Join(await api.AsAsync("irene@example.com"), match);
        var pablo = await api.AsAsync("pablo@example.com");
        await Join(pablo, match);

        (await pablo.PostAsync($"/matches/{match}/leave", null)).EnsureSuccessStatusCode();
        await Join(pablo, match);
        await api.RunMaintenanceAsync();

        Assert.Equal(8, Recipients(api, "Your match is full").Length);
    }

    [Fact]
    public async Task Withdrawing_a_match_tells_the_other_players_but_not_the_organizer()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var match = await Publish(lucia, await ConfirmedBooking(lucia));
        await Join(await api.AsAsync("marc@example.com"), match);

        (await lucia.PostAsync($"/matches/{match}/cancel", null)).EnsureSuccessStatusCode();
        await api.RunMaintenanceAsync();

        Assert.Equal(["marc@example.com"], Recipients(api, "Your match was cancelled"));
    }

    [Fact]
    public async Task Cancelling_the_booking_cancels_the_match_and_tells_the_players_who_did_not_cancel()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var booking = await ConfirmedBooking(lucia);
        var match = await Publish(lucia, booking);
        await Join(await api.AsAsync("marc@example.com"), match);

        (await lucia.PostAsync($"/bookings/{booking}/cancel", null)).EnsureSuccessStatusCode();
        await api.RunMaintenanceAsync();

        Assert.Equal(["marc@example.com"], Recipients(api, "Your match was cancelled"));
    }

    [Fact]
    public async Task A_match_that_is_not_full_twelve_hours_before_is_released_and_everyone_in_it_is_told()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var booking = await ConfirmedBooking(lucia);
        var match = await Publish(lucia, booking);
        await Join(await api.AsAsync("marc@example.com"), match);

        api.Clock.SetUtcNow(Morning - TimeSpan.FromHours(12) - TimeSpan.FromMinutes(1));
        Assert.Equal(0, (await api.RunMaintenanceAsync()).MatchesReleased);

        api.Clock.Advance(TimeSpan.FromMinutes(1));
        var report = await api.RunMaintenanceAsync();
        var again = await api.RunMaintenanceAsync();

        Assert.Equal(1, report.MatchesReleased);
        Assert.Equal(0, again.MatchesReleased);
        Assert.Equal(["lucia@example.com", "marc@example.com"], Recipients(api, "Your match was released"));
        var later = await api.AsAsync("lucia@example.com"); // the week that passed outlived the first token
        Assert.Equal("Cancelled", (await Json(await later.GetAsync($"/bookings/{booking}"))).GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_booking_gets_one_reminder_per_person_once_it_is_within_a_day()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var booking = await ConfirmedBooking(lucia);
        var match = await Publish(lucia, booking);
        await Join(await api.AsAsync("marc@example.com"), match);

        api.Clock.SetUtcNow(Morning - TimeSpan.FromHours(24) - TimeSpan.FromMinutes(1));
        Assert.Equal(0, (await api.RunMaintenanceAsync()).RemindersQueued);

        api.Clock.Advance(TimeSpan.FromMinutes(2));
        var first = await api.RunMaintenanceAsync();
        var second = await api.RunMaintenanceAsync();

        Assert.Equal(2, first.RemindersQueued);
        Assert.Equal(0, second.RemindersQueued);
        Assert.Equal(["lucia@example.com", "marc@example.com"], Recipients(api, "Reminder: you play soon"));
        Assert.Contains("Court 1 on Wed 17 Feb from 09:00 to 10:30", api.Mail.Sent[0].Body, StringComparison.Ordinal); // Madrid time, not UTC
    }

    [Fact]
    public async Task Lapsed_holds_are_marked_expired_in_storage()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var id = (await Json(await lucia.PostAsJsonAsync("/bookings", new { courtId = Court1, slotStart = Morning }))).GetProperty("id").GetGuid();

        Assert.Equal(0, (await api.RunMaintenanceAsync()).HoldsExpired);
        api.Clock.Advance(TimeSpan.FromMinutes(11));
        var report = await api.RunMaintenanceAsync();

        Assert.Equal(1, report.HoldsExpired);
        await using var scope = api.Services.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<PadelDbContext>().Bookings.FindAsync(id);
        Assert.Equal(BookingStatus.Expired, stored!.Status);
    }

    [Fact]
    public async Task A_mail_outage_does_not_lose_messages_and_they_go_out_once_it_ends()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var match = await Publish(lucia, await ConfirmedBooking(lucia));
        await Join(await api.AsAsync("marc@example.com"), match);
        (await lucia.PostAsync($"/matches/{match}/cancel", null)).EnsureSuccessStatusCode();

        api.Mail.FailNext = 1;
        var down = await api.RunMaintenanceAsync();
        var up = await api.RunMaintenanceAsync();
        await api.RunMaintenanceAsync();

        Assert.Equal((0, 1), (down.MailsSent, down.MailsFailed));
        Assert.Equal((1, 0), (up.MailsSent, up.MailsFailed));
        Assert.Single(api.Mail.Sent);
    }

    [Fact]
    public async Task A_message_that_keeps_failing_is_given_up_after_five_tries_and_does_not_block_others()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var match = await Publish(lucia, await ConfirmedBooking(lucia));
        await Join(await api.AsAsync("marc@example.com"), match);
        (await lucia.PostAsync($"/matches/{match}/cancel", null)).EnsureSuccessStatusCode();

        api.Mail.FailNext = 100;
        for (var i = 0; i < Notification.MaxAttempts; i++)
        {
            Assert.Equal(1, (await api.RunMaintenanceAsync()).MailsFailed);
        }

        var after = await api.RunMaintenanceAsync();
        Assert.Equal((0, 0), (after.MailsSent, after.MailsFailed));
    }

    [Fact]
    public async Task The_background_worker_runs_the_same_work_on_its_timer_and_survives_a_failing_round()
    {
        await using var api = await postgres.StartApiAsync(worker: true);
        var lucia = await api.AsAsync("lucia@example.com");
        var match = await Publish(lucia, await ConfirmedBooking(lucia));
        await Join(await api.AsAsync("marc@example.com"), match);
        (await lucia.PostAsync($"/matches/{match}/cancel", null)).EnsureSuccessStatusCode();

        api.Mail.FailNext = 1; // the first round that reaches the mail fails and must not kill the worker
        for (var i = 0; i < 100 && api.Mail.Sent.Count == 0; i++)
        {
            api.Clock.Advance(TimeSpan.FromSeconds(60));
            await Task.Delay(100);
        }

        Assert.Equal(["marc@example.com"], Recipients(api, "Your match was cancelled"));
    }
}
