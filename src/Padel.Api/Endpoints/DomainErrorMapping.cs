using Padel.Domain;

namespace Padel.Api.Endpoints;

internal static class DomainErrorMapping
{
    /// <summary>Business failures become ProblemDetails with a stable `code` the frontend can switch on.</summary>
    public static IResult ToProblem(this DomainError error)
    {
        var (status, title) = error switch
        {
            DomainError.CourtNotFound or DomainError.PlayerNotFound or DomainError.BookingNotFound
                => (StatusCodes.Status404NotFound, "Not found"),
            DomainError.InvalidCredentials => (StatusCodes.Status401Unauthorized, "Sign-in failed"),
            DomainError.SlotTaken or DomainError.EmailTaken or DomainError.InvalidState or DomainError.HoldExpired
                or DomainError.TooLateToCancel or DomainError.ConcurrentUpdate
                => (StatusCodes.Status409Conflict, "Conflict"),
            _ => (StatusCodes.Status422UnprocessableEntity, "Request cannot be processed"),
        };

        return Results.Problem(
            statusCode: status,
            title: title,
            detail: Describe(error),
            extensions: new Dictionary<string, object?> { ["code"] = error.ToString() });
    }

    private static string Describe(DomainError error) => error switch
    {
        DomainError.InvalidCredentials => "Wrong email or password.",
        DomainError.EmailTaken => "That email is already registered.",
        DomainError.SlotTaken => "That court is already booked or held at that time.",
        DomainError.HoldExpired => "The 10-minute hold ran out. Pick the slot again.",
        DomainError.TooLateToCancel => "A confirmed booking can be cancelled up to 24 hours before it starts.",
        DomainError.InvalidSlot => "That is not a bookable slot of the club (check the date, opening hours and slot start).",
        DomainError.SlotInPast => "That slot has already started.",
        DomainError.CourtNotFound => "There is no such court.",
        DomainError.PlayerNotFound => "There is no such player.",
        DomainError.BookingNotFound => "There is no such booking.",
        DomainError.InvalidState => "That is not possible in the booking's current state.",
        DomainError.ConcurrentUpdate => "The booking was changed by someone else at the same time. Try again.",
        _ => error.ToString(),
    };
}
