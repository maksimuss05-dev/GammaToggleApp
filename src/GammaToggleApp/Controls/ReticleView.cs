using System.Buffers.Binary;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GammaToggleApp.Models;
using Point = System.Windows.Point;
using Brushes = System.Windows.Media.Brushes;
using Pen = System.Windows.Media.Pen;

namespace GammaToggleApp.Controls;

public sealed class ReticleView : FrameworkElement
{
    private static readonly Geometry Heart = Geometry.Parse(
        "M0,1 C-0.24,0.72 -1,0.22 -1,-0.37 C-1,-1.03 -0.33,-1.23 0,-0.63 C0.33,-1.23 1,-1.03 1,-0.37 C1,0.22 0.24,0.72 0,1 Z");
    private static readonly Geometry Diamond = Geometry.Parse("M0,-1 L1,0 0,1 -1,0 Z");

    private static Geometry ScaleFigure(Geometry source, double radius)
    {
        var figure = source.Clone();
        figure.Transform = new ScaleTransform(radius, radius);
        return figure;
    }

    private static Rect CenteredSquare(double radius) => new(-radius, -radius, 2 * radius, 2 * radius);

    private Geometry? _geometry;
    private System.Windows.Media.Brush _brush = Brushes.White;
    private Pen? _outline;
    private BitmapSource? _image;
    private CrosshairSettings? _options;
    internal bool PhysicalPixels { get; set; }
    internal double Extent { get; private set; }

    internal void Update(CrosshairSettings options, BitmapSource? image)
    {
        _options = options;
        _image = image;
        var r = options.Design;
        var g = new GeometryGroup { FillRule = FillRule.Nonzero };
        var half = r.Thickness / 2;
        void Bar(double x, double y, double w, double h) => g.Children.Add(new RectangleGeometry(new Rect(x,y,w,h)));
        if (r.Shape is ReticleShape.Крест or ReticleShape.Т)
        {
            Bar(r.Gap, -half, r.Length, r.Thickness);
            Bar(-r.Gap-r.Length, -half, r.Length, r.Thickness);
            Bar(-half, r.Gap, r.Thickness, r.Length);
            if (r.Shape == ReticleShape.Крест) Bar(-half, -r.Gap-r.Length, r.Thickness, r.Length);
        }
        else if (r.Shape == ReticleShape.Круг)
        {
            var circle = new EllipseGeometry(new Point(), r.Length, r.Length);
            g.Children.Add(circle.GetWidenedPathGeometry(new Pen(Brushes.Black, r.Thickness)));
        }
        else if (r.Shape == ReticleShape.Шеврон)
        {
            var path = new StreamGeometry();
            using (var p = path.Open())
            {
                p.BeginFigure(new Point(-r.Length, r.Length + r.Gap), false, false);
                p.LineTo(new Point(0, r.Gap), true, false);
                p.LineTo(new Point(r.Length, r.Length + r.Gap), true, false);
            }
            g.Children.Add(path.GetWidenedPathGeometry(new Pen(Brushes.Black, r.Thickness)));
        }
        else if (r.Shape == ReticleShape.BigDot)
            g.Children.Add(new EllipseGeometry(new Point(), r.Length, r.Length));
        else if (r.Shape == ReticleShape.Square)
            g.Children.Add(new RectangleGeometry(CenteredSquare(r.Length / 2)));
        else if (r.Shape is ReticleShape.HollowSquare or ReticleShape.CircleInSquare or ReticleShape.HollowCircle)
        {
            var hole = Math.Max(0, r.Gap);
            var outer = hole + r.Thickness;
            Geometry Boundary(double radius) => r.Shape == ReticleShape.HollowCircle
                ? new EllipseGeometry(new Point(), radius, radius) : new RectangleGeometry(CenteredSquare(radius));
            g.Children.Add(new CombinedGeometry(GeometryCombineMode.Exclude, Boundary(outer), Boundary(hole)));
            if (r.Shape == ReticleShape.CircleInSquare && hole > 0)
            {
                var dotRadius = hole / 3;
                g.Children.Add(new EllipseGeometry(new Point(), dotRadius, dotRadius));
            }
        }
        else if (r.Shape == ReticleShape.Heart)
            g.Children.Add(ScaleFigure(Heart, r.Length / 2));
        else if (r.Shape == ReticleShape.Diamond)
        {
            var radius = r.Length / 2;
            var outer = ScaleFigure(Diamond, radius);
            var innerRadius = radius - r.Thickness * Math.Sqrt(2);
            g.Children.Add(r.HollowDiamond && innerRadius > 0
                ? new CombinedGeometry(GeometryCombineMode.Exclude, outer, ScaleFigure(Diamond, innerRadius)) : outer);
        }
        if (r.Shape == ReticleShape.Точка || (r.Shape < ReticleShape.BigDot && r.Dot))
            g.Children.Add(new EllipseGeometry(new Point(), half, half));
        g.Freeze();
        _geometry = g;
        _brush = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(r.Color));
        _outline = r.Outline > 0 ? new Pen(Brushes.Black, r.Outline * 2) { LineJoin = PenLineJoin.Round } : null;
        var bounds = g.GetRenderBounds(_outline);
        var radiusNeeded = bounds.IsEmpty ? 0 : Math.Max(Math.Max(-bounds.Left, bounds.Right), Math.Max(-bounds.Top, bounds.Bottom));
        Extent = image == null ? 2 * Math.Ceiling(radiusNeeded + 1) : options.PngSize + 2;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_options is not { } s) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        dc.PushTransform(new TranslateTransform(ActualWidth/2, ActualHeight/2));
        dc.PushTransform(new ScaleTransform(PhysicalPixels ? 1 / dpi.DpiScaleX : 1, PhysicalPixels ? 1 / dpi.DpiScaleY : 1));
        if (!PhysicalPixels) dc.PushTransform(new TranslateTransform(s.OffsetX, s.OffsetY));
        dc.PushOpacity(s.Opacity / 100.0 * (_image == null ? s.Design.Alpha : 1));
        if (_image is { } image)
        {
            var scale = (double)s.PngSize / Math.Max(image.PixelWidth, image.PixelHeight);
            var w = image.PixelWidth * scale;
            var h = image.PixelHeight * scale;
            dc.DrawImage(image, new Rect(-w/2, -h/2, w, h));
        }
        else
        {
            if (_outline != null) dc.DrawGeometry(Brushes.Black, _outline, _geometry);
            dc.DrawGeometry(_brush, null, _geometry);
        }
        dc.Pop();
        if (!PhysicalPixels) dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    internal static BitmapSource ReadPng(string path)
    {
        using var stream = File.OpenRead(path);
        Span<byte> header = stackalloc byte[24];
        stream.ReadExactly(header);
        ReadOnlySpan<byte> signature = [137,80,78,71,13,10,26,10];
        var width = BinaryPrimitives.ReadUInt32BigEndian(header[16..]);
        var height = BinaryPrimitives.ReadUInt32BigEndian(header[20..]);
        if (!header[..8].SequenceEqual(signature) || width == 0 || height == 0 ||
            (ulong)width * height > 16777216 || stream.Length > 32 * 1024 * 1024)
            throw new InvalidDataException("Выберите PNG до 16 мегапикселей и 32 МБ.");
        stream.Position = 0;
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        if (width >= height) bitmap.DecodePixelWidth = (int)Math.Min(width, 256);
        else bitmap.DecodePixelHeight = (int)Math.Min(height, 256);
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }
}
