using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Padel.Application;

namespace Padel.Infrastructure.Persistence;

public static class PersistenceSetup
{
    public static DbContextOptions<PadelDbContext> Options(string connectionString) =>
        new DbContextOptionsBuilder<PadelDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

    public static IServiceCollection AddPersistence(this IServiceCollection services, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddDbContext<PadelDbContext>(o => o.UseNpgsql(connectionString).UseSnakeCaseNamingConvention());
        services.AddScoped<IBookingRepository, BookingRepository>();
        return services;
    }
}
