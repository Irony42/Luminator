namespace Luminator.Core.Effects;

/// <summary>Turns the time into the hour of a model day where the sun rises at 6 and sets at 20.5, in every season.</summary>
public static class SunClock
{
    public const double Rise = 6, Set = 20.5;

    // The middle of France, in its own time zone. Another zone gets the same sun on its own clock.
    private const double Latitude = 47, Longitude = 2.5, Zone = 1;

    /// <param name="standard">Offset of the time zone without daylight saving.</param>
    public static double Hour(DateTimeOffset now, TimeSpan standard)
    {
        var (rise, set) = Sun(now, standard);
        double hour = now.TimeOfDay.TotalHours, day = set - rise;
        double since = ((hour - rise) % 24 + 24) % 24;
        return since < day
            ? Rise + (Set - Rise) * since / day
            : (Set + (24 - Set + Rise) * (since - day) / (24 - day)) % 24;
    }

    /// <summary>Sunrise and sunset in local hours, right to a few minutes.</summary>
    public static (double Rise, double Set) Sun(DateTimeOffset now, TimeSpan standard)
    {
        double turn = 2 * Math.PI / 365, b = turn * (now.DayOfYear - 81), latitude = Latitude * Math.PI / 180;
        double tilt = -23.44 * Math.PI / 180 * Math.Cos(turn * (now.DayOfYear + 10));
        double late = (9.87 * Math.Sin(2 * b) - 7.53 * Math.Cos(b) - 1.5 * Math.Sin(b)) / 60;
        double noon = 12 - Longitude / 15 - late + Zone + (now.Offset - standard).TotalHours;
        double horizon = Math.Sin(-0.833 * Math.PI / 180);
        double half = Math.Acos((horizon - Math.Sin(latitude) * Math.Sin(tilt)) / (Math.Cos(latitude) * Math.Cos(tilt))) * 12 / Math.PI;
        return (noon - half, noon + half);
    }
}
