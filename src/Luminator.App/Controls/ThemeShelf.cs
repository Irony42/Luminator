using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Luminator.App.Controls;

/// <summary>Lays out the themes. In a wide window: a ribbon, where the current theme takes more room.
/// In a small one: five columns of classics and one of reactive themes.</summary>
/// <remarks>Each heading (a <see cref="TextBlock"/>) starts a group with the themes that follow it.</remarks>
public sealed class ThemeShelf : Panel
{
    private const double HeadingHeight = 28, Gap = 10, GroupGap = 30, NarrowGroupGap = 20, RowGap = 4, OpenShare = 2;
    private const int NarrowColumns = 5;

    /// <summary>From 0, as wide as the others, to 1, the current theme.</summary>
    public static readonly DependencyProperty OpenProperty = DependencyProperty.RegisterAttached("Open", typeof(double), typeof(ThemeShelf),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    public static readonly DependencyProperty IsWideProperty = DependencyProperty.Register(nameof(IsWide), typeof(bool), typeof(ThemeShelf),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty ThemeHeightProperty = DependencyProperty.Register(nameof(ThemeHeight), typeof(double), typeof(ThemeShelf),
        new FrameworkPropertyMetadata(200.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public bool IsWide { get => (bool)GetValue(IsWideProperty); set => SetValue(IsWideProperty, value); }

    /// <summary>Height of one theme with its name.</summary>
    public double ThemeHeight { get => (double)GetValue(ThemeHeightProperty); set => SetValue(ThemeHeightProperty, value); }

    private static readonly DependencyProperty IsOpenProperty = DependencyProperty.RegisterAttached("IsOpen", typeof(bool), typeof(ThemeShelf));

    public static void SetOpen(UIElement theme, bool open, bool animate)
    {
        if (open == (bool)theme.GetValue(IsOpenProperty)) return;
        theme.SetValue(IsOpenProperty, open);
        double target = open ? 1 : 0;
        if (!animate) { theme.BeginAnimation(OpenProperty, null); theme.SetValue(OpenProperty, target); return; }
        theme.BeginAnimation(OpenProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(450)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    protected override Size MeasureOverride(Size available)
    {
        double width = double.IsInfinity(available.Width) ? 1000 : available.Width, height = 0;
        foreach (var (child, place) in Places(width))
        {
            child.Measure(place.Size);
            height = Math.Max(height, place.Bottom);
        }
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size size)
    {
        foreach (var (child, place) in Places(size.Width)) child.Arrange(place);
        return size;
    }

    private IEnumerable<(UIElement Child, Rect Place)> Places(double width)
    {
        var children = InternalChildren.Cast<UIElement>().ToArray();
        int themes = children.Count(c => c is not TextBlock), groups = children.Length - themes;
        if (themes == 0) yield break;

        if (IsWide)
        {
            double shares = children.Where(c => c is not TextBlock).Sum(Share);
            double unit = Math.Max(1, (width - Gap * (themes - groups) - GroupGap * (groups - 1)) / shares), x = 0;
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i] is TextBlock)
                {
                    if (i > 0) x += GroupGap - Gap;
                    yield return (children[i], new Rect(x, 0, Math.Max(1, width - x), HeadingHeight));
                    continue;
                }
                double size = unit * Share(children[i]);
                yield return (children[i], new Rect(x, HeadingHeight, size, ThemeHeight));
                x += size + Gap;
            }
            yield break;
        }

        double column = Math.Max(1, (width - Gap * (NarrowColumns - 1) - NarrowGroupGap) / (NarrowColumns + 1)), left = 0;
        int group = -1, place = 0;
        foreach (var child in children)
        {
            if (child is TextBlock)
            {
                group++;
                place = 0;
                left = group * (NarrowColumns * (column + Gap) - Gap + NarrowGroupGap);
                yield return (child, new Rect(left, 0, Math.Max(1, group == 0 ? width - column : column), HeadingHeight));
                continue;
            }
            int across = group == 0 ? NarrowColumns : 1;
            yield return (child, new Rect(left + place % across * (column + Gap), HeadingHeight + place / across * (ThemeHeight + RowGap), column, ThemeHeight));
            place++;
        }

        static double Share(UIElement theme) => 1 + OpenShare * (double)theme.GetValue(OpenProperty);
    }
}
