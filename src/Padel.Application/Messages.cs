using System.Globalization;
using Padel.Domain;

namespace Padel.Application;

/// <summary>The wording of every message, in one place. Times are shown in the club's time zone.</summary>
public sealed class Messages(ClubSettings club)
{
    private string When(Slot slot)
    {
        var start = ClubTime.ToLocal(club.Schedule.TimeZone, slot.Start);
        var end = ClubTime.ToLocal(club.Schedule.TimeZone, slot.End);
        return string.Create(CultureInfo.InvariantCulture, $"{start:ddd d MMM} from {start:HH:mm} to {end:HH:mm}");
    }

    public Notification MatchFull(Guid playerId, OpenMatch match, string court, DateTimeOffset now) => new(
        playerId, NotificationKind.MatchFull,
        "Your match is full",
        $"{court} on {When(match.Slot)} now has four players. See you on court.",
        // A match can fill, lose a player and fill again, and each fill deserves its message, so this key is unique per event.
        $"match-full:{match.Id}:{playerId}:{Guid.NewGuid():N}", now);

    public Notification MatchReleased(Guid playerId, OpenMatch match, string court, DateTimeOffset now) => new(
        playerId, NotificationKind.MatchReleased,
        "Your match was released",
        $"The match on {court}, {When(match.Slot)}, was not full 12 hours before the start, so the court was released and the match is off.",
        $"match-released:{match.Id}:{playerId}", now);

    public Notification MatchCancelled(Guid playerId, OpenMatch match, string court, DateTimeOffset now) => new(
        playerId, NotificationKind.MatchCancelled,
        "Your match was cancelled",
        $"The match on {court}, {When(match.Slot)}, was cancelled.",
        $"match-cancelled:{match.Id}:{playerId}", now);

    public Notification Reminder(Guid playerId, Booking booking, string court, DateTimeOffset now) => new(
        playerId, NotificationKind.Reminder,
        "Reminder: you play soon",
        $"You have {court} on {When(booking.Slot)}.",
        $"reminder:{booking.Id}:{playerId}", now);
}
