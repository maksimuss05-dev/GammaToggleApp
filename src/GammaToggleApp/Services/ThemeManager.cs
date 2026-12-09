using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace GammaToggleApp.Services;

public sealed class ThemeManager
{
    public static readonly ThemeManager Instance = new();

    private ThemeManager() { }

    public event Action? ThemeChanged;

    public IReadOnlyList<ThemeDefinition> AvailableThemes { get; } = new List<ThemeDefinition>
    {
        // 1. SKELP Amber (графит + теплый янтарь)
        new ThemeDefinition
        {
            Name = "SKELP Amber",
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
        // 2. Subnautica Deep (глубокий океанический темно-синий + биолюминесцентный бирюзовый)
        new ThemeDefinition
        {
            Name = "Subnautica Deep",
            Key = "Subnautica Deep",
            BgDark = "#050D18",
            BgPanel = "#09182B",
            BgElevated = "#0D2138",
            BorderSubtle = "#1A3A5C",
            Accent = "#00E5FF",
            AccentDim = "#00B4CC",
            TextPrimary = "#E0F7FF",
            TextMuted = "#6EC6D9"
        },
        // 3. Cozy Bear (пастельно-розовая и карамельно-шоколадная палитра)
        new ThemeDefinition
        {
            Name = "Cozy Bear",
            Key = "Cozy Bear",
            BgDark = "#FADAD8",
            BgPanel = "#FDF6EC",
            BgElevated = "#F5E6D3",
            BorderSubtle = "#DFC3AD",
            Accent = "#C88B59",
            AccentDim = "#A67448",
            TextPrimary = "#4B2E1E",
            TextMuted = "#8B6B4F"
        },
        // 4. Monochrome Dark (угольно-черный + чисто белый акцент)
        new ThemeDefinition
        {
            Name = "Monochrome Dark",
            Key = "Monochrome Dark",
            BgDark = "#0A0A0C",
            BgPanel = "#121214",
            BgElevated = "#1A1A1C",
            BorderSubtle = "#2A2A2C",
            Accent = "#F4F4F6",
            AccentDim = "#D4D4D6",
            TextPrimary = "#F4F4F6",
            TextMuted = "#A3A3A3"
        },
        // 5. Pure Light (светлый фон + графитово-черный акцент)
        new ThemeDefinition
        {
            Name = "Pure Light",
            Key = "Pure Light",
            BgDark = "#F5F6F8",
            BgPanel = "#FFFFFF",
            BgElevated = "#FAFBFC",
            BorderSubtle = "#E4E6E8",
            Accent = "#18181B",
            AccentDim = "#3F3F46",
            TextPrimary = "#141518",
            TextMuted = "#71717A"
        },
        // 6. Warm Cream (кремовый фон + карамельно-бронзовый акцент)
        new ThemeDefinition
        {
            Name = "Warm Cream",
            Key = "Warm Cream",
            BgDark = "#F3EDE2",
            BgPanel = "#FAF6EE",
            BgElevated = "#F5EEDC",
            BorderSubtle = "#E8DCC8",
            Accent = "#B86B28",
            AccentDim = "#9A5A22",
            TextPrimary = "#2C241B",
            TextMuted = "#8C7A65"
        },
        // 7. Arctic Cyan (темно-сланцевый + ледяной голубой)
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
        // 8. Soft Violet (ночной фиолетовый + мягкий неон-сирень)
        new ThemeDefinition
        {
            Name = "Soft Violet",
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
        // 9. Emerald Stealth (тактический темно-зеленый + изумруд)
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
        // 10. Crimson Obsidian (обсидиан + неоновый малиново-красный)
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
        },
        // 11. Cyberpunk Yellow (глубокий сине-черный + кислотно-желтый)
        new ThemeDefinition
        {
            Name = "Cyberpunk Yellow",
            Key = "Cyberpunk Yellow",
            BgDark = "#0A0A12",
            BgPanel = "#12121A",
            BgElevated = "#1A1A24",
            BorderSubtle = "#2A2A3A",
            Accent = "#FCEE09",
            AccentDim = "#D4C607",
            TextPrimary = "#FFFBE0",
            TextMuted = "#E8E06B"
        },
        // 12. Synthwave Sunset (темный индиго + неоново-розовый)
        new ThemeDefinition
        {
            Name = "Synthwave Sunset",
            Key = "Synthwave Sunset",
            BgDark = "#0F0A1A",
            BgPanel = "#1A1228",
            BgElevated = "#241A36",
            BorderSubtle = "#3A2A50",
            Accent = "#FF2A85",
            AccentDim = "#D61A6E",
            TextPrimary = "#FFE8F4",
            TextMuted = "#E89DBC"
        },
        // 13. Nordic Frost (холодный серо-синий Nord + морозный голубой)
        new ThemeDefinition
        {
            Name = "Nordic Frost",
            Key = "Nordic Frost",
            BgDark = "#2E3440",
            BgPanel = "#3B4252",
            BgElevated = "#434C5E",
            BorderSubtle = "#4C566A",
            Accent = "#88C0D0",
            AccentDim = "#5E81AC",
            TextPrimary = "#ECEFF4",
            TextMuted = "#D8DEE9"
        },
        // 14. Matrix Terminal (черный терминал + матричный зеленый)
        new ThemeDefinition
        {
            Name = "Matrix Terminal",
            Key = "Matrix Terminal",
            BgDark = "#000000",
            BgPanel = "#0D110D",
            BgElevated = "#1A1F1A",
            BorderSubtle = "#2A3A2A",
            Accent = "#00FF41",
            AccentDim = "#00CC33",
            TextPrimary = "#00FF41",
            TextMuted = "#00AA33"
        },
        // 15. Blood Moon (темно-бордовый + алый)
        new ThemeDefinition
        {
            Name = "Blood Moon",
            Key = "Blood Moon",
            BgDark = "#1A0A0C",
            BgPanel = "#2A1216",
            BgElevated = "#3A1A20",
            BorderSubtle = "#4A222A",
            Accent = "#FF3B30",
            AccentDim = "#CC2E26",
            TextPrimary = "#FFE0E0",
            TextMuted = "#D99A9A"
        },
        // 16. Royal Gold (черный бархат + королевское золото)
        new ThemeDefinition
        {
            Name = "Royal Gold",
            Key = "Royal Gold",
            BgDark = "#080808",
            BgPanel = "#101010",
            BgElevated = "#1A1A1A",
            BorderSubtle = "#2A2A2A",
            Accent = "#FFD700",
            AccentDim = "#CCAC00",
            TextPrimary = "#FFF8DC",
            TextMuted = "#E8D8A0"
        }
    };

    public string CurrentThemeKey { get; private set; } = "SKELP Amber";

    private string _currentAccentOverride = "По теме";
    public string CurrentAccentOverride
    {
        get => _currentAccentOverride;
        private set
        {
            _currentAccentOverride = value;
        }
    }

    public void ApplyTheme(string themeKey)
    {
        var theme = AvailableThemes.FirstOrDefault(t => t.Key == themeKey) ?? AvailableThemes[0];
        ApplyTheme(theme);
        CurrentThemeKey = theme.Key;
        // Сбрасываем акцент на "По теме" при смене темы
        CurrentAccentOverride = "По теме";
        ThemeChanged?.Invoke();
    }

    public void ApplyTheme(string themeKey, string accentOverride)
    {
        var theme = AvailableThemes.FirstOrDefault(t => t.Key == themeKey) ?? AvailableThemes[0];
        ApplyTheme(theme, accentOverride);
        CurrentThemeKey = theme.Key;
        CurrentAccentOverride = accentOverride;
        ThemeChanged?.Invoke();
    }

    public void ApplyTheme(ThemeDefinition theme)
    {
        ApplyTheme(theme, "По теме");
    }

    public void ApplyTheme(ThemeDefinition theme, string accentOverride)
    {
        var resources = System.Windows.Application.Current.Resources;

        resources["BgDark"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BgDark);
        resources["BgPanel"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BgPanel);
        resources["BgElevated"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BgElevated);
        resources["BorderSubtle"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BorderSubtle);
        resources["TextPrimary"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.TextPrimary);
        resources["TextMuted"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.TextMuted);

        // Определяем акцент: родной темы или переопределенный
        var (accentHex, accentDimHex) = ResolveAccent(theme, accentOverride);

        resources["AccentAmber"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(accentHex);
        resources["AccentAmberDim"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(accentDimHex);

        RefreshBrushResources(resources, theme, accentHex, accentDimHex);
    }

    private (string accent, string accentDim) ResolveAccent(ThemeDefinition theme, string accentOverride)
    {
        return accentOverride switch
        {
            "По теме" => (theme.Accent, theme.AccentDim),
            "Янтарный" => ("#E5A93C", "#B88A2E"),
            "Бирюзовый" => ("#00E5FF", "#00B4CC"),
            "Карамельный" => ("#C88B59", "#A67448"),
            "Румяный розовый" => ("#FF2A85", "#D61A6E"),
            "Белый" => ("#F4F4F6", "#D4D4D6"),
            "Черный" => ("#18181B", "#3F3F46"),
            "Фиолетовый" => ("#9D7BFF", "#7B5CD6"),
            "Изумрудный" => ("#34D399", "#059669"),
            "Красный" => ("#FF3B30", "#CC2E26"),
            "Золотой" => ("#FFD700", "#CCAC00"),
            _ => (theme.Accent, theme.AccentDim)
        };
    }

    private void RefreshBrushResources(ResourceDictionary resources, ThemeDefinition theme, string accentHex, string accentDimHex)
    {
        var bgDarkColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BgDark);
        var bgPanelColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BgPanel);
        var bgElevatedColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BgElevated);
        var borderSubtleColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.BorderSubtle);
        var textPrimaryColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.TextPrimary);
        var textMutedColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(theme.TextMuted);
        var accentColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(accentHex);
        var accentDimColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(accentDimHex);

        resources["BgDarkBrush"] = new SolidColorBrush(bgDarkColor);
        resources["BgPanelBrush"] = new SolidColorBrush(bgPanelColor);
        resources["BgElevatedBrush"] = new SolidColorBrush(bgElevatedColor);
        resources["AccentAmberBrush"] = new SolidColorBrush(accentColor);
        resources["AccentAmberDimBrush"] = new SolidColorBrush(accentDimColor);
        resources["TextPrimaryBrush"] = new SolidColorBrush(textPrimaryColor);
        resources["TextMutedBrush"] = new SolidColorBrush(textMutedColor);
        resources["BorderSubtleBrush"] = new SolidColorBrush(borderSubtleColor);

        // Auto-contrast foreground for accent button: calculate luminance of accent color
        // Luminance = 0.299*R + 0.587*G + 0.114*B (normalized to 0-1)
        double luminance = (0.299 * accentColor.R + 0.587 * accentColor.G + 0.114 * accentColor.B) / 255.0;
        var accentForegroundColor = luminance > 0.5 
            ? System.Windows.Media.Color.FromRgb(0x11, 0x11, 0x15)  // Dark text for light accents
            : System.Windows.Media.Colors.White;                     // White text for dark accents
        resources["AccentForegroundBrush"] = new SolidColorBrush(accentForegroundColor);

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

    // Список доступных вариантов акцента для ComboBox
    public static readonly IReadOnlyList<string> AccentOptions = new List<string>
    {
        "По теме",
        "Янтарный",
        "Бирюзовый",
        "Карамельный",
        "Румяный розовый",
        "Белый",
        "Черный",
        "Фиолетовый",
        "Изумрудный",
        "Красный",
        "Золотой"
    };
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