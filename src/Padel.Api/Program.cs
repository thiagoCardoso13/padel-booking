using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Padel.Api;
using Padel.Api.Endpoints;
using Padel.Application;
using Padel.Infrastructure.Mail;
using Padel.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddPersistence(sp => sp.GetRequiredService<IConfiguration>().GetConnectionString("Padel")
    ?? throw new InvalidOperationException("Set ConnectionStrings:Padel (PostgreSQL)."));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(ClubSettings.Default());
builder.Services.AddSingleton<Messages>();
builder.Services.AddScoped<MatchService>();
builder.Services.AddScoped<MaintenanceService>();
builder.Services.AddOptions<WorkerOptions>().BindConfiguration(WorkerOptions.Section);
builder.Services.AddHostedService<MaintenanceWorker>();

// Mail: the log in development, Resend when Mail:Provider is "Resend" (needs Mail:ApiKey and Mail:From).
if (builder.Configuration["Mail:Provider"] == "Resend")
{
    builder.Services.AddOptions<ResendOptions>().BindConfiguration(ResendOptions.Section)
        .Validate(o => !string.IsNullOrWhiteSpace(o.ApiKey) && !string.IsNullOrWhiteSpace(o.From), "Mail:ApiKey and Mail:From are required for Resend.")
        .ValidateOnStart();
    builder.Services.AddHttpClient<IMailSender, ResendMailSender>();
}
else
{
    builder.Services.AddSingleton<IMailSender, ConsoleMailSender>();
}

builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<IValidator<CreateBookingRequest>, CreateBookingRequestValidator>();
builder.Services.AddSingleton<IValidator<RegisterRequest>, RegisterRequestValidator>();
builder.Services.AddSingleton<IValidator<LoginRequest>, LoginRequestValidator>();
builder.Services.AddSingleton<IValidator<PublishMatchRequest>, PublishMatchRequestValidator>();
builder.Services.AddExceptionHandler<RequestExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// The signing key must exist and be long enough, or the app refuses to start.
builder.Services.AddOptions<JwtOptions>().BindConfiguration(JwtOptions.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>, TimeProvider>((bearer, jwt, clock) =>
    {
        bearer.MapInboundClaims = false;
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Value.Issuer,
            ValidAudience = jwt.Value.Audience,
            IssuerSigningKey = jwt.Value.SigningKey,
            NameClaimType = "sub",
            RoleClaimType = "role",
            // Lifetime is judged by the injected clock so tests can move time.
            LifetimeValidator = (notBefore, expires, _, _) =>
            {
                var skew = TimeSpan.FromSeconds(30);
                var now = clock.GetUtcNow().UtcDateTime;
                return (notBefore is null || notBefore.Value - skew <= now) && expires is not null && expires.Value + skew > now;
            },
        };
    });
builder.Services.AddAuthorizationBuilder().AddPolicy("Owner", policy => policy.RequireRole(nameof(Padel.Domain.PlayerRole.Owner)));

// Browser origins allowed to call the API (the web app's address). Read when the policy is first used.
builder.Services.AddOptions<Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions>().Configure<IConfiguration>((cors, config) =>
    cors.AddDefaultPolicy(policy => policy
        .WithOrigins(config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
        .WithHeaders("Authorization", "Content-Type")
        .WithMethods("GET", "POST")));
builder.Services.AddCors();

// Sign-in and sign-up are limited per client address to slow down password guessing.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Behind a proxy the connection comes from the proxy. A header counts only when the host is known to
    // write it itself, replacing whatever the caller sent.
    o.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        ClientAddress(context, builder.Configuration["RateLimit:ClientIpHeader"]),
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("RateLimit:AuthPerMinute", 10),
            Window = TimeSpan.FromMinutes(1),
        }));
});

static string ClientAddress(HttpContext context, string? header)
{
    var reported = string.IsNullOrEmpty(header) ? null : context.Request.Headers[header].ToString();
    return string.IsNullOrEmpty(reported) ? context.Connection.RemoteIpAddress?.ToString() ?? "unknown" : reported;
}

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapOpenApi();
app.MapBookingEndpoints();
app.MapAccountEndpoints();
app.MapMatchEndpoints();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStart"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<PadelDbContext>();
    await db.Database.MigrateAsync();
    if (app.Configuration.GetValue<bool>("Database:SeedDemo"))
    {
        var password = app.Configuration["Database:DemoPassword"]
            ?? throw new InvalidOperationException("Database:SeedDemo needs Database:DemoPassword.");
        await DemoSeed.RunAsync(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher>(), password);
    }
}

app.Run();

// Exposed so integration tests can build the app with WebApplicationFactory.
public partial class Program;
