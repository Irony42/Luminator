using System.Numerics;
using Luminator.Core.Keyboard;
using static Luminator.Core.Effects.Maths;

namespace Luminator.Core.Effects;

internal sealed class Fire : IEffect
{
    private static readonly (double, Vector3)[] Flames =
        [(0, Rgb(6, 0, 0)), (0.25, Rgb(90, 6, 0)), (0.5, Rgb(225, 38, 0)), (0.75, Rgb(255, 85, 0)), (1, Rgb(255, 140, 8))];

    public void Render(in FrameInput frame, Span<Vector3> colors)
    {
        double t = frame.Time;
        foreach (var k in KeyLayout.Keys)
        {
            double up = (KeyLayout.Height - k.Y) / KeyLayout.Height;
            double tongue = Noise(k.X * 0.55, k.Y * 0.6 + t * 2.1, t * 0.7);
            double flicker = Noise(k.X * 1.3 + 40, k.Y * 1.1 + t * 3.6, t * 1.4);
            double breath = 0.12 * Math.Sin(t * 0.8 + k.X * 0.3);
            colors[k.Index] = Ramp(Flames, Clamp(1.12 - up * 1.45 + (tongue - 0.45) * 1.25 + (flicker - 0.5) * 0.45 + breath * up));
        }
    }
}

internal sealed class Aurora : IEffect
{
    private static readonly (double, Vector3)[] Veil =
        [(0, Rgb(20, 255, 110)), (0.45, Rgb(0, 225, 165)), (0.75, Rgb(70, 90, 255)), (1, Rgb(175, 40, 235))];

    public void Render(in FrameInput frame, Span<Vector3> colors)
    {
        double t = frame.Time;
        foreach (var k in KeyLayout.Keys)
        {
            double up = (KeyLayout.Height - k.Y) / KeyLayout.Height;
            double drift = Noise(k.X * 0.16, 3, t * 0.12) * 7;
            double fold = 0.5 + 0.5 * Math.Sin(k.X * 0.62 + drift + t * 0.35 + up * 0.9);
            double ray = 0.65 + 0.35 * Noise(k.X * 1.5 + t * 0.5, k.Y * 0.2, t * 0.6);
            double light = Math.Pow(fold, 2.2) * ray * (0.55 + 0.45 * Noise(k.X * 0.2 + 9, 1, t * 0.2));
            double hue = Clamp(up * 0.75 + (Noise(k.X * 0.25, 8, t * 0.1) - 0.35) * 0.6);
            colors[k.Index] = Rgb(0, 5, 16) + Ramp(Veil, hue) * (float)(light * 1.25);
        }
    }
}

internal sealed class Rain : IEffect
{
    private sealed class Drop { public double X, Y, Speed, Tone; }

    private readonly List<Drop> drops = [];
    private double next, boltAt = 3, boltX = 6;
    private bool twice;
    private long seed = 1;

    public void Render(in FrameInput frame, Span<Vector3> colors)
    {
        double t = frame.Time;
        next -= frame.Delta;
        while (next <= 0)
        {
            drops.Add(new Drop { X = Hash(seed++) * KeyLayout.Width, Y = -0.5, Speed = 5.5 + Hash(seed++) * 4, Tone = Hash(seed++) });
            next += 0.07;
        }
        foreach (var d in drops) d.Y += d.Speed * frame.Delta;
        while (drops.Count > 0 && drops[0].Y > KeyLayout.Height + 6) drops.RemoveAt(0);

        // Like real ones: often close together, sometimes a long wait. About 5 s apart.
        if (t > boltAt + 1.2) { boltAt = t + 0.5 + Math.Min(9, -Math.Log(1 - Hash(seed++)) * 3); boltX = 3 + Hash(seed++) * 16; twice = Hash(seed++) < 1.0 / 12; }
        // A soft glow that fades out, now and then a second one right after: never a strobe.
        double bolt = Math.Max(Flash(t - boltAt), twice ? Flash(t - boltAt - 0.32) : 0);
        static double Flash(double age) => age > 0 ? Smooth(0, 0.09, age) * Math.Exp(-age * 4) : 0;

        foreach (var k in KeyLayout.Keys)
        {
            double light = 0, tone = 0;
            foreach (var d in drops)
            {
                if (Math.Abs(d.X - k.X) > k.Width / 2 + 0.15) continue;
                double behind = d.Y - k.Y;
                double v = behind < 0 ? Smooth(-0.7, 0, behind) : Math.Exp(-behind * 1.1);
                if (v > light) { light = v; tone = d.Tone; }
            }
            var drop = Mix(Rgb(15, 80, 255), Rgb(130, 215, 255), light * 0.8 + tone * 0.2);
            double flash = bolt * Math.Exp(-Math.Abs(k.X - boltX) * 0.16);
            colors[k.Index] = Rgb(0, 4, 16) + drop * (float)light + Rgb(190, 200, 255) * (float)flash;
        }
    }
}

internal sealed class Ocean : IEffect
{
    private static readonly (double, Vector3)[] Water =
        [(0, Rgb(0, 8, 45)), (0.45, Rgb(0, 55, 130)), (0.72, Rgb(0, 160, 175)), (0.9, Rgb(90, 235, 215)), (1, Rgb(225, 255, 250))];

    private sealed class Wave { public double X, Size, Speed, Slant, Phase; }

    private readonly List<Wave> waves = [];
    private long seed = 900;
    private double next;

    public Ocean()
    {
        for (double x = KeyLayout.Width; x > -6; x -= Gap() * 2.5) waves.Add(NewWave(x));
    }

    // Every wave has its own size, slant and speed. Big ones are wider and a little faster.
    private Wave NewWave(double x)
    {
        double size = 0.25 + 0.75 * Math.Pow(Hash(seed++), 1.3);
        return new Wave { X = x, Size = size, Speed = 1.9 + size * 0.8 + Hash(seed++) * 0.4, Slant = (Hash(seed++) - 0.5) * 0.7, Phase = Hash(seed++) * 6.3 };
    }

    private double Gap() => 1 + 4.2 * Math.Pow(Hash(seed++), 1.4); // seconds

    public void Render(in FrameInput frame, Span<Vector3> colors)
    {
        double t = frame.Time;
        next -= frame.Delta;
        if (next <= 0) { waves.Add(NewWave(-7)); next += Gap(); }
        foreach (var w in waves) w.X += w.Speed * frame.Delta;
        waves.RemoveAll(w => w.X > KeyLayout.Width + 12);

        foreach (var k in KeyLayout.Keys)
        {
            double calm = 1;
            foreach (var w in waves)
            {
                double ahead = k.X - w.X - k.Y * w.Slant - Math.Sin(k.Y * 0.75 + t * 0.4 + w.Phase) * 0.8;
                double part = ahead / (ahead > 0 ? 1.1 + w.Size * 0.7 : 1.8 + w.Size * 2.4); // steep front, long back
                calm *= 1 - w.Size * Math.Exp(-part * part);
            }
            double chop = 0.5 + 0.5 * Math.Sin(k.X * 1.15 - k.Y * 0.9 - t * 1.9);
            double foam = Noise(k.X * 0.9 - t * 0.8, k.Y * 0.9, t * 0.5);
            colors[k.Index] = Ramp(Water, Clamp((1 - calm) * 0.74 + chop * 0.12 + foam * 0.2));
        }
    }
}

internal sealed class Night : IEffect
{
    private sealed record Shot(double Start, double X, double Y, double Vx, double Vy);

    private Shot? shot;
    private long seed = 500;
    private double nextAt = 2.5;

    public void Render(in FrameInput frame, Span<Vector3> colors)
    {
        double t = frame.Time;
        if (shot is null && t > nextAt)
        {
            bool right = Hash(seed++) > 0.5;
            double x = right ? 1 + Hash(seed++) * 6 : 21 - Hash(seed++) * 6;
            shot = new Shot(t, x, Hash(seed++) * 1.5, (right ? 1 : -1) * 13, 3.6);
        }
        if (shot is not null && t - shot.Start > 1.8) { shot = null; nextAt = t + 3 + Hash(seed++) * 5; }

        foreach (var k in KeyLayout.Keys)
        {
            double own = Hash(k.Index * 31 + 7);
            double twinkle = own > 0.45 ? Math.Pow(0.5 + 0.5 * Math.Sin(t * (0.5 + own * 1.1) + own * 60), 5) : 0;
            var star = Mix(Rgb(255, 205, 140), Rgb(175, 205, 255), Hash(k.Index * 17 + 3));
            var c = Rgb(14, 10, 62) * (float)(0.55 + 0.45 * Noise(k.X * 0.25, k.Y * 0.3, t * 0.08)) + star * (float)(twinkle * 0.85);
            if (shot is not null)
            {
                double age = t - shot.Start, speed = Math.Sqrt(shot.Vx * shot.Vx + shot.Vy * shot.Vy);
                double ux = shot.Vx / speed, uy = shot.Vy / speed;
                double dx = k.X - (shot.X + shot.Vx * age), dy = k.Y - (shot.Y + shot.Vy * age);
                double along = dx * ux + dy * uy, across = Math.Abs(dx * uy - dy * ux);
                double tail = along > 0 ? Math.Exp(-along * 2.5) : Math.Exp(along * 0.42);
                c += Rgb(255, 250, 235) * (float)(tail * Smooth(0.95, 0.15, across));
            }
            colors[k.Index] = c;
        }
    }
}

internal sealed class Lava : IEffect
{
    private static readonly (double, Vector3)[] Wax =
        [(0, Rgb(5, 0, 26)), (0.35, Rgb(26, 0, 58)), (0.6, Rgb(225, 12, 45)), (0.82, Rgb(255, 65, 5)), (1, Rgb(255, 135, 15))];

    private readonly (double X, double Phase, double Speed, double Radius)[] blobs =
        [.. Enumerable.Range(0, 6).Select(i => (1.5 + i * 3.9, Hash(i + 80) * 6.3, 0.22 + Hash(i + 90) * 0.2, 1.4 + Hash(i + 70) * 0.9))];

    public void Render(in FrameInput frame, Span<Vector3> colors)
    {
        double t = frame.Time;
        foreach (var k in KeyLayout.Keys)
        {
            double field = 0;
            foreach (var b in blobs)
            {
                double dx = k.X - (b.X + Math.Sin(t * b.Speed * 0.8 + b.Phase * 2) * 2.1);
                double dy = k.Y - (KeyLayout.Height / 2 + Math.Sin(t * b.Speed * 1.7 + b.Phase) * 3.2);
                field += b.Radius * b.Radius / (dx * dx + dy * dy + 0.7);
            }
            colors[k.Index] = Ramp(Wax, Smooth(0.35, 2.1, field));
        }
    }
}

/// <summary>Random colours shot from the middle, each one to a dark key: first all around, then closer and closer.</summary>
internal sealed class Projections : IEffect
{
    private const double CenterX = KeyLayout.Width / 2, CenterY = 3.1;
    private const double Every = 0.17, Speed = 30, Hold = 1.2, Fade = 0.7, Pause = 0.4; // seconds, key widths per second
    private const double Rest = 1; // seconds between two colours crossing the same key: never more than 3 flashes a second, even at 200 %

    private static readonly Vector3 Dark = Rgb(3, 3, 7), White = Rgb(255, 255, 255);
    private static readonly int[] Ring = Rings();

    private struct Cell { public Vector3 Color; public bool Lit, Wanted; public double At, Crossed; public Bolt? Bolt; }

    private sealed class Bolt { public required Key Key; public Vector3 Color; public double Ux, Uy, Length, Gone; }

    private readonly Cell[] cells = new Cell[KeyLayout.Keys.Count];
    private readonly List<Bolt> bolts = [];
    private readonly List<Key> outer = [];
    private long seed = 4000;
    private double next, full, hue;

    public void Render(in FrameInput frame, Span<Vector3> colors)
    {
        double t = frame.Time;
        if (Array.TrueForAll(cells, c => c.Lit))
        {
            full += frame.Delta;
            if (full > Hold + Fade + Pause) { Array.Clear(cells); full = 0; next = 0; }
        }
        else
        {
            next -= frame.Delta;
            while (next <= 0) { Shoot(); next += Every; }
        }
        foreach (var b in bolts)
        {
            b.Gone += Speed * frame.Delta;
            if (b.Gone < b.Length) continue;
            ref var reached = ref cells[b.Key.Index];
            (reached.Color, reached.Lit, reached.At) = (b.Color, true, t);
        }
        bolts.RemoveAll(b => b.Gone >= b.Length);

        double lit = 1 - Clamp((full - Hold) / Fade);
        foreach (var k in KeyLayout.Keys)
        {
            ref var cell = ref cells[k.Index];
            var c = cell.Lit ? Mix(Dark, cell.Color, lit) : Dark;
            if (cell.Lit) c = Mix(c, White, 0.75 * Clamp(1 - (t - cell.At) / 0.3)); // arrival
            foreach (var b in bolts)
            {
                double x = k.X - CenterX, y = k.Y - CenterY, along = x * b.Ux + y * b.Uy, behind = b.Gone - along;
                double across = Math.Max(0, Math.Abs(x * b.Uy - y * b.Ux) - (k.Width - 1) / 2 * Math.Abs(b.Uy));
                if (along < -0.6 || across > 0.75 || behind < -0.5) continue;
                if (cell.Bolt != b)
                {
                    if (cell.Bolt != null && t - cell.Crossed < Rest) continue;
                    (cell.Bolt, cell.Crossed) = (b, t);
                }
                c = Mix(c, b.Color, (behind < 0 ? 1 : Math.Exp(-behind * 0.55)) * (1 - across * 0.6));
            }
            colors[k.Index] = c;
        }
    }

    private void Shoot()
    {
        outer.Clear();
        foreach (var k in KeyLayout.Keys)
        {
            if (cells[k.Index].Lit || cells[k.Index].Wanted) continue;
            if (outer.Count > 0 && Ring[k.Index] < Ring[outer[0].Index]) outer.Clear();
            if (outer.Count == 0 || Ring[k.Index] == Ring[outer[0].Index]) outer.Add(k);
        }
        if (outer.Count == 0) return;
        var key = outer[(int)(Hash(seed++) * outer.Count)];
        double dx = key.X - CenterX, dy = key.Y - CenterY, length = Math.Max(0.01, Math.Sqrt(dx * dx + dy * dy));
        cells[key.Index].Wanted = true;
        bolts.Add(new Bolt { Key = key, Color = Vivid(), Ux = dx / length, Uy = dy / length, Length = length });
    }

    private Vector3 Vivid()
    {
        hue = (hue + 70 + Hash(seed++) * 220) % 360; // never close to the previous one
        return Rgb(Channel(5), Channel(3), Channel(1));

        float Channel(int n)
        {
            double k = (n + hue / 60) % 6;
            return (float)(255 * (1 - Clamp(Math.Min(k, 4 - k))));
        }
    }

    /// <summary>How far each key is from the border, counted in keys: 0 all around the keyboard.</summary>
    private static int[] Rings()
    {
        var rings = new int[KeyLayout.Keys.Count];
        for (int row = 0; row < KeyLayout.Rows; row++)
        {
            // the tall keys of the row above count too: numpad + stands between 6 and the border
            var line = KeyLayout.Keys.Where(k => k.Row == row || (k.Row == row - 1 && k.Height > 1)).OrderBy(k => k.X).ToList();
            for (int i = 0; i < line.Count; i++)
                if (line[i].Row == row) rings[line[i].Index] = Math.Min(Math.Min(row, KeyLayout.Rows - 1 - row), Math.Min(i, line.Count - 1 - i));
        }
        return rings;
    }
}

/// <summary>Flakes pile up on the bottom rows, then everything melts.</summary>
internal sealed class Snow : IEffect
{
    private const int Columns = 24;
    private const double Pace = 0.6, Fade = 0.3;

    private static readonly Vector3 Sky = Rgb(0, 3, 20), Falling = Rgb(130, 205, 255), Pile = Rgb(50, 135, 255);

    private sealed class Flake { public double X, Y, Speed, Sway, Landed = -1; }

    private readonly double[] depth = new double[Columns];
    private readonly List<Flake> flakes = [];
    private long seed = 11;
    private double next;
    private bool melting;

    public void Render(in FrameInput frame, Span<Vector3> colors)
    {
        double delta = frame.Delta * Pace;
        int steps = Math.Max(1, (int)Math.Ceiling(delta / 0.05));
        for (int i = 0; i < steps; i++) Step(delta / steps);

        foreach (var k in KeyLayout.Keys)
        {
            double cover = Clamp(depth[Math.Min(Columns - 1, (int)k.X)] - (KeyLayout.Height - k.Y - 0.5));
            double light = 0;
            foreach (var f in flakes) light = Math.Max(light, Clamp(1.15 - Near(k, f.X + Math.Sin(f.Sway) * 0.35, f.Y)) * (f.Landed >= 0 ? Clamp(1 - f.Landed / Fade) : 1));
            double sparkle = 0.75 + 0.25 * Noise(k.X, k.Y, frame.Time * Pace * 0.6);
            colors[k.Index] = Mix(Mix(Sky, Falling, light * (1 - cover)), Pile, cover * sparkle);
        }
    }

    private void Step(double delta)
    {
        next -= delta;
        if (next <= 0 && !melting)
        {
            flakes.Add(new Flake { X = Hash(seed++) * KeyLayout.Width, Y = -0.6, Speed = 1.7 + Hash(seed++) * 1.1, Sway = Hash(seed++) * 6 });
            next = 0.15;
        }
        for (int n = flakes.Count - 1; n >= 0; n--)
        {
            var f = flakes[n];
            if (f.Landed >= 0)
            {
                f.Landed += delta;
                if (f.Landed > Fade) flakes.RemoveAt(n);
                continue;
            }
            f.Y += f.Speed * delta;
            f.Sway += delta * 1.6;
            int i = Math.Min(Columns - 1, (int)f.X);
            if (f.Y <= KeyLayout.Height - depth[i]) continue;
            f.Landed = 0;
            if (melting) continue;
            if (i > 0) depth[i - 1] += 0.12;
            depth[i] += 0.24;
            if (i < Columns - 1) depth[i + 1] += 0.12;
        }
        for (int i = 1; i < Columns; i++) // the piles level out
        {
            double slide = (depth[i] - depth[i - 1]) * delta * 0.4;
            depth[i] -= slide;
            depth[i - 1] += slide;
        }
        double mean = 0;
        foreach (double d in depth) mean += d / Columns;
        if (mean > 3.3) melting = true;
        if (!melting) return;
        for (int i = 0; i < Columns; i++) depth[i] = Math.Max(0, depth[i] - delta * (0.5 + 0.3 * Hash(i)));
        if (mean < 0.02) melting = false;
    }
}

/// <summary>The sky of the hour: the sun by day, the moon and the stars by night.</summary>
internal sealed class SunCourse : IEffect
{
    private static readonly (double, Vector3)[] Top =
        [(0, Rgb(1, 2, 24)), (5, Rgb(4, 3, 40)), (6.5, Rgb(60, 15, 130)), (8.5, Rgb(0, 70, 220)), (13, Rgb(0, 85, 255)),
         (18, Rgb(0, 60, 210)), (20, Rgb(90, 0, 120)), (21.5, Rgb(20, 2, 70)), (23, Rgb(1, 2, 24)), (24, Rgb(1, 2, 24))];
    private static readonly (double, Vector3)[] Bottom =
        [(0, Rgb(2, 6, 44)), (5, Rgb(30, 6, 70)), (6.5, Rgb(255, 60, 50)), (8.5, Rgb(40, 140, 255)), (13, Rgb(0, 150, 255)),
         (18, Rgb(60, 110, 230)), (20, Rgb(255, 50, 0)), (21.5, Rgb(110, 5, 50)), (23, Rgb(2, 6, 44)), (24, Rgb(2, 6, 44))];
    private static readonly Vector3 LowSun = Rgb(255, 75, 0), HighSun = Rgb(255, 190, 0), Moon = Rgb(110, 170, 255), Star = Rgb(90, 120, 255);

    public void Render(in FrameInput frame, Span<Vector3> colors)
    {
        double t = frame.Time, hour = frame.Hour;
        double day = (hour - SunClock.Rise) / (SunClock.Set - SunClock.Rise), night = (hour - SunClock.Set + 24) % 24 / (24 - SunClock.Set + SunClock.Rise);
        bool sun = day is >= 0 and <= 1;
        double dark = hour is > 5 and < 22 ? 1 - Clamp(Math.Min(hour - 5, 22 - hour)) : 1;
        double height = Math.Sin((sun ? day : Clamp(night)) * Math.PI);
        double x = (sun ? day : night) * KeyLayout.Width, y = sun ? 6 - height * 4.9 : 5.6 - height * 4.4, size = sun ? 1.5 : 0.9;
        double edge = sun ? Smooth(0, 0.05, day) * (1 - Smooth(0.95, 1, day)) : Smooth(0, 0.08, night) * (1 - Smooth(0.92, 1, night));
        Vector3 top = Ramp(Top, hour), bottom = Ramp(Bottom, hour), orb = sun ? Mix(LowSun, HighSun, Smooth(0, 0.6, height)) : Moon;

        foreach (var k in KeyLayout.Keys)
        {
            var c = Mix(top, bottom, Smooth(0.1, 1, k.Y / KeyLayout.Height));
            double star = Hash(k.Index * 31 + 7);
            if (star > 0.8) c += Star * (float)(dark * (0.45 + 0.45 * Math.Sin(t * (0.7 + star) + star * 40)));
            double d = Near(k, x, y), halo = sun ? 0.3 * Math.Exp(-d / 3) * edge : 0;
            colors[k.Index] = Mix(c, orb, Clamp(Math.Exp(-(d / size) * (d / size)) * edge + halo));
        }
    }
}

/// <summary>Drops of colour that spread and mix in dark water.</summary>
internal sealed class Inks : IEffect
{
    private const double Life = 13;

    private static readonly Vector3 Water = Rgb(0, 2, 14);
    private static readonly Vector3[] Palette = [Rgb(0, 170, 255), Rgb(255, 0, 120), Rgb(255, 150, 0), Rgb(120, 20, 255), Rgb(0, 230, 90)];

    private readonly record struct Drop(double X, double Y, Vector3 Color, double Born, double Amount);

    private readonly List<Drop> drops = [];
    private long seed = 700;
    private double next, clock;
    private int last;

    public void Render(in FrameInput frame, Span<Vector3> colors)
    {
        double t = frame.Time;
        int steps = Math.Max(1, (int)Math.Ceiling(frame.Delta / 0.05));
        for (int i = 0; i < steps; i++) Step(frame.Delta / steps);

        foreach (var k in KeyLayout.Keys)
        {
            double x = k.X + (Noise(k.X * 0.35, k.Y * 0.5, t * 0.16) - 0.5) * 3.2, y = k.Y + (Noise(k.X * 0.35 + 30, k.Y * 0.5, t * 0.16) - 0.5) * 2.4;
            double sum = 0;
            var c = Vector3.Zero;
            foreach (var d in drops)
            {
                double age = clock - d.Born, spread = 0.5 + age * 0.85, dx = x - d.X, dy = y - d.Y;
                double ink = Smooth(0, 0.35, age) * d.Amount * Math.Min(1.3, 2.6 / (1 + spread))
                    * Math.Exp(-(dx * dx + dy * dy) / (1.6 * spread)) * (1 - Smooth(9, Life, age));
                sum += ink;
                c += d.Color * (float)ink;
            }
            if (sum > 1e-6) c /= (float)sum;
            var grey = new Vector3(Math.Min(c.X, Math.Min(c.Y, c.Z)) * 0.8f); // two inks mixed stay bright, not muddy
            colors[k.Index] = Mix(Water, c - grey, Clamp(sum * 1.25));
        }
    }

    private void Step(double delta)
    {
        clock += delta;
        next -= delta;
        while (drops.Count > 0 && clock - drops[0].Born > Life) drops.RemoveAt(0);
        if (next > 0) return;
        last = (last + 1 + (int)(Hash(seed++) * (Palette.Length - 1))) % Palette.Length;
        drops.Add(new Drop(1 + Hash(seed++) * (KeyLayout.Width - 2), 0.8 + Hash(seed++) * (KeyLayout.Height - 1.6), Palette[last], clock, 0.8 + Hash(seed++) * 0.7));
        next = 1 + Hash(seed++) * 1.1;
    }
}
