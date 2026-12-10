using System.IO;
using System.Text.Json;
using GammaToggleApp.Models;

namespace GammaToggleApp.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _settingsPath;

    public SettingsService()
    {
        _settingsPath = ResolveSettingsPath();
    }

    public static string ResolveSettingsPath()
    {
        var baseDir = AppContext.BaseDirectory;
        var portableMarker = Path.Combine(baseDir, "portable.txt");
        var localSettings = Path.Combine(baseDir, "settings.json");

        if (File.Exists(portableMarker) || File.Exists(localSettings))
        {
            return localSettings;
        }

        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GammaToggleApp");
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, "settings.json");
    }

    public string SettingsFilePath => _settingsPath;

    public AppSettings Load()
    {
        if (!File.Exists(_settingsPath))
        {
            return CreateDefaultSettings();
        }

        try
        {
            var json = File.ReadAllText(_settingsPath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? CreateDefaultSettings();
            return Normalize(settings);
        }
        catch
        {
            return CreateDefaultSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        var normalized = Normalize(settings);
        var json = JsonSerializer.Serialize(normalized, JsonOptions);
        var temporaryPath = $"{_settingsPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, _settingsPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static AppSettings CreateDefaultSettings()
    {
        var game = new GammaProfile
        {
            Name = "Игра",
            GammaOne = GammaValues.DefaultGammaOne,
            GammaTwo = GammaValues.DefaultGammaTwo,
            UseFirstGamma = true
        };
        return new AppSettings
        {
            SettingsSchemaVersion = 2,
            Profiles = [game],
            ActiveProfileId = game.Id
        };
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        MigrateLegacyProfiles(settings);

        var useLegacyGammaScale = settings.SettingsSchemaVersion < 2;

        var profiles = settings.Profiles
            .Select(p => NormalizeProfile(p, useLegacyGammaScale))
            .ToList();

        if (profiles.Count == 0)
        {
            profiles.Add(new GammaProfile
            {
                Name = "Игра",
                GammaOne = GammaValues.DefaultGammaOne,
                GammaTwo = GammaValues.DefaultGammaTwo,
                UseFirstGamma = true
            });
        }

        var activeId = settings.ActiveProfileId;
        if (profiles.All(p => p.Id != activeId))
        {
            activeId = profiles[0].Id;
        }

        return new AppSettings
        {
            SettingsSchemaVersion = 2,
            Profiles = profiles,
            ActiveProfileId = activeId,
            HotkeyKey = string.IsNullOrWhiteSpace(settings.HotkeyKey) ? "F9" : settings.HotkeyKey,
            UseCtrl = settings.UseCtrl,
            UseAlt = settings.UseAlt,
            UseShift = settings.UseShift,
            UseWin = settings.UseWin,
            Autostart = settings.Autostart,
            MinimizeToTray = settings.MinimizeToTray,
            GammaLockEnabled = settings.GammaLockEnabled,
            SmoothGammaTransition = settings.SmoothGammaTransition,
            ShowGameOsd = settings.ShowGameOsd,
            Crosshair = settings.Crosshair ?? new(),
            GameAudio = settings.GameAudio ?? new(),
            Osd = settings.Osd?.Normalize() ?? new(),
            TargetMonitorId = string.IsNullOrWhiteSpace(settings.TargetMonitorId) ? null : settings.TargetMonitorId,
            WindowPlacement = settings.WindowPlacement is { } placement && placement.IsValid() ? placement : null,
            CardLayout = settings.CardLayout,
            UiScale = AppSettings.NormalizeUiScale(settings.UiScale),
            Theme = string.IsNullOrWhiteSpace(settings.Theme) ? "SKELP Amber" : settings.Theme,
            AccentOverride = string.IsNullOrWhiteSpace(settings.AccentOverride) ? "По теме" : settings.AccentOverride,
            SnowRefreshRate = string.IsNullOrWhiteSpace(settings.SnowRefreshRate) ? "60 Гц" : settings.SnowRefreshRate,
            SnowColor = string.IsNullOrWhiteSpace(settings.SnowColor) ? "Белый" : settings.SnowColor,
            SnowShape = string.IsNullOrWhiteSpace(settings.SnowShape) ? "Снежинки" : settings.SnowShape,
            SnowScale = settings.SnowScale <= 0 ? 1.0 : Math.Clamp(settings.SnowScale, 0.5, 2.5),
            SnowDirection = string.IsNullOrWhiteSpace(settings.SnowDirection) ? "Сверху вниз" : settings.SnowDirection,
            SnowSpeed = settings.SnowSpeed <= 0 ? 1.0 : Math.Clamp(settings.SnowSpeed, 0.5, 2.0),
            SnowSway = settings.SnowSway < 0 ? 1.0 : Math.Clamp(settings.SnowSway, 0.0, 2.0),
            CornerBoostHotkeyKey = string.IsNullOrWhiteSpace(settings.CornerBoostHotkeyKey) ? "None" : settings.CornerBoostHotkeyKey,
            CornerBoostUseCtrl = settings.CornerBoostUseCtrl,
            CornerBoostUseAlt = settings.CornerBoostUseAlt,
            CornerBoostUseShift = settings.CornerBoostUseShift,
            CornerBoostUseWin = settings.CornerBoostUseWin
        };
    }

    private static GammaProfile NormalizeProfile(GammaProfile p, bool useLegacyGammaScale)
    {
        var gammaOne = p.GammaOne;
        var gammaTwo = p.GammaTwo;

        if (gammaOne <= 0 && gammaTwo <= 0 && p.GammaValue > 0)
        {
            gammaOne = p.GammaValue;
            gammaTwo = GammaValues.DefaultGammaTwo;
        }

        if (gammaOne <= 0)
        {
            gammaOne = GammaValues.DefaultGammaOne;
        }

        if (gammaTwo <= 0)
        {
            gammaTwo = GammaValues.DefaultGammaTwo;
        }

        if (useLegacyGammaScale)
        {
            gammaOne = GammaValues.MigrateLegacyHundredths(gammaOne);
            gammaTwo = GammaValues.MigrateLegacyHundredths(gammaTwo);
        }
        else
        {
            gammaOne = GammaValues.Clamp(gammaOne);
            gammaTwo = GammaValues.Clamp(gammaTwo);
        }

        var color = new ColorCorrection(p.Red, p.Green, p.Blue, p.ShadowContrast).Normalize();
        return new GammaProfile
        {
            Id = p.Id == Guid.Empty ? Guid.NewGuid() : p.Id,
            Name = string.IsNullOrWhiteSpace(p.Name) ? "Профиль" : p.Name.Trim(),
            GammaOne = gammaOne,
            GammaTwo = gammaTwo,
            UseFirstGamma = p.UseFirstGamma,
            DarkCornerBoost = p.DarkCornerBoost,
            ShadowBoostLevel = Math.Clamp(p.ShadowBoostLevel, 0, 100),
            Red = color.Red,
            Green = color.Green,
            Blue = color.Blue,
            ShadowContrast = color.ShadowContrast,
            IsDefaultDesktop = p.IsDefaultDesktop,
            BassLevel = Math.Clamp(p.BassLevel, 0, 4),
            AttachedProcesses = p.AttachedProcesses?.Trim() ?? string.Empty
        };
    }

    private static void MigrateLegacyProfiles(AppSettings settings)
    {
        if (settings.Profiles.Count > 0)
        {
            return;
        }

        var first = new GammaProfile
        {
            Name = "Профиль 1",
            GammaOne = settings.GammaOne > 0 ? settings.GammaOne : GammaValues.DefaultGammaOne,
            GammaTwo = settings.GammaTwo > 0 ? settings.GammaTwo : GammaValues.DefaultGammaTwo,
            UseFirstGamma = settings.IsFirstProfileActive
        };

        settings.Profiles = [first];
        settings.ActiveProfileId = first.Id;
    }
}
