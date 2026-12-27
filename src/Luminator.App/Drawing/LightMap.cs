using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Luminator.App.Drawing;

/// <summary>A small picture of the light that the keys send around them, to be stretched.
/// The share of each key in each point is worked out once; a frame is then only a sum.</summary>
internal sealed class LightMap
{
    private readonly int columns, rows, keys;
    private readonly int[] first; // where the shares of each point start
    private readonly (int Key, float Share)[] shares;
    private readonly uint[] pixels;

    /// <param name="share">Light received by a point, given in the unit of <paramref name="size"/>, from a key.</param>
    public LightMap(Size size, int columns, int rows, int keys, Func<Point, int, double> share)
    {
        (this.columns, this.rows, this.keys) = (columns, rows, keys);
        pixels = new uint[columns * rows];
        first = new int[pixels.Length + 1];
        var list = new List<(int, float)>();
        for (int i = 0; i < pixels.Length; i++)
        {
            first[i] = list.Count;
            var point = new Point((i % columns + 0.5) / columns * size.Width, (i / columns + 0.5) / rows * size.Height);
            for (int key = 0; key < keys; key++)
            {
                double value = share(point, key);
                if (value > 0.0002) list.Add((key, (float)value));
            }
        }
        first[^1] = list.Count;
        shares = [.. list];
        Picture = new WriteableBitmap(columns, rows, 96, 96, PixelFormats.Pbgra32, null);
    }

    public WriteableBitmap Picture { get; }

    public void Update(ReadOnlySpan<Vector3> light, Func<Vector3, uint> toPixel)
    {
        if (light.Length != keys) throw new ArgumentException("One colour per key.", nameof(light));
        for (int i = 0; i < pixels.Length; i++)
        {
            var sum = Vector3.Zero;
            foreach (var (key, share) in shares.AsSpan(first[i]..first[i + 1])) sum += light[key] * share;
            pixels[i] = toPixel(sum);
        }
        Picture.WritePixels(new Int32Rect(0, 0, columns, rows), pixels, columns * 4, 0);
    }
}
