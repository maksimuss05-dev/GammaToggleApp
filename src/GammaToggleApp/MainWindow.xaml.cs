using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using GammaToggleApp.Controls;
using GammaToggleApp.Models;
using GammaToggleApp.Services;
using GammaToggleApp.ViewModels;

namespace GammaToggleApp;

public partial class MainWindow : Window
{
    private static readonly TimeSpan PreviewDebounce = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan SaveDebounce = TimeSpan.FromMilliseconds(600);

    // Win32 API для нативных скругленных углов Windows 11
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    [DllImport("dwmapi.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly MainViewModel _viewModel;
    private readonly HotkeyManager _hotkeyManager = new();
    private readonly TrayManager _trayManager = new();
    private readonly GammaReapplyScheduler _reapplyScheduler;
    private readonly SystemMonitorService _systemMonitor = new();
    private readonly DispatcherTimer _previewTimer = new();
    private readonly DispatcherTimer _saveTimer = new();
    private readonly UpdateService _updateService = new();
    private readonly CancellationTokenSource _updateCancellation = new();

    private ForegroundWatcher? _foregroundWatcher;
    private DispatcherOperation? _foregroundUpdate;
    private DispatcherOperation? _curveUpdate;
    private bool _uiActive;
    private bool _foregroundNeedsLock;
    private HotkeyDefinition _configuredGammaHotkey = new();
    private HotkeyDefinition _configuredCornerBoostHotkey = new() { Key = Key.None };
    private bool _isExitRequested;
    private bool _isSyncingGammaUi;
    private OsdOverlayWindow? _osdOverlay;
    private bool? _previewFirstGamma;
    private ProfileItemViewModel? _subscribedProfile;

    public MainWindow(MainViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        _cardLayout = new CardLayout(CardsBoard, DraggedCardLayer, LeftCards, MiddleCards, RightCards);
        DataContext = _viewModel;

        _reapplyScheduler = new GammaReapplyScheduler(() =>
        {
            if (_foregroundWatcher?.IsActive != true)
            {
                RefreshForeground();
            }
            if (ShouldReapplyGamma)
            {
                _viewModel.RefreshCurrentGamma();
            }
        });

        InitializeUi();
        InitializeTray();
        InitializeTimers();

        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
        _viewModel.TrayPresentationChanged += SyncTrayPresentation;
        _viewModel.GameOsdRequested += ShowGameOsd;

        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
        Closed += MainWindow_Closed;
        StateChanged += MainWindow_StateChanged;
        IsVisibleChanged += (_, _) => SyncUiActivity();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        UpdateWindowLimits(ensureVisible: false);
        AttachSizeAndMoveHook();

        // Включаем нативные скругленные углы Windows 11 (DWM)
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            var preference = DWMWCP_ROUND;
            DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(int));
        }
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.StatusMessage):
                if (_uiActive)
                {
                    StatusTextBlock.Text = _viewModel.StatusMessage;
                }
                SyncTrayIndicator();
                _trayManager.UpdateTrayText(_viewModel.TrayHint);
                break;
            case nameof(MainViewModel.SelectedProfile):
                SyncBassEditor();
                if (_uiActive)
                {
                    SyncEditorFromSelectedProfile();
                }
                break;
            case nameof(MainViewModel.IsEnabled):
                RefreshGameTools();
                ConfigureLockTimer();
                QueueForegroundCheck();
                break;
            case nameof(MainViewModel.CanDeleteProfile):
                DeleteProfileButton.IsEnabled = _viewModel.CanDeleteProfile;
                break;
        }
    }

    private void InitializeUi()
        {
            for (var i = 1; i <= 12; i++)
            {
                HotkeyComboBox.Items.Add($"F{i}");
                CornerBoostHotkeyComboBox.Items.Add($"F{i}");
            }
            CornerBoostHotkeyComboBox.Items.Add("None");

            // Populate theme combo box
            foreach (var theme in ThemeManager.Instance.AvailableThemes)
            {
                ThemeComboBox.Items.Add(theme.Name);
            }

            // Populate accent combo box
            foreach (var accent in ThemeManager.AccentOptions)
            {
                AccentComboBox.Items.Add(accent);
            }

            SnowComboBox.ItemsSource = snowRates;
            SnowColorComboBox.ItemsSource = snowColors;
            SnowShapeComboBox.ItemsSource = snowShapes;
            SnowDirectionComboBox.ItemsSource = snowDirections;
            SnowScaleComboBox.ItemsSource = snowScales;

            GammaPresetComboBox.ItemsSource = GammaPreset.All;
            var settings = _viewModel.LoadSettings();
            ApplySettingsToControls(settings);
            InitializeDashboard(settings);
            InitializeGameTools(settings);

            // Initialize system monitor
            _systemMonitor.StatsUpdated += OnSystemStatsUpdated;
            SnowCanvas.SetPaused(true);

            GammaOneSlider.ValueChanged += (_, _) =>
            OnGammaSliderChanged(GammaOneSlider, GammaOneTextBox, isFirstGamma: true);
        GammaTwoSlider.ValueChanged += (_, _) =>
            OnGammaSliderChanged(GammaTwoSlider, GammaTwoTextBox, isFirstGamma: false);
        ShadowBoostSlider.ValueChanged += (_, _) =>
            OnShadowBoostSliderChanged();

        StatusTextBlock.Text = _viewModel.StatusMessage;
        DeleteProfileButton.IsEnabled = _viewModel.CanDeleteProfile;
        SyncEditorFromSelectedProfile();
        SyncTrayPresentation();
    }

        private void ApplySettingsToControls(AppSettings settings)
        {
            _configuredGammaHotkey = _viewModel.CreateHotkeyFromSettings(settings);
            _configuredCornerBoostHotkey = _viewModel.CreateCornerBoostHotkeyFromSettings(settings);
            CtrlCheckBox.IsChecked = settings.UseCtrl;
            AltCheckBox.IsChecked = settings.UseAlt;
            ShiftCheckBox.IsChecked = settings.UseShift;
            WinCheckBox.IsChecked = settings.UseWin;
            HotkeyComboBox.SelectedItem = settings.HotkeyKey;
            AutostartCheckBox.IsChecked = settings.Autostart;
            MinimizeToTrayCheckBox.IsChecked = settings.MinimizeToTray;
            GammaLockCheckBox.IsChecked = settings.GammaLockEnabled;
            SmoothFadeCheckBox.IsChecked = settings.SmoothGammaTransition;
            ShowGameOsdCheckBox.IsChecked = settings.ShowGameOsd;

            // Corner Boost hotkey
            CornerBoostCtrlCheckBox.IsChecked = settings.CornerBoostUseCtrl;
            CornerBoostAltCheckBox.IsChecked = settings.CornerBoostUseAlt;
            CornerBoostShiftCheckBox.IsChecked = settings.CornerBoostUseShift;
            CornerBoostWinCheckBox.IsChecked = settings.CornerBoostUseWin;
            CornerBoostHotkeyComboBox.SelectedItem = settings.CornerBoostHotkeyKey;

            var themeIndex = ThemeManager.Instance.AvailableThemes.ToList().FindIndex(t => t.Key == settings.Theme);
            ThemeComboBox.SelectedIndex = themeIndex >= 0 ? themeIndex : 0;

            var accentIndex = ThemeManager.AccentOptions.ToList().FindIndex(a => a == settings.AccentOverride);
            AccentComboBox.SelectedIndex = accentIndex >= 0 ? accentIndex : 0;

            var snowIndex = Array.IndexOf(snowRates, settings.SnowRefreshRate);
            SnowComboBox.SelectedIndex = snowIndex >= 0 ? snowIndex : 1; // Default to "60 Гц"

            var snowColorIndex = Array.IndexOf(snowColors, settings.SnowColor);
            SnowColorComboBox.SelectedIndex = snowColorIndex >= 0 ? snowColorIndex : 0; // Default to "Белый"

            var snowShapeIndex = Array.IndexOf(snowShapes, settings.SnowShape);
            SnowShapeComboBox.SelectedIndex = snowShapeIndex >= 0 ? snowShapeIndex : 0; // Default to "Снежинки"

            var snowScaleIndex = Array.IndexOf(snowScales, GetSnowScaleDisplayName(settings.SnowScale));
            SnowScaleComboBox.SelectedIndex = snowScaleIndex >= 0 ? snowScaleIndex : 1; // Default to "Обычные (1.0x)"

            var snowDirectionIndex = Array.IndexOf(snowDirections, settings.SnowDirection);
            SnowDirectionComboBox.SelectedIndex = snowDirectionIndex >= 0 ? snowDirectionIndex : 0; // Default to "Сверху вниз"

            SnowSpeedSlider.Value = settings.SnowSpeed;
            SnowSpeedValueText.Text = $"{settings.SnowSpeed:F1}x";

            SnowSwaySlider.Value = settings.SnowSway;
            SnowSwayValueText.Text = settings.SnowSway <= 0 ? "Выкл" : $"{settings.SnowSway:F1}x";

            // Apply snow settings to canvas directly
            SnowCanvas.SetRefreshRate(settings.SnowRefreshRate);
            SnowCanvas.SetSnowColor(settings.SnowColor);
            SnowCanvas.SetSnowShape(settings.SnowShape);
            SnowCanvas.SetSnowScale(settings.SnowScale);
            SnowCanvas.SetSnowDirection(Enum.Parse<SnowDirection>(settings.SnowDirection switch
            {
                "Сверху вниз" => "TopToBottom",
                "Снизу вверх" => "BottomToTop",
                "Слева направо" => "LeftToRight",
                "Справа налево" => "RightToLeft",
                "По диагонали ↘" => "DiagonalTopLeftToBottomRight",
                _ => "TopToBottom"
            }));
            SnowCanvas.SetSnowSpeed(settings.SnowSpeed);
            SnowCanvas.SetSnowSway(settings.SnowSway);
        }

        private static string GetSnowScaleDisplayName(double scale)
        {
            return scale switch
            {
                <= 0.65 => "Мелкие (0.6x)",
                <= 1.25 => "Обычные (1.0x)",
                <= 1.75 => "Крупные (1.5x)",
                _ => "Очень крупные (2.0x)"
            };
        }

        private static readonly string[] snowRates = { "Выкл", "30 Гц", "60 Гц", "120 Гц", "144 Гц", "165 Гц", "240 Гц", "360 Гц", "540 Гц" };
        private static readonly string[] snowColors = { "Белый", "Голубой лед", "Золотой", "Фиолетовый", "Малиновый", "Изумрудный" };
        private static readonly string[] snowShapes = { "Снежинки", "Сердечки", "Звездочки", "Искры" };
        private static readonly string[] snowScales = { "Мелкие (0.6x)", "Обычные (1.0x)", "Крупные (1.5x)", "Очень крупные (2.0x)" };
        private static readonly double[] snowScaleValues = { 0.6, 1.0, 1.5, 2.0 };
        private static readonly string[] snowDirections = { "Сверху вниз", "Снизу вверх", "Слева направо", "Справа налево", "По диагонали ↘" };

    private void InitializeTray()
    {
        _trayManager.EnabledChanged += (_, enabled) =>
        {
            _viewModel.SetEnabled(enabled);
            SyncTrayPresentation();
        };

        _trayManager.ExitRequested += (_, _) =>
        {
            _isExitRequested = true;
            Close();
        };

        _trayManager.OpenRequested += (_, _) => ShowFromTray();
        _trayManager.ProfileSelected += (_, profileId) =>
        {
            _viewModel.ActivateProfile(profileId, apply: true);
            SchedulePersistSettings();
        };
        _trayManager.NextProfileRequested += async (_, _) =>
        {
            await _viewModel.ToggleActiveProfileGammaAsync();
            SchedulePersistSettings();
        };
        _trayManager.ResetGammaRequested += (_, _) => _viewModel.ResetToDefaultGamma();
    }

    private void InitializeTimers()
    {
        _previewTimer.Interval = PreviewDebounce;
        _previewTimer.Tick += (_, _) =>
        {
            _previewTimer.Stop();
            if (_previewFirstGamma is { } isFirst)
            {
                _viewModel.PreviewProfile(isFirst);
            }
        };

        _saveTimer.Interval = SaveDebounce;
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            PersistSettingsFromUi();
        };

    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= MainWindow_Loaded;
        StartDashboard();
        var foregroundWatcher = new ForegroundWatcher(QueueForegroundCheck);
        _foregroundWatcher = foregroundWatcher;
        ConfigureLockTimer();
        SyncUiActivity();
        WireHotkeyPressed();
        var gammaResult = _hotkeyManager.RegisterGamma(this, _configuredGammaHotkey);
        _viewModel.SetActiveHotkey(_hotkeyManager.RegisteredGamma);
        if (!gammaResult.Success)
        {
            ReportHotkeyError(gammaResult.ErrorMessage);
        }

        if (_configuredCornerBoostHotkey.Key != Key.None)
        {
            var boostResult = _hotkeyManager.RegisterCornerBoost(this, _configuredCornerBoostHotkey);
            if (!boostResult.Success)
            {
                ReportHotkeyError(boostResult.ErrorMessage);
            }
        }

        StartGameTools();
        _viewModel.ApplyCurrentGamma();
        SyncTrayPresentation();
        InvalidateGammaCurve();
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        _cardLayout.FinishGesture();
        if (!_isExitRequested)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        RememberWindowPlacement();
    }

    private void MainWindow_Closed(object? sender, EventArgs e)
    {
        _isExitRequested = true;
        _hotkeyManager.Dispose();
        if (_dashboardReady)
        {
            try
            {
                PersistSettingsFromUi();
            }
            catch (Exception ex)
            {
                Utils.FileLogger.Instance.Error("Could not save settings on exit", ex);
            }
        }

        StopGameTools();
        StopDashboard();
        UnsubscribeProfile(_subscribedProfile);
        _previewTimer.Stop();
        _saveTimer.Stop();
        _reapplyScheduler.Dispose();
        _foregroundUpdate?.Abort();
        _curveUpdate?.Abort();
        _foregroundWatcher?.Dispose();
        _updateCancellation.Cancel();
        _updateCancellation.Dispose();
        _viewModel.GameOsdRequested -= ShowGameOsd;
        _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        _viewModel.TrayPresentationChanged -= SyncTrayPresentation;
        _systemMonitor.StatsUpdated -= OnSystemStatsUpdated;
        _osdOverlay?.Close();
        _trayManager.Dispose();
        _systemMonitor.Dispose();
        _viewModel.Dispose();
    }

    private void SaveProfileButton_Click(object sender, RoutedEventArgs e)
    {
        if (TryApplyFromUi())
        {
            _trayManager.ShowBalloon("Gamma Toggle", "Профиль сохранён");
        }
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e) => TryApplyFromUi();

    private void ResetGammaButton_Click(object sender, RoutedEventArgs e) => _viewModel.ResetToDefaultGamma();

    private void AddProfileButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.AddProfile();
        SyncEditorFromSelectedProfile();
        SchedulePersistSettings();
    }

    private void SmoothFade_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.SmoothGammaTransition = SmoothFadeCheckBox.IsChecked == true;
        SchedulePersistSettings();
    }

    private void CopyCode_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedProfile is not { } profile) return;
        CommitEditorFields();
        try
        {
            System.Windows.Clipboard.SetText(ProfileCode.Encode(profile.ToModel()));
            StatusTextBlock.Text = "Код профиля скопирован";
        }
        catch (ExternalException)
        {
            StatusTextBlock.Text = "Буфер обмена занят. Повторите копирование.";
        }
    }

    private void PasteCode_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var profile = ProfileCode.Decode(System.Windows.Clipboard.GetText());
            _viewModel.AddProfile(profile);
            SchedulePersistSettings();
            StatusTextBlock.Text = $"Добавлен профиль «{profile.Name}»";
        }
        catch (Exception ex) when (ex is FormatException or System.Text.Json.JsonException)
        {
            StatusTextBlock.Text = "В буфере обмена нет корректного кода GT1.";
        }
        catch (ExternalException)
        {
            StatusTextBlock.Text = "Буфер обмена занят. Повторите вставку.";
        }
    }

    private void DeleteProfileButton_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedProfile is not { } profile)
        {
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            $"Удалить профиль «{profile.Name}»?",
            "Gamma Toggle",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        if (!_viewModel.TryDeleteProfile(profile, out var error))
        {
            StatusTextBlock.Text = error;
            return;
        }

        SyncEditorFromSelectedProfile();
        SchedulePersistSettings();
    }

    private void ActivateProfileButton_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedProfile is null)
        {
            return;
        }

        CommitEditorFields();
        _viewModel.CommitSelectedProfileEdits();
        _viewModel.ActivateProfile(_viewModel.SelectedProfile, apply: true);
        SchedulePersistSettings();
    }

    private void ProfilesListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_uiActive)
        {
            SyncEditorFromSelectedProfile();
        }
    }

    private void ProfilesListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel.SelectedProfile is null)
        {
            return;
        }

        CommitEditorFields();
        _viewModel.ActivateProfile(_viewModel.SelectedProfile, apply: true);
        SchedulePersistSettings();
    }

    private void ProfileNameTextBox_LostFocus(object sender, RoutedEventArgs e) => CommitProfileName();

    private void ProfileNameTextBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        CommitProfileName();
        e.Handled = true;
    }

    private void GammaOneTextBox_LostFocus(object sender, RoutedEventArgs e) =>
        CommitGammaTextBox(GammaOneTextBox, GammaOneSlider, isFirstGamma: true);

    private void GammaTwoTextBox_LostFocus(object sender, RoutedEventArgs e) =>
        CommitGammaTextBox(GammaTwoTextBox, GammaTwoSlider, isFirstGamma: false);

    private void GammaTextBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        if (ReferenceEquals(sender, GammaOneTextBox))
        {
            CommitGammaTextBox(GammaOneTextBox, GammaOneSlider, isFirstGamma: true);
        }
        else if (ReferenceEquals(sender, GammaTwoTextBox))
        {
            CommitGammaTextBox(GammaTwoTextBox, GammaTwoSlider, isFirstGamma: false);
        }

        e.Handled = true;
    }

    private bool TryApplyFromUi()
    {
        if (BuildHotkeyFromUi() is not { } gamma)
        {
            StatusTextBlock.Text = "Ошибка: выберите хоткей гаммы";
            return false;
        }

        var cornerBoost = BuildCornerBoostHotkeyFromUi() ?? new HotkeyDefinition { Key = Key.None };
        var result = _hotkeyManager.RegisterHotkeys(this, gamma, cornerBoost);
        _viewModel.SetActiveHotkey(_hotkeyManager.RegisteredGamma);
        if (!result.Success)
        {
            ReportHotkeyError(result.ErrorMessage);
            return false;
        }

        _configuredGammaHotkey = gamma;
        _configuredCornerBoostHotkey = cornerBoost;
        CommitEditorFields();
        _viewModel.CommitSelectedProfileEdits();
        _viewModel.SetAutostart(AutostartCheckBox.IsChecked == true);
        PersistSettingsFromUi();
        return true;
    }

    private void ReportHotkeyError(string? error)
    {
        var message = error ?? "Ошибка регистрации хоткея";
        _viewModel.OnHotkeyRegistrationFailed(message);
        System.Windows.MessageBox.Show(this, message, "Gamma Toggle — Ошибка хоткея", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private HotkeyDefinition? BuildHotkeyFromUi() =>
        _viewModel.TryBuildHotkey(
            CtrlCheckBox.IsChecked == true,
            AltCheckBox.IsChecked == true,
            ShiftCheckBox.IsChecked == true,
            WinCheckBox.IsChecked == true,
            HotkeyComboBox.SelectedItem as string,
            out _);

    private HotkeyDefinition? BuildCornerBoostHotkeyFromUi() =>
        _viewModel.TryBuildHotkey(
            CornerBoostCtrlCheckBox.IsChecked == true,
            CornerBoostAltCheckBox.IsChecked == true,
            CornerBoostShiftCheckBox.IsChecked == true,
            CornerBoostWinCheckBox.IsChecked == true,
            CornerBoostHotkeyComboBox.SelectedItem as string,
            out _);

        private void PersistSettingsFromUi()
        {
            var theme = ThemeManager.Instance.GetCurrentTheme().Key;
            var snowRate = SnowComboBox.SelectedItem as string ?? "60 Гц";
            var snowColor = SnowColorComboBox.SelectedItem as string ?? "Белый";
            var snowShape = SnowShapeComboBox.SelectedItem as string ?? "Снежинки";
            var snowScaleIndex = SnowScaleComboBox.SelectedIndex;
            var snowScale = (snowScaleIndex >= 0 && snowScaleIndex < snowScaleValues.Length) ? snowScaleValues[snowScaleIndex] : 1.0;
            var snowDirection = SnowDirectionComboBox.SelectedItem as string ?? "Сверху вниз";
            var snowSpeed = SnowSpeedSlider.Value;
            var snowSway = SnowSwaySlider.Value;
            var gammaModifiers = _configuredGammaHotkey.Modifiers;
            var cornerBoostModifiers = _configuredCornerBoostHotkey.Modifiers;
            var settings = _viewModel.CaptureSettings(
                gammaModifiers.HasFlag(ModifierKeys.Control),
                gammaModifiers.HasFlag(ModifierKeys.Alt),
                gammaModifiers.HasFlag(ModifierKeys.Shift),
                gammaModifiers.HasFlag(ModifierKeys.Windows),
                _configuredGammaHotkey.Key.ToString(),
                AutostartCheckBox.IsChecked == true,
                MinimizeToTrayCheckBox.IsChecked == true,
                GammaLockCheckBox.IsChecked == true,
                ShowGameOsdCheckBox.IsChecked == true,
                theme,
                AccentComboBox.SelectedItem as string ?? "По теме",
                snowRate,
                snowColor,
                snowShape,
                snowScale,
                snowDirection,
                snowSpeed,
                snowSway,
                cornerBoostModifiers.HasFlag(ModifierKeys.Control),
                cornerBoostModifiers.HasFlag(ModifierKeys.Alt),
                cornerBoostModifiers.HasFlag(ModifierKeys.Shift),
                cornerBoostModifiers.HasFlag(ModifierKeys.Windows),
                _configuredCornerBoostHotkey.Key.ToString());
            settings.TargetMonitorId = _selectedDisplay?.Id;
            settings.WindowPlacement = _windowPlacement;
            settings.CardLayout = _cardLayout.Capture();
            settings.UiScale = (int)UiScaleSlider.Value;
            settings.Crosshair = _crosshair;
            settings.GameAudio = _gameAudio;
            settings.Osd = CaptureOsdSettings();
            _viewModel.SaveSettings(settings);
        }

    private void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || ThemeComboBox.SelectedIndex < 0)
        {
            return;
        }

        var theme = ThemeManager.Instance.AvailableThemes[ThemeComboBox.SelectedIndex];
        ThemeManager.Instance.ApplyTheme(theme.Key);
        
        // Сбрасываем акцент на "По теме" при смене темы
        AccentComboBox.SelectedIndex = 0; // "По теме"
        
        InvalidateGammaCurve();
        PersistSettingsFromUi();
    }

    private void AccentComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || AccentComboBox.SelectedIndex < 0)
        {
            return;
        }

        var themeKey = ThemeManager.Instance.CurrentThemeKey;
        var accentOverride = AccentComboBox.SelectedItem as string ?? "По теме";
        ThemeManager.Instance.ApplyTheme(themeKey, accentOverride);
        
        InvalidateGammaCurve();
        PersistSettingsFromUi();
    }

    private void SnowComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || SnowComboBox.SelectedIndex < 0)
        {
            return;
        }

        var rate = SnowComboBox.SelectedItem as string ?? "60 Гц";
        SnowCanvas.SetRefreshRate(rate);
        PersistSettingsFromUi();
    }

    private void SnowColorComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || SnowColorComboBox.SelectedIndex < 0)
        {
            return;
        }

        var color = SnowColorComboBox.SelectedItem as string ?? "Белый";
        SnowCanvas.SetSnowColor(color);
        PersistSettingsFromUi();
    }

    private void SnowShapeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || SnowShapeComboBox.SelectedIndex < 0)
        {
            return;
        }

        var shape = SnowShapeComboBox.SelectedItem as string ?? "Снежинки";
        SnowCanvas.SetSnowShape(shape);
        PersistSettingsFromUi();
    }

    private void SnowScaleComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || SnowScaleComboBox.SelectedIndex < 0)
        {
            return;
        }

        var index = SnowScaleComboBox.SelectedIndex;
        if (index >= 0 && index < snowScaleValues.Length)
        {
            SnowCanvas.SetSnowScale(snowScaleValues[index]);
            PersistSettingsFromUi();
        }
    }

    private void SnowDirectionComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || SnowDirectionComboBox.SelectedIndex < 0)
        {
            return;
        }

        var directionStr = SnowDirectionComboBox.SelectedItem as string ?? "Сверху вниз";
        var direction = directionStr switch
        {
            "Сверху вниз" => SnowDirection.TopToBottom,
            "Снизу вверх" => SnowDirection.BottomToTop,
            "Слева направо" => SnowDirection.LeftToRight,
            "Справа налево" => SnowDirection.RightToLeft,
            "По диагонали ↘" => SnowDirection.DiagonalTopLeftToBottomRight,
            _ => SnowDirection.TopToBottom
        };
        SnowCanvas.SetSnowDirection(direction);
        PersistSettingsFromUi();
    }

    private void SnowSpeedSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded)
        {
            return;
        }

        var speed = Math.Round(e.NewValue, 1);
        SnowSpeedSlider.Value = speed;
        SnowSpeedValueText.Text = $"{speed:F1}x";
        SnowCanvas.SetSnowSpeed(speed);
        PersistSettingsFromUi();
    }

    private void SnowSwaySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded)
        {
            return;
        }

        var sway = Math.Round(e.NewValue, 1);
        SnowSwaySlider.Value = sway;
        SnowSwayValueText.Text = sway <= 0 ? "Выкл" : $"{sway:F1}x";
        SnowCanvas.SetSnowSway(sway);
        PersistSettingsFromUi();
    }

    private void BehaviorSetting_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        _viewModel.SetAutostart(AutostartCheckBox.IsChecked == true);
        ConfigureLockTimer();
        PersistSettingsFromUi();
    }

    private void DefaultDesktopCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isSyncingGammaUi || _viewModel.SelectedProfile is null)
        {
            return;
        }

        var isDefault = IsDefaultDesktopCheckBox.IsChecked == true;
        if (isDefault)
        {
            // Ensure only one profile is default desktop
            foreach (var p in _viewModel.Profiles)
            {
                p.IsDefaultDesktop = (p.Id == _viewModel.SelectedProfile.Id);
            }
        }
        else
        {
            _viewModel.SelectedProfile.IsDefaultDesktop = false;
        }

        _viewModel.CommitSelectedProfileEdits();
        SchedulePersistSettings();
    }

    private void AttachedProcessesTextBox_LostFocus(object sender, RoutedEventArgs e) => CommitAttachedProcesses();

    private void AttachedProcessesTextBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        CommitAttachedProcesses();
        e.Handled = true;
    }

    private void CommitAttachedProcesses()
    {
        if (_isSyncingGammaUi || _viewModel.SelectedProfile is null)
        {
            return;
        }

        _viewModel.SelectedProfile.AttachedProcesses = AttachedProcessesTextBox.Text.Trim();
        _viewModel.CommitSelectedProfileEdits();
        SchedulePersistSettings();
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Maximized)
        {
            WindowState = WindowState.Normal;
            UpdateWindowLimits(ensureVisible: true);
            return;
        }

        SyncUiActivity();
        if (!_isExitRequested && WindowState == WindowState.Minimized && MinimizeToTrayCheckBox.IsChecked == true)
        {
            Dispatcher.BeginInvoke(HideToTray, DispatcherPriority.Background);
        }
    }

    private void SyncUiActivity()
    {
        var active = _dashboardReady && !_isExitRequested && IsVisible && WindowState == WindowState.Normal;
        if (active == _uiActive)
        {
            return;
        }

        _uiActive = active;
        SnowCanvas.SetPaused(!active);
        if (active)
        {
            StatusTextBlock.Text = _viewModel.StatusMessage;
            SyncEditorFromSelectedProfile();
            _systemMonitor.Resume();
        }
        else
        {
            _systemMonitor.Pause();
            _previewTimer.Stop();
            UnsubscribeProfile(_subscribedProfile);
            _subscribedProfile = null;
        }

        RefreshForeground();
    }

    private bool ShouldReapplyGamma =>
        GammaLockCheckBox.IsChecked == true && _foregroundNeedsLock;

    private void ConfigureLockTimer() =>
        _reapplyScheduler.Configure(_viewModel.IsEnabled, ShouldReapplyGamma,
            _foregroundWatcher?.IsActive != true);

    private void RefreshForeground()
    {
        _viewModel.CheckActiveWindowAndAutoSwitch();
        RefreshGameTools();
        _foregroundNeedsLock = _viewModel.ForegroundMatchesProfile || DisplayService.IsForegroundFullScreen();
        ConfigureLockTimer();
    }

    private void QueueForegroundCheck()
    {
        if (_isExitRequested || !_viewModel.IsEnabled || _foregroundUpdate?.Status == DispatcherOperationStatus.Pending)
        {
            return;
        }

        _foregroundUpdate = Dispatcher.InvokeAsync(RefreshForeground, DispatcherPriority.Background);
    }

    private void OnSystemStatsUpdated(double cpu, double ram, double? gpu)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (!_uiActive || _isExitRequested) return;

            // Update CPU badge
            CpuText.Text = $"CPU {cpu:F0}%";
            CpuBar.Width = CpuText.ActualWidth * Math.Clamp(cpu / 100.0, 0, 1);

            // Update RAM badge
            RamText.Text = $"RAM {ram:F0}%";
            RamBar.Width = RamText.ActualWidth * Math.Clamp(ram / 100.0, 0, 1);

            // Update GPU badge
            if (gpu.HasValue)
            {
                GpuText.Text = $"GPU {gpu.Value:F0}%";
                GpuBar.Width = GpuText.ActualWidth * Math.Clamp(gpu.Value / 100.0, 0, 1);
            }
            else
            {
                GpuText.Text = "GPU N/A";
                GpuBar.Width = 0;
            }
        });
    }

    private void SchedulePersistSettings()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void WireHotkeyPressed()
    {
        _hotkeyManager.GammaHotkeyPressed += HotkeyManager_GammaHotkeyPressed;
        _hotkeyManager.CornerBoostHotkeyPressed += HotkeyManager_CornerBoostHotkeyPressed;
    }

    private async void HotkeyManager_GammaHotkeyPressed(object? sender, EventArgs e)
    {
        RefreshForeground();
        if (_viewModel.IsEnabled && _viewModel.Profiles.FirstOrDefault(p => p.IsActive) is { } active)
            PlayFeedback(active.UseFirstGamma);
        await _viewModel.ToggleActiveProfileGammaAsync();
        SchedulePersistSettings();
    }

    private void HotkeyManager_CornerBoostHotkeyPressed(object? sender, EventArgs e)
    {
        _viewModel.ToggleCornerBoost();
        if (_viewModel.IsEnabled && _viewModel.Profiles.FirstOrDefault(p => p.IsActive) is { } active)
            PlayFeedback(active.DarkCornerBoost);
        SchedulePersistSettings();
        InvalidateGammaCurve();
    }

    private void SyncTrayPresentation()
    {
        RefreshGameTools();
        _trayManager.RebuildProfileMenu(_viewModel.GetTrayProfiles());
        SyncTrayIndicator();
        _trayManager.UpdateTrayText(_viewModel.TrayHint);
    }

    private void SyncTrayIndicator()
    {
        var active = _viewModel.Profiles.FirstOrDefault(profile => profile.IsActive);
        var accented = active is { UseFirstGamma: false } && (active.GammaTwo != 100 ||
            active.Color != ColorCorrection.Neutral || (active.DarkCornerBoost && active.ShadowBoostLevel > 0));
        _trayManager.SetEnabled(_viewModel.IsEnabled, accented);
    }

    private void ShowGameOsd(string message)
    {
        if (ShowGameOsdCheckBox.IsChecked == true)
        {
            DisplayOsd(message);
        }
    }

    private void ShowGameOsdCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (ShowGameOsdCheckBox.IsChecked != true)
        {
            _osdOverlay?.HideMessage();
        }

        PersistSettingsFromUi();
    }

    private void SyncColorControls(ColorCorrection color)
    {
        RedSlider.Value = color.Red;
        GreenSlider.Value = color.Green;
        BlueSlider.Value = color.Blue;
        ShadowContrastSlider.Value = color.ShadowContrast;
    }

    private void ColorSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded || _isSyncingGammaUi)
        {
            return;
        }

        SetSelectedColor(new ColorCorrection((int)RedSlider.Value, (int)GreenSlider.Value,
            (int)BlueSlider.Value, (int)ShadowContrastSlider.Value));
    }

    private void ResetColorButton_Click(object sender, RoutedEventArgs e) =>
        SetSelectedColor(ColorCorrection.Neutral);

    private void SetSelectedColor(ColorCorrection color)
    {
        if (_viewModel.SelectedProfile is not { } profile || profile.Color == color)
        {
            return;
        }

        profile.Color = color;
        _viewModel.PreviewProfile(profile.UseFirstGamma);
        SchedulePersistSettings();
    }

    private void GammaPresetComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GammaPresetComboBox.SelectedItem is GammaPreset preset)
        {
            _viewModel.ApplyPreset(preset);
            GammaPresetComboBox.SelectedIndex = -1;
            PersistSettingsFromUi();
        }
    }

    private async void CheckUpdatesButton_Click(object sender, RoutedEventArgs e)
    {
        CheckUpdatesButton.IsEnabled = false;
        UpdateStatusTextBlock.Visibility = Visibility.Visible;
        UpdateStatusTextBlock.Text = "Проверяем обновления…";
        var token = _updateCancellation.Token;
        try
        {
            var update = await _updateService.CheckAsync(token);
            if (update is null)
            {
                UpdateStatusTextBlock.Text = $"Установлена последняя версия (v{_updateService.CurrentVersion.ToString(3)})";
                return;
            }

            var version = update.Version.Revision > 0 ? update.Version.ToString(4) : update.Version.ToString(3);
            UpdateStatusTextBlock.Text = $"Доступна версия v{version}.";
            if (update.Installer is not { } installer)
            {
                UpdateStatusTextBlock.Text += " MSI ещё не опубликован.";
                return;
            }

            var choice = System.Windows.MessageBox.Show(this,
                $"Доступна версия v{version}. Скачать MSI и запустить установщик? GammaToggleApp закроется после запуска установщика.",
                "Обновление GammaToggleApp", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (choice != MessageBoxResult.Yes)
            {
                return;
            }

            UpdateStatusTextBlock.Text = $"Скачиваем v{version}…";
            await _updateService.DownloadAndLaunchAsync(installer, token);
            _isExitRequested = true;
            Close();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            Utils.FileLogger.Instance.Error("Update failed", ex);
            UpdateStatusTextBlock.Text = "Не удалось проверить или установить обновление.";
        }
        finally
        {
            CheckUpdatesButton.IsEnabled = true;
        }
    }

        private void SyncEditorFromSelectedProfile()
        {
            _previewTimer.Stop();
            UnsubscribeProfile(_subscribedProfile);

            if (_viewModel.SelectedProfile is not { } profile)
            {
                _subscribedProfile = null;
                InvalidateGammaCurve();
                return;
            }

            _subscribedProfile = profile;
            profile.PropertyChanged += SelectedProfile_PropertyChanged;

            _isSyncingGammaUi = true;
            try
            {
                ProfileNameTextBox.Text = profile.Name;
                GammaOneSlider.Value = profile.GammaOne;
                GammaOneTextBox.Text = profile.GammaOne.ToString();
                GammaOneExponentLabel.Text = profile.GammaOneExponentText;
                GammaTwoSlider.Value = profile.GammaTwo;
                GammaTwoTextBox.Text = profile.GammaTwo.ToString();
                GammaTwoExponentLabel.Text = profile.GammaTwoExponentText;
                DarkCornerBoostCheckBox.IsChecked = profile.DarkCornerBoost;
                ShadowBoostSlider.Value = profile.ShadowBoostLevel;
                ShadowBoostTextBox.Text = profile.ShadowBoostLevel.ToString();
                SyncColorControls(profile.Color);
                IsDefaultDesktopCheckBox.IsChecked = profile.IsDefaultDesktop;
                AttachedProcessesTextBox.Text = profile.AttachedProcesses;
            }
            finally
            {
                _isSyncingGammaUi = false;
            }

            InvalidateGammaCurve();
        }

        private void SelectedProfile_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_isSyncingGammaUi || sender is not ProfileItemViewModel profile)
            {
                return;
            }

            if (!ReferenceEquals(profile, _viewModel.SelectedProfile))
            {
                return;
            }

            _isSyncingGammaUi = true;
            try
            {
                switch (e.PropertyName)
                {
                    case nameof(ProfileItemViewModel.GammaOne):
                        GammaOneSlider.Value = profile.GammaOne;
                        GammaOneTextBox.Text = profile.GammaOne.ToString();
                        GammaOneExponentLabel.Text = profile.GammaOneExponentText;
                        break;
                    case nameof(ProfileItemViewModel.GammaTwo):
                        GammaTwoSlider.Value = profile.GammaTwo;
                        GammaTwoTextBox.Text = profile.GammaTwo.ToString();
                        GammaTwoExponentLabel.Text = profile.GammaTwoExponentText;
                        break;
                    case nameof(ProfileItemViewModel.Name):
                        if (ProfileNameTextBox.Text != profile.Name)
                        {
                            ProfileNameTextBox.Text = profile.Name;
                        }

                        break;
                    case nameof(ProfileItemViewModel.ShadowBoostLevel):
                        ShadowBoostSlider.Value = profile.ShadowBoostLevel;
                        ShadowBoostTextBox.Text = profile.ShadowBoostLevel.ToString();
                        break;
                    case nameof(ProfileItemViewModel.DarkCornerBoost):
                        DarkCornerBoostCheckBox.IsChecked = profile.DarkCornerBoost;
                        break;
                    case nameof(ProfileItemViewModel.Color):
                        SyncColorControls(profile.Color);
                        break;
                    case nameof(ProfileItemViewModel.IsDefaultDesktop):
                        IsDefaultDesktopCheckBox.IsChecked = profile.IsDefaultDesktop;
                        break;
                    case nameof(ProfileItemViewModel.AttachedProcesses):
                        if (AttachedProcessesTextBox.Text != profile.AttachedProcesses)
                        {
                            AttachedProcessesTextBox.Text = profile.AttachedProcesses;
                        }
                        break;
                    case nameof(ProfileItemViewModel.UseFirstGamma):
                        // When switching between Gamma 1/2, update curve
                        break;
                }
            }
            finally
            {
                _isSyncingGammaUi = false;
            }

            InvalidateGammaCurve();
        }

    private void UnsubscribeProfile(ProfileItemViewModel? profile)
    {
        if (profile is null)
        {
            return;
        }

        profile.PropertyChanged -= SelectedProfile_PropertyChanged;
    }

    private void CommitEditorFields()
    {
        CommitProfileName();
        CommitGammaTextBox(GammaOneTextBox, GammaOneSlider, isFirstGamma: true);
        CommitGammaTextBox(GammaTwoTextBox, GammaTwoSlider, isFirstGamma: false);
    }

    private void CommitProfileName()
    {
        if (_isSyncingGammaUi || _viewModel.SelectedProfile is null)
        {
            return;
        }

        _viewModel.SelectedProfile.Name = ProfileNameTextBox.Text.Trim();
        SchedulePersistSettings();
    }

        private void OnGammaSliderChanged(
            System.Windows.Controls.Slider slider,
            System.Windows.Controls.TextBox textBox,
            bool isFirstGamma)
        {
            if (_isSyncingGammaUi || !IsLoaded)
            {
                return;
            }

            var value = GammaValues.Clamp((int)Math.Round(slider.Value));

            _isSyncingGammaUi = true;
            try
            {
                slider.Value = value;
                textBox.Text = value.ToString();
            }
            finally
            {
                _isSyncingGammaUi = false;
            }

            var ok = isFirstGamma
                ? _viewModel.TrySetSelectedGammaOne(value, out _)
                : _viewModel.TrySetSelectedGammaTwo(value, out _);
            if (!ok)
            {
                return;
            }

            if (isFirstGamma)
            {
                GammaOneExponentLabel.Text = $"γ = {GammaValues.ToExponent(value):F2}";
            }
            else
            {
                GammaTwoExponentLabel.Text = $"γ = {GammaValues.ToExponent(value):F2}";
            }

            _previewFirstGamma = isFirstGamma;
            _previewTimer.Stop();
            if (_viewModel.CanPreviewGammaSlot(isFirstGamma))
            {
                _previewTimer.Start();
            }

            InvalidateGammaCurve();
            SchedulePersistSettings();
        }

    private void CommitGammaTextBox(
        System.Windows.Controls.TextBox textBox,
        System.Windows.Controls.Slider slider,
        bool isFirstGamma)
    {
        if (_isSyncingGammaUi || _viewModel.SelectedProfile is null)
        {
            return;
        }

        var ok = isFirstGamma
            ? _viewModel.TrySetSelectedGammaOne(textBox.Text, out var error)
            : _viewModel.TrySetSelectedGammaTwo(textBox.Text, out error);

        if (!ok)
        {
            StatusTextBlock.Text = error;
            RestoreGammaControl(isFirstGamma, textBox, slider);
            return;
        }

        RestoreGammaControl(isFirstGamma, textBox, slider);
        if (_viewModel.CanPreviewGammaSlot(isFirstGamma))
        {
            _viewModel.PreviewProfile(isFirstGamma);
        }

        SchedulePersistSettings();
    }

        private void RestoreGammaControl(
            bool isFirstGamma,
            System.Windows.Controls.TextBox textBox,
            System.Windows.Controls.Slider slider)
        {
            if (_viewModel.SelectedProfile is not { } profile)
            {
                return;
            }

            var value = isFirstGamma ? profile.GammaOne : profile.GammaTwo;
            _isSyncingGammaUi = true;
            try
            {
                slider.Value = value;
                textBox.Text = value.ToString();
                if (isFirstGamma)
                {
                    GammaOneExponentLabel.Text = $"γ = {GammaValues.ToExponent(value):F2}";
                }
                else
                {
                    GammaTwoExponentLabel.Text = $"γ = {GammaValues.ToExponent(value):F2}";
                }
            }
            finally
            {
                _isSyncingGammaUi = false;
            }
        }

        private void OnShadowBoostSliderChanged()
        {
            if (_isSyncingGammaUi || !IsLoaded || _viewModel.SelectedProfile is null)
            {
                return;
            }

            var value = (int)Math.Round(ShadowBoostSlider.Value);
            _isSyncingGammaUi = true;
            try
            {
                ShadowBoostSlider.Value = value;
                ShadowBoostTextBox.Text = value.ToString();
            }
            finally
            {
                _isSyncingGammaUi = false;
            }

            _viewModel.SelectedProfile.ShadowBoostLevel = value;
            if (_viewModel.CanPreviewGammaSlot(_viewModel.SelectedProfile.UseFirstGamma))
            {
                _viewModel.PreviewProfile(_viewModel.SelectedProfile.UseFirstGamma);
            }

            InvalidateGammaCurve();
            SchedulePersistSettings();
        }

        private void DarkCornerBoostCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded || _isSyncingGammaUi || _viewModel.SelectedProfile is null)
            {
                return;
            }

            _viewModel.SelectedProfile.DarkCornerBoost = DarkCornerBoostCheckBox.IsChecked == true;
            _viewModel.CommitSelectedProfileEdits();
            InvalidateGammaCurve();
            SchedulePersistSettings();
        }

    private void ShadowBoostTextBox_LostFocus(object sender, RoutedEventArgs e) =>
        CommitShadowBoostTextBox();

    private void ShadowBoostTextBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        CommitShadowBoostTextBox();
        e.Handled = true;
    }

        private void CommitShadowBoostTextBox()
        {
            if (_isSyncingGammaUi || _viewModel.SelectedProfile is null)
            {
                return;
            }

            if (!int.TryParse(ShadowBoostTextBox.Text.Trim(), out var val))
            {
                val = _viewModel.SelectedProfile.ShadowBoostLevel;
            }

            val = Math.Clamp(val, 0, 100);
            _viewModel.SelectedProfile.ShadowBoostLevel = val;

            _isSyncingGammaUi = true;
            try
            {
                ShadowBoostSlider.Value = val;
                ShadowBoostTextBox.Text = val.ToString();
            }
            finally
            {
                _isSyncingGammaUi = false;
            }

            if (_viewModel.CanPreviewGammaSlot(_viewModel.SelectedProfile.UseFirstGamma))
            {
                _viewModel.PreviewProfile(_viewModel.SelectedProfile.UseFirstGamma);
            }

            InvalidateGammaCurve();
            SchedulePersistSettings();
        }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            return;
        }

        DragMove();
    }

    private void BrowseProcessButton_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedProfile is null)
        {
            return;
        }

        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Выберите исполняемый файл игры (.exe)",
            Filter = "Игры и приложения (*.exe)|*.exe|Все файлы (*.*)|*.*",
            CheckFileExists = true
        };

        if (dlg.ShowDialog(this) == true)
        {
            try
            {
                var fileName = System.IO.Path.GetFileName(dlg.FileName);
                AddProcessNameToSelectedProfile(fileName);
            }
            catch
            {
                // ignored
            }
        }
    }

    private void SelectRunningProcessButton_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedProfile is null)
        {
            return;
        }

        var runningProcesses = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in System.Diagnostics.Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.MainWindowHandle != IntPtr.Zero && process.ProcessName is { Length: > 0 } name)
                    {
                        runningProcesses.Add(name + ".exe");
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
                {
                    // The process may have exited during enumeration.
                }
            }
        }

        var picker = new RunningProcessPickerDialog(runningProcesses.ToList())
        {
            Owner = this
        };

        if (picker.ShowDialog() == true && !string.IsNullOrWhiteSpace(picker.SelectedProcess))
        {
            AddProcessNameToSelectedProfile(picker.SelectedProcess);
        }
    }

    private void AddProcessNameToSelectedProfile(string exeName)
    {
        if (_viewModel.SelectedProfile is null)
        {
            return;
        }

        var current = _viewModel.SelectedProfile.AttachedProcesses ?? string.Empty;
        var list = current.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .ToList();

        if (!list.Contains(exeName, StringComparer.OrdinalIgnoreCase))
        {
            list.Add(exeName);
            var updated = string.Join(", ", list);
            _viewModel.SelectedProfile.AttachedProcesses = updated;
            AttachedProcessesTextBox.Text = updated;
            _viewModel.CommitSelectedProfileEdits();
            SchedulePersistSettings();
        }
    }

    private void HelpButton_Click(object sender, RoutedEventArgs e)
    {
        var helpWindow = new HelpWindow
        {
            Owner = this
        };
        helpWindow.ShowDialog();
    }

    private void TitleCloseButton_Click(object sender, RoutedEventArgs e) => HideToTray();

    private void HideToTrayButton_Click(object sender, RoutedEventArgs e) => HideToTray();

    private void MinimizeWindow()
    {
        if (MinimizeToTrayCheckBox.IsChecked == true)
        {
            HideToTray();
            return;
        }

        MinimizeToTaskbar();
    }

    private void HideToTray()
    {
        RememberWindowPlacement();
        Hide();
        ShowInTaskbar = false;
        _trayManager.ShowBalloon("Gamma Toggle", "Приложение свернуто в трей.");
    }

    private void MinimizeToTaskbar()
    {
        ShowInTaskbar = true;
        Show();
        WindowState = WindowState.Minimized;
    }

    public void ShowFromTray()
    {
        ShowInTaskbar = true;
        WindowState = WindowState.Normal;
        UpdateWindowLimits(ensureVisible: true);
        Show();
        Activate();
    }

    private void GammaCurveCanvas_Loaded(object sender, RoutedEventArgs e) => InvalidateGammaCurve();

    private void GammaCurveCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => InvalidateGammaCurve();

    private void DrawGammaCurve()
    {
        if (GammaCurveCanvas is null || _viewModel.SelectedProfile is null)
        {
            return;
        }

        var width = GammaCurveCanvas.ActualWidth;
        var height = GammaCurveCanvas.ActualHeight;

        if (width <= 0 || height <= 0)
        {
            return;
        }

        var canvas = GammaCurveCanvas;
        canvas.Children.Clear();

        // Drawing area with small margins
        const double marginLeft = 12;
        const double marginRight = 12;
        const double marginTop = 8;
        const double marginBottom = 8;

        var drawWidth = width - marginLeft - marginRight;
        var drawHeight = height - marginTop - marginBottom;

        if (drawWidth <= 0 || drawHeight <= 0)
        {
            return;
        }

        var profile = _viewModel.SelectedProfile;
        var gamma = GammaValues.ToExponent(profile.ActiveGammaValue);
        Span<ushort> ramp = stackalloc ushort[GammaRamp.Length];
        GammaRamp.Fill(ramp, gamma, profile.DarkCornerBoost, profile.ShadowBoostLevel, profile.Color);

        // Coordinate transformation: input [0,1] -> x [marginLeft, width-marginRight]
        // output [0,1] -> y [height-marginBottom, marginTop] (inverted Y)

        // Draw subtle grid lines
        var gridBrush = (System.Windows.Media.Brush)FindResource("BorderSubtleBrush");

        // Vertical grid lines (0.25, 0.5, 0.75)
        for (int i = 1; i <= 3; i++)
        {
            var x = marginLeft + (drawWidth * i / 4.0);
            var line = new Line
            {
                X1 = x,
                Y1 = marginTop,
                X2 = x,
                Y2 = height - marginBottom,
                Stroke = gridBrush,
                StrokeThickness = 0.5,
                StrokeDashArray = new DoubleCollection { 2, 4 },
                SnapsToDevicePixels = true
            };
            canvas.Children.Add(line);
        }

        // Horizontal grid lines (0.25, 0.5, 0.75)
        for (int i = 1; i <= 3; i++)
        {
            var y = marginTop + (drawHeight * i / 4.0);
            var line = new Line
            {
                X1 = marginLeft,
                Y1 = y,
                X2 = width - marginRight,
                Y2 = y,
                Stroke = gridBrush,
                StrokeThickness = 0.5,
                StrokeDashArray = new DoubleCollection { 2, 4 },
                SnapsToDevicePixels = true
            };
            canvas.Children.Add(line);
        }

        // Draw diagonal baseline (γ = 1.0) - dashed
        var baseline = new Line
        {
            X1 = marginLeft,
            Y1 = height - marginBottom,
            X2 = width - marginRight,
            Y2 = marginTop,
            Stroke = (System.Windows.Media.Brush)FindResource("TextMutedBrush"),
            StrokeThickness = 1,
            StrokeDashArray = new DoubleCollection { 4, 4 },
            Opacity = 0.6,
            SnapsToDevicePixels = true
        };
        canvas.Children.Add(baseline);

        var accentAmberBrush = (System.Windows.Media.Brush)FindResource("AccentAmberBrush");
        var accentAmberColor = (System.Windows.Media.Color)FindResource("AccentAmber");
        var rgb = profile.Color;
        var sharedCurve = rgb.Red == rgb.Green && rgb.Green == rgb.Blue;
        System.Windows.Media.Brush[] strokes = sharedCurve
            ? [accentAmberBrush]
            : [System.Windows.Media.Brushes.IndianRed, System.Windows.Media.Brushes.MediumSeaGreen, System.Windows.Media.Brushes.CornflowerBlue];

        for (var channel = 0; channel < strokes.Length; channel++)
        {
            var points = new PointCollection(GammaRamp.ChannelSize);
            for (var i = 0; i < GammaRamp.ChannelSize; i++)
            {
                var corrected = ramp[channel * GammaRamp.ChannelSize + i] / (double)ushort.MaxValue;
                points.Add(new System.Windows.Point(
                    marginLeft + drawWidth * i / (GammaRamp.ChannelSize - 1),
                    height - marginBottom - corrected * drawHeight));
            }

            canvas.Children.Add(new Polyline
            {
                Points = points,
                Stroke = strokes[channel],
                StrokeThickness = 2,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeDashArray = channel == 0 ? null : new DoubleCollection { 3, 2 },
                StrokeDashOffset = channel == 2 ? 2.5 : 0
            });
        }


        // Label showing gamma value - top-left badge
        var gammaLabel = new TextBlock
        {
            Text = $"γ = {gamma:F2}",
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = accentAmberBrush,
            Background = (System.Windows.Media.Brush)FindResource("BgPanelBrush"),
            Padding = new Thickness(4, 1, 4, 1),
            Effect = new DropShadowEffect
            {
                Color = accentAmberColor,
                BlurRadius = 6,
                ShadowDepth = 0,
                Opacity = 0.6
            }
        };
        Canvas.SetLeft(gammaLabel, 8);
        Canvas.SetTop(gammaLabel, 6);
        canvas.Children.Add(gammaLabel);
    }

    private void InvalidateGammaCurve()
    {
        if (_uiActive && _curveUpdate?.Status != DispatcherOperationStatus.Pending)
        {
            _curveUpdate = Dispatcher.InvokeAsync(() =>
            {
                if (_uiActive && !_isExitRequested)
                {
                    DrawGammaCurve();
                }
            }, DispatcherPriority.Render);
        }
    }
}
