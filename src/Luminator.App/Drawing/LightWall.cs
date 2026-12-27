using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Luminator.App.Drawing;

/// <summary>An effect as a wall of small lights with sharp edges.</summary>
public sealed class LightWall : FrameworkElement
{
    private const double Pitch = 9.4;
    private static readonly Vector3 Unlit = new(24, 24, 29);

    private readonly Vector3[] colors;
    private WriteableBitmap? picture;
    private uint[] pixels = [];
    private double scale = 1; // real pixels per unit, in the picture

    public LightWall(int keys)
    {
        colors = new Vector3[keys];
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
    }

    /// <summary>Column of the keyboard shown in the middle.</summary>
    public float Middle { get; init; } = KeyField.Letters;

    /// <summary>How much the whole page is enlarged: the picture keeps one point per real pixel.</summary>
    public double Zoom { get => zoom; set { if (zoom != value) { zoom = value; InvalidateVisual(); } } }

    private double zoom = 1;

    /// <param name="raw">One colour per key, as sent to the keyboard.</param>
    public void SetColors(ReadOnlySpan<Vector3> raw)
    {
        for (int i = 0; i < colors.Length; i++) colors[i] = LightColors.Lift(raw[i]);
        Paint();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double real = VisualTreeHelper.GetDpi(this).PixelsPerDip * zoom;
        int width = (int)Math.Round(ActualWidth * real), height = (int)Math.Round(ActualHeight * real);
        if (width < 1 || height < 1) return;
        if (picture is null || picture.PixelWidth != width || picture.PixelHeight != height)
        {
            scale = real;
            picture = new WriteableBitmap(width, height, 96, 96, PixelFormats.Pbgra32, null);
            pixels = new uint[width * height];
            Paint();
        }
        dc.DrawImage(picture, new Rect(RenderSize));
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        InvalidateVisual();
    }

    private void Paint()
    {
        if (picture is null) return;
        // From the picture, not from the size of the element, which may already be the next one.
        int width = picture.PixelWidth, height = picture.PixelHeight;
        int columns = Math.Max(1, (int)Math.Round(width / scale / Pitch)), rows = Math.Max(1, (int)Math.Round(height / scale / Pitch)), gap = (int)Math.Round(2 * scale);
        float span = Math.Clamp(columns / (float)rows * 7, 5, 22), left = Math.Clamp(Middle - span / 2, 0, 22 - span);

        Array.Clear(pixels);
        for (int row = 0; row < rows; row++)
        {
            int y1 = Line(row, rows, height), y2 = Line(row + 1, rows, height) - gap;
            for (int column = 0; column < columns; column++)
            {
                int x1 = Line(column, columns, width), x2 = Line(column + 1, columns, width) - gap;
                var color = KeyField.Read(colors, left + (column + 0.5f) / columns * span, (row + 0.5f) / rows * KeyField.Rows);
                Light(x1, y1, x2, y2, Vector3.Lerp(Unlit, color, 0.95f), width, 2 * (float)scale);
            }
        }
        picture.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);

        int Line(int i, int count, int size) => (int)Math.Round((double)i * (size + gap) / count); // whole pixels
    }

    private void Light(int x1, int y1, int x2, int y2, Vector3 color, int stride, float radius)
    {
        uint full = LightColors.ToPixel(color);
        for (int y = y1; y < y2; y++)
        {
            pixels.AsSpan(y * stride + x1, Math.Max(0, x2 - x1)).Fill(full);
            float down = radius - MathF.Min(y - y1, y2 - 1 - y) - 0.5f;
            if (down <= 0) continue;
            for (int x = 0; x < radius && x1 + x < x2; x++) // the four round corners
            {
                float across = radius - x - 0.5f, cover = Math.Clamp(radius - MathF.Sqrt(across * across + down * down) + 0.5f, 0, 1);
                if (cover < 1) pixels[y * stride + x1 + x] = pixels[y * stride + x2 - 1 - x] = LightColors.ToPixel(color, cover);
            }
        }
    }
}
