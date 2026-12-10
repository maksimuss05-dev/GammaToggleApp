using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GammaToggleApp.Controls;

public sealed class AdaptiveLayout : Decorator
{
    private const double MinimumContentWidth = 1105; // Workspace plus navigation and gutter.
    private const double MinimumContentHeight = 200;

    private static readonly DependencyProperty ScaleProperty = DependencyProperty.Register(
        "Scale", typeof(double), typeof(AdaptiveLayout),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    internal void SetScale(double scale, bool animate)
    {
        var current = (double)GetValue(ScaleProperty);
        SetValue(ScaleProperty, scale);
        BeginAnimation(ScaleProperty, animate ? new DoubleAnimation(current, scale, TimeSpan.FromMilliseconds(140))
        {
            FillBehavior = FillBehavior.Stop,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        } : null);
    }

    protected override System.Windows.Size MeasureOverride(System.Windows.Size availableSize)
    {
        if (Child is not Border wrapper)
        {
            return base.MeasureOverride(availableSize);
        }

        // Scale the viewport, independently of the height of the modules in its scrollable columns.
        var scale = Math.Min((double)GetValue(ScaleProperty), Math.Min(
            availableSize.Width / MinimumContentWidth,
            availableSize.Height / MinimumContentHeight));
        scale = Math.Max(scale, 0.01);
        if (wrapper.LayoutTransform is not ScaleTransform current || Math.Abs(current.ScaleX - scale) > 0.00001)
        {
            var transform = new ScaleTransform(scale, scale);
            transform.Freeze();
            wrapper.LayoutTransform = transform;
        }

        wrapper.Measure(availableSize);
        return wrapper.DesiredSize;
    }

    protected override System.Windows.Size ArrangeOverride(System.Windows.Size finalSize)
    {
        Child?.Arrange(new Rect(finalSize));
        return finalSize;
    }
}
