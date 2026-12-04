using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Padel.Application;
using Padel.Domain;

namespace Padel.Api.Endpoints;

public static class MatchEndpoints
{
    public static IEndpointRouteBuilder MapMatchEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapPost("/bookings/{id:guid}/match", async (Guid id, PublishMatchRequest request, ClaimsPrincipal user, MatchService service, CancellationToken ct) =>
        {
            var result = await service.PublishAsync(user.ToActor(), id, request.LevelFrom, request.LevelTo, ct);
            return result.IsSuccess
                ? Results.Created($"/matches/{result.Value.Match.Id}", ToResponse(result.Value, user.ToActor().PlayerId))
                : result.Error!.Value.ToProblem();
        }).WithTags("Bookings").RequireAuthorization().AddEndpointFilter<ValidationFilter<PublishMatchRequest>>();

        var matches = app.MapGroup("/matches").WithTags("Matches").RequireAuthorization();

        matches.MapGet("/", async ([FromQuery] decimal? level, ClaimsPrincipal user, MatchService service, CancellationToken ct) =>
        {
            if (level is < OpenMatch.MinLevel or > OpenMatch.MaxLevel)
            {
                return DomainError.InvalidLevelRange.ToProblem();
            }

            var me = user.ToActor().PlayerId;
            return Results.Ok((await service.ListOpenAsync(level, ct)).Select(m => ToResponse(m, me)));
        });

        matches.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, MatchService service, CancellationToken ct) =>
            Respond(await service.GetAsync(id, ct), user));

        matches.MapPost("/{id:guid}/join", async (Guid id, ClaimsPrincipal user, MatchService service, CancellationToken ct) =>
            Respond(await service.JoinAsync(user.ToActor(), id, ct), user));

        matches.MapPost("/{id:guid}/leave", async (Guid id, ClaimsPrincipal user, MatchService service, CancellationToken ct) =>
            Respond(await service.LeaveAsync(user.ToActor(), id, ct), user));

        matches.MapPost("/{id:guid}/cancel", async (Guid id, ClaimsPrincipal user, MatchService service, CancellationToken ct) =>
            Respond(await service.CancelAsync(user.ToActor(), id, ct), user));

        app.MapGet("/me/matches", async (ClaimsPrincipal user, MatchService service, CancellationToken ct) =>
        {
            var me = user.ToActor().PlayerId;
            return Results.Ok((await service.ListForPlayerAsync(me, ct)).Select(m => ToResponse(m, me)));
        }).WithTags("Me").RequireAuthorization();

        return app;
    }

    private static IResult Respond(Result<MatchView> result, ClaimsPrincipal user) =>
        result.IsSuccess ? Results.Ok(ToResponse(result.Value, user.ToActor().PlayerId)) : result.Error!.Value.ToProblem();

    private static MatchResponse ToResponse(MatchView view, Guid me)
    {
        var m = view.Match;
        return new MatchResponse(
            m.Id,
            m.BookingId,
            m.CourtId,
            view.CourtName,
            m.Slot.Start,
            m.Slot.End,
            m.LevelFrom,
            m.LevelTo,
            m.Status.ToString(),
            m.Players.Count,
            OpenMatch.Capacity,
            view.PricePerPlayerCents,
            m.Players.Contains(me),
            m.OrganizerId == me,
            view.Players.Select(p => new MatchPlayerResponse(p.Name, p.Level, p.IsOrganizer)).ToList());
    }
}
