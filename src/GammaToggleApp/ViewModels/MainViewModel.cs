using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Input;
using GammaToggleApp.Models;
using GammaToggleApp.Services;
using GammaToggleApp.Utils;

namespace GammaToggleApp.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly GammaController _gammaController;
    private readonly SettingsService _settingsService;
    private readonly AutostartManager _autostartManager;
    private readonly FileLogger _logger;

    private string _statusMessage = "Готово";
    private Guid _activeProfileId;
    private ProfileItemViewModel? _selectedProfile;
    private bool _isEnabled = true;
    private HotkeyDefinition? _activeHotkey;
    private bool _disposed;

    public MainViewModel(
        GammaController gammaController,
        SettingsService settingsService,
        AutostartManager autostartManager,
        FileLogger logger)
    {
        _gammaController = gammaController;
        _settingsService = settingsService;
        _autostartManager = autostartManager;
        _logger = logger;
        Profiles = new ObservableCollection<ProfileItemViewModel>();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? TrayPresentationChanged;
    private const string GammaApplyError = "Ошибка применения гаммы";
    public event Action<string>? GameOsdRequested;

    public ObservableCollection<ProfileItemViewModel> Profiles { get; }

    public int GammaMin => GammaValues.Min;

    public int GammaMax => GammaValues.Max;

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (_statusMessage == value)
            {
                return;
            }

            _statusMessage = value;
            OnPropertyChanged();
        }
    }

    public ProfileItemViewModel? SelectedProfile
    {
        get => _selectedProfile;
        set
        {
            if (ReferenceEquals(_selectedProfile, value))
            {
                return;
            }

            _selectedProfile = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasSelectedProfile));
        }
    }

    public bool HasSelectedProfile => SelectedProfile is not null;

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled == value)
            {
                return;
            }

            _isEnabled = value;
            OnPropertyChanged();
            UpdateStatusSummary();
        }
    }

    public HotkeyDefinition? ActiveHotkey => _activeHotkey;

    public AppSettings LoadSettings()
    {
        var settings = _settingsService.Load();
        settings.Autostart = _autostartManager.IsEnabled();
        SmoothGammaTransition = settings.SmoothGammaTransition;
        LoadProfilesFromSettings(settings);
        
        // Apply saved theme and accent override
        ThemeManager.Instance.ApplyTheme(settings.Theme, settings.AccentOverride);
        
        return settings;
    }

    public void LoadProfilesFromSettings(AppSettings settings)
    {
        _activeProfileId = settings.ActiveProfileId;
        Profiles.Clear();

        foreach (var profile in settings.Profiles)
        {
            Profiles.Add(new ProfileItemViewModel(profile, profile.Id == _activeProfileId));
        }

        SelectedProfile = Profiles.FirstOrDefault(p => p.Id == _activeProfileId) ?? Profiles.FirstOrDefault();
        UpdateStatusSummary();
        NotifyTrayPresentationChanged();
    }

    public AppSettings CaptureSettings(
        bool useCtrl,
        bool useAlt,
        bool useShift,
        bool useWin,
        string hotkeyKey,
        bool autostart,
        bool minimizeToTray,
        bool gammaLockEnabled,
        bool showGameOsd,
        string theme,
        string accentOverride,
        string snowRefreshRate,
        string snowColor,
        string snowShape,
        double snowScale,
        string snowDirection,
        double snowSpeed,
        double snowSway,
        bool cornerBoostUseCtrl,
        bool cornerBoostUseAlt,
        bool cornerBoostUseShift,
        bool cornerBoostUseWin,
        string cornerBoostHotkeyKey)
    {
        SyncSelectedProfileToCollection();

        return new AppSettings
        {
            SettingsSchemaVersion = 2,
            Profiles = Profiles.Select(p => p.ToModel()).ToList(),
            ActiveProfileId = _activeProfileId,
            HotkeyKey = hotkeyKey,
            UseCtrl = useCtrl,
            UseAlt = useAlt,
            UseShift = useShift,
            UseWin = useWin,
            Autostart = autostart,
            MinimizeToTray = minimizeToTray,
            GammaLockEnabled = gammaLockEnabled,
            SmoothGammaTransition = SmoothGammaTransition,
            ShowGameOsd = showGameOsd,
            Theme = theme,
            AccentOverride = accentOverride,
            SnowRefreshRate = snowRefreshRate,
            SnowColor = snowColor,
            SnowShape = snowShape,
            SnowScale = snowScale,
            SnowDirection = snowDirection,
            SnowSpeed = snowSpeed,
            SnowSway = snowSway,
            CornerBoostUseCtrl = cornerBoostUseCtrl,
            CornerBoostUseAlt = cornerBoostUseAlt,
            CornerBoostUseShift = cornerBoostUseShift,
            CornerBoostUseWin = cornerBoostUseWin,
            CornerBoostHotkeyKey = cornerBoostHotkeyKey
        };
    }

    public void SaveSettings(AppSettings settings) => _settingsService.Save(settings);

    public ProfileItemViewModel AddProfile()
    {
        var model = new GammaProfile
        {
            Name = $"Профиль {Profiles.Count + 1}",
            GammaOne = GammaValues.DefaultGammaOne,
            GammaTwo = GammaValues.DefaultGammaTwo,
            UseFirstGamma = true
        };
        return AddProfile(model);
    }

    public ProfileItemViewModel AddProfile(GammaProfile model)
    {
        var item = new ProfileItemViewModel(model, isActive: false);
        Profiles.Add(item);
        SelectedProfile = item;
        OnPropertyChanged(nameof(CanDeleteProfile));
        NotifyTrayPresentationChanged();
        return item;
    }

    public bool CanDeleteProfile => Profiles.Count > 1;

    public bool TryDeleteProfile(ProfileItemViewModel profile, out string errorMessage)
    {
        errorMessage = string.Empty;
        if (Profiles.Count <= 1)
        {
            errorMessage = "Нельзя удалить последний профиль";
            return false;
        }

        var index = Profiles.IndexOf(profile);
        if (index < 0)
        {
            return false;
        }

        Profiles.RemoveAt(index);

        if (profile.Id == _activeProfileId)
        {
            var next = Profiles[Math.Min(index, Profiles.Count - 1)];
            ActivateProfile(next, apply: true);
        }

        if (ReferenceEquals(SelectedProfile, profile))
        {
            SelectedProfile = Profiles[Math.Min(index, Profiles.Count - 1)];
        }

        OnPropertyChanged(nameof(CanDeleteProfile));
        NotifyTrayPresentationChanged();
        return true;
    }

    private bool _manualOverride;

    public void ActivateProfile(ProfileItemViewModel profile, bool apply = true, bool manual = true)
    {
        if (manual)
        {
            _manualOverride = true;
        }

        _activeProfileId = profile.Id;

        foreach (var item in Profiles)
        {
            item.IsActive = item.Id == profile.Id;
        }

        SelectedProfile = profile;

        if (apply && IsEnabled)
        {
            if (ApplyCurrentGamma() && !manual)
            {
                ShowGammaOsd(profile);
            }
        }
        else
        {
            UpdateStatusSummary();
        }

        NotifyTrayPresentationChanged();
    }

    public void ActivateProfile(Guid profileId, bool apply = true)
    {
        var profile = Profiles.FirstOrDefault(p => p.Id == profileId);
        if (profile is not null)
        {
            ActivateProfile(profile, apply);
        }
    }

    public bool SmoothGammaTransition { get; set; } = true;

    public async Task ToggleActiveProfileGammaAsync()
    {
        _manualOverride = true;
        var active = Profiles.FirstOrDefault(p => p.Id == _activeProfileId);
        if (active is null || !IsEnabled)
        {
            return;
        }

        active.UseFirstGamma = !active.UseFirstGamma;
        var success = SmoothGammaTransition
            ? await _gammaController.FadeToAsync(GammaValues.ToExponent(active.ActiveGammaValue),
                active.DarkCornerBoost, active.ShadowBoostLevel, active.Color)
            : ApplyCurrentGamma();
        if (success is null)
        {
            return;
        }
        if (success.Value)
        {
            UpdateStatusSummary();
            ShowGammaOsd(active);
        }
        else
        {
            StatusMessage = GammaApplyError;
        }
        NotifyTrayPresentationChanged();
    }

    public void ApplyPreset(GammaPreset preset)
    {
        if (SelectedProfile is not { } profile)
        {
            return;
        }

        profile.GammaTwo = GammaValues.FromExponent(preset.Gamma);
        profile.UseFirstGamma = false;
        profile.DarkCornerBoost = preset.DarkCornerBoost;
        profile.ShadowBoostLevel = preset.ShadowBoostLevel;
        profile.Color = preset.Color;
        ActivateProfile(profile);
    }

    private void ShowGammaOsd(ProfileItemViewModel profile)
    {
        var slot = profile.UseFirstGamma ? 1 : 2;
        var gamma = GammaValues.ToExponent(profile.ActiveGammaValue);
        GameOsdRequested?.Invoke($"{profile.Name} · Гамма {slot} ({gamma:0.00})");
    }

    public void ToggleCornerBoost()
    {
        _manualOverride = true;
        var active = Profiles.FirstOrDefault(p => p.Id == _activeProfileId);
        if (active is null || !IsEnabled)
        {
            return;
        }

        active.DarkCornerBoost = !active.DarkCornerBoost;
        ApplyCurrentGamma();
        NotifyTrayPresentationChanged();
    }

    /// <summary>Превью на экране только для активного профиля и текущего слота γ1/γ2.</summary>
    public bool CanPreviewGammaSlot(bool isFirstGamma) =>
        SelectedProfile is not null
        && IsEnabled
        && SelectedProfile.Id == _activeProfileId
        && SelectedProfile.UseFirstGamma == isFirstGamma;

    public void PreviewProfile(bool isFirstGamma)
    {
        if (!CanPreviewGammaSlot(isFirstGamma))
        {
            return;
        }

        var profile = SelectedProfile!;
        var value = isFirstGamma ? profile.GammaOne : profile.GammaTwo;
        ApplyGammaValue(profile, value);
    }

    public bool ApplyCurrentGamma()
    {
        var active = Profiles.FirstOrDefault(p => p.Id == _activeProfileId);
        if (active is null)
        {
            UpdateStatusSummary();
            return true;
        }

        return ApplyGammaValue(active, active.ActiveGammaValue);
    }

    internal void ConfigureDisplays(IReadOnlyList<DisplayInfo> displays, string? target, bool topologyChanged) =>
        _gammaController.ConfigureDisplays(displays, target, topologyChanged);

    internal void RefreshCurrentGamma()
    {
        if (IsEnabled && !_gammaController.IsTransitioning && Profiles.FirstOrDefault(profile => profile.IsActive) is { } active)
        {
            ApplyGammaValue(active, active.ActiveGammaValue, refreshing: true);
        }
    }

    public bool TrySetSelectedGammaOne(int value, out string errorMessage) =>
        TrySetSelectedGamma(value, isFirst: true, out errorMessage);

    public bool TrySetSelectedGammaTwo(int value, out string errorMessage) =>
        TrySetSelectedGamma(value, isFirst: false, out errorMessage);

    public bool TrySetSelectedGammaOne(string text, out string errorMessage) =>
        TrySetSelectedGamma(text, isFirst: true, out errorMessage);

    public bool TrySetSelectedGammaTwo(string text, out string errorMessage) =>
        TrySetSelectedGamma(text, isFirst: false, out errorMessage);

    private bool TrySetSelectedGamma(string text, bool isFirst, out string errorMessage)
    {
        if (!GammaValues.TryParse(text, out var value))
        {
            errorMessage = $"Ошибка: введите число от {GammaMin} до {GammaMax}";
            return false;
        }

        return TrySetSelectedGamma(value, isFirst, out errorMessage);
    }

    private bool TrySetSelectedGamma(int value, bool isFirst, out string errorMessage)
    {
        if (SelectedProfile is null)
        {
            errorMessage = "Выберите профиль";
            return false;
        }

        if (value < GammaMin || value > GammaMax)
        {
            errorMessage = $"Ошибка: введите число от {GammaMin} до {GammaMax}";
            return false;
        }

        if (isFirst)
        {
            SelectedProfile.GammaOne = value;
        }
        else
        {
            SelectedProfile.GammaTwo = value;
        }

        errorMessage = string.Empty;
        return true;
    }

    public void CommitSelectedProfileEdits()
    {
        if (SelectedProfile is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(SelectedProfile.Name))
        {
            SelectedProfile.Name = "Профиль";
        }

        if (SelectedProfile.Id == _activeProfileId && IsEnabled)
        {
            ApplyCurrentGamma();
        }

        UpdateStatusSummary();
        NotifyTrayPresentationChanged();
    }

    public HotkeyDefinition? TryBuildHotkey(
        bool useCtrl,
        bool useAlt,
        bool useShift,
        bool useWin,
        string? hotkeyKey,
        out string errorMessage)
    {
        errorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(hotkeyKey) ||
            !Enum.TryParse<Key>(hotkeyKey, out var key))
        {
            errorMessage = "Ошибка: выберите хоткей";
            return null;
        }

        var modifiers = ModifierKeys.None;
        if (useCtrl) modifiers |= ModifierKeys.Control;
        if (useAlt) modifiers |= ModifierKeys.Alt;
        if (useShift) modifiers |= ModifierKeys.Shift;
        if (useWin) modifiers |= ModifierKeys.Windows;

        return new HotkeyDefinition
        {
            Key = key,
            Modifiers = modifiers
        };
    }

    public HotkeyDefinition CreateHotkeyFromSettings(AppSettings settings) =>
        TryBuildHotkey(settings.UseCtrl, settings.UseAlt, settings.UseShift, settings.UseWin, settings.HotkeyKey, out _) ??
        new HotkeyDefinition { Key = Key.F9 };

    public HotkeyDefinition CreateCornerBoostHotkeyFromSettings(AppSettings settings) =>
        TryBuildHotkey(settings.CornerBoostUseCtrl, settings.CornerBoostUseAlt, settings.CornerBoostUseShift, settings.CornerBoostUseWin, settings.CornerBoostHotkeyKey, out _) ??
        new HotkeyDefinition { Key = Key.None };

    public void SetAutostart(bool enabled) => _autostartManager.SetEnabled(enabled);

    public void SetActiveHotkey(HotkeyDefinition? hotkey)
    {
        if (_activeHotkey != hotkey)
        {
            _activeHotkey = hotkey;
            OnPropertyChanged(nameof(ActiveHotkey));
        }

        UpdateStatusSummary();
    }

    public void ResetToDefaultGamma()
    {
        var active = Profiles.FirstOrDefault(p => p.Id == _activeProfileId);
        if (active is not null)
        {
            active.GammaOne = 100;
            active.GammaTwo = 100;
            active.UseFirstGamma = true;
            active.DarkCornerBoost = false;
            active.ShadowBoostLevel = 0;
            active.Color = ColorCorrection.Neutral;
        }

        var restored = _gammaController.RestoreDefaultGamma();
        if (active is not null)
        {
            var settings = _settingsService.Load();
            settings.Profiles = Profiles.Select(p => p.ToModel()).ToList();
            settings.ActiveProfileId = _activeProfileId;
            _settingsService.Save(settings);
        }

        NotifyTrayPresentationChanged();
        if (!restored)
        {
            StatusMessage = "Ошибка сброса гаммы";
            return;
        }

        StatusMessage = "Сброшено: γ = 1.0 (стандарт Windows)";
        GameOsdRequested?.Invoke(active is null ? "Сброс гаммы (1.00)" : $"{active.Name} · Сброс гаммы (1.00)");
        _logger.Info("Gamma reset to 1.0 by user. Profile parameters reset to defaults.");
    }

    public void RestoreDefaultGamma() => _ = _gammaController.RestoreDefaultGamma();

    public void SetEnabled(bool enabled)
    {
        IsEnabled = enabled;
        if (!enabled)
        {
            RestoreDefaultGamma();
            StatusMessage = BuildStatusSummaryLine();
            _logger.Info("Enabled changed: false");
            return;
        }

        ApplyCurrentGamma();
        _logger.Info("Enabled changed: true");
    }

    public void OnHotkeyRegistrationFailed(string errorMessage)
    {
        StatusMessage = errorMessage;
        _logger.Error($"Failed to register hotkey: {errorMessage}");
    }

    public IReadOnlyList<ProfileTrayInfo> GetTrayProfiles() =>
        Profiles.Select(p => new ProfileTrayInfo(
            p.Id,
            p.Name,
            p.GammaOne,
            p.GammaTwo,
            p.UseFirstGamma,
            p.IsActive)).ToList();

    public string TrayHint => BuildStatusSummaryLine();

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _gammaController.Dispose();
        _disposed = true;
    }

    private bool ApplyGammaValue(ProfileItemViewModel profile, int gammaValue, bool refreshing = false)
    {
        if (!IsEnabled)
        {
            UpdateStatusSummary();
            return true;
        }

        var gamma = GammaValues.ToExponent(gammaValue);
        var success = _gammaController.ApplyGamma(gamma, profile.DarkCornerBoost, profile.ShadowBoostLevel, profile.Color);
        if (!success)
        {
            StatusMessage = GammaApplyError;
            return false;
        }

        if (!refreshing || StatusMessage == GammaApplyError)
        {
            UpdateStatusSummary();
        }
        return true;
    }

    private void SyncSelectedProfileToCollection()
    {
        if (SelectedProfile is null)
        {
            return;
        }

        SelectedProfile.Name = SelectedProfile.Name.Trim();
    }

    private string BuildStatusSummaryLine()
    {
        var hotkeyText = _activeHotkey?.ToString() ?? "не задан";
        if (!IsEnabled)
        {
            return $"Выкл · хоткей {hotkeyText}";
        }

        var active = Profiles.FirstOrDefault(p => p.Id == _activeProfileId);
        if (active is null)
        {
            return $"Вкл · {hotkeyText}";
        }

        var slot = active.UseFirstGamma ? "1" : "2";
        var value = active.ActiveGammaValue;
        var gamma = GammaValues.ToExponent(value);
        return $"Вкл · {hotkeyText} · {active.Name} γ{slot}: {value} (γ = {gamma:0.##})";
    }

    private void UpdateStatusSummary() => StatusMessage = BuildStatusSummaryLine();

    private string _lastForegroundProcess = string.Empty;

    internal Guid? ForegroundGameId { get; private set; }
    internal bool ForegroundMatchesProfile => ForegroundGameId.HasValue;

    public void CheckActiveWindowAndAutoSwitch()
    {
        if (!IsEnabled)
        {
            return;
        }

        var hwnd = DisplayService.GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
        {
            _lastForegroundProcess = string.Empty;
            ForegroundGameId = null;
            return;
        }

        _ = GetWindowThreadProcessId(hwnd, out var processId);
        if (processId == 0)
        {
            _lastForegroundProcess = string.Empty;
            ForegroundGameId = null;
            return;
        }

        string processName;
        try
        {
            using var proc = System.Diagnostics.Process.GetProcessById((int)processId);
            processName = proc.ProcessName + ".exe";
        }
        catch
        {
            _lastForegroundProcess = string.Empty;
            ForegroundGameId = null;
            return;
        }

        // Try to find matching profile by AttachedProcesses
        ProfileItemViewModel? matchedProfile = null;
        foreach (var p in Profiles)
        {
            if (string.IsNullOrWhiteSpace(p.AttachedProcesses))
            {
                continue;
            }

            var exes = p.AttachedProcesses.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries)
                .Select(e => e.Trim().ToLowerInvariant());

            if (exes.Contains(processName.ToLowerInvariant()))
            {
                matchedProfile = p;
                break;
            }
        }

        if (string.Equals(_lastForegroundProcess, processName, StringComparison.OrdinalIgnoreCase) &&
            ForegroundGameId == matchedProfile?.Id)
            return;

        _lastForegroundProcess = processName;
        ForegroundGameId = matchedProfile?.Id;
        if (matchedProfile is not null)
        {
            // Game window active -> switch automatically and clear manual override so game profile takes over
            if (_activeProfileId != matchedProfile.Id)
            {
                _manualOverride = false;
                ActivateProfile(matchedProfile, apply: true, manual: false);
            }
        }
        else
        {
            // Desktop / non-game window active -> if manual override is active, do not disturb user. 
            // Otherwise, switch to default desktop profile if defined.
            if (_manualOverride)
            {
                return;
            }

            var defaultDesktop = Profiles.FirstOrDefault(p => p.IsDefaultDesktop) ?? Profiles.FirstOrDefault();
            if (defaultDesktop is not null && _activeProfileId != defaultDesktop.Id)
            {
                ActivateProfile(defaultDesktop, apply: true, manual: false);
            }
        }
    }

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    private void NotifyTrayPresentationChanged() => TrayPresentationChanged?.Invoke();

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed record ProfileTrayInfo(
    Guid Id,
    string Name,
    int GammaOne,
    int GammaTwo,
    bool UseFirstGamma,
    bool IsActive);
