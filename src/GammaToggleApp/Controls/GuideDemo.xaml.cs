using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using GammaToggleApp.Models;
using GammaToggleApp.Services;
using Point = System.Windows.Point;

namespace GammaToggleApp.Controls;

internal enum GuideScene { None, Gamma, Night, Profiles, Osd, Layout }

public partial class GuideDemo : System.Windows.Controls.UserControl
{
    private static readonly DependencyProperty LevelProperty = DependencyProperty.Register(
        nameof(Level), typeof(double), typeof(GuideDemo),
        new PropertyMetadata(0.5, (d, _) => ((GuideDemo)d).UpdateLevel()));
    private double Level { get => (double)GetValue(LevelProperty); set => SetValue(LevelProperty, value); }
    private readonly GuideScene _scene;
    private readonly Storyboard _loop = new() { RepeatBehavior = RepeatBehavior.Forever };
    private bool _running;
    private bool _paused;
    private BitmapSource? _landscape;

    internal GuideDemo(GuideScene scene)
    {
        InitializeComponent();
        _scene = scene;
        switch (scene)
        {
            case GuideScene.Gamma:
                Gamma.Visibility = Visibility.Visible;
                Track(this, LevelProperty, (0,0), (1.6,0), (2,1), (4,1), (4.4,0), (5.4,0));
                Track(KeyCap, Canvas.TopProperty, (0,40), (1.53,40), (1.65,46), (1.83,40), (3.93,40), (4.06,46), (4.25,40));
                break;
            case GuideScene.Night:
                Night.Visibility = NightOptions.Visibility = ColorOptions.Visibility = Visibility.Visible;
                RestoreLandscape();
                Track(this, LevelProperty, (0,.5), (1.7,.12), (2.3,.12), (5.5,.88), (6.1,.88), (7.8,.5));
                break;
            case GuideScene.Profiles:
                Profiles.Visibility = Visibility.Visible;
                Track(Desktop, OpacityProperty, (0,1), (1,1), (1.45,.35), (5,.35), (5.45,1), (6.2,1));
                Track(Game, OpacityProperty, (0,.35), (1,.35), (1.45,1), (5,1), (5.45,.35));
                Track(Shield, OpacityProperty, (0,.22), (1,.22), (1.45,.7), (3,.7), (3.22,.25), (3.5,1), (4,.7), (5,.7), (5.45,.22));
                var text = new StringAnimationUsingKeyFrames();
                foreach (var (seconds, value) in new[] { (0d,"γ = 1.85"), (3d,"Сброс игры · γ = 1.00"), (3.4,"Восстановлено · γ = 1.85"), (5d,"γ = 1.85") })
                    text.KeyFrames.Add(new DiscreteStringKeyFrame(value, TimeSpan.FromSeconds(seconds)));
                AddTrack(text, GameValue, TextBlock.TextProperty);
                break;
            case GuideScene.Osd:
                Osd.Visibility = OsdOptions.Visibility = Visibility.Visible;
                PositionToast();
                Track(Toast, OpacityProperty, (0,0), (.35,1), (1.65,1), (1.95,0), (3,0));
                break;
            case GuideScene.Layout:
                Layout.Visibility = Visibility.Visible;
                Track(Flying, Canvas.LeftProperty, (0,12), (1,12), (2.1,172), (3.6,172), (4.7,12), (5.6,12));
                Track(Flying, Canvas.TopProperty, (0,17), (.75,17), (1.05,6), (1.85,6), (2.15,17), (3.45,17), (3.75,6), (4.45,6), (4.75,17));
                foreach (var axis in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
                    Track(Lift, axis, (0,1), (.75,1), (1,1.04), (1.85,1.04), (2.15,1), (3.45,1), (3.75,1.04), (4.45,1.04), (4.75,1));
                Track(LeftCard, Canvas.TopProperty, (0,78), (1.15,78), (1.6,17), (4,17), (4.5,78));
                Track(MiddleCard, Canvas.TopProperty, (0,17), (1.35,17), (1.8,78), (3.9,78), (4.4,17));
                break;
        }
        UpdateLevel();
    }

    private void Track(DependencyObject target, DependencyProperty property, params (double Seconds, double Value)[] keys)
    {
        var animation = new DoubleAnimationUsingKeyFrames();
        foreach (var (seconds, value) in keys)
            animation.KeyFrames.Add(new SplineDoubleKeyFrame(value, TimeSpan.FromSeconds(seconds),
                new KeySpline(.3, 0, .3, 1)));
        AddTrack(animation, target, property);
    }

    private void AddTrack(Timeline animation, DependencyObject target, DependencyProperty property)
    {
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, new PropertyPath(property));
        _loop.Children.Add(animation);
    }

    private void DemoLoaded(object sender, RoutedEventArgs e)
    {
        if (!_running) Start();
    }

    private void Start()
    {
        _loop.Begin(this, true);
        _running = true;
        _paused = false;
        Playback.Content = "Приостановить";
    }

    internal void Stop()
    {
        if (_running) _loop.Remove(this);
        _running = false;
        _paused = false;
    }

    private void DemoUnloaded(object sender, RoutedEventArgs e) => Stop();

    private void TogglePlayback(object sender, RoutedEventArgs e)
    {
        if (!_running) { Start(); return; }
        if (_paused) _loop.Resume(this);
        else _loop.Pause(this);
        _paused = !_paused;
        Playback.Content = _paused ? "Продолжить" : "Приостановить";
    }

    private void UpdateLevel()
    {
        if (_scene == GuideScene.Night)
        {
            double x = 480 * Level;
            Canvas.SetLeft(Divider, x);
            AfterClip.Rect = new Rect(x, 0, 480 - x, 150);
        }
        else if (_scene == GuideScene.Gamma)
        {
            Span<ushort> ramp = stackalloc ushort[GammaRamp.Length];
            GammaRamp.Fill(ramp, 1 + .85 * Level, false, 0, ColorCorrection.Neutral);
            var points = new PointCollection(33);
            for (int i = 0; i <= 32; i++)
            {
                int index = Math.Min(255, i * 8);
                points.Add(new Point(174 + 272 * index / 255d, 124 - 100 * ramp[index] / 65535d));
            }
            points.Freeze();
            Curve.Points = points;
            GammaLabel.Text = Level < .5 ? "Гамма 1 (1.00)" : "Гамма 2 (1.85)";
            Brightness.Opacity = .05 + .22 * Level;
        }
    }

    private void SplitDown(object sender, MouseButtonEventArgs e)
    {
        var handle = (UIElement)sender;
        if (!handle.CaptureMouse()) return;
        Stop();
        Playback.Content = "Продолжить";
        SetSplit(e);
        e.Handled = true;
    }

    private void SplitMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (((UIElement)sender).IsMouseCaptured) SetSplit(e);
    }

    private void SplitUp(object sender, MouseButtonEventArgs e) => ((UIElement)sender).ReleaseMouseCapture();
    private void SetSplit(System.Windows.Input.MouseEventArgs e) => Level = Math.Clamp(e.GetPosition(Night).X / Night.ActualWidth, 0, 1);

    private void MoveToast(object sender, SelectionChangedEventArgs e) => PositionToast();

    private void PositionToast()
    {
        if (Corner is null || ScreenChoice is null) return;
        int position = Corner.SelectedIndex;
        double screenLeft = ScreenChoice.SelectedIndex == 1 ? 248 : 6;
        Canvas.SetLeft(Toast, screenLeft + (position switch { 1 or 3 => 6, 4 => 55, _ => 105 }));
        Canvas.SetTop(Toast, position is 2 or 3 ? 85 : 21);
    }

    private void RestoreLandscape(object sender, RoutedEventArgs e) => RestoreLandscape();

    private void RestoreLandscape()
    {
        if (_landscape == null)
        {
            var drawing = (DrawingImage)System.Windows.Application.LoadComponent(
                new Uri("/GammaToggleApp;component/Controls/NightLandscape.xaml", UriKind.Relative));
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen()) dc.DrawImage(drawing, new Rect(0, 0, 960, 300));
            var bitmap = new RenderTargetBitmap(960, 300, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            _landscape = bitmap;
        }
        ShowComparison(_landscape);
        Restore.Visibility = Visibility.Collapsed;
    }

    private void LoadScreenshot(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Скриншоты (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        try
        {
            ShowComparison(ReadScreenshot(dialog.FileName));
            Restore.Visibility = Visibility.Visible;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FormatException or UnauthorizedAccessException or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), "Не удалось открыть изображение. " + ex.Message,
                "Сравнение скриншота", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static BitmapSource ReadScreenshot(string path)
    {
        using var stream = File.OpenRead(path);
        var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
        int width = frame.PixelWidth, height = frame.PixelHeight;
        stream.Position = 0;
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        if (width >= height) image.DecodePixelWidth = Math.Min(width, 1200);
        else image.DecodePixelHeight = Math.Min(height, 1200);
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private void ChangeCorrection(object sender, RoutedEventArgs e)
    {
        if (Original.Source is BitmapSource source) ShowComparison(source);
    }

    private void ShowComparison(BitmapSource source)
    {
        var preset = GammaPreset.RustNvg;
        Span<ushort> ramp = stackalloc ushort[GammaRamp.Length];
        var color = Channels.IsChecked == true ? preset.Color : ColorCorrection.Neutral;
        color = color with { ShadowContrast = Haze.IsChecked == true ? preset.Color.ShadowContrast : 0 };
        GammaRamp.Fill(ramp, preset.Gamma, Boost.IsChecked == true, preset.ShadowBoostLevel, color);
        AfterLabel.Text = color == preset.Color && Boost.IsChecked == true ? "Anti-Haze + NVG" : "Своя коррекция";
        var bitmap = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int stride = bitmap.PixelWidth * 4;
        var pixels = new byte[stride * bitmap.PixelHeight];
        bitmap.CopyPixels(pixels, stride, 0);
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = (byte)(ramp[512 + pixels[i]] >> 8);
            pixels[i + 1] = (byte)(ramp[256 + pixels[i + 1]] >> 8);
            pixels[i + 2] = (byte)(ramp[pixels[i + 2]] >> 8);
        }
        var after = BitmapSource.Create(bitmap.PixelWidth, bitmap.PixelHeight, source.DpiX, source.DpiY,
            PixelFormats.Bgra32, null, pixels, stride);
        after.Freeze();
        Original.Source = source;
        Corrected.Source = after;
    }
}
