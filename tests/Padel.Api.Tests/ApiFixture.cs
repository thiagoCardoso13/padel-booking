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

    public async Task<TestApi> StartApiAsync()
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
    public HttpClient Client { get; } = factory.CreateClient();

    public FakeTimeProvider Clock => clock;

    public IServiceProvider Services => factory.Services;

    public ValueTask DisposeAsync()
    {
        Client.Dispose();
        return factory.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class PostgresTestGroup : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
