using System.Text.Json;

namespace GammaToggleApp.Models;

internal sealed record ProfileCode(string Name, int GammaOne, int GammaTwo, bool UseFirstGamma,
    bool DarkCornerBoost, int ShadowBoostLevel, ColorCorrection Color, string AttachedProcesses, int BassLevel = 0)
{
    private const string Prefix = "GT1:";

    internal static string Encode(GammaProfile profile)
    {
        var preset = new ProfileCode(profile.Name, profile.GammaOne, profile.GammaTwo, profile.UseFirstGamma,
            profile.DarkCornerBoost, profile.ShadowBoostLevel,
            new ColorCorrection(profile.Red, profile.Green, profile.Blue, profile.ShadowContrast),
            profile.AttachedProcesses, profile.BassLevel);
        return Prefix + Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(preset));
    }

    internal static GammaProfile Decode(string text)
    {
        var code = text.Trim();
        if (!code.StartsWith(Prefix, StringComparison.Ordinal))
            throw new FormatException();

        var preset = JsonSerializer.Deserialize<ProfileCode>(Convert.FromBase64String(code[Prefix.Length..]));
        if (preset is null || string.IsNullOrWhiteSpace(preset.Name) ||
            preset.GammaOne != GammaValues.Clamp(preset.GammaOne) ||
            preset.GammaTwo != GammaValues.Clamp(preset.GammaTwo) ||
            preset.ShadowBoostLevel is < 0 or > 100 || preset.Color != preset.Color.Normalize())
            throw new FormatException();

        return new GammaProfile
        {
            Name = preset.Name.Trim(),
            GammaOne = preset.GammaOne,
            GammaTwo = preset.GammaTwo,
            UseFirstGamma = preset.UseFirstGamma,
            DarkCornerBoost = preset.DarkCornerBoost,
            ShadowBoostLevel = preset.ShadowBoostLevel,
            Red = preset.Color.Red,
            Green = preset.Color.Green,
            Blue = preset.Color.Blue,
            ShadowContrast = preset.Color.ShadowContrast,
            BassLevel = Math.Clamp(preset.BassLevel, 0, 4),
            AttachedProcesses = preset.AttachedProcesses ?? string.Empty
        };
    }
}
