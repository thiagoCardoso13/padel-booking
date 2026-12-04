using Padel.Domain;

namespace Padel.Api.Endpoints;

internal static class DomainErrorMapping
{
    /// <summary>Business failures become ProblemDetails with a stable `code` the frontend can switch on.</summary>
    public static IResult ToProblem(this DomainError error)
    {
        var (status, title) = error switch
        {
            DomainError.CourtNotFound or DomainError.PlayerNotFound or DomainError.BookingNotFound or DomainError.MatchNotFound
                => (StatusCodes.Status404NotFound, "Not found"),
            DomainError.InvalidCredentials => (StatusCodes.Status401Unauthorized, "Sign-in failed"),
            DomainError.SlotTaken or DomainError.EmailTaken or DomainError.InvalidState
                or DomainError.MatchFull or DomainError.MatchClosed or DomainError.AlreadyJoined or DomainError.NotInMatch
                or DomainError.OrganizerCannotLeave or DomainError.MatchAlreadyPublished or DomainError.HoldExpired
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
        DomainError.MatchNotFound => "There is no such match.",
        DomainError.MatchFull => "The match already has four players.",
        DomainError.MatchClosed => "The match is closed: it was released, cancelled, or starts too soon to join.",
        DomainError.AlreadyJoined => "You are already in this match.",
        DomainError.NotInMatch => "You are not in this match.",
        DomainError.OrganizerCannotLeave => "The organizer cannot leave; cancel the match instead.",
        DomainError.MatchAlreadyPublished => "That booking already has a match.",
        DomainError.LevelOutOfRange => "Your level is outside the range this match accepts.",
        DomainError.InvalidLevelRange => "Levels go from 1.0 to 7.0 and 'from' cannot be above 'to'.",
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
