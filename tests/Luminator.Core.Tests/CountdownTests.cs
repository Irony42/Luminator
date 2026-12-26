using System.Diagnostics;
using System.Numerics;
using Luminator.Core.Effects;
using Luminator.Core.Engine;
using Luminator.Core.Keyboard;

namespace Luminator.Core.Tests;

public class CountdownTests
{
    private static readonly Vector3 Effect = new(10, 20, 30);

    private static Vector3[] Draw(double seconds, double light = 1)
    {
        var colors = Enumerable.Repeat(Effect, KeyLayout.Keys.Count).ToArray();
        var countdown = new Countdown(TimeSpan.FromSeconds(120), 1000);
        CountdownLight.Draw(countdown, 1000 + (long)(seconds * Stopwatch.Frequency), light, colors);
        return colors;
    }

    private static float Level(Vector3[] colors, int f) => colors[KeyLayout.Get("F" + f).Index].Length();

    [Theory]
    [InlineData(0, 12)]
    [InlineData(60, 6)]
    [InlineData(110, 1)]
    public void One_key_goes_out_for_each_twelfth_of_the_time(double seconds, int lit)
    {
        var colors = Draw(seconds);
        for (int f = 1; f <= 12; f++) Assert.Equal(f <= lit, Level(colors, f) > 100);
        Assert.Equal(Effect, colors[KeyLayout.Get("Escape").Index]);
        Assert.Equal(Effect, colors[KeyLayout.Get("KeyA").Index]);
    }

    [Fact]
    public void A_key_dims_before_it_goes_out()
    {
        Assert.InRange(Level(Draw(5), 12), 1, Level(Draw(0), 12) - 1);
        Assert.Equal(Level(Draw(30), 1) / 2, Level(Draw(30, light: 0.5), 1), 2);
    }

    [Fact]
    public void Keyboard_flashes_at_the_end_then_shows_the_effect_again()
    {
        Assert.All(Draw(120.1, light: 0.2), c => Assert.Equal(new Vector3(255), c));
        Assert.All(Draw(120.35), c => Assert.Equal(Vector3.Zero, c));
        Assert.All(Draw(120.6), c => Assert.Equal(new Vector3(255), c));
        Assert.All(Draw(120 + CountdownLight.AlarmSeconds + 1), c => Assert.Equal(Effect, c));
    }

    [Fact]
    public void Flashes_stay_under_three_per_second()
    {
        const int steps = 1000;
        for (double from = 120; from < 120 + CountdownLight.AlarmSeconds - 1; from += 0.13)
        {
            int flashes = 0;
            bool lit = true;
            for (int i = 0; i <= steps; i++)
            {
                bool now = Draw(from + i / (double)steps)[0].X > 200;
                if (now && !lit) flashes++;
                lit = now;
            }
            Assert.InRange(flashes, 1, 2);
        }
    }

    [Fact]
    public void A_timer_that_ended_during_sleep_flashes_at_wake_up()
    {
        long now = 5000 * Stopwatch.Frequency;
        var late = new Countdown(TimeSpan.FromMinutes(25), 0);
        Assert.True(late.Remaining(now) < TimeSpan.FromMinutes(-10));
        Assert.Equal(0, late.EndingAt(now).Remaining(now).TotalSeconds, 3);
    }

    [Fact]
    public void Composer_draws_the_timer_over_the_effect()
    {
        var composer = new FrameComposer(EffectCatalog.Get("ocean"), new()) { Countdown = Countdown.Start(TimeSpan.FromMinutes(5)) };
        composer.Step(1 / 60.0, new float[EffectCatalog.SpectrumSize]);
        var c = composer.Colors[KeyLayout.Get("F1").Index];
        Assert.Equal(new Vector3(0, 220, 80), c);
    }
}
