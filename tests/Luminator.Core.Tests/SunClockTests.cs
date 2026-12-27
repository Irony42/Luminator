using Luminator.Core.Effects;

namespace Luminator.Core.Tests;

public class SunClockTests
{
    private static readonly TimeSpan Paris = TimeSpan.FromHours(1);

    [Theory] // Bourges, from the almanac
    [InlineData("2026-12-27T12:00+01:00", 8.7, 17.2)]
    [InlineData("2026-06-21T12:00+02:00", 5.9, 21.8)]
    [InlineData("2026-03-20T12:00+01:00", 6.9, 19.1)]
    public void Sunrise_and_sunset_are_right_to_ten_minutes(string date, double rise, double set)
    {
        var sun = SunClock.Sun(DateTimeOffset.Parse(date), Paris);
        Assert.InRange(sun.Rise, rise - 0.17, rise + 0.17);
        Assert.InRange(sun.Set, set - 0.17, set + 0.17);
    }

    [Theory]
    [InlineData("2026-12-27T12:58+01:00", 13, 13.6)] // noon of the sun
    [InlineData("2026-12-27T08:46+01:00", 6, 6.3)] // it has just risen
    [InlineData("2026-12-27T17:20+01:00", 20.5, 20.8)] // it has just set
    [InlineData("2026-12-27T23:59+01:00", 0, 1.5)]
    [InlineData("2026-12-27T00:01+01:00", 0, 1.5)]
    [InlineData("2026-06-21T21:30+02:00", 19.8, 20.5)]
    public void The_model_day_follows_the_season(string date, double from, double to) =>
        Assert.InRange(SunClock.Hour(DateTimeOffset.Parse(date), Paris), from, to);

    [Theory]
    [InlineData(-5)]
    [InlineData(0)]
    [InlineData(9)]
    public void Noon_is_day_in_every_time_zone(int zone)
    {
        var offset = TimeSpan.FromHours(zone);
        Assert.InRange(SunClock.Hour(new DateTimeOffset(2026, 12, 27, 12, 0, 0, offset), offset), 10, 14);
    }

    [Fact]
    public void The_model_day_never_jumps()
    {
        var now = DateTimeOffset.Parse("2026-10-10T00:00+02:00");
        double before = SunClock.Hour(now, Paris);
        for (int minute = 1; minute < 3 * 24 * 60; minute++)
        {
            double hour = SunClock.Hour(now.AddMinutes(minute), Paris), step = (hour - before + 24) % 24;
            Assert.InRange(step, 0, 0.1);
            Assert.InRange(hour, 0, 24);
            before = hour;
        }
    }
}
