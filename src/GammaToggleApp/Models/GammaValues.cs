namespace GammaToggleApp.Models;

public static class GammaValues
{
    /// <summary>Значение в UI (ползунок / профиль).</summary>
    public const int Min = 1;

    public const int Max = 400;

    public const double ExponentMin = 0.24;

    public const double ExponentMax = 4.0;

    public const int DefaultGammaOne = 82;

    public const int DefaultGammaTwo = 400;

    public static int Clamp(int value) => Math.Clamp(value, Min, Max);

    public static bool TryParse(string text, out int value)
    {
        if (!int.TryParse(text.Trim(), out value))
        {
            return false;
        }

        if (value < Min || value > Max)
        {
            return false;
        }

        return true;
    }

    public static double ToExponent(int uiValue)
    {
        var v = Clamp(uiValue);
        // Map 1..400 to standard gamma values:
        // uiValue 100 -> 1.0 (neutral)
        // uiValue > 100 -> 1.0 to 3.5 (brighten)
        // uiValue < 100 -> 0.3 to 1.0 (darken)
        if (v == 100)
        {
            return 1.0;
        }
        else if (v > 100)
        {
            var t = (v - 100) / (double)(Max - 100);
            return 1.0 + t * 2.5; // 1.0 to 3.5
        }
        else
        {
            var t = (v - Min) / (double)(100 - Min);
            return 0.3 + t * 0.7; // 0.3 to 1.0
        }
    }

    public static int FromExponent(double exponent)
    {
        var g = Math.Clamp(exponent, 0.3, 3.5);
        if (Math.Abs(g - 1.0) < 0.001)
        {
            return 100;
        }
        else if (g > 1.0)
        {
            var t = (g - 1.0) / 2.5;
            return Clamp((int)Math.Round(100 + t * (Max - 100)));
        }
        else
        {
            var t = (g - 0.3) / 0.7;
            return Clamp((int)Math.Round(Min + t * (100 - Min)));
        }
    }

    /// <summary>Старая шкала: число ÷ 100 = γ.</summary>
    public static int MigrateLegacyHundredths(int legacyValue)
    {
        if (legacyValue <= 0)
        {
            return DefaultGammaOne;
        }

        var exponent = Math.Clamp(legacyValue / 100.0, ExponentMin, ExponentMax);
        return FromExponent(exponent);
    }
}
