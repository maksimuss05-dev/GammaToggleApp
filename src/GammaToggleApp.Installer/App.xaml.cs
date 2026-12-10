using System.Windows;

namespace GammaToggleApp.Installer;

public partial class App : Application
{
    public static void RunFromPackage()
    {
        PackageInstaller.PayloadDirectory = AppContext.BaseDirectory;
        Main();
    }
}
