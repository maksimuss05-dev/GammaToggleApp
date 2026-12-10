namespace GammaToggleApp.Models;

public enum OsdPosition { TopRight, TopLeft, BottomRight, BottomLeft, TopCenter }

public enum OsdSize { Compact, Normal, Large }

public sealed record OsdSettings(
    OsdPosition Position = OsdPosition.TopRight,
    double Duration = 1.6,
    OsdSize Size = OsdSize.Normal,
    int Opacity = 100)
{
    public OsdSettings Normalize() => new(
        Enum.IsDefined(Position) ? Position : OsdPosition.TopRight,
        double.IsFinite(Duration) ? Math.Clamp(Duration, 0.5, 4.0) : 1.6,
        Enum.IsDefined(Size) ? Size : OsdSize.Normal,
        Math.Clamp(Opacity, 50, 100));
}
