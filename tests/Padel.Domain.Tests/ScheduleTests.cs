namespace Padel.Domain.Tests;

public class ScheduleTests
{
    private static readonly TimeZoneInfo Madrid = TestClub.Madrid;

    [Fact]
    public void A_weekday_has_nine_slots_of_90_minutes()
    {
        var slots = TestClub.Schedule.SlotsFor(new DateOnly(2027, 2, 16)); // Tuesday, winter

        Assert.Equal(9, slots.Count);
        Assert.All(slots, s => Assert.Equal(TimeSpan.FromMinutes(90), s.End - s.Start));
        Assert.Equal(new TimeOnly(9, 0), TimeOnly.FromDateTime(ClubTime.ToLocal(Madrid, slots[0].Start).DateTime));
        Assert.Equal(new TimeOnly(22, 30), TimeOnly.FromDateTime(ClubTime.ToLocal(Madrid, slots[^1].End).DateTime));
    }

    [Fact]
    public void Slots_do_not_overlap_and_are_back_to_back()
    {
        var slots = TestClub.Schedule.SlotsFor(new DateOnly(2027, 2, 16));

        for (var i = 1; i < slots.Count; i++)
        {
            Assert.Equal(slots[i - 1].End, slots[i].Start);
            Assert.False(slots[i - 1].Overlaps(slots[i]));
        }
    }

    [Fact]
    public void A_saturday_has_eight_slots_and_a_closed_sunday_has_none()
    {
        Assert.Equal(8, TestClub.Schedule.SlotsFor(new DateOnly(2027, 2, 20)).Count);
        Assert.Empty(TestClub.Schedule.SlotsFor(new DateOnly(2027, 2, 21)));
    }

    [Fact]
    public void Local_opening_time_maps_to_a_different_utc_hour_in_winter_and_summer()
    {
        var winter = TestClub.Schedule.SlotsFor(new DateOnly(2027, 2, 16))[0].Start;
        var summer = TestClub.Schedule.SlotsFor(new DateOnly(2027, 6, 15))[0].Start;

        Assert.Equal(TestClub.Utc(2027, 2, 16, 8), winter);
        Assert.Equal(TestClub.Utc(2027, 6, 15, 7), summer);
    }

    [Fact]
    public void A_time_that_does_not_exist_moves_forward_on_the_spring_change()
    {
        // 2027-03-28: clocks go from 02:00 to 03:00, so 02:30 does not exist.
        var instant = ClubTime.ToUtc(Madrid, new DateOnly(2027, 3, 28), new TimeOnly(2, 30));

        Assert.Equal(TestClub.Utc(2027, 3, 28, 1, 30), instant);
        Assert.Equal(new TimeOnly(3, 30), TimeOnly.FromDateTime(ClubTime.ToLocal(Madrid, instant).DateTime));
    }

    [Fact]
    public void A_time_that_happens_twice_means_the_first_one_on_the_autumn_change()
    {
        // 2027-10-31: clocks go from 03:00 back to 02:00, so 02:30 happens twice.
        var instant = ClubTime.ToUtc(Madrid, new DateOnly(2027, 10, 31), new TimeOnly(2, 30));

        Assert.Equal(TestClub.Utc(2027, 10, 31, 0, 30), instant);
    }

    [Theory]
    [InlineData(2027, 3, 26, 4)] // normal Friday: 6 real hours
    [InlineData(2027, 3, 28, 3)] // spring change: 5 real hours
    [InlineData(2027, 10, 31, 4)] // autumn change: 7 real hours
    public void Slots_follow_real_elapsed_time_on_a_night_schedule(int year, int month, int day, int expected)
    {
        var night = new OpeningHours(new TimeOnly(0, 0), new TimeOnly(6, 0));
        var schedule = new ClubSchedule(
            Madrid,
            Enum.GetValues<DayOfWeek>().ToDictionary(d => d, _ => night));

        var slots = schedule.SlotsFor(new DateOnly(year, month, day));

        Assert.Equal(expected, slots.Count);
    }

    [Fact]
    public void A_daytime_schedule_is_unchanged_on_a_daylight_saving_day()
    {
        var everyDay = new OpeningHours(new TimeOnly(9, 0), new TimeOnly(21, 0));
        var schedule = new ClubSchedule(Madrid, Enum.GetValues<DayOfWeek>().ToDictionary(d => d, _ => everyDay));

        Assert.Equal(8, schedule.SlotsFor(new DateOnly(2027, 3, 28)).Count);
        Assert.Equal(8, schedule.SlotsFor(new DateOnly(2027, 10, 31)).Count);
    }

    [Fact]
    public void Invalid_hours_and_slots_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => new OpeningHours(new TimeOnly(10, 0), new TimeOnly(10, 0)));
        var t = TestClub.Utc(2027, 2, 16, 8);
        Assert.Throws<ArgumentException>(() => new Slot(t, t));
    }

    [Fact]
    public void Slots_that_touch_do_not_overlap_but_shared_time_does()
    {
        var a = TestClub.SlotAt(TestClub.Utc(2027, 2, 16, 8));
        var touching = TestClub.SlotAt(a.End);
        var shifted = TestClub.SlotAt(a.Start + TimeSpan.FromMinutes(30));

        Assert.False(a.Overlaps(touching));
        Assert.True(a.Overlaps(shifted));
    }
}
