using System.Text.RegularExpressions;
using System.Windows.Input;

namespace GammaToggleApp.Models;

public enum ReticleShape { Крест, Точка, Круг, Т, Шеврон, BigDot, Square, HollowSquare, HollowCircle, CircleInSquare, Heart, Diamond }

public sealed record Reticle(ReticleShape Shape = ReticleShape.Крест, double Length = 7,
    double Thickness = 2, double Gap = 3, double Outline = 1, string Color = "#66FF99",
    bool Dot = false, double Alpha = 1, bool HollowDiamond = false)
{
    public Reticle Normalize() => this with
    {
        Shape = Enum.IsDefined(Shape) ? Shape : ReticleShape.Крест,
        Length = Math.Clamp(Length, 0, 820), Thickness = Math.Clamp(Thickness, 0.5, 32),
        Gap = Math.Clamp(Gap, -13, 255), Outline = Math.Clamp(Outline, 0, 128),
        Alpha = Math.Clamp(Alpha, 0, 1),
        Color = Color is not null && Regex.IsMatch(Color, "^#[a-fA-F0-9]{6}$") ? Color : "#66FF99"
    };
}

public sealed class CrosshairSettings
{
    public Reticle Design { get; set; } = new();
    public bool Enabled { get; set; }
    public bool GameOnly { get; set; }
    public bool HideOnRightClick { get; set; }
    public HotkeyDefinition Hotkey { get; set; } = new() { Key = Key.None };
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }
    public string? PngPath { get; set; }
    public int PngSize { get; set; } = 48;
    public int Opacity { get; set; } = 100;
    public int Background { get; set; }

    internal void Normalize()
    {
        Design = (Design ?? new()).Normalize();
        Hotkey ??= new() { Key = Key.None };
        OffsetX = Math.Clamp(OffsetX, -500, 500);
        OffsetY = Math.Clamp(OffsetY, -500, 500);
        PngSize = Math.Clamp(PngSize, 8, 256);
        Opacity = Math.Clamp(Opacity, 0, 100);
        Background = Math.Clamp(Background, 0, 2);
    }
}

public sealed class GameAudioSettings
{
    public bool Feedback { get; set; }
    public int Volume { get; set; } = 50;
    public int Style { get; set; }
    public int BassLevel { get; set; }
    public bool UseProfileBass { get; set; }
}
