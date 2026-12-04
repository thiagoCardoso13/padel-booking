using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Padel.Application;

namespace Padel.Infrastructure.Persistence;

public static class PersistenceSetup
{
    public static DbContextOptions<PadelDbContext> Options(string connectionString) =>
        new DbContextOptionsBuilder<PadelDbContext>()
            .UseNpgsql(ConnectionStrings.Normalize(connectionString))
            .UseSnakeCaseNamingConvention()
            .Options;

    /// <summary>The connection string is read when the context is first built, so host overrides (tests, env) apply.</summary>
    public static IServiceCollection AddPersistence(this IServiceCollection services, Func<IServiceProvider, string> connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(connectionString);
        services.AddDbContext<PadelDbContext>((sp, o) => o.UseNpgsql(ConnectionStrings.Normalize(connectionString(sp))).UseSnakeCaseNamingConvention());
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IMatchRepository, MatchRepository>();
        services.AddScoped<IClubCatalog, ClubCatalog>();
        services.AddScoped<IPlayerStore, PlayerStore>();
        services.AddScoped<INotificationOutbox, NotificationOutbox>();
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        return services;
    }
}
