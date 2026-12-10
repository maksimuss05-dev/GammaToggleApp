using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using GammaToggleApp.Controls;
using GammaToggleApp.Models;
using GammaToggleApp.Services;
using Microsoft.Win32;
using PixelPoint = System.Drawing.Point;
using PixelRect = System.Drawing.Rectangle;
using Screen = System.Windows.Forms.Screen;

namespace GammaToggleApp;

public partial class MainWindow
{
    private const double WorkAreaFraction = 0.94;
    private const double MinimumWindowWidth = 420;
    private const double MinimumWindowHeight = 280;
    private readonly CardLayout _cardLayout;
    private DisplayInfo[] _displays = [];
    private DisplayInfo? _selectedDisplay;
    private WindowPlacement? _windowPlacement;
    private bool _refreshingDisplays;
    private bool _dashboardReady;
    private DispatcherOperation? _placementUpdate;
    private HwndSource? _sizeAndMoveSource;

    private void InitializeDashboard(AppSettings settings)
    {
        _cardLayout.Restore(settings.CardLayout);
        UiScaleSlider.Value = settings.UiScale;
        DashboardViewport.SetScale(settings.UiScale / 100.0, animate: false);
        _windowPlacement = settings.WindowPlacement;
        OsdPositionComboBox.ItemsSource = new[]
        {
            "Верхний правый", "Верхний левый", "Нижний правый", "Нижний левый", "По центру сверху"
        };
        OsdSizeComboBox.ItemsSource = new[] { "Компактный", "Обычный", "Крупный" };
        OsdPositionComboBox.SelectedIndex = (int)settings.Osd.Position;
        OsdSizeComboBox.SelectedIndex = (int)settings.Osd.Size;
        OsdDurationSlider.Value = settings.Osd.Duration;
        OsdOpacitySlider.Value = settings.Osd.Opacity;
        RefreshDisplays(settings.TargetMonitorId, topologyChanged: true);
    }

    private void StartDashboard()
    {
        RestoreWindowPlacement();
        RememberWindowPlacement();
        _dashboardReady = true;
        _cardLayout.Changed += SchedulePersistSettings;
        LocationChanged += WindowPlacement_Changed;
        SizeChanged += WindowPlacement_Changed;
        DpiChanged += WindowPlacement_Changed;
        SystemEvents.DisplaySettingsChanged += DisplaySettings_Changed;
        SystemEvents.UserPreferenceChanged += UserPreference_Changed;
    }

    private void StopDashboard()
    {
        _dashboardReady = false;
        _placementUpdate?.Abort();
        if (_sizeAndMoveSource is { IsDisposed: false } source)
        {
            source.RemoveHook(DashboardWindowMessage);
        }
        SystemEvents.DisplaySettingsChanged -= DisplaySettings_Changed;
        SystemEvents.UserPreferenceChanged -= UserPreference_Changed;
        LocationChanged -= WindowPlacement_Changed;
        SizeChanged -= WindowPlacement_Changed;
        DpiChanged -= WindowPlacement_Changed;
        _cardLayout.Changed -= SchedulePersistSettings;
        _cardLayout.Dispose();
    }

    private void RefreshDisplays(string? selectedId, bool topologyChanged)
    {
        _displays = DisplayService.Enumerate();
        var choices = new List<DisplayChoice> { new(null) };
        choices.AddRange(_displays.Select(display => new DisplayChoice(display)));
        var choice = choices.FirstOrDefault(item => item.Display is { } display &&
            string.Equals(display.Id, selectedId, StringComparison.OrdinalIgnoreCase)) ?? choices[0];

        _refreshingDisplays = true;
        try
        {
            TargetMonitorComboBox.ItemsSource = choices;
            TargetMonitorComboBox.SelectedItem = choice;
        }
        finally
        {
            _refreshingDisplays = false;
        }

        _selectedDisplay = choice.Display;
        _viewModel.ConfigureDisplays(_displays, _selectedDisplay?.DeviceName, topologyChanged);
        ShowReticle();
    }

    private void TargetMonitorComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_dashboardReady || _refreshingDisplays || TargetMonitorComboBox.SelectedItem is not DisplayChoice choice)
        {
            return;
        }

        _selectedDisplay = choice.Display;
        ShowReticle();
        _viewModel.ConfigureDisplays(_displays, _selectedDisplay?.DeviceName, topologyChanged: false);
        _viewModel.ApplyCurrentGamma();
        SchedulePersistSettings();
    }

    private void DisplaySettings_Changed(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (!_dashboardReady)
            {
                return;
            }

            var selectedId = _selectedDisplay?.Id;
            RefreshDisplays(selectedId, topologyChanged: true);
            _viewModel.ApplyCurrentGamma();
            UpdateWindowLimits(ensureVisible: true);
            if (selectedId != _selectedDisplay?.Id)
            {
                SchedulePersistSettings();
            }
        });

    private void UserPreference_Changed(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.Desktop or UserPreferenceCategory.General)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                if (_dashboardReady)
                {
                    UpdateWindowLimits(ensureVisible: true);
                }
            });
        }
    }

    private void WindowPlacement_Changed(object? sender, EventArgs e)
    {
        if (!_dashboardReady || !IsVisible || WindowState != WindowState.Normal ||
            _placementUpdate?.Status == DispatcherOperationStatus.Pending)
        {
            return;
        }

        _placementUpdate = Dispatcher.InvokeAsync(() =>
        {
            if (!_dashboardReady || !IsVisible || WindowState != WindowState.Normal)
            {
                return;
            }

            UpdateWindowLimits(ensureVisible: false);
            RememberWindowPlacement();
            SchedulePersistSettings();
        }, DispatcherPriority.Background);
    }

    private void AttachSizeAndMoveHook()
    {
        _sizeAndMoveSource = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        _sizeAndMoveSource?.AddHook(DashboardWindowMessage);
    }

    private IntPtr DashboardWindowMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int wmSizing = 0x0214;
        const int wmExitSizeMove = 0x0232;
        if (!_dashboardReady)
        {
            return IntPtr.Zero;
        }

        if (message == wmSizing)
        {
            var rect = Marshal.PtrToStructure<SizingRect>(lParam);
            var area = DisplayService.GetScreen(hwnd).WorkingArea;
            var maxHeight = (int)(area.Height * WorkAreaFraction);
            var height = Math.Clamp(rect.Bottom - rect.Top, 1, Math.Max(1, maxHeight));
            if (wParam.ToInt32() is 3 or 4 or 5)
            {
                rect.Bottom = Math.Clamp(rect.Bottom, area.Top + height, area.Bottom);
                rect.Top = rect.Bottom - height;
            }
            else
            {
                rect.Top = Math.Clamp(rect.Top, area.Top, area.Bottom - height);
                rect.Bottom = rect.Top + height;
            }
            Marshal.StructureToPtr(rect, lParam, false);
            handled = true;
            return new IntPtr(1);
        }
        else if (message == wmExitSizeMove)
        {
            Dispatcher.InvokeAsync(() =>
            {
                if (_dashboardReady)
                {
                    UpdateWindowLimits(ensureVisible: true);
                    RememberWindowPlacement();
                    SchedulePersistSettings();
                }
            }, DispatcherPriority.Background);
        }
        return IntPtr.Zero;
    }

    private void RestoreWindowPlacement()
    {
        var window = new WindowInteropHelper(this).Handle;
        var current = DisplayService.GetScreen(window);
        var saved = _windowPlacement;
        var savedScreen = saved is null ? null : FindScreen(saved);
        var target = saved is null ? current : savedScreen ?? Screen.PrimaryScreen ?? current;
        var dpi = DisplayService.DpiAt(target.Bounds.Location);
        UpdateLimits(target.WorkingArea, dpi.X, dpi.Y);
        if (saved is null && TryGetPlacement(window) is { } initial)
        {
            ResizeAndPosition(window, initial, target, center: true);
        }
        else if (saved is not null)
        {
            ResizeAndPosition(window, saved, target, center: savedScreen is null);
        }
    }

    private static Screen? FindScreen(WindowPlacement placement)
    {
        var bounds = new PixelRect(placement.X, placement.Y, placement.Width, placement.Height);
        return Screen.AllScreens.Select(screen =>
            {
                var overlap = PixelRect.Intersect(screen.WorkingArea, bounds);
                return (Screen: screen, Area: (long)overlap.Width * overlap.Height);
            })
            .Where(candidate => candidate.Area > 0)
            .DefaultIfEmpty()
            .MaxBy(candidate => candidate.Area).Screen;
    }

    private void UpdateWindowLimits(bool ensureVisible)
    {
        var window = new WindowInteropHelper(this).Handle;
        if (window == IntPtr.Zero)
        {
            return;
        }

        var screen = DisplayService.GetScreen(window);
        var dpi = GetDpiForWindow(window);
        if (dpi == 0)
        {
            dpi = 96;
        }
        UpdateLimits(screen.WorkingArea, dpi, dpi);
        if (ensureVisible && WindowState == WindowState.Normal && TryGetPlacement(window) is { } placement)
        {
            ResizeAndPosition(window, placement, screen, center: false);
        }
    }

    private void UpdateLimits(PixelRect area, uint dpiX, uint dpiY)
    {
        var maxWidth = Math.Floor(area.Width * WorkAreaFraction * 96 / dpiX);
        var maxHeight = Math.Floor(area.Height * WorkAreaFraction * 96 / dpiY);
        MinWidth = Math.Min(MinimumWindowWidth, maxWidth);
        MinHeight = Math.Min(MinimumWindowHeight, maxHeight);
        MaxWidth = maxWidth;
        MaxHeight = maxHeight;
    }

    private void ResizeAndPosition(IntPtr window, WindowPlacement placement, Screen screen, bool center)
    {
        var area = screen.WorkingArea;
        var dpi = DisplayService.DpiAt(screen.Bounds.Location);
        var maxWidth = Math.Max(1, (int)(area.Width * WorkAreaFraction));
        var maxHeight = Math.Max(1, (int)(area.Height * WorkAreaFraction));
        var width = Math.Clamp(placement.Width, Math.Min((int)(MinimumWindowWidth * dpi.X / 96), maxWidth), maxWidth);
        var height = Math.Clamp(placement.Height, Math.Min((int)(MinimumWindowHeight * dpi.Y / 96), maxHeight), maxHeight);
        var x = center ? area.Left + (area.Width - width) / 2 : Math.Clamp(placement.X, area.Left, area.Right - width);
        var y = center ? area.Top + (area.Height - height) / 2 : Math.Clamp(placement.Y, area.Top, area.Bottom - height);
        _ = SetWindowPos(window, IntPtr.Zero, x, y, width, height, 0x0004 | 0x0010);
    }

    private void RememberWindowPlacement()
    {
        if (IsVisible && WindowState == WindowState.Normal && TryGetPlacement(new WindowInteropHelper(this).Handle) is { } placement)
        {
            _windowPlacement = placement;
        }
    }

    private static WindowPlacement? TryGetPlacement(IntPtr window) =>
        DisplayService.WindowBounds(window) is { } bounds
            ? new WindowPlacement(bounds.X, bounds.Y, bounds.Width, bounds.Height)
            : null;

    private void CardGrip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) =>
        _cardLayout.GripPressed((FrameworkElement)sender, e);

    private void ResetCardLayout_Click(object sender, RoutedEventArgs e)
    {
        _cardLayout.Restore(null);
        SchedulePersistSettings();
    }

    private void UiScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_dashboardReady)
        {
            DashboardViewport.SetScale(e.NewValue / 100.0, animate: true);
            SchedulePersistSettings();
        }
    }

    private OsdSettings CaptureOsdSettings() =>
        new OsdSettings((OsdPosition)OsdPositionComboBox.SelectedIndex, OsdDurationSlider.Value,
            (OsdSize)OsdSizeComboBox.SelectedIndex, (int)OsdOpacitySlider.Value).Normalize();

    private void OsdSetting_Changed(object sender, RoutedEventArgs e)
    {
        if (_dashboardReady)
        {
            SchedulePersistSettings();
        }
    }

    private void TestOsd_Click(object sender, RoutedEventArgs e) =>
        DisplayOsd("Тест OSD · Гамма 2 (1.85)");

    private void DisplayOsd(string message) =>
        (_osdOverlay ??= new OsdOverlayWindow()).ShowMessage(message, _selectedDisplay, CaptureOsdSettings());

    private sealed record DisplayChoice(DisplayInfo? Display)
    {
        public string Label => Display?.Label ?? "Все мониторы";
        public string? Details => Display?.Details;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct SizingRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
