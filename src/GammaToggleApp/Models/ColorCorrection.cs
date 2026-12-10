namespace GammaToggleApp.Models;

public readonly record struct ColorCorrection(int Red, int Green, int Blue, int ShadowContrast)
{
    public static ColorCorrection Neutral => new(100, 100, 100, 0);

    public ColorCorrection Normalize() => new(
        Math.Clamp(Red, 50, 150),
        Math.Clamp(Green, 50, 150),
        Math.Clamp(Blue, 50, 150),
        Math.Clamp(ShadowContrast, 0, 100));
}
