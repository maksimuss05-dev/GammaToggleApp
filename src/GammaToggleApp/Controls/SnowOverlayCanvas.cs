using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace GammaToggleApp.Controls;

public enum SnowDirection
{
    TopToBottom = 0,
    BottomToTop = 1,
    LeftToRight = 2,
    RightToLeft = 3,
    DiagonalTopLeftToBottomRight = 4
}

public sealed class SnowOverlayCanvas : Canvas
{
    private readonly Stopwatch _stopwatch = new();
    private readonly List<Snowflake> _snowflakes = new();
    private readonly DispatcherTimer _animationTimer;
    private readonly Random _random = new();
    private long _targetFrameTicks = TimeSpan.TicksPerSecond / 60;
    private long _lastFrameTicks = 0;
    private bool _isRunning = false;
    private double _currentWidth = 0;
    private double _currentHeight = 0;
    private SolidColorBrush _snowBrush = new(Colors.White);
    private string _currentShape = "Снежинки";
    private double _snowScale = 1.0;
    private SnowDirection _currentDirection = SnowDirection.TopToBottom;
    private double _snowSpeed = 1.0;
    private double _snowSway = 1.0;
    private double _speedMultiplier = 1.0;
    private double _swayMultiplier = 1.0;

    // Cached frozen StreamGeometry for each shape (high performance at 144-540 Hz)
    private StreamGeometry? _snowflakeGeometry;
    private StreamGeometry? _heartGeometry;
    private StreamGeometry? _starGeometry;
    private StreamGeometry? _sparkGeometry;

    public SnowOverlayCanvas()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        Background = System.Windows.Media.Brushes.Transparent;

        _animationTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(1)
        };
        _animationTimer.Tick += OnAnimationTick;

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        SizeChanged += OnSizeChanged;

        InitializeGeometries();
    }

    public static readonly DependencyProperty RefreshRateProperty =
        DependencyProperty.Register(
            nameof(RefreshRate),
            typeof(string),
            typeof(SnowOverlayCanvas),
            new PropertyMetadata("60 Гц"));

    public string RefreshRate
    {
        get => (string)GetValue(RefreshRateProperty);
        set => SetValue(RefreshRateProperty, value);
    }

    public static readonly DependencyProperty SnowEnabledProperty =
        DependencyProperty.Register(
            nameof(SnowEnabled),
            typeof(bool),
            typeof(SnowOverlayCanvas),
            new PropertyMetadata(true));

    public bool SnowEnabled
    {
        get => (bool)GetValue(SnowEnabledProperty);
        set => SetValue(SnowEnabledProperty, value);
    }

    public static readonly DependencyProperty SnowColorProperty =
        DependencyProperty.Register(
            nameof(SnowColor),
            typeof(string),
            typeof(SnowOverlayCanvas),
            new PropertyMetadata("Белый"));

    public string SnowColor
    {
        get => (string)GetValue(SnowColorProperty);
        set => SetValue(SnowColorProperty, value);
    }

    public void SetRefreshRate(string rate)
    {
        RefreshRate = rate;
        ApplyRefreshRate(rate);
    }

    public void SetSnowColor(string colorName)
    {
        SnowColor = colorName;
        ApplySnowColor(colorName);
    }

    public void SetSnowShape(string shape)
    {
        _currentShape = shape;
        InvalidateVisual();
    }

    public void SetSnowScale(double scale)
    {
        _snowScale = Math.Clamp(scale, 0.5, 2.5);
        InvalidateVisual();
    }

    public void SetSnowDirection(SnowDirection direction)
    {
        _currentDirection = direction;
        // Reinitialize particles to spawn from correct edge
        if (_isRunning)
        {
            InitializeSnowflakes();
        }
    }

    public void SetSnowSpeed(double speed)
    {
        _snowSpeed = Math.Clamp(speed, 0.5, 2.0);
        _speedMultiplier = _snowSpeed;
    }

    public void SetSnowSway(double sway)
    {
        _snowSway = Math.Clamp(sway, 0.0, 2.0);
        _swayMultiplier = _snowSway;
    }

    private void InitializeGeometries()
    {
        // Snowflake - soft circle with slight transparency (current behavior)
        var snowflake = new StreamGeometry();
        using (var ctx = snowflake.Open())
        {
            ctx.BeginFigure(new System.Windows.Point(0, 0), false, false);
            // Will draw as ellipse in OnRender using size
        }
        snowflake.Freeze();
        _snowflakeGeometry = snowflake;

        // Heart - vector heart shape (classic smooth symmetric heart using cubic Bezier curves)
        // Upright orientation, only gentle swaying (±6°)
        var heart = new StreamGeometry();
        using (var ctx = heart.Open())
        {
            ctx.BeginFigure(new System.Windows.Point(0, -0.3), true, true);
            // Left lobe: top -> left curve -> bottom
            ctx.BezierTo(
                new System.Windows.Point(-0.45, -0.6),  // control 1: left-top
                new System.Windows.Point(-0.75, -0.1),  // control 2: left-middle
                new System.Windows.Point(0, 0.6),       // end: bottom point
                true, false);
            // Right lobe: bottom -> right curve -> top
            ctx.BezierTo(
                new System.Windows.Point(0.75, -0.1),   // control 1: right-middle
                new System.Windows.Point(0.45, -0.6),   // control 2: right-top
                new System.Windows.Point(0, -0.3),      // end: top center
                true, false);
        }
        heart.Freeze();
        _heartGeometry = heart;

        // Star - 5-pointed soft star, upright with gentle swaying (±6°)
        var star = new StreamGeometry();
        using (var ctx = star.Open())
        {
            var points = new List<System.Windows.Point>();
            for (int i = 0; i < 10; i++)
            {
                double angle = -Math.PI / 2 + i * Math.PI / 5;
                double radius = (i % 2 == 0) ? 0.5 : 0.22; // Outer and inner radius
                points.Add(new System.Windows.Point(radius * Math.Cos(angle), radius * Math.Sin(angle)));
            }
            ctx.BeginFigure(points[0], true, true);
            for (int i = 1; i < points.Count; i++)
            {
                ctx.LineTo(points[i], true, false);
            }
        }
        star.Freeze();
        _starGeometry = star;

        // Spark - elongated glowing petal aligned with movement vector
        var spark = new StreamGeometry();
        using (var ctx = spark.Open())
        {
            ctx.BeginFigure(new System.Windows.Point(0, -0.5), true, true);
            // Top point to left curve
            ctx.BezierTo(new System.Windows.Point(-0.15, -0.3), new System.Windows.Point(-0.25, -0.1), new System.Windows.Point(-0.15, 0.1), true, false);
            // Left curve to bottom
            ctx.BezierTo(new System.Windows.Point(-0.1, 0.3), new System.Windows.Point(0, 0.4), new System.Windows.Point(0, 0.5), true, false);
            // Bottom to right curve
            ctx.BezierTo(new System.Windows.Point(0, 0.4), new System.Windows.Point(0.1, 0.3), new System.Windows.Point(0.15, 0.1), true, false);
            // Right curve back to top
            ctx.BezierTo(new System.Windows.Point(0.25, -0.1), new System.Windows.Point(0.15, -0.3), new System.Windows.Point(0, -0.5), true, false);
        }
        spark.Freeze();
        _sparkGeometry = spark;
    }

    private void ApplyRefreshRate(string rate)
    {
        _targetFrameTicks = rate switch
        {
            "Выкл" => long.MaxValue,
            "30 Гц" => TimeSpan.TicksPerSecond / 30,
            "60 Гц" => TimeSpan.TicksPerSecond / 60,
            "120 Гц" => TimeSpan.TicksPerSecond / 120,
            "144 Гц" => TimeSpan.TicksPerSecond / 144,
            "165 Гц" => TimeSpan.TicksPerSecond / 165,
            "240 Гц" => TimeSpan.TicksPerSecond / 240,
            "360 Гц" => TimeSpan.TicksPerSecond / 360,
            "540 Гц" => TimeSpan.TicksPerSecond / 540,
            _ => TimeSpan.TicksPerSecond / 60
        };
        UpdateAnimationState();
    }

    private void ApplySnowColor(string colorName)
    {
        var color = colorName switch
        {
            "Белый" => System.Windows.Media.Colors.White,
            "Голубой лед" => System.Windows.Media.Color.FromRgb(0x64, 0xB5, 0xF6),
            "Золотой" => System.Windows.Media.Color.FromRgb(0xFF, 0xD7, 0x00),
            "Фиолетовый" => System.Windows.Media.Color.FromRgb(0xBA, 0x68, 0xC8),
            "Малиновый" => System.Windows.Media.Color.FromRgb(0xE9, 0x1E, 0x63),
            "Изумрудный" => System.Windows.Media.Color.FromRgb(0x4C, 0xAF, 0x50),
            _ => System.Windows.Media.Colors.White
        };

        _snowBrush = new SolidColorBrush(color);
        _snowBrush.Freeze();
        InvalidateVisual();
    }

    private void UpdateAnimationState()
    {
        var shouldRun = SnowEnabled && _targetFrameTicks != long.MaxValue;

        if (shouldRun && !_isRunning)
        {
            StartAnimation();
        }
        else if (!shouldRun && _isRunning)
        {
            StopAnimation();
        }
    }

    private void StartAnimation()
    {
        if (_isRunning) return;

        InitializeSnowflakes();
        _stopwatch.Restart();
        _lastFrameTicks = _stopwatch.ElapsedTicks;
        _animationTimer.Start();
        _isRunning = true;
        Visibility = Visibility.Visible;
    }

    private void StopAnimation()
    {
        if (!_isRunning) return;

        _animationTimer.Stop();
        _stopwatch.Stop();
        _isRunning = false;
        _snowflakes.Clear();
        Visibility = Visibility.Collapsed;
        InvalidateVisual();
    }

    private void InitializeSnowflakes()
    {
        _snowflakes.Clear();

        if (_currentWidth <= 0 || _currentHeight <= 0) return;

        var flakeCount = Math.Max(30, (int)(_currentWidth * _currentHeight / 50000));
        flakeCount = Math.Min(flakeCount, 150);

        for (int i = 0; i < flakeCount; i++)
        {
            _snowflakes.Add(CreateSnowflake());
        }
    }

        private Snowflake CreateSnowflake()
        {
            var baseSize = _random.NextDouble() * 3.0 + 1.5;
            double x, y, baseX, baseY;

            // Spawn from appropriate edge based on direction
            switch (_currentDirection)
            {
                case SnowDirection.TopToBottom:
                    x = _random.NextDouble() * _currentWidth;
                    y = -_random.NextDouble() * _currentHeight * 0.5; // Start above screen
                    baseX = x;
                    baseY = y;
                    break;
                case SnowDirection.BottomToTop:
                    x = _random.NextDouble() * _currentWidth;
                    y = _currentHeight + _random.NextDouble() * _currentHeight * 0.5; // Start below screen
                    baseX = x;
                    baseY = y;
                    break;
                case SnowDirection.LeftToRight:
                    x = -_random.NextDouble() * _currentWidth * 0.5; // Start left of screen
                    y = _random.NextDouble() * _currentHeight;
                    baseX = x;
                    baseY = y;
                    break;
                case SnowDirection.RightToLeft:
                    x = _currentWidth + _random.NextDouble() * _currentWidth * 0.5; // Start right of screen
                    y = _random.NextDouble() * _currentHeight;
                    baseX = x;
                    baseY = y;
                    break;
                case SnowDirection.DiagonalTopLeftToBottomRight:
                    // Spawn along top edge or left edge for diagonal movement
                    if (_random.Next(2) == 0)
                    {
                        // Top edge
                        x = _random.NextDouble() * _currentWidth;
                        y = -baseSize;
                        baseX = x;
                        baseY = y;
                    }
                    else
                    {
                        // Left edge
                        x = -baseSize;
                        y = _random.NextDouble() * _currentHeight;
                        baseX = x;
                        baseY = y;
                    }
                    break;
                default:
                    x = _random.NextDouble() * _currentWidth;
                    y = _random.NextDouble() * _currentHeight;
                    baseX = x;
                    baseY = y;
                    break;
            }

            var speed = (_random.NextDouble() * 30.0 + 15.0) * _speedMultiplier;
            var swayAmplitude = (_random.NextDouble() * 15.0 + 5.0) * _swayMultiplier;
            var swayFrequency = _random.NextDouble() * 0.5 + 0.3;
            var phase = _random.NextDouble() * Math.PI * 2;
            var opacity = _random.NextDouble() * 0.4 + 0.2;
            var swayDirection = _random.Next(2) == 0 ? 1 : -1;
            // Rotation for stars/sparks - gentle swaying only (±6° = ~0.1 rad)
            var rotation = 0.0; // Start upright
            var rotationSpeed = (_random.NextDouble() - 0.5) * 0.1; // Very slow gentle rotation

            return new Snowflake
            {
                X = x,
                Y = y,
                BaseX = baseX,
                BaseY = baseY,
                Speed = speed,
                SwayAmplitude = swayAmplitude,
                SwayFrequency = swayFrequency,
                Phase = phase,
                SwayDirection = swayDirection,
                Size = baseSize,
                Opacity = opacity,
                Rotation = rotation,
                RotationSpeed = rotationSpeed
            };
        }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        var currentTicks = _stopwatch.ElapsedTicks;
        var elapsedTicks = currentTicks - _lastFrameTicks;

        if (elapsedTicks < _targetFrameTicks)
        {
            return;
        }

        var deltaTime = elapsedTicks / (double)TimeSpan.TicksPerSecond;
        _lastFrameTicks = currentTicks;

        UpdateSnowflakes(deltaTime);
        InvalidateVisual();
    }

        private void UpdateSnowflakes(double deltaTime)
        {
            foreach (var flake in _snowflakes)
            {
                // Apply movement based on direction with speed multiplier
                switch (_currentDirection)
                {
                    case SnowDirection.TopToBottom:
                        flake.Y += flake.Speed * _speedMultiplier * deltaTime;
                        flake.Phase += flake.SwayFrequency * deltaTime * 2 * Math.PI;
                        flake.X = flake.BaseX + flake.SwayDirection * flake.SwayAmplitude * _swayMultiplier * Math.Sin(flake.Phase);
                        break;
                    case SnowDirection.BottomToTop:
                        flake.Y -= flake.Speed * _speedMultiplier * deltaTime;
                        flake.Phase += flake.SwayFrequency * deltaTime * 2 * Math.PI;
                        flake.X = flake.BaseX + flake.SwayDirection * flake.SwayAmplitude * _swayMultiplier * Math.Sin(flake.Phase);
                        break;
                    case SnowDirection.LeftToRight:
                        flake.X += flake.Speed * _speedMultiplier * deltaTime;
                        flake.Phase += flake.SwayFrequency * deltaTime * 2 * Math.PI;
                        flake.Y = flake.BaseY + flake.SwayDirection * flake.SwayAmplitude * _swayMultiplier * Math.Sin(flake.Phase);
                        break;
                    case SnowDirection.RightToLeft:
                        flake.X -= flake.Speed * _speedMultiplier * deltaTime;
                        flake.Phase += flake.SwayFrequency * deltaTime * 2 * Math.PI;
                        flake.Y = flake.BaseY + flake.SwayDirection * flake.SwayAmplitude * _swayMultiplier * Math.Sin(flake.Phase);
                        break;
                    case SnowDirection.DiagonalTopLeftToBottomRight:
                        // Move diagonally at ~40° (tan(40°) ≈ 0.84)
                        // X increases, Y increases
                        flake.X += flake.Speed * _speedMultiplier * deltaTime;
                        flake.Y += flake.Speed * _speedMultiplier * deltaTime * 0.84;
                        flake.Phase += flake.SwayFrequency * deltaTime * 2 * Math.PI;
                        // Sway perpendicular to diagonal direction
                        var perpendicularSway = flake.SwayDirection * flake.SwayAmplitude * _swayMultiplier * Math.Sin(flake.Phase);
                        // Perpendicular to diagonal (40°) is -50° or 130°
                        // Project onto X and Y axes
                        flake.X += perpendicularSway * Math.Cos(-50.0 * Math.PI / 180.0);
                        flake.Y += perpendicularSway * Math.Sin(-50.0 * Math.PI / 180.0);
                        break;
                }

                // Gentle rotation for stars/sparks (±6° sway)
                if (_currentShape == "Звездочки" || _currentShape == "Искры")
                {
                    var swayRotation = Math.Sin(flake.Phase * 0.5) * 0.105; // ±6° = ~0.105 rad
                    flake.Rotation = swayRotation;
                }

                // Wrap around when particle goes off screen
                bool shouldReset = false;
                double newX = flake.X;
                double newY = flake.Y;

                switch (_currentDirection)
                {
                    case SnowDirection.TopToBottom:
                        if (flake.Y > _currentHeight + flake.Size) shouldReset = true;
                        break;
                    case SnowDirection.BottomToTop:
                        if (flake.Y < -flake.Size) shouldReset = true;
                        break;
                    case SnowDirection.LeftToRight:
                        if (flake.X > _currentWidth + flake.Size) shouldReset = true;
                        break;
                    case SnowDirection.RightToLeft:
                        if (flake.X < -flake.Size) shouldReset = true;
                        break;
                    case SnowDirection.DiagonalTopLeftToBottomRight:
                        if (flake.X > _currentWidth + flake.Size || flake.Y > _currentHeight + flake.Size) shouldReset = true;
                        break;
                }

                if (shouldReset)
                {
                    // Respawn from the opposite edge
                    switch (_currentDirection)
                    {
                        case SnowDirection.TopToBottom:
                            newY = -flake.Size;
                            newX = _random.NextDouble() * _currentWidth;
                            break;
                        case SnowDirection.BottomToTop:
                            newY = _currentHeight + flake.Size;
                            newX = _random.NextDouble() * _currentWidth;
                            break;
                        case SnowDirection.LeftToRight:
                            newX = -flake.Size;
                            newY = _random.NextDouble() * _currentHeight;
                            break;
                        case SnowDirection.RightToLeft:
                            newX = _currentWidth + flake.Size;
                            newY = _random.NextDouble() * _currentHeight;
                            break;
                        case SnowDirection.DiagonalTopLeftToBottomRight:
                            // Respawn along top edge or left edge
                            if (_random.Next(2) == 0)
                            {
                                // Top edge
                                newY = -flake.Size;
                                newX = _random.NextDouble() * _currentWidth;
                            }
                            else
                            {
                                // Left edge
                                newX = -flake.Size;
                                newY = _random.NextDouble() * _currentHeight;
                            }
                            break;
                    }

                    flake.X = newX;
                    flake.Y = newY;
                    flake.BaseX = newX;
                    flake.BaseY = newY;
                    flake.Phase = _random.NextDouble() * Math.PI * 2;
                    flake.Rotation = 0.0;
                }
            }
        }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        if (!_isRunning || _snowflakes.Count == 0)
            return;

        var color = _snowBrush.Color;
        color.A = 255;

        foreach (var flake in _snowflakes)
        {
            var brush = new SolidColorBrush(color) { Opacity = flake.Opacity };
            brush.Freeze();

            var center = new System.Windows.Point(flake.X, flake.Y);
            var size = flake.Size;

            switch (_currentShape)
            {
                case "Снежинки":
                    // Soft circles (current behavior)
                    dc.DrawEllipse(brush, null, center, size * _snowScale, size * _snowScale);
                    break;

                case "Сердечки":
                    // Heart shape - upright with gentle swaying (±6°)
                    DrawHeart(dc, brush, center, size, flake);
                    break;

                case "Звездочки":
                    // 5-pointed star with gentle swaying (±6°)
                    DrawStar(dc, brush, center, size, flake);
                    break;

                case "Искры":
                    // Elongated spark aligned with movement vector
                    DrawSpark(dc, brush, center, size, flake);
                    break;

                default:
                    dc.DrawEllipse(brush, null, center, size * _snowScale, size * _snowScale);
                    break;
            }
        }
    }

    private void DrawHeart(DrawingContext dc, SolidColorBrush brush, System.Windows.Point center, double size, Snowflake flake)
    {
        if (_heartGeometry is null) return;

        // Gentle swaying rotation for hearts (±6°)
        var swayAngle = flake.Rotation; // Already computed in UpdateSnowflakes

        var transform = new TransformGroup();
        transform.Children.Add(new ScaleTransform(size * 1.8 * _snowScale, size * 1.8 * _snowScale)); // Scale to particle size
        transform.Children.Add(new RotateTransform(swayAngle * 180 / Math.PI));
        transform.Children.Add(new TranslateTransform(center.X, center.Y));
        transform.Freeze();

        dc.PushTransform(transform);
        dc.DrawGeometry(brush, null, _heartGeometry);
        dc.Pop();
    }

    private void DrawStar(DrawingContext dc, SolidColorBrush brush, System.Windows.Point center, double size, Snowflake flake)
    {
        if (_starGeometry is null) return;

        var transform = new TransformGroup();
        transform.Children.Add(new ScaleTransform(size * 2.2 * _snowScale, size * 2.2 * _snowScale)); // Scale to particle size
        transform.Children.Add(new RotateTransform(flake.Rotation * 180 / Math.PI));
        transform.Children.Add(new TranslateTransform(center.X, center.Y));
        transform.Freeze();

        dc.PushTransform(transform);
        dc.DrawGeometry(brush, null, _starGeometry);
        dc.Pop();
    }

        private void DrawSpark(DrawingContext dc, SolidColorBrush brush, System.Windows.Point center, double size, Snowflake flake)
        {
            if (_sparkGeometry is null) return;

            // Calculate rotation angle based on movement direction
            double movementAngle = _currentDirection switch
            {
                SnowDirection.TopToBottom => -Math.PI / 2,    // Pointing down (90° clockwise from upright)
                SnowDirection.BottomToTop => Math.PI / 2,     // Pointing up
                SnowDirection.LeftToRight => 0,                // Pointing right
                SnowDirection.RightToLeft => Math.PI,          // Pointing left
                SnowDirection.DiagonalTopLeftToBottomRight => -40.0 * Math.PI / 180.0, // ~40° diagonal down-right
                _ => -Math.PI / 2
            };

            // Add gentle swaying perpendicular to movement (±6°)
            var swayAngle = Math.Sin(flake.Phase * 0.5) * 0.105; // ±6°

            var transform = new TransformGroup();
            // Elongated along movement axis
            transform.Children.Add(new ScaleTransform(size * 1.5 * _snowScale, size * 3.0 * _snowScale));
            // Rotate to align with movement + gentle sway
            transform.Children.Add(new RotateTransform((movementAngle + swayAngle) * 180 / Math.PI));
            transform.Children.Add(new TranslateTransform(center.X, center.Y));
            transform.Freeze();

            dc.PushTransform(transform);
            dc.DrawGeometry(brush, null, _sparkGeometry);
            dc.Pop();
        }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyRefreshRate(RefreshRate);
        ApplySnowColor(SnowColor);
        UpdateAnimationState();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        StopAnimation();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        _currentWidth = e.NewSize.Width;
        _currentHeight = e.NewSize.Height;

        if (_isRunning && _currentWidth > 0 && _currentHeight > 0)
        {
            InitializeSnowflakes();
        }
    }

    private sealed class Snowflake
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double BaseX { get; set; }
        public double BaseY { get; set; }
        public double Speed { get; set; }
        public double SwayAmplitude { get; set; }
        public double SwayFrequency { get; set; }
        public double Phase { get; set; }
        public int SwayDirection { get; set; }
        public double Size { get; set; }
        public double Opacity { get; set; }
        public double Rotation { get; set; }
        public double RotationSpeed { get; set; }
    }
}