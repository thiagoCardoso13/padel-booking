namespace Padel.Domain;

/// <summary>
/// Converts club wall-clock time to instants. Rules at the daylight saving edges:
/// a time that does not exist (spring gap) moves forward, a time that happens twice
/// (autumn overlap) means the first occurrence.
/// </summary>
public static class ClubTime
{
    public static DateTimeOffset ToUtc(TimeZoneInfo zone, DateOnly date, TimeOnly time)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);

        TimeSpan offset;
        if (zone.IsInvalidTime(local))
        {
            offset = zone.BaseUtcOffset;
        }
        else if (zone.IsAmbiguousTime(local))
        {
            offset = zone.GetAmbiguousTimeOffsets(local).Max();
        }
        else
        {
            offset = zone.GetUtcOffset(local);
        }

        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    public static DateTimeOffset ToLocal(TimeZoneInfo zone, DateTimeOffset instant)
    {
        ArgumentNullException.ThrowIfNull(zone);
        return TimeZoneInfo.ConvertTime(instant, zone);
    }
}
