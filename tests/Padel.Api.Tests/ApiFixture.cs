using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Padel.Api.Tests;

/// <summary>One PostgreSQL container for the run; every test gets its own database and its own clock.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async Task InitializeAsync() => await _container.StartAsync();

    public async Task DisposeAsync() => await _container.DisposeAsync();

    /// <param name="authPerMinute">Sign-in limit; tests that sign in many players raise it.</param>
    public async Task<TestApi> StartApiAsync(int authPerMinute = 1000)
    {
        var name = "t_" + Guid.NewGuid().ToString("N");
        await using (var admin = new NpgsqlConnection(_container.GetConnectionString()))
        {
            await admin.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", admin);
            await create.ExecuteNonQueryAsync();
        }

        var connection = new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = name }.ConnectionString;
        // A Wednesday, noon UTC (13:00 in Madrid).
        var clock = new FakeTimeProvider(new DateTimeOffset(2027, 2, 10, 12, 0, 0, TimeSpan.Zero));
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Padel"] = connection,
                ["Database:MigrateOnStart"] = "true",
                ["Database:SeedDemo"] = "true",
                ["Database:DemoPassword"] = TestApi.DemoPassword,
                ["Jwt:Key"] = TestApi.JwtKey,
                ["Cors:AllowedOrigins:0"] = "https://app.example",
                ["RateLimit:AuthPerMinute"] = authPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));
            host.ConfigureServices(services =>
            {
                services.AddSingleton<TimeProvider>(clock);
            });
        });
        return new TestApi(factory, clock);
    }
}

public sealed class TestApi(WebApplicationFactory<Program> factory, FakeTimeProvider clock) : IAsyncDisposable
{
    public const string DemoPassword = "test-password-123";
    public const string JwtKey = "test-signing-key-test-signing-key-0123456789";

    private readonly List<HttpClient> _clients = [];

    /// <summary>A client with no sign-in.</summary>
    public HttpClient Client { get; } = factory.CreateClient();

    /// <summary>Signs in as a seeded account and returns a client that sends its token.</summary>
    public async Task<HttpClient> AsAsync(string email)
    {
        var response = await Client.PostAsJsonAsync("/auth/login", new { email, password = DemoPassword });
        response.EnsureSuccessStatusCode();
        var token = (await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("token").GetString()!;
        return WithToken(token);
    }

    /// <summary>Creates a new player and returns a client signed in as them.</summary>
    public async Task<HttpClient> RegisterAsync(string email, double level = 4.0)
    {
        var response = await Client.PostAsJsonAsync("/auth/register", new { name = "Test Player", email, password = DemoPassword, level });
        response.EnsureSuccessStatusCode();
        var token = (await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("token").GetString()!;
        return WithToken(token);
    }

    public HttpClient WithToken(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        _clients.Add(client);
        return client;
    }

    public FakeTimeProvider Clock => clock;

    public IServiceProvider Services => factory.Services;

    public ValueTask DisposeAsync()
    {
        Client.Dispose();
        foreach (var client in _clients)
        {
            client.Dispose();
        }

        return factory.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class PostgresTestGroup : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
