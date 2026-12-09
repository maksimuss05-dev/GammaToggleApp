using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GammaToggleApp.Services;
using GammaToggleApp.Utils;
using GammaToggleApp.ViewModels;

namespace GammaToggleApp;

public partial class App : System.Windows.Application
{
    private SingleInstanceManager? _singleInstanceManager;
    private GammaController? _gammaController;
    private bool _isVerifyUiMode;
    private List<string>? _verifyIssues;

    protected override void OnStartup(StartupEventArgs e)
    {
        // Initialize logger FIRST, before anything else
        FileLogger.Initialize();
        var logger = FileLogger.Instance;

        try
        {
            logger.Info("Application startup initiated");
            logger.Info($"Command line args: {string.Join(" ", e.Args)}");

            // Check for --verify-ui flag
            _isVerifyUiMode = e.Args.Contains("--verify-ui", StringComparer.OrdinalIgnoreCase);
            if (_isVerifyUiMode)
            {
                logger.Info("UI verification mode enabled (--verify-ui)");
            }

            base.OnStartup(e);

            // Global exception handlers
            SetupGlobalExceptionHandlers(logger);

            if (!SingleInstanceManager.TryBecomePrimary(out _singleInstanceManager))
            {
                logger.Warn("Another instance is already running, shutting down");
                System.Windows.MessageBox.Show(
                    "Gamma Toggle уже запущен. Повторный экземпляр закрыт.",
                    "Gamma Toggle",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                Shutdown();
                return;
            }

            _gammaController = new GammaController();
            var viewModel = new MainViewModel(
                _gammaController,
                new SettingsService(),
                new AutostartManager(),
                logger);

            var window = new MainWindow(viewModel);
            MainWindow = window;

            // Handle verify-ui mode
            if (_isVerifyUiMode)
            {
                window.Loaded += async (_, _) => await RunUiVerification(window, logger);
            }

            _singleInstanceManager!.ListenForShowRequests(() =>
            {
                if (MainWindow is MainWindow mainWindow)
                {
                    mainWindow.ShowFromTray();
                }
            });

            window.Show();
            logger.Info("MainWindow shown successfully");
        }
        catch (Exception ex)
        {
            logger.Error("Fatal error during startup", ex);
            throw;
        }
    }

    private void SetupGlobalExceptionHandlers(FileLogger logger)
    {
        // UI thread exceptions
        DispatcherUnhandledException += (sender, args) =>
        {
            logger.Error("DispatcherUnhandledException", args.Exception);
            args.Handled = true;
            
            if (!_isVerifyUiMode)
            {
                System.Windows.MessageBox.Show(
                    $"Необработанная ошибка: {args.Exception.Message}\n\nПодробности записаны в app.log",
                    "Gamma Toggle - Ошибка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            Shutdown(1);
        };

        // Non-UI thread exceptions
        AppDomain.CurrentDomain.UnhandledException += (sender, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                logger.Error("AppDomain.UnhandledException", ex);
            }
            else
            {
                logger.Error($"AppDomain.UnhandledException: {args.ExceptionObject}");
            }
            
            if (!_isVerifyUiMode)
            {
                // Can't show MessageBox from non-UI thread reliably
            }
        };

        // Task exceptions
        TaskScheduler.UnobservedTaskException += (sender, args) =>
        {
            logger.Error("TaskScheduler.UnobservedTaskException", args.Exception);
            args.SetObserved();
        };
    }

    private async Task RunUiVerification(MainWindow window, FileLogger logger)
    {
        _verifyIssues = new List<string>();

        try
        {
            logger.Info("Starting UI verification...");
            
            // Wait for layout to complete
            await Task.Delay(500);
            window.UpdateLayout();
            await Task.Delay(200);

            // Check ComboBox Hotkey
            if (window.HotkeyComboBox is { } hotkeyCombo)
            {
                var bounds = GetElementBounds(hotkeyCombo, window);
                var containerBounds = GetElementBounds(hotkeyCombo.Parent as FrameworkElement, window);
                if (bounds.Height < 20 || bounds.Width < 50)
                {
                    _verifyIssues.Add($"HotkeyComboBox too small: {bounds.Width}x{bounds.Height}");
                }
                if (bounds.Bottom > containerBounds.Bottom + 2)
                {
                    _verifyIssues.Add($"HotkeyComboBox clipped by container: bottom={bounds.Bottom}, containerBottom={containerBounds.Bottom}");
                }
                logger.Debug($"HotkeyComboBox bounds: {bounds}");
            }

            // Check Shadow Boost Slider
            if (window.ShadowBoostSlider is { } shadowSlider)
            {
                var bounds = GetElementBounds(shadowSlider, window);
                if (bounds.Width < 100)
                {
                    _verifyIssues.Add($"ShadowBoostSlider too narrow: {bounds.Width}px (expected >= 120)");
                }
                logger.Debug($"ShadowBoostSlider bounds: {bounds}");
            }

            // Check Profile ListBox / tiles
            if (window.ProfilesListBox is { } profilesList)
            {
                var bounds = GetElementBounds(profilesList, window);
                if (bounds.Width < 200)
                {
                    _verifyIssues.Add($"ProfilesListBox too narrow: {bounds.Width}px");
                }
                logger.Debug($"ProfilesListBox bounds: {bounds}");
            }

            // Check bottom action buttons
            var buttons = new[] { window.SaveProfileButton, window.ApplyButton, window.ResetGammaButton, window.HideToTrayButton };
            foreach (var btn in buttons)
            {
                if (btn is { } b)
                {
                    var bounds = GetElementBounds(b, window);
                    if (bounds.Height < 30 || bounds.Width < 60)
                    {
                        _verifyIssues.Add($"Button {b.Name} too small: {bounds.Width}x{bounds.Height}");
                    }
                    logger.Debug($"Button {b.Name} bounds: {bounds}");
                }
            }

            // Take screenshot
            await TakeScreenshot(window, logger);

            if (_verifyIssues.Count == 0)
            {
                logger.Info("UI_VERIFY_OK: All elements rendered correctly");
            }
            else
            {
                logger.Error("UI_VERIFY_FAILED: " + string.Join("; ", _verifyIssues));
            }

            logger.Info("UI verification completed");
        }
        catch (Exception ex)
        {
            logger.Error("Error during UI verification", ex);
        }
        finally
        {
            Shutdown(_verifyIssues?.Count == 0 ? 0 : 1);
        }
    }

    private System.Windows.Rect GetElementBounds(FrameworkElement? element, Window window)
    {
        if (element == null) return System.Windows.Rect.Empty;
        try
        {
            var transform = element.TransformToAncestor(window);
            var point = transform.Transform(new System.Windows.Point(0, 0));
            return new System.Windows.Rect(point, new System.Windows.Size(element.ActualWidth, element.ActualHeight));
        }
        catch
        {
            return System.Windows.Rect.Empty;
        }
    }

    private async Task TakeScreenshot(MainWindow window, FileLogger logger)
    {
        try
        {
            var assetsDir = FindAssetsDirectory();
            if (assetsDir == null)
            {
                logger.Warn("assets directory not found, skipping screenshot");
                return;
            }

            var screenshotPath = Path.Combine(assetsDir, "screenshot.png");
            
            var renderTarget = new RenderTargetBitmap(
                (int)window.ActualWidth,
                (int)window.ActualHeight,
                96, 96, PixelFormats.Pbgra32);
            
            renderTarget.Render(window);
            
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(renderTarget));
            
            using var fs = new FileStream(screenshotPath, FileMode.Create);
            encoder.Save(fs);
            
            logger.Info($"Screenshot saved to: {screenshotPath}");
        }
        catch (Exception ex)
        {
            logger.Error("Failed to take screenshot", ex);
        }
    }

    private string? FindAssetsDirectory()
    {
        var baseDir = AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(baseDir, "assets"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "assets")), // repo root
            Path.GetFullPath(Path.Combine(baseDir, "..", "assets")),
        };

        foreach (var dir in candidates)
        {
            if (Directory.Exists(dir))
                return dir;
        }
        return null;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            FileLogger.Instance.Info("Application shutting down");
            _gammaController?.RestoreDefaultGamma();
            _gammaController?.Dispose();
        }
        catch (Exception ex)
        {
            FileLogger.Instance.Error("Error during shutdown", ex);
        }

        _singleInstanceManager?.Dispose();
        base.OnExit(e);
    }
}