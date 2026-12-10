using System.Windows.Input;

namespace GammaToggleApp.Models;

public sealed record HotkeyDefinition
{
    public ModifierKeys Modifiers { get; init; }

    public Key Key { get; init; } = Key.F9;

    public override string ToString()
    {
        if (Modifiers == ModifierKeys.None)
        {
            return Key.ToString();
        }

        return $"{Modifiers}+{Key}";
    }
}
