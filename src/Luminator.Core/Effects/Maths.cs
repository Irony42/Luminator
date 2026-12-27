using System.Numerics;
using Luminator.Core.Keyboard;

namespace Luminator.Core.Effects;

/// <summary>Same formulas as the top of <c>effects.js</c>. Colours are red, green, blue from 0 to 255.</summary>
internal static class Maths
{
    public static double Clamp(double v, double lo = 0, double hi = 1) => Math.Min(hi, Math.Max(lo, v));

    public static double Mix(double a, double b, double t) => a + (b - a) * t;

    public static double Smooth(double lo, double hi, double v)
    {
        double t = Clamp((v - lo) / (hi - lo));
        return t * t * (3 - 2 * t);
    }

    public static Vector3 Mix(Vector3 a, Vector3 b, double t) => a + (b - a) * (float)t;

    public static Vector3 Rgb(float r, float g, float b) => new(r, g, b);

    public static Vector3 Ramp((double At, Vector3 Color)[] stops, double v)
    {
        if (v <= stops[0].At) return stops[0].Color;
        for (int i = 1; i < stops.Length; i++)
            if (v <= stops[i].At)
                return Mix(stops[i - 1].Color, stops[i].Color, (v - stops[i - 1].At) / (stops[i].At - stops[i - 1].At));
        return stops[^1].Color;
    }

    /// <summary>Distance from a point to a key, along the whole length of the wide ones.</summary>
    public static double Near(Key k, double x, double y)
    {
        double dx = Math.Max(0, Math.Abs(x - k.X) - (k.Width - 1) / 2), dy = Math.Max(0, Math.Abs(y - k.Y) - (k.Height - 1) / 2);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Repeatable pseudo-random number in [0, 1).</summary>
    public static double Hash(long n)
    {
        unchecked
        {
            uint h = ((uint)n ^ 0x9e3779b9u) * 0x85ebca6bu;
            h = (h ^ (h >> 13)) * 0xc2b2ae35u;
            return (h ^ (h >> 16)) / 4294967296.0;
        }
    }

    /// <summary>Smooth 3D value noise in [0, 1].</summary>
    public static double Noise(double x, double y, double z)
    {
        double xi = Math.Floor(x), yi = Math.Floor(y), zi = Math.Floor(z);
        double u = Fade(x - xi), v = Fade(y - yi), w = Fade(z - zi);
        return Mix(Plane(0), Plane(1), w);

        double At(int a, int b, int c) => Hash(((long)xi + a) * 7919 + ((long)yi + b) * 104729 + ((long)zi + c) * 1299709);
        double Plane(int c) => Mix(Mix(At(0, 0, c), At(1, 0, c), u), Mix(At(0, 1, c), At(1, 1, c), u), v);
        static double Fade(double t) => t * t * (3 - 2 * t);
    }
}
