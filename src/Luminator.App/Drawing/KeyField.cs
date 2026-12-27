using System.Numerics;
using Luminator.Core.Keyboard;

namespace Luminator.App.Drawing;

/// <summary>The light of the keys as a small picture without holes, to be read at any point.</summary>
internal static class KeyField
{
    public const int Columns = 23, Rows = 6;

    /// <summary>Middle of the letters, where the narrow pictures are cut out.</summary>
    public const float Letters = 7.5f;

    private static readonly int[] Nearest = [.. Enumerable.Range(0, Columns * Rows).Select(FindKey)];

    public static Vector3 At(ReadOnlySpan<Vector3> colors, int column, int row) => colors[Nearest[row * Columns + column]];

    /// <summary>Reads between the points.</summary>
    public static Vector3 Read(ReadOnlySpan<Vector3> colors, float column, float row)
    {
        column = Math.Clamp(column - 0.5f, 0, Columns - 1);
        row = Math.Clamp(row - 0.5f, 0, Rows - 1);
        int x = Math.Min((int)column, Columns - 2), y = Math.Min((int)row, Rows - 2);
        return Vector3.Lerp(
            Vector3.Lerp(At(colors, x, y), At(colors, x + 1, y), column - x),
            Vector3.Lerp(At(colors, x, y + 1), At(colors, x + 1, y + 1), column - x), row - y);
    }

    private static int FindKey(int point)
    {
        double x = point % Columns + 0.25, y = point / Columns is 0 ? 0.5 : point / Columns + 0.75;
        return KeyLayout.Keys.MinBy(k => Math.Pow(Math.Max(0, Math.Abs(x - k.X) - (k.Width - 1) / 2), 2) + Math.Pow((y - k.Y) * 1.6, 2))!.Index;
    }
}
