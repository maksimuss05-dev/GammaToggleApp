using GammaToggleApp.Models;

namespace GammaToggleApp.Services;

internal static class GammaRamp
{
    internal const int ChannelSize = 256;
    internal const int Length = 3 * ChannelSize;

    internal static void Fill(Span<ushort> ramp, double gamma, bool darkCornerBoost, int shadowBoostLevel, ColorCorrection color)
    {
        var power = 1.0 / Math.Max(gamma, 0.01);
        var boost = darkCornerBoost ? Math.Clamp(shadowBoostLevel / 100.0, 0.0, 1.0) : 0.0;
        color = color.Normalize();
        var contrast = color.ShadowContrast / 100.0;
        const int shadowEnd = 18;
        const int transitionEnd = 32;
        var shadowCeiling = contrast > 0 ? BaseCurve(shadowEnd / 255.0, power, boost) : 0;
        var previous = 0.0;

        for (var i = 0; i < ChannelSize; i++)
        {
            var value = BaseCurve(i / 255.0, power, boost);
            if (contrast > 0 && i < transitionEnd)
            {
                if (i <= shadowEnd)
                {
                    // Shift the steep part of the S-curve into the first visible shadow levels.
                    var t = i / (double)shadowEnd;
                    var detailed = shadowCeiling * SmoothStep(t * (2.0 - t));
                    value += (detailed - value) * contrast;
                }
                else
                {
                    var fade = 1.0 - SmoothStep((i - shadowEnd) / (double)(transitionEnd - shadowEnd));
                    value += (shadowCeiling - value) * contrast * fade;
                }
            }

            // Dark Corner Boost can bend down before joining the main curve at low gamma.
            value = Math.Max(previous, value);
            previous = value;
            ramp[i] = Quantize(value, color.Red);
            ramp[i + ChannelSize] = Quantize(value, color.Green);
            ramp[i + 2 * ChannelSize] = Quantize(value, color.Blue);
        }
    }

    private static double BaseCurve(double input, double power, double boost)
    {
        var standard = Math.Pow(input, power);
        if (boost == 0 || input > 0.48)
        {
            return standard;
        }

        var shadowFactor = Math.Sin((0.48 - input) / 0.48 * (Math.PI / 2.0));
        var lifted = input + (Math.Sqrt(input) - input) * boost * shadowFactor * 1.3;
        return standard + Math.Max(0, lifted - standard) * shadowFactor * 0.7;
    }

    private static double SmoothStep(double t) => t * t * (3.0 - 2.0 * t);

    private static ushort Quantize(double value, int percent)
    {
        // Apply channel gain with highlight roll-off and preserve both endpoints.
        var gain = percent / 100.0;
        var adjusted = value * gain / (1.0 + (gain - 1.0) * value);
        return (ushort)Math.Clamp((int)(adjusted * ushort.MaxValue), 0, ushort.MaxValue);
    }
}
