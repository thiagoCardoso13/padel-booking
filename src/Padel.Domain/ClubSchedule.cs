namespace Padel.Domain;

public readonly record struct OpeningHours
{
    public OpeningHours(TimeOnly open, TimeOnly close)
    {
        if (close <= open)
        {
            throw new ArgumentException("Closing time must be after opening time (same day).", nameof(close));
        }

        Open = open;
        Close = close;
    }

    public TimeOnly Open { get; }

    public TimeOnly Close { get; }
}

/// <summary>
/// Opening hours per weekday and the slots they produce. Slots are laid out in real
/// elapsed time from the opening instant, so a day with a daylight saving change
/// has 23 or 25 hours and gets slots accordingly.
/// </summary>
public sealed class ClubSchedule
{
    public static readonly TimeSpan DefaultSlotLength = TimeSpan.FromMinutes(90);

    private readonly Dictionary<DayOfWeek, OpeningHours> _hours;

    public ClubSchedule(TimeZoneInfo timeZone, IReadOnlyDictionary<DayOfWeek, OpeningHours> hours, TimeSpan? slotLength = null)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        ArgumentNullException.ThrowIfNull(hours);
        TimeZone = timeZone;
        SlotLength = slotLength ?? DefaultSlotLength;
        if (SlotLength <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(slotLength), "Slot length must be positive.");
        }

        _hours = new Dictionary<DayOfWeek, OpeningHours>(hours);
    }

    public TimeZoneInfo TimeZone { get; }

    public TimeSpan SlotLength { get; }

    /// <summary>Slots of one local calendar day. Days without opening hours have none.</summary>
    public IReadOnlyList<Slot> SlotsFor(DateOnly date)
    {
        if (!_hours.TryGetValue(date.DayOfWeek, out var hours))
        {
            return [];
        }

        var closeAt = ClubTime.ToUtc(TimeZone, date, hours.Close);
        var slots = new List<Slot>();
        var start = ClubTime.ToUtc(TimeZone, date, hours.Open);
        while (start + SlotLength <= closeAt)
        {
            slots.Add(new Slot(start, start + SlotLength));
            start += SlotLength;
        }

        return slots;
    }
}
