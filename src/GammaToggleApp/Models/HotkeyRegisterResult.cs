namespace GammaToggleApp.Models;

public sealed class HotkeyRegisterResult
{
    public bool Success { get; init; }

    public string? ErrorMessage { get; init; }

    public static HotkeyRegisterResult Ok() => new() { Success = true };

    public static HotkeyRegisterResult Fail(string message) =>
        new() { Success = false, ErrorMessage = message };
}
