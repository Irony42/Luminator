using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Luminator.Core.Keyboard;

namespace Luminator.App.Drawing;

/// <summary>The dark room behind the whole window, lit by the keyboard.</summary>
public sealed class RoomView : FrameworkElement
{
    private const int Columns = 72;

    private static readonly Brush Grain = MakeGrain();
    private static readonly Vector3 Night = new(5, 5, 8);

    private readonly Vector3[] light = new Vector3[KeyLayout.Keys.Count];
    private LightMap? map;

    public RoomView()
    {
        IsHitTestVisible = false;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.Linear);
    }

    /// <summary>To call when the window or the keyboard changed size.</summary>
    /// <param name="keys">Middle of each key, from the corner of the room.</param>
    public void Place(Size size, IReadOnlyList<Point> keys)
    {
        (Width, Height) = (size.Width, size.Height);
        double reach = (keys.Max(k => k.X) - keys.Min(k => k.X)) * 0.15;
        map = new LightMap(size, Columns, Math.Max(20, (int)(Columns * size.Height / size.Width)), keys.Count, (point, i) =>
        {
            var key = KeyLayout.Keys[i];
            double x = (point.X - keys[i].X) / reach, y = (point.Y - keys[i].Y) * 1.15 / reach;
            return 0.024 * Math.Sqrt(key.Width * key.Height) / Math.Pow(1 + x * x + y * y, 1.7);
        });
        InvalidateVisual();
    }

    /// <param name="colors">One colour per key, as the screen must show it.</param>
    public void SetColors(ReadOnlySpan<Vector3> colors)
    {
        for (int i = 0; i < light.Length; i++) light[i] = colors[i] * colors[i] / (255 * 255); // lights add up as energy
        map?.Update(light, static sum => LightColors.ToPixel(Night + 235 * Vector3.SquareRoot(sum / (Vector3.One + 6 * sum)))); // never so bright that a text is lost
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (map is null) return;
        var all = new Rect(RenderSize);
        dc.DrawImage(map.Picture, all);
        dc.DrawRectangle(Grain, null, all);
    }

    /// <summary>A little noise: without it, slow dark gradients show steps.</summary>
    private static ImageBrush MakeGrain()
    {
        const int size = 256;
        var pixels = new byte[size * size];
        new Random(1).NextBytes(pixels);
        var picture = BitmapSource.Create(size, size, 96, 96, PixelFormats.Gray8, null, pixels, size);
        var brush = new ImageBrush(picture) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, size, size), ViewportUnits = BrushMappingMode.Absolute, Opacity = 0.028 };
        brush.Freeze();
        return brush;
    }
}
