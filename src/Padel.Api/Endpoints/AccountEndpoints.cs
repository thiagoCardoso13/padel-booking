using Padel.Application;
using Padel.Domain;

namespace Padel.Api.Endpoints;

public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var auth = app.MapGroup("/auth").WithTags("Auth").RequireRateLimiting("auth");

        auth.MapPost("/register", async (RegisterRequest request, AccountService accounts, TokenService tokens, CancellationToken ct) =>
        {
            var result = await accounts.RegisterAsync(request.Name, request.Email, request.Password, request.Level, ct);
            return result.IsSuccess
                ? Results.Created("/me", Authenticated(result.Value, tokens))
                : result.Error!.Value.ToProblem();
        }).AddEndpointFilter<ValidationFilter<RegisterRequest>>();

        auth.MapPost("/login", async (LoginRequest request, AccountService accounts, TokenService tokens, CancellationToken ct) =>
        {
            var result = await accounts.LoginAsync(request.Email, request.Password, ct);
            return result.IsSuccess ? Results.Ok(Authenticated(result.Value, tokens)) : result.Error!.Value.ToProblem();
        }).AddEndpointFilter<ValidationFilter<LoginRequest>>();

        var me = app.MapGroup("/me").WithTags("Me").RequireAuthorization();

        me.MapGet("/", async (System.Security.Claims.ClaimsPrincipal user, AccountService accounts, CancellationToken ct) =>
        {
            var player = await accounts.FindAsync(user.ToActor().PlayerId, ct);
            return player is null ? Results.Unauthorized() : Results.Ok(ToResponse(player));
        });

        me.MapGet("/bookings", async (System.Security.Claims.ClaimsPrincipal user, BookingService service, CancellationToken ct) =>
            Results.Ok((await service.ListForPlayerAsync(user.ToActor().PlayerId, ct)).Select(b => BookingEndpoints.ToResponse(b, service))));

        return app;
    }

    private static AuthResponse Authenticated(Player player, TokenService tokens)
    {
        var issued = tokens.Issue(player);
        return new AuthResponse(issued.Token, issued.ExpiresAt, ToResponse(player));
    }

    private static PlayerResponse ToResponse(Player p) => new(p.Id, p.Name, p.Email, p.Level, p.Role.ToString());
}
