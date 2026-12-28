using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Padel.Infrastructure.Persistence;

namespace Padel.Api.Tests;

[Collection(PostgresTestGroup.Name)]
public class AuthApiTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Morning = new(2027, 2, 17, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid Court1 = DemoSeed.Courts[0].Id;

    private static async Task<JsonElement> Json(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private static Task<HttpResponseMessage> Register(TestApi api, string email = "ana@example.com", string password = "a-long-password") =>
        api.Client.PostAsJsonAsync("/auth/register", new { name = "Ana Beltran", email, password, level = 3.5 });

    private static Task<HttpResponseMessage> Login(TestApi api, string email, string password) =>
        api.Client.PostAsJsonAsync("/auth/login", new { email, password });

    [Fact]
    public async Task Registering_returns_a_token_and_the_new_player()
    {
        await using var api = await postgres.StartApiAsync();

        var response = await Register(api);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await Json(response);
        Assert.False(string.IsNullOrEmpty(body.GetProperty("token").GetString()));
        Assert.Equal(api.Clock.GetUtcNow().AddHours(8), body.GetProperty("expiresAt").GetDateTimeOffset());
        var player = body.GetProperty("player");
        Assert.Equal("ana@example.com", player.GetProperty("email").GetString());
        Assert.Equal("Player", player.GetProperty("role").GetString());
        Assert.Equal(3.5m, player.GetProperty("level").GetDecimal());
    }

    [Fact]
    public async Task Responses_never_contain_the_password_or_its_hash()
    {
        await using var api = await postgres.StartApiAsync();

        var registered = await Register(api, password: "very-secret-pw");
        var registeredText = await registered.Content.ReadAsStringAsync();
        var loginText = await (await Login(api, "ana@example.com", "very-secret-pw")).Content.ReadAsStringAsync();
        var me = api.WithToken(JsonElement.Parse(loginText).GetProperty("token").GetString()!);
        var meText = await (await me.GetAsync("/me")).Content.ReadAsStringAsync();

        // The secret itself never comes back, and no field is named like a credential.
        foreach (var text in new[] { registeredText, loginText, meText })
        {
            Assert.DoesNotContain("very-secret-pw", text, StringComparison.Ordinal);
            Assert.All(FieldNames(JsonElement.Parse(text)), name =>
            {
                Assert.DoesNotContain("password", name, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("hash", name, StringComparison.OrdinalIgnoreCase);
            });
        }
    }

    private static IEnumerable<string> FieldNames(JsonElement element) =>
        element.ValueKind == JsonValueKind.Object
            ? element.EnumerateObject().SelectMany(p => FieldNames(p.Value).Prepend(p.Name))
            : [];

    [Fact]
    public async Task Sign_up_cannot_choose_the_role()
    {
        await using var api = await postgres.StartApiAsync();

        var response = await api.Client.PostAsJsonAsync("/auth/register", new
        {
            name = "Sneaky Sam",
            email = "sam@example.com",
            password = "a-long-password",
            level = 3.0,
            role = "Owner",
        });

        Assert.Equal("Player", (await Json(response)).GetProperty("player").GetProperty("role").GetString());
    }

    [Fact]
    public async Task The_same_email_cannot_register_twice_whatever_the_case()
    {
        await using var api = await postgres.StartApiAsync();
        await Register(api, "ana@example.com");

        var again = await Register(api, "  ANA@Example.com ");

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("EmailTaken", (await Json(again)).GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("A", "ana@example.com", "a-long-password", 3.5, "Name")]
    [InlineData("Ana Beltran", "not-an-email", "a-long-password", 3.5, "Email")]
    [InlineData("Ana Beltran", "ana@example.com", "short", 3.5, "Password")]
    [InlineData("Ana Beltran", "ana@example.com", "a-long-password", 8.0, "Level")]
    [InlineData("Ana Beltran", "ana@example.com", "a-long-password", 0.5, "Level")]
    public async Task Bad_sign_up_input_is_rejected_with_field_errors(string name, string email, string password, double level, string field)
    {
        await using var api = await postgres.StartApiAsync();

        var response = await api.Client.PostAsJsonAsync("/auth/register", new { name, email, password, level });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task A_registered_player_can_sign_in_and_read_their_profile()
    {
        await using var api = await postgres.StartApiAsync();
        await Register(api);

        var login = await Login(api, "Ana@example.com", "a-long-password");
        var token = (await Json(login)).GetProperty("token").GetString()!;
        var me = await api.WithToken(token).GetAsync("/me");

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal("ana@example.com", (await Json(me)).GetProperty("email").GetString());
    }

    [Fact]
    public async Task A_wrong_password_and_an_unknown_email_fail_the_same_way()
    {
        await using var api = await postgres.StartApiAsync();
        await Register(api);

        var wrong = await Login(api, "ana@example.com", "not-the-password");
        var unknown = await Login(api, "ghost@example.com", "a-long-password");

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(Strip(await wrong.Content.ReadAsStringAsync()), Strip(await unknown.Content.ReadAsStringAsync()));
    }

    // Drops the per-request trace id so the two bodies can be compared.
    private static string Strip(string body) => System.Text.RegularExpressions.Regex.Replace(body, "\"traceId\":\"[^\"]*\"", string.Empty);

    [Fact]
    public async Task Signing_in_is_limited_to_ten_tries_a_minute()
    {
        await using var api = await postgres.StartApiAsync(authPerMinute: 10);

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 12; i++)
        {
            statuses.Add((await Login(api, "ana@example.com", $"guess-number-{i}")).StatusCode);
        }

        Assert.Equal(10, statuses.Count(s => s == HttpStatusCode.Unauthorized));
        Assert.Equal(2, statuses.Count(s => s == HttpStatusCode.TooManyRequests));
    }

    private static async Task<HttpStatusCode> Guess(TestApi api, string visitor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/auth/login")
        {
            Content = JsonContent.Create(new { email = "nobody@example.com", password = "not-the-password" }),
        };
        request.Headers.Add("CF-Connecting-IP", visitor);
        return (await api.Client.SendAsync(request)).StatusCode;
    }

    [Fact]
    public async Task Behind_a_host_that_reports_the_visitor_each_one_has_its_own_limit()
    {
        await using var api = await postgres.StartApiAsync(authPerMinute: 2, clientIpHeader: "CF-Connecting-IP");

        Assert.Equal(HttpStatusCode.Unauthorized, await Guess(api, "203.0.113.1"));
        Assert.Equal(HttpStatusCode.Unauthorized, await Guess(api, "203.0.113.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Guess(api, "203.0.113.1"));
        Assert.Equal(HttpStatusCode.Unauthorized, await Guess(api, "203.0.113.2"));
    }

    [Fact]
    public async Task Without_such_a_host_the_header_does_not_buy_more_tries()
    {
        await using var api = await postgres.StartApiAsync(authPerMinute: 2);

        Assert.Equal(HttpStatusCode.Unauthorized, await Guess(api, "203.0.113.1"));
        Assert.Equal(HttpStatusCode.Unauthorized, await Guess(api, "203.0.113.2"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Guess(api, "203.0.113.3"));
    }

    [Fact]
    public async Task Protected_endpoints_need_a_token()
    {
        await using var api = await postgres.StartApiAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Client.GetAsync("/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Client.GetAsync("/me/bookings")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Client.PostAsJsonAsync("/bookings", new { courtId = Court1, slotStart = Morning })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Client.GetAsync($"/bookings/{Guid.NewGuid()}")).StatusCode);
        // Public on purpose:
        Assert.Equal(HttpStatusCode.OK, (await api.Client.GetAsync("/courts")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.Client.GetAsync("/availability?date=2027-02-17")).StatusCode);
    }

    [Fact]
    public async Task A_garbage_token_and_a_token_from_another_key_are_refused()
    {
        await using var api = await postgres.StartApiAsync();

        var garbage = await api.WithToken("not.a.token").GetAsync("/me");

        // A well-formed token signed with a different secret.
        var forged = new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler().CreateToken(new Microsoft.IdentityModel.Tokens.SecurityTokenDescriptor
        {
            Issuer = "padel-booking",
            Audience = "padel-booking-web",
            Expires = api.Clock.GetUtcNow().AddHours(1).UtcDateTime,
            SigningCredentials = new Microsoft.IdentityModel.Tokens.SigningCredentials(
                new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes("another-secret-another-secret-0123456789")),
                Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object> { ["sub"] = DemoSeed.Owner.Id.ToString(), ["role"] = "Owner" },
        });
        var forgedResponse = await api.WithToken(forged).GetAsync("/me");

        Assert.Equal(HttpStatusCode.Unauthorized, garbage.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, forgedResponse.StatusCode);
    }

    [Fact]
    public async Task A_token_stops_working_after_eight_hours()
    {
        await using var api = await postgres.StartApiAsync();
        var client = await api.AsAsync("lucia@example.com");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/me")).StatusCode);

        api.Clock.Advance(TimeSpan.FromHours(7));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/me")).StatusCode);

        api.Clock.Advance(TimeSpan.FromHours(2));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/me")).StatusCode);
    }

    [Fact]
    public async Task Players_cannot_see_or_change_each_others_bookings_but_the_owner_can()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var marc = await api.AsAsync("marc@example.com");
        var owner = await api.AsAsync("owner@example.com");
        var id = (await Json(await lucia.PostAsJsonAsync("/bookings", new { courtId = Court1, slotStart = Morning }))).GetProperty("id").GetGuid();

        var peek = await marc.GetAsync($"/bookings/{id}");
        var confirm = await marc.PostAsync($"/bookings/{id}/confirm", null);
        var cancel = await marc.PostAsync($"/bookings/{id}/cancel", null);

        Assert.All([peek, confirm, cancel], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Equal("Held", (await Json(await lucia.GetAsync($"/bookings/{id}"))).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/bookings/{id}")).StatusCode);
        Assert.Equal("Cancelled", (await Json(await owner.PostAsync($"/bookings/{id}/cancel", null))).GetProperty("status").GetString());
    }

    [Fact]
    public async Task My_bookings_lists_only_mine_newest_first_including_cancelled_ones()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");
        var marc = await api.AsAsync("marc@example.com");
        var early = Morning;
        var late = Morning.AddDays(1);
        var first = (await Json(await lucia.PostAsJsonAsync("/bookings", new { courtId = Court1, slotStart = early }))).GetProperty("id").GetGuid();
        await lucia.PostAsJsonAsync("/bookings", new { courtId = Court1, slotStart = late });
        await marc.PostAsJsonAsync("/bookings", new { courtId = Court1, slotStart = Morning.AddDays(2) });
        await lucia.PostAsync($"/bookings/{first}/cancel", null);

        var mine = await Json(await lucia.GetAsync("/me/bookings"));

        Assert.Equal(2, mine.GetArrayLength());
        Assert.Equal(late, mine[0].GetProperty("slotStart").GetDateTimeOffset());
        Assert.Equal("Cancelled", mine[1].GetProperty("status").GetString());
    }

    [Fact]
    public async Task The_booking_belongs_to_the_signed_in_player_not_to_anyone_named_in_the_body()
    {
        await using var api = await postgres.StartApiAsync();
        var lucia = await api.AsAsync("lucia@example.com");

        var response = await lucia.PostAsJsonAsync("/bookings", new { courtId = Court1, slotStart = Morning, playerId = DemoSeed.Players[1].Id });

        Assert.Equal(DemoSeed.Players[0].Id, (await Json(response)).GetProperty("playerId").GetGuid());
    }
}
