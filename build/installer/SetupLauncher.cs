using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Forms;

// Small first stage compiled for the CLR supplied with Windows 10/11. The
// actual WPF wizard is the .NET 8 program in the MSI's embedded cabinet.
internal static class SetupLauncher
{
    private const string PackageName = "GammaToggleApp-Setup.msi";

    [STAThread]
    private static int Main()
    {
        string folder = Path.Combine(Path.GetTempPath(), "GammaToggle-" + Guid.NewGuid().ToString("N"));
        string msi = Path.Combine(folder, PackageName);
        string cabinet = Path.Combine(folder, "gamma.cab");
        string host = Path.Combine(folder, "GammaToggleApp-Installer.exe");
        try
        {
            Directory.CreateDirectory(folder);
            using (Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream(PackageName))
            using (FileStream output = new FileStream(msi, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                source.CopyTo(output);
            using (FileStream packageLock = LockVerified(msi, PayloadHashes.Package))
            {
                ExtractCabinet(msi, cabinet);
                var expand = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "expand.exe"),
                    "gamma.cab GammaToggleApp-Installer.exe") {
                    WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true
                };
                if (Run(expand) != 0) throw new IOException("Не удалось распаковать программу установки.");
                using (FileStream hostLock = LockVerified(host, PayloadHashes.Host))
                    return Run(new ProcessStartInfo(host, "--gt-setup") { WorkingDirectory = folder, UseShellExecute = false });
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Gamma Toggle", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
        finally
        {
            try
            {
                foreach (string path in new[] { host, cabinet, msi }) File.Delete(path);
                if (Directory.Exists(folder)) Directory.Delete(folder);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static FileStream LockVerified(string path, string expected)
    {
        var stream = File.OpenRead(path);
        try
        {
            using (SHA256 sha = SHA256.Create())
                if (Convert.ToBase64String(sha.ComputeHash(stream)) != expected)
                    throw new InvalidDataException("Проверка целостности установщика не пройдена.");
            return stream;
        }
        catch { stream.Dispose(); throw; }
    }

    private static int Run(ProcessStartInfo start)
    {
        using (Process process = Process.Start(start))
        {
            process.WaitForExit();
            return process.ExitCode;
        }
    }

    private static void Check(uint status)
    {
        if (status != 0) throw new Win32Exception((int)status);
    }

    private static void ExtractCabinet(string msi, string destination)
    {
        uint db = 0, view = 0, record = 0;
        try
        {
            Check(MsiOpenDatabase(msi, IntPtr.Zero, out db));
            Check(MsiDatabaseOpenView(db, "SELECT `Data` FROM `_Streams` WHERE `Name`='gamma1.cab'", out view));
            Check(MsiViewExecute(view, 0));
            Check(MsiViewFetch(view, out record));
            using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[131072];
                uint bytes;
                do
                {
                    bytes = (uint)buffer.Length;
                    Check(MsiRecordReadStream(record, 1, buffer, ref bytes));
                    output.Write(buffer, 0, (int)bytes);
                } while (bytes == buffer.Length);
            }
        }
        finally
        {
            if (record != 0) MsiCloseHandle(record);
            if (view != 0) MsiCloseHandle(view);
            if (db != 0) MsiCloseHandle(db);
        }
    }

    [DllImport("msi.dll", CharSet = CharSet.Unicode)] private static extern uint MsiOpenDatabase(string path, IntPtr mode, out uint db);
    [DllImport("msi.dll", CharSet = CharSet.Unicode)] private static extern uint MsiDatabaseOpenView(uint db, string query, out uint view);
    [DllImport("msi.dll")] private static extern uint MsiViewExecute(uint view, uint parameters);
    [DllImport("msi.dll")] private static extern uint MsiViewFetch(uint view, out uint record);
    [DllImport("msi.dll")] private static extern uint MsiRecordReadStream(uint record, uint field, [Out] byte[] data, ref uint size);
    [DllImport("msi.dll")] private static extern uint MsiCloseHandle(uint handle);
}
