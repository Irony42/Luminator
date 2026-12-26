using System.Globalization;
using System.Numerics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using Luminator.Core.Keyboard;

namespace Luminator.App;

public enum KeyboardLook
{
    /// <summary>Flat coloured keys, for the thumbnails.</summary>
    Thumbnail,
    /// <summary>Light only, to put behind <see cref="Caps"/> with a blur.</summary>
    Glow,
    /// <summary>Dark caps with lit legends.</summary>
    Caps,
}

/// <summary>Draws the keyboard once, then only changes the colour of its brushes.</summary>
public sealed class KeyboardView : FrameworkElement
{
    private const double Border = 0.45; // chassis around the keys, in key widths

    private static readonly Brush Chassis = Frozen(10, 10, 11), CapDark = Frozen(22, 22, 24), Unlit = Frozen(24, 24, 26);
    private static readonly Typeface LetterFace = new(new FontFamily("Bahnschrift, Segoe UI Symbol, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface WordFace = new(new FontFamily("Bahnschrift, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    private readonly SolidColorBrush[] light = [.. KeyLayout.Keys.Select(_ => new SolidColorBrush(Colors.Black))];
    private readonly SolidColorBrush[] tint = [.. KeyLayout.Keys.Select(_ => new SolidColorBrush(Colors.Black) { Opacity = 0.2 })];

    public KeyboardLook Look { get; set; }

    /// <param name="colors">One colour per key, 0 to 255.</param>
    /// <param name="strength">Dims the picture without touching the effect.</param>
    public void SetColors(ReadOnlySpan<Vector3> colors, double strength = 1)
    {
        for (int i = 0; i < light.Length; i++)
        {
            var c = Color.FromRgb(Lift(colors[i].X * strength), Lift(colors[i].Y * strength), Lift(colors[i].Z * strength));
            if (light[i].Color == c) continue;
            light[i].Color = c;
            if (Look == KeyboardLook.Caps) tint[i].Color = c;
        }
        // LEDs look brighter than the same value on a screen.
        static byte Lift(double v) => (byte)Math.Round(255 * Math.Pow(Math.Clamp(v, 0, 255) / 255, 0.72));
    }

    protected override AutomationPeer? OnCreateAutomationPeer() =>
        AutomationProperties.GetName(this).Length > 0 ? new PicturePeer(this) : null;

    private sealed class PicturePeer(KeyboardView view) : FrameworkElementAutomationPeer(view)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;
    }

    protected override Size MeasureOverride(Size available)
    {
        const double ratio = (KeyLayout.Height + Border * 2) / (KeyLayout.Width + Border * 2);
        double width = double.IsInfinity(available.Width) ? 400 : available.Width;
        if (!double.IsInfinity(available.Height)) width = Math.Min(width, available.Height / ratio);
        return new Size(width, width * ratio);
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double unit = ActualWidth / (KeyLayout.Width + Border * 2);
        if (unit <= 0) return;
        if (Look != KeyboardLook.Caps) dc.DrawRoundedRectangle(Chassis, null, new Rect(RenderSize), unit * 0.4, unit * 0.4);

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        foreach (var key in KeyLayout.Keys)
        {
            var shape = Shape(key, unit, Look switch { KeyboardLook.Glow => 0.02, KeyboardLook.Caps => 0.085, _ => 0.07 });
            switch (Look)
            {
                case KeyboardLook.Thumbnail:
                    dc.DrawGeometry(Unlit, null, shape);
                    dc.DrawGeometry(light[key.Index], null, shape);
                    break;
                case KeyboardLook.Glow:
                    dc.DrawGeometry(light[key.Index], null, shape);
                    break;
                default:
                    dc.DrawGeometry(light[key.Index], null, Shape(key, unit, 0.05));
                    dc.DrawGeometry(CapDark, null, shape);
                    dc.DrawGeometry(tint[key.Index], null, shape);
                    DrawLegend(dc, key, unit, dpi);
                    break;
            }
        }
    }

    private void DrawLegend(DrawingContext dc, Key key, double unit, double dpi)
    {
        if (unit < 20 || key.Legend.Length == 0) return;
        bool word = key.Legend.Length > 1;
        var text = new FormattedText(key.Legend, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            word ? WordFace : LetterFace, unit * (word ? 0.25 : 0.42), light[key.Index], dpi);
        double middle = key.IsIsoEnter ? key.Top + 0.5 : key.Y;
        dc.DrawText(text, new Point((key.X + Border) * unit - text.Width / 2, (middle + Border) * unit - text.Height / 2));
    }

    private static Geometry Shape(Key key, double unit, double inset)
    {
        double x1 = (key.Left + Border + inset) * unit, x2 = (key.Left + key.Width + Border - inset) * unit;
        double y1 = (key.Top + Border + inset) * unit, y2 = (key.Top + key.Height + Border - inset) * unit, r = unit * 0.12;
        Geometry shape = new RectangleGeometry(new Rect(x1, y1, x2 - x1, y2 - y1), r, r);
        if (key.IsIsoEnter)
        {
            // Two rows high, and a quarter of a key wider at the top.
            double top = (key.Top - 1 + Border + inset) * unit, step = (key.Top + Border - inset) * unit;
            var tall = new RectangleGeometry(new Rect(x1, top, x2 - x1, y2 - top), r, r);
            var wide = new RectangleGeometry(new Rect(x1 - unit * 0.25, top, x2 - x1 + unit * 0.25, step - top), r, r);
            shape = new CombinedGeometry(GeometryCombineMode.Union, tall, wide);
        }
        shape.Freeze();
        return shape;
    }

    private static SolidColorBrush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
