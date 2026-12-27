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
