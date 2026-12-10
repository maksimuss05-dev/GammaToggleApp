namespace GammaToggleApp;

// Only the MSI payload includes the wizard. Both entry points run on the
// same bundled .NET 8 Windows Desktop runtime, even on a clean machine.
internal static class PackageEntryPoint
{
    [System.STAThread]
    private static void Main(string[] args)
    {
        if (args is ["--gt-setup"])
            Installer.App.RunFromPackage();
        else
            App.Main();
    }
}
