using System.Drawing;

namespace GammaToggleApp.Utils;

public static class TrayIconFactory
{
    public static Icon Create(bool active)
    {
        var file = active ? "GT.ico" : "GT-Idle.ico";
        var uri = new Uri($"pack://application:,,,/GammaToggleApp;component/Assets/{file}");
        using var stream = System.Windows.Application.GetResourceStream(uri).Stream;
        using var icon = new Icon(stream, System.Windows.Forms.SystemInformation.SmallIconSize);
        return (Icon)icon.Clone();
    }
}
