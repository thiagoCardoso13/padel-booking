namespace Padel.Api;

public sealed record CourtResponse(Guid Id, string Name);

public sealed record SlotResponse(DateTimeOffset Start, DateTimeOffset End, int PriceCents, bool Available);

public sealed record CourtAvailabilityResponse(Guid CourtId, string CourtName, IReadOnlyList<SlotResponse> Slots);

public sealed record AvailabilityResponse(DateOnly Date, IReadOnlyList<CourtAvailabilityResponse> Courts);

/// <summary>The player is the signed-in user, taken from the token.</summary>
public sealed record CreateBookingRequest(Guid CourtId, DateTimeOffset SlotStart);

public sealed record BookingResponse(
    Guid Id,
    Guid CourtId,
    Guid PlayerId,
    DateTimeOffset SlotStart,
    DateTimeOffset SlotEnd,
    int PriceCents,
    string Status,
    DateTimeOffset HeldUntil);

public sealed record RegisterRequest(string Name, string Email, string Password, decimal Level);

public sealed record LoginRequest(string Email, string Password);

public sealed record PlayerResponse(Guid Id, string Name, string Email, decimal Level, string Role);

public sealed record AuthResponse(string Token, DateTimeOffset ExpiresAt, PlayerResponse Player);

public sealed record PublishMatchRequest(decimal LevelFrom, decimal LevelTo);

public sealed record MatchPlayerResponse(string Name, decimal Level, bool IsOrganizer);

public sealed record MatchResponse(
    Guid Id,
    Guid BookingId,
    Guid CourtId,
    string CourtName,
    DateTimeOffset SlotStart,
    DateTimeOffset SlotEnd,
    decimal LevelFrom,
    decimal LevelTo,
    string Status,
    int PlayersCount,
    int Capacity,
    int PricePerPlayerCents,
    bool Joined,
    bool OrganizedByMe,
    IReadOnlyList<MatchPlayerResponse> Players);

public sealed record AgendaEntryResponse(
    Guid BookingId,
    Guid CourtId,
    string CourtName,
    string PlayerName,
    DateTimeOffset SlotStart,
    DateTimeOffset SlotEnd,
    int PriceCents,
    string Status);

public sealed record AgendaResponse(DateOnly Date, IReadOnlyList<AgendaEntryResponse> Entries);
