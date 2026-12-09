using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace GammaToggleApp.Services;

public sealed class ThemeManager
{
    public static readonly ThemeManager Instance = new();

    private ThemeManager() { }

    public event Action? ThemeChanged;

    public IReadOnlyList<ThemeDefinition> AvailableThemes { get; } = new List<ThemeDefinition>
    {
        new ThemeDefinition
        {
            Name = "SKELP Amber (По умолчанию)",
            Key = "SKELP Amber",
            BgDark = "#0E0E11",
            BgPanel = "#16161B",
            BgElevated = "#1C1C23",
            BorderSubtle = "#26262E",
            Accent = "#E5A93C",
            AccentDim = "#B88A2E",
            TextPrimary = "#E8E6E0",
            TextMuted = "#7A7A82"
        },
        new ThemeDefinition
        {
            Name = "Soft Violet (Классическая)",
            Key = "Soft Violet",
            BgDark = "#12101C",
            BgPanel = "#1A1728",
            BgElevated = "#231F36",
            BorderSubtle = "#2D2842",
            Accent = "#9D7BFF",
            AccentDim = "#7B5CD6",
            TextPrimary = "#E8E6F0",
            TextMuted = "#8E8AA3"
        },
        new ThemeDefinition
        {
            Name = "Arctic Cyan",
            Key = "Arctic Cyan",
            BgDark = "#0D1318",
            BgPanel = "#141D24",
            BgElevated = "#1B2730",
            BorderSubtle = "#22303C",
            Accent = "#38BDF8",
            AccentDim = "#0284C7",
            TextPrimary = "#E0F2FE",
            TextMuted = "#7DD3FC"
        },
        new ThemeDefinition
        {
            Name = "Emerald Stealth",
            Key = "Emerald Stealth",
            BgDark = "#0D1412",
            BgPanel = "#141F1C",
            BgElevated = "#1B2925",
            BorderSubtle = "#21332E",
            Accent = "#34D399",
            AccentDim = "#059669",
            TextPrimary = "#E8F5E9",
            TextMuted = "#6EE7B7"
        },
        new ThemeDefinition
        {
            Name = "Crimson Obsidian",
            Key = "Crimson Obsidian",
            BgDark = "#120E10",
            BgPanel = "#1B1417",
            BgElevated = "#241B1F",
            BorderSubtle = "#302329",
            Accent = "#F43F5E",
            AccentDim = "#BE123C",
            TextPrimary = "#FFF1F2",
            TextMuted = "#FDA4AF"
        }
    };

    public string CurrentThemeKey { get; private set; } = "SKELP Amber";

    public void ApplyTheme(string themeKey)
    {
        var theme = AvailableThemes.FirstOrDefault(t => t.Key == themeKey) ?? AvailableThemes[0];
        ApplyTheme(theme);
        CurrentThemeKey = theme.Key;
        ThemeChanged?.Invoke();
    }

    public void ApplyTheme(ThemeDefinition theme)
    {
        var resources = System.Windows.Application.Current.Resources;

        resources["BgDark"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BgDark);
        resources["BgPanel"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BgPanel);
        resources["BgElevated"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BgElevated);
        resources["BorderSubtle"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BorderSubtle);
        resources["AccentAmber"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.Accent);
        resources["AccentAmberDim"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.AccentDim);
        resources["TextPrimary"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.TextPrimary);
        resources["TextMuted"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.TextMuted);

        RefreshBrushResources(resources, theme);
    }

    private void RefreshBrushResources(ResourceDictionary resources, ThemeDefinition theme)
    {
        var bgDarkColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BgDark);
        var bgPanelColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BgPanel);
        var bgElevatedColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BgElevated);
        var borderSubtleColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BorderSubtle);
        var accentColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.Accent);
        var accentDimColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.AccentDim);
        var textPrimaryColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.TextPrimary);
        var textMutedColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.TextMuted);

        resources["BgDarkBrush"] = new SolidColorBrush(bgDarkColor);
        resources["BgPanelBrush"] = new SolidColorBrush(bgPanelColor);
        resources["BgElevatedBrush"] = new SolidColorBrush(bgElevatedColor);
        resources["AccentAmberBrush"] = new SolidColorBrush(accentColor);
        resources["AccentAmberDimBrush"] = new SolidColorBrush(accentDimColor);
        resources["TextPrimaryBrush"] = new SolidColorBrush(textPrimaryColor);
        resources["TextMutedBrush"] = new SolidColorBrush(textMutedColor);
        resources["BorderSubtleBrush"] = new SolidColorBrush(borderSubtleColor);

        var buttonGradient = new LinearGradientBrush
        {
            StartPoint = new System.Windows.Point(0, 0),
            EndPoint = new System.Windows.Point(1, 1)
        };
        buttonGradient.GradientStops.Add(new GradientStop(LightenColor(accentColor, 0.15), 0));
        buttonGradient.GradientStops.Add(new GradientStop(accentColor, 0.6));
        buttonGradient.GradientStops.Add(new GradientStop(LightenColor(accentColor, 0.25), 1));
        resources["NeonButtonGradient"] = buttonGradient;

        var accentLineGradient = new LinearGradientBrush
        {
            StartPoint = new System.Windows.Point(0, 0),
            EndPoint = new System.Windows.Point(1, 0)
        };
        accentLineGradient.GradientStops.Add(new GradientStop(DarkenColor(accentColor, 0.4), 0));
        accentLineGradient.GradientStops.Add(new GradientStop(accentColor, 0.5));
        accentLineGradient.GradientStops.Add(new GradientStop(DarkenColor(accentColor, 0.4), 1));
        resources["AccentLineGradient"] = accentLineGradient;

        resources["GlowSoft"] = new DropShadowEffect
        {
            Color = accentColor,
            BlurRadius = 16,
            ShadowDepth = 0,
            Opacity = 0
        };

        resources["GlowFocus"] = new DropShadowEffect
        {
            Color = accentColor,
            BlurRadius = 14,
            ShadowDepth = 0,
            Opacity = 0
        };

        resources["GlowHover"] = new DropShadowEffect
        {
            Color = accentColor,
            BlurRadius = 20,
            ShadowDepth = 0,
            Opacity = 0
        };
    }

    private static System.Windows.Media.Color LightenColor(System.Windows.Media.Color color, double factor)
    {
        var r = (byte)Math.Min(255, color.R + (255 - color.R) * factor);
        var g = (byte)Math.Min(255, color.G + (255 - color.G) * factor);
        var b = (byte)Math.Min(255, color.B + (255 - color.B) * factor);
        return System.Windows.Media.Color.FromRgb(r, g, b);
    }

    private static System.Windows.Media.Color DarkenColor(System.Windows.Media.Color color, double factor)
    {
        var r = (byte)Math.Max(0, color.R * (1 - factor));
        var g = (byte)Math.Max(0, color.G * (1 - factor));
        var b = (byte)Math.Max(0, color.B * (1 - factor));
        return System.Windows.Media.Color.FromRgb(r, g, b);
    }

    public ThemeDefinition GetCurrentTheme() =>
        AvailableThemes.FirstOrDefault(t => t.Key == CurrentThemeKey) ?? AvailableThemes[0];

    public ThemeDefinition GetThemeByKey(string key) =>
        AvailableThemes.FirstOrDefault(t => t.Key == key) ?? AvailableThemes[0];
}

public sealed class ThemeDefinition
{
    public string Name { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string BgDark { get; set; } = string.Empty;
    public string BgPanel { get; set; } = string.Empty;
    public string BgElevated { get; set; } = string.Empty;
    public string BorderSubtle { get; set; } = string.Empty;
    public string Accent { get; set; } = string.Empty;
    public string AccentDim { get; set; } = string.Empty;
    public string TextPrimary { get; set; } = string.Empty;
    public string TextMuted { get; set; } = string.Empty;
}