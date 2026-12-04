using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Padel.Infrastructure.Persistence;

/// <summary>Lets `dotnet ef` build the context without starting the API.</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<PadelDbContext>
{
    public PadelDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("PADEL_DB")
            ?? "Host=localhost;Port=5432;Database=padel;Username=postgres;Password=postgres";
        return new PadelDbContext(PersistenceSetup.Options(connection));
    }
}
