using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Point = System.Windows.Point;

namespace GammaToggleApp.Controls;

internal sealed class CardLayout : IDisposable
{
    private static readonly Duration MotionTime = new(TimeSpan.FromMilliseconds(180));
    private static readonly DropShadowEffect DragShadow = CreateShadow();
    private static readonly Dictionary<string, string> LegacyKeys = new()
    {
        ["hotkeys"] = "profiles",
        ["color"] = "parameters",
        ["status"] = "osd"
    };

    private readonly Grid _board;
    private readonly Canvas _layer;
    private readonly SmoothScrollViewer[] _scrolls;
    private readonly StackPanel[] _columns;
    private readonly Dictionary<string, FrameworkElement> _cards;
    private readonly string[][] _defaultLayout;
    private readonly DispatcherTimer _edgeScroll;
    private FrameworkElement? _pressedCard;
    private Point _pressPoint;
    private Point _pointer;
    private DraggedCard? _drag;
    private System.Windows.Input.Cursor? _previousCursor;
    private bool _overridesCursor;

    internal CardLayout(Grid board, Canvas layer, params SmoothScrollViewer[] scrolls)
    {
        _board = board;
        _layer = layer;
        _scrolls = scrolls;
        _columns = scrolls.Select(scroll => (StackPanel)scroll.Content).ToArray();
        _defaultLayout = Capture();
        _cards = _columns.SelectMany(column => column.Children.OfType<FrameworkElement>())
            .ToDictionary(card => (string)card.Tag);

        _edgeScroll = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(25) };
        _edgeScroll.Tick += EdgeScroll_Tick;
        _board.PreviewMouseMove += Board_MouseMove;
        _board.PreviewMouseLeftButtonUp += Board_MouseUp;
        _board.LostMouseCapture += Board_LostMouseCapture;
        _board.PreviewKeyDown += Board_KeyDown;
    }

    internal event Action? Changed;

    internal string[][] Capture() => _drag?.PreviousLayout ?? _columns.Select(column =>
        column.Children.OfType<FrameworkElement>().Select(card => (string)card.Tag).ToArray()).ToArray();

    internal void Restore(string[][]? layout)
    {
        StopDrag();
        var placed = new HashSet<string>();
        var saved = layout?.Length == _columns.Length ? layout : _defaultLayout;
        var savedKeys = saved.SelectMany(column => column ?? []).ToHashSet();
        for (var i = 0; i < _columns.Length; i++)
        {
            _columns[i].Children.Clear();
        }

        for (var i = 0; i < _columns.Length; i++)
        {
            foreach (var key in saved[i] ?? [])
            {
                if (key is null)
                {
                    continue;
                }

                var name = LegacyKeys.TryGetValue(key, out var merged) && !savedKeys.Contains(merged) ? merged : key;
                if (_cards.TryGetValue(name, out var card) && placed.Add(name))
                {
                    card.RenderTransform = Transform.Identity;
                    _columns[i].Children.Add(card);
                }
            }

            _scrolls[i].StopWheelAnimation();
            _scrolls[i].ScrollToTop();
        }

        for (var i = 0; i < _columns.Length; i++)
        {
            foreach (var key in _defaultLayout[i].Where(placed.Add))
            {
                _cards[key].RenderTransform = Transform.Identity;
                _columns[i].Children.Add(_cards[key]);
            }
        }
    }

    internal void GripPressed(FrameworkElement grip, MouseButtonEventArgs e)
    {
        if (_drag is not null || grip.Tag is not string key || !_cards.TryGetValue(key, out var card) ||
            !_board.CaptureMouse())
        {
            return;
        }

        _pressedCard = card;
        _pressPoint = e.GetPosition(_layer);
        _previousCursor = Mouse.OverrideCursor;
        _overridesCursor = true;
        Mouse.OverrideCursor = System.Windows.Input.Cursors.SizeAll;
        _board.Focus();
        e.Handled = true;
    }

    private void Board_MouseMove(object sender, MouseEventArgs e)
    {
        _pointer = e.GetPosition(_layer);
        if (_pressedCard is { } card)
        {
            var distance = _pointer - _pressPoint;
            if (Math.Abs(distance.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(distance.Y) < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            BeginDrag(card);
        }

        if (_drag is { Settling: false } drag)
        {
            drag.Offset.X = _pointer.X - drag.GrabOffset.X;
            drag.Offset.Y = _pointer.Y - drag.GrabOffset.Y;
            PreviewPlacement(drag);
            e.Handled = true;
        }
    }

    private void BeginDrag(FrameworkElement card)
    {
        _pressedCard = null;
        var previousLayout = Capture();
        var originalColumn = (StackPanel)card.Parent;
        var originalIndex = originalColumn.Children.IndexOf(card);
        var margin = card.Margin;
        var origin = card.TranslatePoint(new Point(), _layer);
        var slot = new Border { Height = card.ActualHeight, Margin = margin, IsHitTestVisible = false };
        var offset = new TranslateTransform(origin.X, origin.Y);
        var scale = new ScaleTransform(1.02, 1.02);
        var transform = new TransformGroup { Children = { scale, offset } };
        var floating = new Border
        {
            Width = card.ActualWidth,
            Opacity = 0.9,
            Effect = DragShadow,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = transform
        };

        originalColumn.Children.RemoveAt(originalIndex);
        originalColumn.Children.Insert(originalIndex, slot);
        card.RenderTransform = Transform.Identity;
        card.Margin = new Thickness(0);
        floating.Child = card;
        _layer.Children.Add(floating);
        _drag = new DraggedCard(card, originalColumn, originalIndex, margin, slot, floating, offset, scale,
            _pressPoint - origin, previousLayout);

        foreach (var scroll in _scrolls)
        {
            scroll.StopWheelAnimation();
        }
        _board.UpdateLayout();
        _edgeScroll.Start();
    }

    private void PreviewPlacement(DraggedCard drag)
    {
        var column = ColumnAtPointer();
        if (column >= 0)
        {
            var panel = _columns[column];
            MoveSlot(drag, panel, InsertionIndex(panel, drag.Slot, _layer.TranslatePoint(_pointer, panel).Y), animate: true);
        }
    }

    private int ColumnAtPointer()
    {
        var boardPoint = _layer.TranslatePoint(_pointer, _board);
        if (!new Rect(_board.RenderSize).Contains(boardPoint))
        {
            return -1;
        }

        for (var i = 0; i < _scrolls.Length; i++)
        {
            var point = _layer.TranslatePoint(_pointer, _scrolls[i]);
            if (point.X >= -5 && point.X <= _scrolls[i].ActualWidth + 5)
            {
                return i;
            }
        }
        return -1;
    }

    private static int InsertionIndex(StackPanel panel, Border slot, double y)
    {
        var index = 0;
        foreach (FrameworkElement item in panel.Children)
        {
            var top = System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot(item).Top;
            if (ReferenceEquals(item, slot))
            {
                // Keep the slot stable while the pointer is inside the gap it already opened.
                if (y < top + slot.ActualHeight + slot.Margin.Top + slot.Margin.Bottom)
                {
                    return index;
                }
                continue;
            }

            if (y < top + (item.ActualHeight + item.Margin.Top + item.Margin.Bottom) / 2)
            {
                return index;
            }
            index++;
        }
        return index;
    }

    private void MoveSlot(DraggedCard drag, StackPanel target, int index, bool animate)
    {
        var current = (StackPanel)drag.Slot.Parent;
        if (current == target && current.Children.IndexOf(drag.Slot) == index)
        {
            return;
        }

        var previous = animate
            ? _cards.Values.Where(card => card != drag.Card).ToDictionary(card => card, card => card.TranslatePoint(new Point(), _layer))
            : null;
        current.Children.Remove(drag.Slot);
        target.Children.Insert(index, drag.Slot);

        if (previous is null)
        {
            return;
        }

        foreach (var card in previous.Keys)
        {
            card.RenderTransform = Transform.Identity;
        }
        _board.UpdateLayout();
        foreach (var (card, origin) in previous)
        {
            var displacement = origin - card.TranslatePoint(new Point(), _layer);
            if (displacement.LengthSquared > 0.01)
            {
                var translate = new TranslateTransform();
                card.RenderTransform = translate;
                translate.BeginAnimation(TranslateTransform.XProperty, Motion(displacement.X, 0));
                translate.BeginAnimation(TranslateTransform.YProperty, Motion(displacement.Y, 0));
            }
        }
    }

    private void EdgeScroll_Tick(object? sender, EventArgs e)
    {
        var column = ColumnAtPointer();
        if (column < 0 || _drag is not { Settling: false } drag)
        {
            return;
        }

        var scroll = _scrolls[column];
        var y = _layer.TranslatePoint(_pointer, scroll).Y;
        const double edge = 28;
        var offset = scroll.VerticalOffset;
        var next = Math.Clamp(offset + Math.Clamp(y - (scroll.ViewportHeight - edge), 0, edge) * 0.5
            - Math.Clamp(edge - y, 0, edge) * 0.5, 0, scroll.ScrollableHeight);
        if (Math.Abs(next - offset) > 0.05)
        {
            scroll.ScrollToVerticalOffset(next);
            _board.UpdateLayout();
            PreviewPlacement(drag);
        }
    }

    private void Board_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_pressedCard is not null || _drag is { Settling: false })
        {
            _pointer = e.GetPosition(_layer);
            EndDrag(commit: ColumnAtPointer() >= 0, animate: true);
            e.Handled = true;
        }
    }

    private void Board_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (ReferenceEquals(e.Source, _board) && (_pressedCard is not null || _drag is { Settling: false }))
        {
            EndDrag(commit: false, animate: true);
        }
    }

    private void Board_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape && (_pressedCard is not null || _drag is { Settling: false }))
        {
            EndDrag(commit: false, animate: true);
            e.Handled = true;
        }
    }

    private void StopDrag() => EndDrag(commit: false, animate: false);

    internal void FinishGesture()
    {
        if (_drag is { Settling: true, Committed: true } drag)
        {
            PlaceCard(drag, commit: true);
        }
        else
        {
            StopDrag();
        }
    }

    private void EndDrag(bool commit, bool animate)
    {
        _pressedCard = null;
        _edgeScroll.Stop();
        var drag = _drag;
        if (drag is not null)
        {
            drag.Settling = true;
            drag.Committed = commit;
        }
        if (_board.IsMouseCaptured)
        {
            _board.ReleaseMouseCapture();
        }
        if (_overridesCursor)
        {
            Mouse.OverrideCursor = _previousCursor;
            _previousCursor = null;
            _overridesCursor = false;
        }
        if (drag is null)
        {
            return;
        }

        if (commit)
        {
            PreviewPlacement(drag);
        }
        else
        {
            MoveSlot(drag, drag.OriginalColumn, drag.OriginalIndex, animate);
        }

        if (!animate)
        {
            PlaceCard(drag, commit);
            return;
        }

        _board.UpdateLayout();
        var destination = drag.Slot.TranslatePoint(new Point(), _layer);
        var slide = Motion(drag.Offset.Y, destination.Y);
        slide.Completed += (_, _) => PlaceCard(drag, commit);
        drag.Offset.BeginAnimation(TranslateTransform.XProperty, Motion(drag.Offset.X, destination.X));
        drag.Offset.BeginAnimation(TranslateTransform.YProperty, slide);
        drag.Floating.BeginAnimation(FrameworkElement.WidthProperty, Motion(drag.Floating.ActualWidth, drag.Slot.ActualWidth));
        drag.Floating.BeginAnimation(UIElement.OpacityProperty, Motion(0.9, 1));
        drag.Scale.BeginAnimation(ScaleTransform.ScaleXProperty, Motion(1.02, 1));
        drag.Scale.BeginAnimation(ScaleTransform.ScaleYProperty, Motion(1.02, 1));
    }

    private void PlaceCard(DraggedCard drag, bool commit)
    {
        if (!ReferenceEquals(drag, _drag))
        {
            return;
        }

        var panel = (StackPanel)drag.Slot.Parent;
        var index = panel.Children.IndexOf(drag.Slot);
        drag.Floating.Child = null;
        _layer.Children.Remove(drag.Floating);
        panel.Children.RemoveAt(index);
        drag.Card.Margin = drag.Margin;
        panel.Children.Insert(index, drag.Card);
        _drag = null;
        if (commit && (panel != drag.OriginalColumn || index != drag.OriginalIndex))
        {
            Changed?.Invoke();
        }
    }

    private static DoubleAnimation Motion(double from, double to) => new(from, to, MotionTime)
    {
        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
    };

    private static DropShadowEffect CreateShadow()
    {
        var shadow = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.48 };
        shadow.Freeze();
        return shadow;
    }

    public void Dispose()
    {
        StopDrag();
        _edgeScroll.Tick -= EdgeScroll_Tick;
        _board.PreviewMouseMove -= Board_MouseMove;
        _board.PreviewMouseLeftButtonUp -= Board_MouseUp;
        _board.LostMouseCapture -= Board_LostMouseCapture;
        _board.PreviewKeyDown -= Board_KeyDown;
    }

    private sealed record DraggedCard(FrameworkElement Card, StackPanel OriginalColumn, int OriginalIndex, Thickness Margin,
        Border Slot, Border Floating, TranslateTransform Offset, ScaleTransform Scale, Vector GrabOffset, string[][] PreviousLayout)
    {
        internal bool Settling { get; set; }
        internal bool Committed { get; set; }
    }
}
