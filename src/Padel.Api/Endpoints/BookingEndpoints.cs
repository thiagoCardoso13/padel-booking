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

        var bookings = app.MapGroup("/bookings").WithTags("Bookings");

        bookings.MapPost("/", async (CreateBookingRequest request, BookingService service, CancellationToken ct) =>
        {
            var result = await service.HoldAsync(request.CourtId, request.PlayerId, request.SlotStart, ct);
            return result.IsSuccess
                ? Results.Created($"/bookings/{result.Value.Id}", ToResponse(result.Value, service))
                : result.Error!.Value.ToProblem();
        }).AddEndpointFilter<ValidationFilter<CreateBookingRequest>>();

        bookings.MapGet("/{id:guid}", async (Guid id, BookingService service, CancellationToken ct) =>
            Respond(await service.GetAsync(id, ct), service));

        bookings.MapPost("/{id:guid}/confirm", async (Guid id, BookingService service, CancellationToken ct) =>
            Respond(await service.ConfirmAsync(id, ct), service));

        bookings.MapPost("/{id:guid}/cancel", async (Guid id, BookingService service, CancellationToken ct) =>
            Respond(await service.CancelAsync(id, ct), service));

        return app;
    }

    private static IResult Respond(Result<Booking> result, BookingService service) =>
        result.IsSuccess ? Results.Ok(ToResponse(result.Value, service)) : result.Error!.Value.ToProblem();

    private static BookingResponse ToResponse(Booking b, BookingService service) => new(
        b.Id, b.CourtId, b.PlayerId, b.Slot.Start, b.Slot.End, b.Price.Cents, service.StatusOf(b).ToString(), b.HeldUntil);
}
