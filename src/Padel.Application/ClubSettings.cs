using Padel.Domain;

namespace Padel.Application;

/// <summary>Opening hours, prices and booking rules of the club.</summary>
public sealed record ClubSettings(ClubSchedule Schedule, PriceTable Prices, CancellationPolicy Cancellation, int BookingHorizonDays)
{
    public static ClubSettings Default()
    {
        var weekdays = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        var weekend = new[] { DayOfWeek.Saturday, DayOfWeek.Sunday };
        var hours = new Dictionary<DayOfWeek, OpeningHours>();
        foreach (var day in weekdays)
        {
            hours[day] = new OpeningHours(new TimeOnly(9, 0), new TimeOnly(22, 30));
        }

        foreach (var day in weekend)
        {
            hours[day] = new OpeningHours(new TimeOnly(9, 0), new TimeOnly(21, 0));
        }

        var peak = Money.FromEuros(32);
        var prices = new PriceTable(
            Money.FromEuros(20),
            [
                new PriceRule(weekdays.ToHashSet(), new TimeOnly(17, 0), new TimeOnly(23, 0), peak),
                new PriceRule(weekend.ToHashSet(), new TimeOnly(0, 0), new TimeOnly(23, 59), peak),
            ]);

        return new ClubSettings(
            new ClubSchedule(TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid"), hours),
            prices,
            CancellationPolicy.Default,
            BookingHorizonDays: 28);
    }
}
