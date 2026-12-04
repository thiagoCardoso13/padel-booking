namespace Padel.Domain.Tests;

internal static class TestClub
{
    public static TimeZoneInfo Madrid { get; } = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");

    public static ClubSchedule Schedule { get; } = new(Madrid, new Dictionary<DayOfWeek, OpeningHours>
    {
        [DayOfWeek.Monday] = Weekday,
        [DayOfWeek.Tuesday] = Weekday,
        [DayOfWeek.Wednesday] = Weekday,
        [DayOfWeek.Thursday] = Weekday,
        [DayOfWeek.Friday] = Weekday,
        [DayOfWeek.Saturday] = Weekend,
        // Sunday closed.
    });

    public static PriceTable Prices { get; } = new(
        Money.FromEuros(20),
        [
            new PriceRule(new HashSet<DayOfWeek> { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday }, new TimeOnly(17, 0), new TimeOnly(23, 0), Money.FromEuros(32)),
            new PriceRule(new HashSet<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday }, new TimeOnly(0, 0), new TimeOnly(23, 59), Money.FromEuros(32)),
        ]);

    private static OpeningHours Weekday => new(new TimeOnly(9, 0), new TimeOnly(22, 30));

    private static OpeningHours Weekend => new(new TimeOnly(9, 0), new TimeOnly(21, 0));

    public static DateTimeOffset Utc(int year, int month, int day, int hour = 0, int minute = 0) =>
        new(year, month, day, hour, minute, 0, TimeSpan.Zero);

    public static Slot SlotAt(DateTimeOffset start) => new(start, start + ClubSchedule.DefaultSlotLength);
}
