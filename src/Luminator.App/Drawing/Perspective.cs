using System.Windows;
using System.Windows.Media;
using Luminator.Core.Keyboard;

namespace Luminator.App.Drawing;

/// <summary>The keyboard seen from the chair: turns a place on it, in key widths, into a place in the picture.</summary>
internal sealed class Perspective
{
    private const double Pitch = 57 * Math.PI / 180, Distance = 21, Middle = 3.1;
    private const double Side = 0.6, Front = 0.85, Depth = 0.45; // case around the keys

    private readonly double scale, left, top;

    public Perspective(double width, double sideMargin, double topMargin)
    {
        double half = Project(KeyLayout.Width + 0.7, 7, 0).X;
        scale = (width - sideMargin * 2) / (half * 2);
        left = width / 2;
        top = topMargin - Project(0, -0.7, 0).Y * scale;
        Height = At(0, KeyLayout.Height + 0.8, -Depth).Y;
    }

    /// <summary>Lowest point of the keyboard.</summary>
    public double Height { get; }

    /// <summary>Width of a key in the middle of the keyboard.</summary>
    public double Unit => scale / Distance;

    public Point At(double x, double y, double height)
    {
        var p = Project(x, y, height);
        return new Point(left + p.X * scale, top + p.Y * scale);
    }

    public Geometry Case(bool lower) => Outline(0.35, lower ? -Depth : 0,
        (-Side, -Side), (KeyLayout.Width + Side, -Side), (KeyLayout.Width + Side, KeyLayout.Height - 0.25 + Front), (-Side, KeyLayout.Height - 0.25 + Front));

    public Geometry Key(Key key, double inset, double height, double radius)
    {
        double x1 = key.Left + inset, x2 = key.Left + key.Width - inset, y1 = key.Top + inset, y2 = key.Top + key.Height - inset;
        if (!key.IsIsoEnter) return Outline(radius, height, (x1, y1), (x2, y1), (x2, y2), (x1, y2));
        // Two rows high, and a quarter of a key wider at the top.
        double wide = x1 - 0.25, high = y1 - 1, step = key.Top - inset;
        return Outline(radius, height, (wide, high), (x2, high), (x2, y2), (x1, y2), (x1, step), (wide, step));
    }

    /// <summary>Lays a drawing one unit wide flat on top of a key, around its middle.</summary>
    public Matrix On(double x, double y, double height)
    {
        Point o = At(x, y, height);
        Vector right = (At(x + 0.5, y, height) - o) * 2, down = (At(x, y + 0.5, height) - o) * 2;
        return new Matrix(right.X, right.Y, down.X, down.Y, o.X, o.Y);
    }

    private static Point Project(double x, double y, double height)
    {
        double z = Middle - y, depth = Distance + z * Math.Cos(Pitch) - height * Math.Sin(Pitch);
        return new Point((x - KeyLayout.Width / 2) / depth, -(height * Math.Cos(Pitch) + z * Math.Sin(Pitch)) / depth);
    }

    private StreamGeometry Outline(double radius, double height, params (double X, double Y)[] corners)
    {
        var points = corners.Select(c => At(c.X, c.Y, height)).ToArray();
        var shape = new StreamGeometry();
        using (var context = shape.Open())
        {
            for (int i = 0; i < points.Length; i++)
            {
                Point corner = points[i];
                Point before = Toward(corner, points[(i + points.Length - 1) % points.Length]), after = Toward(corner, points[(i + 1) % points.Length]);
                if (i == 0) context.BeginFigure(before, true, true);
                else context.LineTo(before, true, false);
                context.QuadraticBezierTo(corner, after, true, false);
            }
        }
        shape.Freeze();
        return shape;

        Point Toward(Point from, Point to)
        {
            var way = to - from;
            return from + way * Math.Min(0.5, radius * Unit / Math.Max(way.Length, 0.001));
        }
    }
}
