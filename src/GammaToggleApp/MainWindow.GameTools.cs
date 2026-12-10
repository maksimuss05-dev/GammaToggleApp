using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GammaToggleApp.Controls;
using GammaToggleApp.Models;
using GammaToggleApp.Services;
using Brushes = System.Windows.Media.Brushes;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace GammaToggleApp;

public partial class MainWindow
{
    private CrosshairSettings _crosshair = new();
    private GameAudioSettings _gameAudio = new();
    private readonly HotkeySounds _sounds = new();
    private GameBassService? _bass;
    private readonly DispatcherTimer _rightButtonTimer = new() { Interval = TimeSpan.FromMilliseconds(32) };
    private CrosshairOverlayWindow? _crosshairWindow;
    private BitmapSource? _png;
    private bool _gameControlsReady;
    private bool _syncingGameControls;
    private bool _recordingKey;
    private bool EditingGameControls => _gameControlsReady && !_syncingGameControls;

    private void InitializeGameTools(AppSettings settings)
    {
        _crosshair = settings.Crosshair;
        _crosshair.Normalize();
        _gameAudio = settings.GameAudio;
        PresetCategory.ItemsSource = CrosshairLibrary.All.Select(p => p.Category).Distinct().ToArray();
        PresetCategory.SelectedIndex = 0;
        if (_crosshair.PngPath is { } path && !TryReadPng(path)) _crosshair.PngPath = null;
        PreviewScene.SelectedIndex = _crosshair.Background;
        ReticleEnabled.IsChecked = _crosshair.Enabled;
        ReticleGameOnly.IsChecked = _crosshair.GameOnly;
        ReticleHideRight.IsChecked = _crosshair.HideOnRightClick;
        ReticleX.Value = _crosshair.OffsetX;
        ReticleY.Value = _crosshair.OffsetY;
        PngScale.Value = _crosshair.PngSize;
        ReticleOpacity.Value = _crosshair.Opacity;
        SyncKeyCaption();
        ShowDesign(_crosshair.Design);
        AudioFeedback.IsChecked = _gameAudio.Feedback;
        FeedbackStyle.SelectedIndex = _gameAudio.Style = Math.Clamp(_gameAudio.Style, 0, 2);
        FeedbackVolume.Value = _gameAudio.Volume = Math.Clamp(_gameAudio.Volume, 10, 100);
        _gameAudio.BassLevel = Math.Clamp(_gameAudio.BassLevel, 0, 4);
        BassPerProfile.IsChecked = _gameAudio.UseProfileBass;
        BassStatus.Text = "Обычный звук";
        _sounds.Configure(_gameAudio.Style, _gameAudio.Volume);
        _gameControlsReady = true;
        SyncBassEditor();
        RenderReticle();
    }

    private void StartGameTools()
    {
        _bass = new GameBassService();
        _bass.Status += BassStatusChanged;
        _rightButtonTimer.Tick += RightButtonTick;
        _hotkeyManager.CrosshairPressed += CrosshairHotkeyPressed;
        var result = _hotkeyManager.RegisterCrosshair(this, _crosshair.Hotkey);
        if (!result.Success) ReticleMessage.Text = result.ErrorMessage;
        RefreshGameTools();
    }

    private void StopGameTools()
    {
        _rightButtonTimer.Stop();
        _crosshairWindow?.Close();
        if (_bass != null)
        {
            _bass.Status -= BassStatusChanged;
            _bass.Dispose();
        }
        _sounds.Dispose();
    }

    private void BassStatusChanged(string status) => Dispatcher.BeginInvoke(() => BassStatus.Text = status);
    private void RightButtonTick(object? sender, EventArgs e) => ShowReticle();

    private void RefreshGameTools()
    {
        if (!_dashboardReady || _isExitRequested || !_gameControlsReady) return;
        var active = _viewModel.Profiles.FirstOrDefault(p => p.IsActive);
        var profileLevel = active != null && _viewModel.ForegroundGameId == active.Id ? active.BassLevel : 0;
        _bass?.Request((_gameAudio.UseProfileBass ? (_viewModel.IsEnabled ? profileLevel : 0) : _gameAudio.BassLevel) * 4);
        ShowReticle();
    }

    private void ShowReticle()
    {
        if (!_dashboardReady || _isExitRequested) return;
        bool show = _crosshair.Enabled && (!_crosshair.GameOnly || (_viewModel.IsEnabled &&
            _viewModel.Profiles.Any(p => p.IsActive && p.Id == _viewModel.ForegroundGameId)));
        var pollButton = show && _crosshair.HideOnRightClick;
        if (_rightButtonTimer.IsEnabled != pollButton) _rightButtonTimer.IsEnabled = pollButton;
        if (show && (!_crosshair.HideOnRightClick || (GetAsyncKeyState(2) & 0x8000) == 0))
        {
            if (_crosshairWindow == null)
            {
                _crosshairWindow = new CrosshairOverlayWindow();
                _crosshairWindow.Update(_crosshair, _png);
            }
            _crosshairWindow.Present(_selectedDisplay, _crosshair);
        }
        else if (_crosshairWindow?.IsVisible == true) _crosshairWindow.Hide();
    }

    private void RenderReticle()
    {
        PreviewSurface.Background = _crosshair.Background switch
        {
            1 => Brushes.WhiteSmoke,
            2 => new LinearGradientBrush(System.Windows.Media.Color.FromRgb(17, 38, 62),
                System.Windows.Media.Color.FromRgb(3, 9, 17), 85),
            _ => Brushes.DarkSlateGray
        };
        ReticlePreview.Update(_crosshair, _png);
        _crosshairWindow?.Update(_crosshair, _png);
        ShowReticle();
    }

    private void GameControl_Changed(object sender, RoutedEventArgs e)
    {
        if (!EditingGameControls) return;
        _crosshair.Enabled = ReticleEnabled.IsChecked == true;
        _crosshair.GameOnly = ReticleGameOnly.IsChecked == true;
        _crosshair.HideOnRightClick = ReticleHideRight.IsChecked == true;
        _crosshair.Background = PreviewScene.SelectedIndex;
        _crosshair.OffsetX = (int)ReticleX.Value;
        _crosshair.OffsetY = (int)ReticleY.Value;
        _crosshair.PngSize = (int)PngScale.Value;
        _crosshair.Opacity = (int)ReticleOpacity.Value;
        var design = _crosshair.Design with { Shape = (ReticleShape)ReticleForm.SelectedIndex,
            Length = ArmLength.Value, Thickness = ArmWidth.Value, Gap = ArmGap.Value,
            Outline = ArmOutline.Value, Dot = ReticleCenterDot.IsChecked == true, HollowDiamond = HollowDiamondOption.IsChecked == true };
        if (design != _crosshair.Design)
        {
            _crosshair.Design = design;
            UpdateShapeControls(design);
            ReticlePreset.SelectedIndex = -1;
            ClearPng();
        }
        RenderReticle();
        SchedulePersistSettings();
    }

    private void ShowDesign(Reticle design)
    {
        _syncingGameControls = true;
        _crosshair.Design = design;
        ReticleForm.SelectedIndex = (int)design.Shape;
        ArmLength.Maximum = Math.Max(40, design.Length);
        ArmWidth.Maximum = Math.Max(16, design.Thickness);
        ArmGap.Maximum = Math.Max(40, design.Gap);
        ArmOutline.Maximum = Math.Max(8, design.Outline);
        ArmLength.Value = design.Length;
        ArmWidth.Value = design.Thickness;
        ArmGap.Value = design.Gap;
        ArmOutline.Value = design.Outline;
        HollowDiamondOption.IsChecked = design.HollowDiamond;
        ReticleCenterDot.IsChecked = design.Dot;
        UpdateShapeControls(design);
        ReticleColor.Content = $"Цвет прицела   {design.Color}";
        _syncingGameControls = false;
    }

    private void UpdateShapeControls(Reticle design)
    {
        var shape = design.Shape;
        bool ring = shape is ReticleShape.HollowCircle or ReticleShape.HollowSquare or ReticleShape.CircleInSquare;
        bool custom = shape >= ReticleShape.BigDot;
        bool wall = ring || (shape == ReticleShape.Diamond && design.HollowDiamond);
        LengthCaption.Text = shape == ReticleShape.BigDot ? "Радиус" : custom ? "Размер" : "Длина";
        GapCaption.Text = ring ? "Радиус отверстия" : "Зазор";
        ThicknessCaption.Text = wall ? "Толщина стенки" : "Толщина";
        ((FrameworkElement)ArmLength.Parent).Visibility = ring ? Visibility.Collapsed : Visibility.Visible;
        ((FrameworkElement)ArmWidth.Parent).Visibility = !custom || wall ? Visibility.Visible : Visibility.Collapsed;
        ((FrameworkElement)ArmGap.Parent).Visibility = !custom || ring ? Visibility.Visible : Visibility.Collapsed;
        ReticleCenterDot.Visibility = custom ? Visibility.Collapsed : Visibility.Visible;
        HollowDiamondOption.Visibility = shape == ReticleShape.Diamond ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplyDesign(Reticle design)
    {
        ClearPng();
        ShowDesign(design);
        RenderReticle();
        SchedulePersistSettings();
    }

    private void PresetCategory_Changed(object sender, RoutedEventArgs e)
    {
        ReticlePreset.ItemsSource = CrosshairLibrary.All.Where(p => p.Category == PresetCategory.SelectedItem as string).ToArray();
    }

    private void ReticlePreset_Changed(object sender, RoutedEventArgs e)
    {
        if (EditingGameControls && ReticlePreset.SelectedItem is CrosshairPreset preset) ApplyDesign(preset.Design);
    }

    private void ImportReticle_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var design = CrosshairLibrary.Decode(ReticleCode.Text);
            ReticlePreset.SelectedIndex = -1;
            ApplyDesign(design);
            ReticleMessage.Text = "Код CS2 импортирован";
        }
        catch (FormatException) { ReticleMessage.Text = "Некорректный или неподдерживаемый код CSGO-…"; }
    }

    private void ReticleColor_Click(object sender, RoutedEventArgs e)
    {
        using var picker = new System.Windows.Forms.ColorDialog { FullOpen = true,
            Color = System.Drawing.ColorTranslator.FromHtml(_crosshair.Design.Color) };
        if (picker.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        var c = picker.Color;
        ReticlePreset.SelectedIndex = -1;
        ApplyDesign(_crosshair.Design with { Color = $"#{c.R:X2}{c.G:X2}{c.B:X2}" });
    }

    private bool TryReadPng(string path)
    {
        try { _png = ReticleView.ReadPng(path); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or
            NotSupportedException or ArgumentException or COMException or InvalidDataException)
        { ReticleMessage.Text = $"Не удалось загрузить PNG. {ex.Message}"; return false; }
    }

    private void LoadPng_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Изображение PNG|*.png" };
        if (dialog.ShowDialog(this) != true || !TryReadPng(dialog.FileName)) return;
        _crosshair.PngPath = dialog.FileName;
        ReticlePreset.SelectedIndex = -1;
        ReticleMessage.Text = Path.GetFileName(dialog.FileName);
        RenderReticle();
        SchedulePersistSettings();
    }

    private void ClearPng() { _png = null; _crosshair.PngPath = null; ReticleMessage.Text = ""; }
    private void UseShape_Click(object sender, RoutedEventArgs e) => ApplyDesign(_crosshair.Design);

    private void SyncKeyCaption() => ReticleHotkey.Content = _crosshair.Hotkey.Key == Key.None
        ? "Назначить хоткей прицела" : $"Хоткей прицела   {_crosshair.Hotkey}";

    private void RecordReticleKey_Click(object sender, RoutedEventArgs e)
    {
        _recordingKey = true;
        ReticleHotkey.Content = "Нажмите сочетание · Delete для удаления";
        Keyboard.Focus(ReticleHotkey);
    }

    private void RecordReticleKey_LostFocus(object sender, KeyboardFocusChangedEventArgs e)
    { _recordingKey = false; SyncKeyCaption(); }

    private void RecordReticleKey_Down(object sender, KeyEventArgs e)
    {
        if (!_recordingKey) return;
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
        _recordingKey = false;
        if (key != Key.Escape)
        {
            var hotkey = key == Key.Delete ? new HotkeyDefinition { Key = Key.None } :
                new HotkeyDefinition { Key = key, Modifiers = Keyboard.Modifiers };
            var result = _hotkeyManager.RegisterCrosshair(this, hotkey);
            if (result.Success) { _crosshair.Hotkey = hotkey; SchedulePersistSettings(); }
            ReticleMessage.Text = result.ErrorMessage ?? "";
        }
        SyncKeyCaption();
    }

    private void CrosshairHotkeyPressed(object? sender, EventArgs e)
    {
        if (_recordingKey) return;
        _crosshair.Enabled = !_crosshair.Enabled;
        ReticleEnabled.IsChecked = _crosshair.Enabled;
        RefreshGameTools();
        PlayFeedback(_crosshair.Enabled);
        SchedulePersistSettings();
    }

    private void SyncBassEditor()
    {
        if (!_gameControlsReady) return;
        _syncingGameControls = true;
        var profile = _viewModel.SelectedProfile;
        BassScopeLabel.Text = _gameAudio.UseProfileBass ? $"Профиль: {profile?.Name} · на рабочем столе выключено" : "Для всех приложений";
        BassMode.SelectedIndex = _gameAudio.UseProfileBass ? profile?.BassLevel ?? 0 : _gameAudio.BassLevel;
        _syncingGameControls = false;
    }

    private void BassScope_Click(object sender, RoutedEventArgs e)
    {
        _gameAudio.UseProfileBass = BassPerProfile.IsChecked == true;
        SyncBassEditor();
        RefreshGameTools();
        SchedulePersistSettings();
    }

    private void AudioControl_Changed(object sender, RoutedEventArgs e)
    {
        if (!EditingGameControls) return;
        if (_gameAudio.UseProfileBass && _viewModel.SelectedProfile is { } profile) profile.BassLevel = BassMode.SelectedIndex;
        else _gameAudio.BassLevel = BassMode.SelectedIndex;
        _gameAudio.Feedback = AudioFeedback.IsChecked == true;
        _gameAudio.Volume = (int)FeedbackVolume.Value;
        _gameAudio.Style = FeedbackStyle.SelectedIndex;
        _sounds.Configure(_gameAudio.Style, _gameAudio.Volume);
        RefreshGameTools();
        SchedulePersistSettings();
    }

    private void PlayFeedback(bool enabled)
    {
        if (_gameAudio.Feedback && !_isExitRequested) _sounds.Play(enabled);
    }

    private void TestFeedback_Click(object sender, RoutedEventArgs e) => _sounds.Play(true);

    private void OpenSoundSettings_Click(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo("control.exe", "mmsys.cpl,,0") { UseShellExecute = true });

    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
}
