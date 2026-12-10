namespace GammaToggleApp.Models;

public sealed record WindowPlacement(int X, int Y, int Width, int Height)
{
    internal bool IsValid() => Width is > 0 and <= 32000 && Height is > 0 and <= 32000 &&
        X is >= -32000 and <= 32000 && Y is >= -32000 and <= 32000;
}
