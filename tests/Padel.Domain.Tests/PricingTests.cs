namespace Padel.Domain.Tests;

public class PricingTests
{
    private static Money Price(DateTimeOffset start) => TestClub.Prices.PriceFor(TestClub.SlotAt(start), TestClub.Madrid);

    [Fact]
    public void Weekday_morning_is_off_peak()
    {
        Assert.Equal(Money.FromEuros(20), Price(TestClub.Utc(2027, 2, 16, 8))); // 09:00 local
    }

    [Fact]
    public void Weekday_evening_is_peak()
    {
        Assert.Equal(Money.FromEuros(32), Price(TestClub.Utc(2027, 2, 16, 17))); // 18:00 local
    }

    [Fact]
    public void The_peak_window_starts_exactly_at_its_local_start_time()
    {
        Assert.Equal(Money.FromEuros(20), Price(TestClub.Utc(2027, 2, 16, 15, 29))); // 16:29 local
        Assert.Equal(Money.FromEuros(32), Price(TestClub.Utc(2027, 2, 16, 16))); // 17:00 local
    }

    [Fact]
    public void Peak_follows_local_time_in_summer_too()
    {
        Assert.Equal(Money.FromEuros(32), Price(TestClub.Utc(2027, 6, 15, 15))); // 17:00 local (UTC+2)
        Assert.Equal(Money.FromEuros(20), Price(TestClub.Utc(2027, 6, 15, 14, 59))); // 16:59 local
    }

    [Fact]
    public void Weekends_are_peak_all_day()
    {
        Assert.Equal(Money.FromEuros(32), Price(TestClub.Utc(2027, 2, 20, 8))); // Saturday 09:00 local
    }

    [Fact]
    public void The_day_is_taken_from_local_time_not_utc()
    {
        // Friday 2027-02-19 23:30 UTC is already Saturday 00:30 in Madrid.
        Assert.Equal(Money.FromEuros(32), Price(TestClub.Utc(2027, 2, 19, 23, 30)));
    }
}
