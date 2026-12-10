namespace GammaToggleApp.Models;

public sealed record GammaPreset(string Name, double Gamma, bool DarkCornerBoost, int ShadowBoostLevel, ColorCorrection Color)
{
    internal static GammaPreset RustNvg { get; } = new("Rust (Дальние тени / NVG)", 1.85, true, 75, new(100, 115, 82, 75));

    public static IReadOnlyList<GammaPreset> All { get; } = Array.AsReadOnly<GammaPreset>(
    [
        new("CS2 / Valorant (Чёткие тени)", 1.30, false, 0, new(100, 103, 98, 25)),
        new("Escape from Tarkov (Ночь / Развязка)", 1.65, true, 55, new(100, 108, 95, 55)),
        new("Rust (Ночное видение)", 1.70, true, 60, new(100, 110, 90, 60)),
        RustNvg,
        new("Hunt: Showdown (Тёмные локации)", 1.50, true, 45, new(102, 100, 96, 40)),
        new("Кино / Тёплый вечер (Защита глаз)", 1.05, false, 0, new(108, 100, 75, 0))
    ]);
}
