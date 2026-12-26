using System.Numerics;
using Luminator.Core.Keyboard;
using static Luminator.Core.Effects.Maths;

namespace Luminator.Core.Effects;

/// <summary>Rings leaving each pressed key, drawn on top of another effect.</summary>
public static class Ripple
{
    public const double Duration = 1.7;

    public static Vector3 Light(Key key, IReadOnlyList<KeyPress> presses)
    {
        var light = Vector3.Zero;
        for (int i = 0; i < presses.Count; i++)
        {
            var p = presses[i];
            if (p.Age > Duration) continue;
            double dx = key.X - p.Key.X, dy = key.Y - p.Key.Y;
            double gap = Math.Sqrt(dx * dx + dy * dy) - p.Age * 11;
            double ring = Math.Exp(-gap * gap * 0.75) * Math.Pow(1 - p.Age / Duration, 1.4);
            light += Mix(Rgb(190, 240, 255), Rgb(0, 120, 255), Clamp(p.Age * 2.6)) * (float)ring;
        }
        return light;
    }
}

internal sealed class HeatMap : IEffect
{
    private static readonly (double, Vector3)[] Heat =
        [(0, Rgb(0, 10, 40)), (0.25, Rgb(0, 90, 190)), (0.5, Rgb(0, 210, 120)), (0.75, Rgb(255, 170, 0)), (1, Rgb(255, 30, 0))];

    private readonly float[] heat = new float[KeyLayout.Keys.Count];
    private long lastSeen = -1;

    public void Render(in FrameInput frame, Span<Vector3> colors)
    {
        foreach (var p in frame.Presses)
        {
            if (p.Id <= lastSeen) continue;
            lastSeen = p.Id;
            foreach (var k in KeyLayout.Keys)
            {
                double dx = k.X - p.Key.X, dy = k.Y - p.Key.Y;
                heat[k.Index] += (float)(0.42 * Math.Exp(-(dx * dx + dy * dy) * 0.9));
            }
        }
        double cool = Math.Exp(-frame.Delta * 0.16);
        foreach (var k in KeyLayout.Keys)
        {
            heat[k.Index] = (float)(Math.Min(1.15, heat[k.Index]) * cool);
            colors[k.Index] = Ramp(Heat, heat[k.Index]);
        }
    }
}

public sealed class Equalizer : IEffect
{
    private static readonly (double, Vector3)[] Bars =
        [(0, Rgb(0, 200, 255)), (0.4, Rgb(60, 90, 255)), (0.7, Rgb(200, 30, 255)), (1, Rgb(255, 40, 110))];

    private readonly float[] level = new float[EffectCatalog.SpectrumSize];

    public void Render(in FrameInput frame, Span<Vector3> colors)
    {
        for (int i = 0; i < level.Length; i++) level[i] = (float)Math.Max(frame.Spectrum[i], level[i] - frame.Delta * 1.9);
        foreach (var k in KeyLayout.Keys)
        {
            double up = (5 - k.Row + 0.5) / 6;
            double v = level[Math.Min(level.Length - 1, (int)Math.Floor(k.X + 0.5))];
            colors[k.Index] = Rgb(3, 0, 12) + Ramp(Bars, up) * (float)Smooth(up - 0.12, up + 0.06, v);
        }
    }

    /// <summary>A 118 bpm beat, for the thumbnails and the tests.</summary>
    public static void Simulate(double t, float[] spectrum)
    {
        double beat = t * 118 / 60;
        for (int i = 0; i < spectrum.Length; i++)
        {
            double band = i / (double)(EffectCatalog.SpectrumSize - 1);
            double kick = Math.Exp(-(beat % 1) * 5) * Math.Exp(-band * 5);
            double snare = Math.Floor(beat) % 2 != 0 ? Math.Exp(-(beat % 1) * 6) * Math.Exp(-(band - 0.45) * (band - 0.45) * 16) : 0;
            double hat = Math.Exp(-(beat * 2 % 1) * 7) * Smooth(0.6, 1, band) * 0.55;
            double melody = Noise(band * 7, Math.Floor(beat * 2) * 1.7, t * 1.5) * 0.75 * (1 - band * 0.35);
            spectrum[i] = (float)Clamp(kick + snare * 0.8 + hat + melody * 0.75);
        }
    }
}
