using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using WpfPoint = System.Windows.Point;

namespace GammaToggleApp.Controls;

public enum SnowDirection
{
    TopToBottom,
    BottomToTop,
    LeftToRight,
    RightToLeft,
    DiagonalTopLeftToBottomRight
}

public sealed class SnowOverlayCanvas : FrameworkElement
{
    private const double SwayAngle = 0.105;
    private static readonly (Geometry Circle, Geometry Heart, Geometry Star, Geometry Spark) Shapes = CreateShapes();
    private readonly VisualCollection _visuals;
    private readonly List<Particle> _particles = [];
    private SolidColorBrush _brush = CreateBrush(Colors.White);
    private string _shape = "Снежинки";
    private SnowDirection _direction;
    private double _scale = 1;
    private double _speed = 1;
    private double _sway = 1;
    private double _frameInterval = 1.0 / 60;
    private double _frameDue;
    private long _lastFrame;
    private bool _paused;
    private bool _rendering;

    public SnowOverlayCanvas()
    {
        _visuals = new VisualCollection(this);
        ClipToBounds = true;
        IsHitTestVisible = false;
        Loaded += (_, _) => UpdateSubscription();
        Unloaded += (_, _) => Stop();
        IsVisibleChanged += (_, _) => UpdateSubscription();
        SizeChanged += (_, _) =>
        {
            if (_rendering)
            {
                FitParticleCount();
            }
        };
    }

    protected override int VisualChildrenCount => _visuals.Count;

    protected override Visual GetVisualChild(int index) => _visuals[index];

    public void SetPaused(bool paused)
    {
        _paused = paused;
        UpdateSubscription();
    }

    public void SetRefreshRate(string rate)
    {
        _frameInterval = rate switch
        {
            "Выкл" => double.PositiveInfinity,
            "30 Гц" => 1.0 / 30,
            "120 Гц" => 1.0 / 120,
            "144 Гц" => 1.0 / 144,
            "165 Гц" => 1.0 / 165,
            "240 Гц" => 1.0 / 240,
            "360 Гц" => 1.0 / 360,
            "540 Гц" => 1.0 / 540,
            _ => 1.0 / 60
        };
        _frameDue = 0;
        UpdateSubscription();
    }

    public void SetSnowColor(string colorName)
    {
        var color = colorName switch
        {
            "Голубой лед" => Color.FromRgb(0x64, 0xB5, 0xF6),
            "Золотой" => Color.FromRgb(0xFF, 0xD7, 0x00),
            "Фиолетовый" => Color.FromRgb(0xBA, 0x68, 0xC8),
            "Малиновый" => Color.FromRgb(0xE9, 0x1E, 0x63),
            "Изумрудный" => Color.FromRgb(0x4C, 0xAF, 0x50),
            _ => Colors.White
        };

        if (_brush.Color != color)
        {
            _brush = CreateBrush(color);
            RedrawParticles();
        }
    }

    public void SetSnowShape(string shape)
    {
        if (_shape != shape)
        {
            _shape = shape;
            RedrawParticles();
        }
    }

    public void SetSnowScale(double scale) => _scale = Math.Clamp(scale, 0.5, 2.5);

    public void SetSnowSpeed(double speed) => _speed = Math.Clamp(speed, 0.5, 2.0);

    public void SetSnowSway(double sway) => _sway = Math.Clamp(sway, 0.0, 2.0);

    public void SetSnowDirection(SnowDirection direction)
    {
        if (_direction == direction)
        {
            return;
        }

        _direction = direction;
        foreach (var particle in _particles)
        {
            Respawn(particle, initial: true);
        }
    }

    private void UpdateSubscription()
    {
        if (IsLoaded && IsVisible && !_paused && double.IsFinite(_frameInterval))
        {
            if (!_rendering)
            {
                _rendering = true;
                _lastFrame = 0;
                _frameDue = 0;
                FitParticleCount();
                CompositionTarget.Rendering += RenderFrame;
            }
        }
        else
        {
            Stop();
        }
    }

    private void Stop()
    {
        if (!_rendering)
        {
            return;
        }

        CompositionTarget.Rendering -= RenderFrame;
        _rendering = false;
        _visuals.Clear();
        _particles.Clear();
    }

    private void FitParticleCount()
    {
        var count = ActualWidth > 0 && ActualHeight > 0
            ? Math.Clamp((int)(ActualWidth * ActualHeight / 50000), 30, 150)
            : 0;
        while (_particles.Count > count)
        {
            _particles.RemoveAt(_particles.Count - 1);
            _visuals.RemoveAt(_visuals.Count - 1);
        }
        while (_particles.Count < count)
        {
            var particle = new Particle();
            Respawn(particle, initial: true);
            Advance(particle, 0);
            DrawParticle(particle);
            _particles.Add(particle);
            _visuals.Add(particle.Visual);
        }
    }

    private void RenderFrame(object? sender, EventArgs e)
    {
        var timestamp = Stopwatch.GetTimestamp();
        var seconds = timestamp / (double)Stopwatch.Frequency;
        if (seconds + 0.0005 < _frameDue)
        {
            return;
        }

        var delta = _lastFrame == 0 ? 0 : Math.Min((timestamp - _lastFrame) / (double)Stopwatch.Frequency, 0.1);
        _frameDue = seconds - _frameDue >= _frameInterval ? seconds + _frameInterval : _frameDue + _frameInterval;
        _lastFrame = timestamp;

        foreach (var particle in _particles)
        {
            Advance(particle, delta);
        }
    }

    private void Advance(Particle particle, double delta)
    {
        var distance = particle.Speed * _speed * delta;
        particle.Phase += particle.Frequency * delta * Math.Tau;
        var sway = particle.Amplitude * _sway * Math.Sin(particle.Phase);
        switch (_direction)
        {
            case SnowDirection.TopToBottom:
                particle.Y += distance;
                break;
            case SnowDirection.BottomToTop:
                particle.Y -= distance;
                break;
            case SnowDirection.LeftToRight:
                particle.X += distance;
                break;
            case SnowDirection.RightToLeft:
                particle.X -= distance;
                break;
            case SnowDirection.DiagonalTopLeftToBottomRight:
                particle.X += distance;
                particle.Y += distance * 0.84;
                break;
        }

        var size = particle.Size * _scale;
        var outside = _direction switch
        {
            SnowDirection.TopToBottom => particle.Y > ActualHeight + size,
            SnowDirection.BottomToTop => particle.Y < -size,
            SnowDirection.LeftToRight => particle.X > ActualWidth + size,
            SnowDirection.RightToLeft => particle.X < -size,
            _ => particle.X > ActualWidth + size || particle.Y > ActualHeight + size
        };
        if (outside)
        {
            Respawn(particle, initial: false);
        }

        var (offsetX, offsetY) = _direction switch
        {
            SnowDirection.TopToBottom or SnowDirection.BottomToTop => (sway, 0.0),
            SnowDirection.LeftToRight or SnowDirection.RightToLeft => (0.0, sway),
            _ => (sway * 0.643, sway * -0.766)
        };
        var rotation = Math.Sin(particle.Phase * 0.5) * SwayAngle;
        var (scaleX, scaleY, angle) = _shape switch
        {
            "Сердечки" => (1.8, 1.8, rotation),
            "Звездочки" => (2.2, 2.2, rotation),
            "Искры" => (1.5, 3.0, SparkAngle(_direction) + rotation),
            _ => (1.0, 1.0, 0.0)
        };

        var cos = angle == 0 ? 1 : Math.Cos(angle);
        var sin = angle == 0 ? 0 : Math.Sin(angle);
        var width = scaleX * size;
        var height = scaleY * size;
        particle.Transform.Matrix = new Matrix(width * cos, width * sin, -height * sin, height * cos,
            particle.X + offsetX, particle.Y + offsetY);
    }

    private void Respawn(Particle particle, bool initial)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        var random = Random.Shared;
        var size = particle.Size;
        // Starting particles are scattered across the screen to avoid a blank first frame.
        particle.X = random.NextDouble() * width;
        particle.Y = random.NextDouble() * height;
        if (!initial)
        {
            switch (_direction)
            {
                case SnowDirection.TopToBottom: particle.Y = -size; break;
                case SnowDirection.BottomToTop: particle.Y = height + size; break;
                case SnowDirection.LeftToRight: particle.X = -size; break;
                case SnowDirection.RightToLeft: particle.X = width + size; break;
                default:
                    if (random.Next(2) == 0)
                    {
                        particle.X = -size;
                    }
                    else
                    {
                        particle.Y = -size;
                    }
                    break;
            }
        }

        particle.Phase = random.NextDouble() * Math.Tau;
    }

    private void RedrawParticles()
    {
        foreach (var particle in _particles)
        {
            DrawParticle(particle);
        }
    }

    private void DrawParticle(Particle particle)
    {
        var geometry = _shape switch
        {
            "Сердечки" => Shapes.Heart,
            "Звездочки" => Shapes.Star,
            "Искры" => Shapes.Spark,
            _ => Shapes.Circle
        };
        using var drawing = particle.Visual.RenderOpen();
        drawing.DrawGeometry(_brush, null, geometry);
    }

    private static double SparkAngle(SnowDirection direction) => direction switch
    {
        SnowDirection.LeftToRight or SnowDirection.RightToLeft => Math.PI / 2,
        SnowDirection.DiagonalTopLeftToBottomRight => -50 * Math.PI / 180,
        _ => 0
    };

    private static SolidColorBrush CreateBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static (Geometry, Geometry, Geometry, Geometry) CreateShapes()
    {
        var circle = new EllipseGeometry(new WpfPoint(), 1, 1);
        circle.Freeze();

        var heart = new StreamGeometry();
        using (var ctx = heart.Open())
        {
            ctx.BeginFigure(new System.Windows.Point(0, -0.3), true, true);
            ctx.BezierTo(
                new System.Windows.Point(-0.45, -0.6),  // control 1: left-top
                new System.Windows.Point(-0.75, -0.1),  // control 2: left-middle
                new System.Windows.Point(0, 0.6),       // end: bottom point
                true, false);
            ctx.BezierTo(
                new System.Windows.Point(0.75, -0.1),   // control 1: right-middle
                new System.Windows.Point(0.45, -0.6),   // control 2: right-top
                new System.Windows.Point(0, -0.3),      // end: top center
                true, false);
        }
        heart.Freeze();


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


        var spark = new StreamGeometry();
        using (var ctx = spark.Open())
        {
            ctx.BeginFigure(new System.Windows.Point(0, -0.5), true, true);
            ctx.BezierTo(new System.Windows.Point(-0.15, -0.3), new System.Windows.Point(-0.25, -0.1), new System.Windows.Point(-0.15, 0.1), true, false);
            ctx.BezierTo(new System.Windows.Point(-0.1, 0.3), new System.Windows.Point(0, 0.4), new System.Windows.Point(0, 0.5), true, false);
            ctx.BezierTo(new System.Windows.Point(0, 0.4), new System.Windows.Point(0.1, 0.3), new System.Windows.Point(0.15, 0.1), true, false);
            ctx.BezierTo(new System.Windows.Point(0.25, -0.1), new System.Windows.Point(0.15, -0.3), new System.Windows.Point(0, -0.5), true, false);
        }
        spark.Freeze();
        return (circle, heart, star, spark);
    }

    private sealed class Particle
    {
        internal Particle()
        {
            var random = Random.Shared;
            Size = random.NextDouble() * 3 + 1.5;
            Speed = random.NextDouble() * 30 + 15;
            Amplitude = random.NextDouble() * 15 + 5;
            Frequency = random.NextDouble() * 0.5 + 0.3;
            Visual = new DrawingVisual { Transform = Transform, Opacity = random.NextDouble() * 0.4 + 0.2 };
        }

        internal DrawingVisual Visual { get; }
        internal MatrixTransform Transform { get; } = new();
        internal double X { get; set; }
        internal double Y { get; set; }
        internal double Phase { get; set; }
        internal double Size { get; }
        internal double Speed { get; }
        internal double Amplitude { get; }
        internal double Frequency { get; }
    }
}
