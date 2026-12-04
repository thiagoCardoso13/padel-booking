using Microsoft.EntityFrameworkCore;
using Npgsql;
using Padel.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace Padel.Infrastructure.Tests;

/// <summary>One real PostgreSQL container for the whole run; each test gets its own migrated database.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async Task InitializeAsync() => await _container.StartAsync();

    public async Task DisposeAsync() => await _container.DisposeAsync();

    public async Task<TestDatabase> CreateDatabaseAsync()
    {
        var name = "t_" + Guid.NewGuid().ToString("N");
        await using (var admin = new NpgsqlConnection(_container.GetConnectionString()))
        {
            await admin.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", admin);
            await create.ExecuteNonQueryAsync();
        }

        var connection = new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = name, Pooling = false }.ConnectionString;
        var database = new TestDatabase(connection);
        await using var db = database.NewContext();
        await db.Database.MigrateAsync();
        await DemoSeed.RunAsync(db, new IdentityPasswordHasher(), "test-password-123");
        return database;
    }
}

public sealed class TestDatabase(string connectionString)
{
    public PadelDbContext NewContext() => new(PersistenceSetup.Options(connectionString));
}

[CollectionDefinition(Name)]
public sealed class PostgresTestGroup : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
