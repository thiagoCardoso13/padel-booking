using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Padel.Application;
using Padel.Domain;

namespace Padel.Api.Endpoints;

public static class BookingEndpoints
{
    public static IEndpointRouteBuilder MapBookingEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapGet("/health", () => Results.Ok(new { status = "ok" })).WithTags("Health");

        app.MapGet("/courts", async (BookingService service, CancellationToken ct) =>
            Results.Ok((await service.ListCourtsAsync(ct)).Select(c => new CourtResponse(c.Id, c.Name))))
            .WithTags("Courts");

        app.MapGet("/availability", async ([FromQuery] DateOnly date, BookingService service, CancellationToken ct) =>
        {
            var result = await service.GetAvailabilityAsync(date, ct);
            if (!result.IsSuccess)
            {
                return result.Error!.Value.ToProblem();
            }

            var courts = result.Value.Select(c => new CourtAvailabilityResponse(
                c.Court.Id,
                c.Court.Name,
                c.Slots.Select(s => new SlotResponse(s.Slot.Start, s.Slot.End, s.Price.Cents, s.Available)).ToList()));
            return Results.Ok(new AvailabilityResponse(date, courts.ToList()));
        }).WithTags("Availability");

        app.MapGet("/owner/agenda", async ([FromQuery] DateOnly date, BookingService service, CancellationToken ct) =>
        {
            var entries = await service.GetAgendaAsync(date, ct);
            return Results.Ok(new AgendaResponse(date, entries.Select(e => new AgendaEntryResponse(
                e.Booking.Id,
                e.Booking.CourtId,
                e.CourtName,
                e.PlayerName,
                e.Booking.Slot.Start,
                e.Booking.Slot.End,
                e.Booking.Price.Cents,
                service.StatusOf(e.Booking).ToString())).ToList()));
        }).WithTags("Owner").RequireAuthorization("Owner");

        var bookings = app.MapGroup("/bookings").WithTags("Bookings").RequireAuthorization();

        bookings.MapPost("/", async (CreateBookingRequest request, ClaimsPrincipal user, BookingService service, CancellationToken ct) =>
        {
            var result = await service.HoldAsync(request.CourtId, user.ToActor().PlayerId, request.SlotStart, ct);
            return result.IsSuccess
                ? Results.Created($"/bookings/{result.Value.Id}", ToResponse(result.Value, service))
                : result.Error!.Value.ToProblem();
        }).AddEndpointFilter<ValidationFilter<CreateBookingRequest>>();

        bookings.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, BookingService service, CancellationToken ct) =>
            Respond(await service.GetAsync(user.ToActor(), id, ct), service));

        bookings.MapPost("/{id:guid}/confirm", async (Guid id, ClaimsPrincipal user, BookingService service, CancellationToken ct) =>
            Respond(await service.ConfirmAsync(user.ToActor(), id, ct), service));

        bookings.MapPost("/{id:guid}/cancel", async (Guid id, ClaimsPrincipal user, BookingService service, CancellationToken ct) =>
            Respond(await service.CancelAsync(user.ToActor(), id, ct), service));

        return app;
    }

    private static IResult Respond(Result<Booking> result, BookingService service) =>
        result.IsSuccess ? Results.Ok(ToResponse(result.Value, service)) : result.Error!.Value.ToProblem();

    internal static BookingResponse ToResponse(Booking b, BookingService service) => new(
        b.Id, b.CourtId, b.PlayerId, b.Slot.Start, b.Slot.End, b.Price.Cents, service.StatusOf(b).ToString(), b.HeldUntil);
}
