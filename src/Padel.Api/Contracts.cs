namespace Padel.Api;

public sealed record CourtResponse(Guid Id, string Name);

public sealed record SlotResponse(DateTimeOffset Start, DateTimeOffset End, int PriceCents, bool Available);

public sealed record CourtAvailabilityResponse(Guid CourtId, string CourtName, IReadOnlyList<SlotResponse> Slots);

public sealed record AvailabilityResponse(DateOnly Date, IReadOnlyList<CourtAvailabilityResponse> Courts);

/// <summary>Until sign-in exists (next phase) the player id is sent in the body.</summary>
public sealed record CreateBookingRequest(Guid CourtId, Guid PlayerId, DateTimeOffset SlotStart);

public sealed record BookingResponse(
    Guid Id,
    Guid CourtId,
    Guid PlayerId,
    DateTimeOffset SlotStart,
    DateTimeOffset SlotEnd,
    int PriceCents,
    string Status,
    DateTimeOffset HeldUntil);
