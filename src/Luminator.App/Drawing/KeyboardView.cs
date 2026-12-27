using System.Globalization;
using System.Numerics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Luminator.Core.Keyboard;

using Vector = System.Windows.Vector;

namespace Luminator.App.Drawing;

/// <summary>The live keyboard, seen from the chair. Draws the keys once per size, then only changes the colour of its brushes.</summary>
public sealed class KeyboardView : FrameworkElement
{
    private const double CapHeight = 0.44, Narrow = MainWindow.WideWindow;
    private const int FewSlices = 4, ManySlices = 12;

    private static readonly Typeface Letters = new(new FontFamily("Bahnschrift, Segoe UI Symbol, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Vector3 White = new(255), Wall = new(7, 7, 9), Top = new(21, 21, 25), Edge = new(40, 40, 46), Unlit = new(52, 52, 58);

    private sealed record Paint(SolidColorBrush Light, SolidColorBrush[] Sides, SolidColorBrush Top, SolidColorBrush Edge, SolidColorBrush Legend);

    private readonly Paint[] paints = [.. KeyLayout.Keys.Select(_ => new Paint(new(), [.. Enumerable.Range(0, ManySlices).Select(_ => new SolidColorBrush())], new(), new(), new()))];
    private readonly DrawingVisual body = new(), halo = new(), glow = new(), caps = new();
    private readonly DrawingVisual shadow = new() { Opacity = 0.85, Offset = new Vector(0, 16), CacheMode = new BitmapCache(0.5) };
    private readonly Visual[] layers;
    private int slices = FewSlices; // the sides of a key, from bottom to top; more of them when it is drawn large
    private LightMap? map;
    private Perspective? view;
    private (Size Size, double Widest, double Zoom) drawn;

    public KeyboardView()
    {
        layers = [shadow, body, halo, glow, caps];
        foreach (var layer in layers) AddVisualChild(layer);
        RenderOptions.SetBitmapScalingMode(halo, BitmapScalingMode.Linear);
        glow.Opacity = 0.9;
    }

    /// <summary>Widest keyboard, in a very large window.</summary>
    public double Widest { get; set; } = 1240;

    /// <summary>How much the whole page is enlarged: a blur is measured in real pixels.</summary>
    public double Zoom { get; set; } = 1;

    protected override int VisualChildrenCount => layers.Length;
    protected override Visual GetVisualChild(int index) => layers[index];

    /// <summary>Middle of each key, from the corner of this view.</summary>
    public Point PlaceOf(Key key) => view?.At(key.X, key.Y, 0) ?? default;

    /// <param name="colors">One colour per key, as the screen must show it.</param>
    public void SetColors(ReadOnlySpan<Vector3> colors)
    {
        for (int i = 0; i < paints.Length; i++)
        {
            var c = colors[i];
            var paint = paints[i];
            float power = LightColors.Strongest(c) / 255;
            LightColors.Set(paint.Light, c);
            for (int slice = 0; slice < slices; slice++) LightColors.Set(paint.Sides[slice], Vector3.Lerp(Wall, c, 0.42f - 0.36f * slice / slices));
            LightColors.Set(paint.Top, Vector3.Lerp(Top, c, 0.1f));
            LightColors.Set(paint.Edge, Vector3.Lerp(Edge, c, 0.3f));
            LightColors.Set(paint.Legend, Vector3.Lerp(Vector3.Lerp(Unlit, c, MathF.Min(1, power * 1.6f)), White, 0.3f * power));
        }
        map?.Update(colors, static c =>
        {
            float strongest = MathF.Min(255, LightColors.Strongest(c));
            return strongest < 1 ? 0 : LightColors.ToPixel(Vector3.Min(c * (255 / strongest), White), strongest / 255);
        });
    }

    protected override AutomationPeer? OnCreateAutomationPeer() =>
        AutomationProperties.GetName(this).Length > 0 ? new PicturePeer(this) : null;

    private sealed class PicturePeer(KeyboardView view) : FrameworkElementAutomationPeer(view)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;
    }

    protected override Size MeasureOverride(Size available)
    {
        double width = double.IsInfinity(available.Width) ? Widest : available.Width;
        return new Size(width, Look(width).Height + 18);
    }

    private Perspective Look(double width) =>
        width < Narrow ? new Perspective(width, 28, 20) : new Perspective(width, Math.Max(56, (width - Widest) / 2), 26);

    protected override Size ArrangeOverride(Size size)
    {
        if (view is null || (size, Widest, Zoom) != drawn) Draw(size);
        drawn = (size, Widest, Zoom);
        return size;
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        view = null;
        InvalidateArrange();
    }

    private void Draw(Size size)
    {
        view = Look(size.Width);
        slices = view.Unit * Zoom > 70 ? ManySlices : FewSlices;
        double unit = view.Unit, dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        using (var dc = shadow.RenderOpen()) dc.DrawGeometry(Brushes.Black, null, view.Case(lower: true));
        shadow.Effect = new BlurEffect { Radius = Math.Min(100, 60 * Zoom) };
        using (var dc = body.RenderOpen())
        {
            dc.DrawGeometry(Frozen(3, 3, 4), null, view.Case(lower: true));
            var edge = new Pen(Frozen(28, 28, 31), 1);
            edge.Freeze();
            dc.DrawGeometry(Frozen(12, 12, 15), edge, view.Case(lower: false));
        }

        var outlines = KeyLayout.Keys.Select(k => view.Key(k, 0, 0, 0.12)).ToArray();
        DrawHalo(new Size(size.Width, view.Height + unit), [.. outlines.Select(o => o.Bounds)], unit * 0.5);

        using (var dc = glow.RenderOpen())
        {
            foreach (var key in KeyLayout.Keys) dc.DrawGeometry(paints[key.Index].Light, null, outlines[key.Index]);
        }
        glow.Effect = new BlurEffect { Radius = Math.Min(100, unit * 0.34 * Zoom), RenderingBias = RenderingBias.Performance };

        using (var dc = caps.RenderOpen())
        {
            foreach (var key in KeyLayout.Keys) DrawCap(dc, key, dpi); // back rows first
        }
    }

    /// <summary>The wide glow around the keys: their outlines through a Gaussian blur.</summary>
    private void DrawHalo(Size size, Rect[] outlines, double blur)
    {
        map = new LightMap(size, 124, Math.Max(8, (int)(124 * size.Height / size.Width)), outlines.Length, (point, key) =>
            0.85 * Covered(point.X, outlines[key].Left, outlines[key].Right) * Covered(point.Y, outlines[key].Top, outlines[key].Bottom));
        using var dc = halo.RenderOpen();
        dc.DrawImage(map.Picture, new Rect(size));

        double Covered(double at, double from, double to) => Below((to - at) / blur) - Below((from - at) / blur);
        static double Below(double x) => 1 / (1 + Math.Exp(-1.702 * x)); // close to the normal distribution
    }

    private void DrawCap(DrawingContext dc, Key key, double dpi)
    {
        var paint = paints[key.Index];
        for (int slice = 0; slice < slices; slice++)
        {
            double up = slice / (double)slices;
            dc.DrawGeometry(paint.Sides[slice], null, view!.Key(key, 0.05 + up * 0.075, CapHeight * up, 0.12));
        }
        dc.DrawGeometry(paint.Top, new Pen(paint.Edge, 0.8), view!.Key(key, 0.13, CapHeight, 0.13));
        if (key.Legend.Length == 0) return;

        const double drawn = 100; // text has no size below one pixel: draw it large, then bring it down to the key
        var text = new FormattedText(key.Legend, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Letters, drawn * (key.Legend.Length > 1 ? 0.24 : 0.42), paint.Legend, dpi);
        var matrix = view.On(key.X, key.IsIsoEnter ? key.Top : key.Y, CapHeight);
        matrix.ScalePrepend(1 / drawn, 1 / drawn);
        dc.PushTransform(new MatrixTransform(matrix));
        dc.DrawText(text, new Point(-text.Width / 2, -text.Height / 2));
        dc.Pop();
    }

    private static SolidColorBrush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
