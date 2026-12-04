using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Padel.Api;
using Padel.Api.Endpoints;
using Padel.Application;
using Padel.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddPersistence(sp => sp.GetRequiredService<IConfiguration>().GetConnectionString("Padel")
    ?? throw new InvalidOperationException("Set ConnectionStrings:Padel (PostgreSQL)."));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(ClubSettings.Default());
builder.Services.AddScoped<BookingService>();
builder.Services.AddSingleton<IValidator<CreateBookingRequest>, CreateBookingRequestValidator>();
builder.Services.AddExceptionHandler<RequestExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapOpenApi();
app.MapBookingEndpoints();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStart"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<PadelDbContext>();
    await db.Database.MigrateAsync();
    if (app.Configuration.GetValue<bool>("Database:SeedDemo"))
    {
        await DemoSeed.RunAsync(db);
    }
}

app.Run();

// Exposed so integration tests can build the app with WebApplicationFactory.
public partial class Program;
