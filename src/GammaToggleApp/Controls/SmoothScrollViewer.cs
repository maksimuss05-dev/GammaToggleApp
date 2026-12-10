using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace GammaToggleApp.Controls;

public sealed class SmoothScrollViewer : ScrollViewer
{
    private static readonly DependencyProperty AnimatedOffsetProperty = DependencyProperty.Register(
        "AnimatedOffset", typeof(double), typeof(SmoothScrollViewer),
        new PropertyMetadata(0.0, (sender, e) =>
            ((SmoothScrollViewer)sender).ScrollToVerticalOffset((double)e.NewValue)));
    private double? _wheelTarget;

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (e.Handled || ScrollableHeight <= 0 || e.Delta == 0 || SystemParameters.WheelScrollLines == 0)
        {
            return;
        }

        var step = SystemParameters.WheelScrollLines < 0 ? ViewportHeight : 16 * SystemParameters.WheelScrollLines;
        var target = Math.Clamp((_wheelTarget ?? VerticalOffset) - e.Delta / 120.0 * step, 0, ScrollableHeight);
        e.Handled = true;
        if (target == (_wheelTarget ?? VerticalOffset))
        {
            return;
        }

        _wheelTarget = target;
        var animation = new DoubleAnimation(VerticalOffset, target, TimeSpan.FromMilliseconds(145))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        animation.Completed += (_, _) => EndWheelAnimation(target);
        BeginAnimation(AnimatedOffsetProperty, animation);
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        StopWheelAnimation();
        base.OnPreviewMouseLeftButtonDown(e);
    }

    internal void StopWheelAnimation() => EndWheelAnimation(VerticalOffset);

    private void EndWheelAnimation(double offset)
    {
        if (_wheelTarget is null)
        {
            return;
        }

        SetValue(AnimatedOffsetProperty, offset);
        _wheelTarget = null;
        BeginAnimation(AnimatedOffsetProperty, null);
    }
}
