using System.Diagnostics;
using System.Numerics;
using Luminator.Core.Effects;
using Luminator.Core.Keyboard;

namespace Luminator.Core.Engine;

/// <summary>A timer that started at a given moment (<see cref="Stopwatch"/> ticks, which go on while the PC sleeps).</summary>
public sealed record Countdown(TimeSpan Duration, long StartedAt)
{
    public static readonly TimeSpan Longest = TimeSpan.FromHours(10);

    public static Countdown Start(TimeSpan duration) => new(duration, Stopwatch.GetTimestamp());

    /// <summary>Time left. Negative once the timer is over.</summary>
    public TimeSpan Remaining(long now) => Duration - Stopwatch.GetElapsedTime(StartedAt, now);

    /// <summary>The same timer, ending now: when it ended while the PC slept, the flashes come at wake-up.</summary>
    public Countdown EndingAt(long now) => this with { StartedAt = now - (long)(Duration.TotalSeconds * Stopwatch.Frequency) };
}

/// <summary>Draws a timer over any effect: F12 to F1 go out one by one, then the whole keyboard flashes.</summary>
public static class CountdownLight
{
    /// <summary>How long the keyboard flashes at the end.</summary>
    public const double AlarmSeconds = 10;

    /// <summary>Hard flashes, black to full light. Never 3 or more per second, nor red: risk of epileptic seizure.</summary>
    public const double FlashesPerSecond = 2;

    private static readonly Key[] Bar = [.. Enumerable.Range(1, 12).Select(i => KeyLayout.Get("F" + i))];
    private static readonly (double, Vector3)[] Shades =
        [(0.05, new(255, 25, 0)), (0.35, new(255, 130, 0)), (0.65, new(0, 220, 80))];

    /// <param name="light">Brightness, 0 to 1.</param>
    public static void Draw(Countdown countdown, long now, double light, Span<Vector3> colors)
    {
        double left = countdown.Remaining(now).TotalSeconds;
        if (left > 0)
        {
            double share = left / countdown.Duration.TotalSeconds;
            var shade = Maths.Ramp(Shades, share) * (float)light;
            for (int i = 0; i < Bar.Length; i++)
                colors[Bar[i].Index] = shade * (float)Maths.Clamp(share * Bar.Length - i);
        }
        else if (-left < AlarmSeconds)
        {
            // Full light whatever the brightness setting: this one must be noticed.
            bool on = -left * FlashesPerSecond % 1 < 0.5;
            colors.Fill(on ? new Vector3(255) : Vector3.Zero);
        }
    }
}
