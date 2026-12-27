using System.Numerics;
using System.Windows.Media;

namespace Luminator.App.Drawing;

/// <summary>Colours of the window, as vectors from 0 to 255.</summary>
internal static class LightColors
{
    private static readonly Vector3 White = new(255);
    private static readonly float[] Lifted = [.. Enumerable.Range(0, 1025).Select(i => 255 * MathF.Pow(i / 1024f, 0.72f))];

    /// <summary>LEDs look brighter than the same value on a screen.</summary>
    public static Vector3 Lift(Vector3 c)
    {
        c = Vector3.Clamp(c, Vector3.Zero, White) * (1024 / 255f);
        return new Vector3(Lifted[(int)c.X], Lifted[(int)c.Y], Lifted[(int)c.Z]);
    }

    public static float Strongest(Vector3 c) => MathF.Max(c.X, MathF.Max(c.Y, c.Z));

    /// <summary>The same hue, bright enough to read a text in it.</summary>
    public static Vector3 Vivid(Vector3 c) => Vector3.Lerp(c * (255 / MathF.Max(1, Strongest(c))), White, 0.3f);

    /// <summary>A readable colour for a text lit by <paramref name="c"/>. Falls back to the accent where the light is out.</summary>
    public static Vector3 Readable(Vector3 c, Vector3 accent) => Vector3.Lerp(accent, Vivid(c), MathF.Min(1, Strongest(c) / 110));

    public static Color ToColor(Vector3 c) => Color.FromRgb((byte)c.X, (byte)c.Y, (byte)c.Z);

    /// <summary>One opaque pixel, for the Bgr32 and Pbgra32 formats.</summary>
    public static uint ToPixel(Vector3 c) => 0xFF000000u | (uint)(byte)c.X << 16 | (uint)(byte)c.Y << 8 | (byte)c.Z;

    public static uint ToPixel(Vector3 c, float alpha)
    {
        c *= alpha;
        return (uint)(byte)(255 * alpha) << 24 | (uint)(byte)c.X << 16 | (uint)(byte)c.Y << 8 | (byte)c.Z;
    }

    /// <summary>Changes a brush only when the eye could see it: each change has a cost.</summary>
    public static void Set(SolidColorBrush brush, Vector3 c)
    {
        var old = brush.Color;
        if (MathF.Abs(old.R - c.X) + MathF.Abs(old.G - c.Y) + MathF.Abs(old.B - c.Z) >= 2.5f) brush.Color = ToColor(c);
    }
}
