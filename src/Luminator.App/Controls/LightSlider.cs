using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Luminator.App.Drawing;

namespace Luminator.App.Controls;

/// <summary>A slider drawn as a row of small keys, lit up to its value. Works with the mouse, the arrows and screen readers.</summary>
public sealed class LightSlider : Slider
{
    private LightRow? row;

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        row = GetTemplateChild("PART_Row") as LightRow;
        ShowValue();
    }

    /// <param name="colors">One readable colour per small key.</param>
    public void SetColors(ReadOnlySpan<Vector3> colors) => row?.SetColors(colors);

    protected override void OnValueChanged(double oldValue, double newValue)
    {
        base.OnValueChanged(oldValue, newValue);
        ShowValue();
    }

    private void ShowValue() => row?.Show((Value - Minimum) / (Maximum - Minimum));

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (CaptureMouse()) Follow(e);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured) Follow(e);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (IsMouseCaptured) ReleaseMouseCapture();
    }

    private void Follow(MouseEventArgs e)
    {
        double half = ActualWidth / LightRow.Count / 2, share = (e.GetPosition(this).X - half) / Math.Max(1, ActualWidth - half * 2);
        double value = Minimum + Math.Clamp(share, 0, 1) * (Maximum - Minimum);
        Value = Math.Clamp(Math.Round(value / TickFrequency) * TickFrequency, Minimum, Maximum);
    }
}

/// <summary>The drawing of a <see cref="LightSlider"/>.</summary>
public sealed class LightRow : FrameworkElement
{
    public const int Count = 22;
    private const double Gap = 4;
    private static readonly Vector3 Unlit = new(32, 32, 38), Base = new(20, 20, 24), White = new(255);

    private readonly SolidColorBrush[] brushes = [.. Enumerable.Range(0, Count).Select(_ => new SolidColorBrush())];
    private readonly DrawingVisual glow = new() { Opacity = 0.75, Effect = new BlurEffect { Radius = 13, RenderingBias = RenderingBias.Performance } }, cells = new();
    private int last;

    public LightRow()
    {
        AddVisualChild(glow);
        AddVisualChild(cells);
    }

    protected override int VisualChildrenCount => 2;
    protected override Visual GetVisualChild(int index) => index == 0 ? glow : cells;

    public void Show(double share)
    {
        last = (int)Math.Round(Math.Clamp(share, 0, 1) * (Count - 1));
        Draw();
    }

    public void SetColors(ReadOnlySpan<Vector3> colors)
    {
        for (int i = 0; i < Count; i++)
        {
            LightColors.Set(brushes[i], i > last || !IsEnabled ? Unlit : i == last ? Vector3.Lerp(colors[i], White, 0.35f) : Vector3.Lerp(Base, colors[i], 0.8f));
        }
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        Draw();
    }

    private void Draw()
    {
        double size = (ActualWidth - Gap * (Count - 1)) / Count;
        if (size <= 0) return;
        using var front = cells.RenderOpen();
        using var back = glow.RenderOpen();
        for (int i = 0; i < Count; i++)
        {
            double inset = i == last ? 1 : 5;
            var cell = new Rect(i * (size + Gap), inset, size, Math.Max(1, ActualHeight - inset * 2));
            front.DrawRoundedRectangle(brushes[i], null, cell, 2.5, 2.5);
            if (i <= last) back.DrawRoundedRectangle(brushes[i], null, cell, 2.5, 2.5);
        }
    }

    protected override HitTestResult HitTestCore(PointHitTestParameters hit) => new PointHitTestResult(this, hit.HitPoint);
}
