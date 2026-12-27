using System.Diagnostics;
using System.Numerics;
using Luminator.Core.Effects;
using Luminator.Core.Keyboard;

namespace Luminator.Core.Engine;

/// <param name="Speed">1 is the normal speed.</param>
/// <param name="Light">Brightness, 0 to 1.</param>
/// <param name="Ripple">Adds a ring of light at each key press.</param>
public sealed record EffectSettings(double Speed = 1, double Light = 1, bool Ripple = false)
{
    public EffectSettings Clamped() => this with { Speed = Clamp(Speed, 0.25, 2), Light = Clamp(Light, 0.2, 1) };

    private static double Clamp(double v, double lo, double hi) => double.IsFinite(v) ? Math.Clamp(v, lo, hi) : 1;
}

/// <summary>Runs one effect with its settings and fades from one effect to the next. One thread at a time.</summary>
public sealed class FrameComposer
{
    private const double FadeSeconds = 0.4;

    private readonly List<KeyPress> presses = [];
    private readonly Vector3[] raw = new Vector3[KeyLayout.Keys.Count];
    private readonly Vector3[] output = new Vector3[KeyLayout.Keys.Count];
    private readonly Vector3[] fadeFrom = new Vector3[KeyLayout.Keys.Count];
    private IEffect effect;
    private double time, fade = FadeSeconds;
    private long nextPress;

    public FrameComposer(EffectInfo info, EffectSettings settings)
    {
        Info = info;
        Settings = settings;
        effect = info.Create();
    }

    public EffectInfo Info { get; private set; }
    public EffectSettings Settings { get; set; }
    public Countdown? Countdown { get; set; }

    /// <summary>A whole day in one minute, for the thumbnails; the keyboard follows the clock.</summary>
    public bool FastDay { get; init; }

    /// <summary>Last colours, one per key, 0 to 255.</summary>
    public ReadOnlySpan<Vector3> Colors => output;

    public void Switch(EffectInfo info, EffectSettings settings)
    {
        Settings = settings;
        if (info.Id == Info.Id) return;
        Info = info;
        effect = info.Create();
        time = 0;
        output.CopyTo(fadeFrom, 0);
        fade = 0;
    }

    public void Press(Key key) => presses.Add(new KeyPress(nextPress++, key));

    public void Step(double delta, float[] spectrum)
    {
        foreach (var p in presses) p.Age += delta;
        while (presses.Count > 0 && presses[0].Age > 2) presses.RemoveAt(0);

        double scaled = Info.UsesClock ? delta : delta * Settings.Speed;
        time += scaled;
        double hour = FastDay ? (6 + time / 60 * 24) % 24 : SunClock.Hour(DateTimeOffset.Now, TimeZoneInfo.Local.BaseUtcOffset);
        effect.Render(new FrameInput(time, scaled, presses, spectrum, hour), raw);

        fade += delta;
        float blend = (float)Math.Min(1, fade / FadeSeconds);
        foreach (var key in KeyLayout.Keys)
        {
            var c = raw[key.Index];
            if (Settings.Ripple) c += Ripple.Light(key, presses);
            c = Vector3.Clamp(c * (float)Settings.Light, Vector3.Zero, new Vector3(255));
            output[key.Index] = blend < 1 ? Vector3.Lerp(fadeFrom[key.Index], c, blend) : c;
        }
        if (Countdown is not null) CountdownLight.Draw(Countdown, Stopwatch.GetTimestamp(), Settings.Light, output);
    }
}

/// <summary>Turns one colour per key into the 6 x 22 grid of the keyboard.</summary>
public static class KeyGrid
{
    // A cell without a key copies the nearest key of its row, in case a wide key is lit from another cell.
    private static readonly int[] Source =
        [.. from row in Enumerable.Range(0, KeyLayout.Rows)
            from column in Enumerable.Range(0, KeyLayout.Columns)
            select KeyLayout.Keys.Where(k => k.Row == row).MinBy(k => Math.Abs(k.Column - column))!.Index];

    public static void Pack(ReadOnlySpan<Vector3> colors, byte[] rgb)
    {
        for (int cell = 0; cell < Source.Length; cell++)
        {
            var c = colors[Source[cell]];
            rgb[cell * 3] = Channel(c.X);
            rgb[cell * 3 + 1] = Channel(c.Y);
            rgb[cell * 3 + 2] = Channel(c.Z);
        }
        static byte Channel(float v) => (byte)Math.Clamp((int)MathF.Round(v), 0, 255);
    }
}
