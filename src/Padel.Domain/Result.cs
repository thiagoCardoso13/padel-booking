namespace Padel.Domain;

/// <summary>Expected business failures. Exceptions are kept for programming errors.</summary>
public enum DomainError
{
    SlotInPast,
    InvalidState,
    HoldExpired,
    TooLateToCancel,
    InvalidLevelRange,
    LevelOutOfRange,
    MatchFull,
    MatchClosed,
    AlreadyJoined,
    NotInMatch,
    OrganizerCannotLeave,
    SlotTaken,
    InvalidSlot,
    CourtNotFound,
    PlayerNotFound,
    BookingNotFound,
    ConcurrentUpdate,
    EmailTaken,
    InvalidCredentials,
    MatchNotFound,
    MatchAlreadyPublished,
}

public readonly record struct Result(DomainError? Error)
{
    public bool IsSuccess => Error is null;

    public static Result Ok { get; } = new(null);

    public static Result Fail(DomainError error) => new(error);
}

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1000", Justification = "Result<T>.Ok/Fail is the usual factory shape.")]
public sealed class Result<T>
{
    private readonly T? _value;

    private Result(T? value, DomainError? error)
    {
        _value = value;
        Error = error;
    }

    public DomainError? Error { get; }

    public bool IsSuccess => Error is null;

    public T Value => IsSuccess ? _value! : throw new InvalidOperationException($"Result failed with {Error}.");

    public static Result<T> Ok(T value) => new(value, null);

    public static Result<T> Fail(DomainError error) => new(default, error);
}
