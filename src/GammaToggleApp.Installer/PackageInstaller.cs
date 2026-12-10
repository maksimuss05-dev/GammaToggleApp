using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace GammaToggleApp.Installer;

internal sealed record SetupOptions(string Folder, bool Desktop, bool StartMenu, bool Autostart);
internal sealed record InstallStage(double Fraction, string Text);
internal sealed record InstallResult(int ExitCode, string? Log);

internal static class PackageInstaller
{
    private const string Resource = "GammaToggleApp-Setup.msi";
    internal static string? PayloadDirectory { private get; set; }

    internal static string LocalFolder(string input)
    {
        var value = input.Trim();
        if (!Path.IsPathFullyQualified(value) || !Path.IsPathRooted(value) ||
            value.Length < 3 || !char.IsAsciiLetter(value[0]) || value[1] != ':' ||
            value.IndexOfAny(['"', '*', '?', '<', '>', '|']) >= 0 || value[2..].Contains(':') || value.Any(char.IsControl))
            throw new ArgumentException("Укажите полный путь к папке на локальном диске.");
        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(value));
        if (folder.Length <= 3 || File.Exists(folder))
            throw new ArgumentException("Выберите папку для файлов приложения.");
        return folder;
    }

    internal static async Task<InstallResult> RunAsync(SetupOptions options, IProgress<InstallStage> progress)
    {
        var temp = Directory.CreateTempSubdirectory("GammaToggle-").FullName;
        var package = Path.Combine(temp, Resource);
        var log = Path.Combine(temp, "install.log");
        bool keepLog = false;
        try
        {
            using var embedded = PayloadDirectory is { } directory
                ? File.OpenRead(Path.Combine(directory, Resource))
                : typeof(PackageInstaller).Assembly.GetManifestResourceStream(Resource)
                ?? throw new InvalidDataException("В установщике отсутствует MSI-пакет.");
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var file = new FileStream(package, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, true))
            {
                byte[] buffer = new byte[131072];
                int count;
                int lastPercent = -1;
                while ((count = await embedded.ReadAsync(buffer)) > 0)
                {
                    hash.AppendData(buffer, 0, count);
                    await file.WriteAsync(buffer.AsMemory(0, count));
                    var percent = (int)(file.Position * 100 / embedded.Length);
                    if (percent != lastPercent)
                    {
                        progress.Report(new(.24 * percent / 100, "Распаковка пакета…"));
                        lastPercent = percent;
                    }
                }
            }

            // Verify and hold the extracted file read-only through elevation and installation.
            await using var locked = new FileStream(package, FileMode.Open, FileAccess.Read, FileShare.Read, 131072, true);
            var extractedHash = await SHA256.HashDataAsync(locked);
            if (!CryptographicOperations.FixedTimeEquals(hash.GetHashAndReset(), extractedHash))
                throw new InvalidDataException("Проверка целостности MSI не пройдена.");

            progress.Report(new(.27, "Ожидание разрешения Windows…"));
            var start = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "msiexec.exe"),
                WorkingDirectory = Environment.SystemDirectory,
                UseShellExecute = true,
                Verb = "runas",
                Arguments = $"/i \"{package}\" /qn /norestart INSTALLFOLDER=\"{options.Folder}\" " +
                    $"INSTALL_DESKTOP_SHORTCUT={Convert.ToInt32(options.Desktop)} " +
                    $"INSTALL_STARTMENU_SHORTCUT={Convert.ToInt32(options.StartMenu)} " +
                    $"INSTALL_AUTOSTART={Convert.ToInt32(options.Autostart)} /L!ia \"{log}\""
            };
            using var process = Process.Start(start) ?? throw new IOException("Не удалось запустить Windows Installer.");
            progress.Report(new(.34, "Установка компонентов…"));
            var exit = process.WaitForExitAsync();
            using var monitor = new LogMonitor(log);
            while (!exit.IsCompleted)
            {
                if (monitor.ReadStage() is { } stage) progress.Report(stage);
                await Task.WhenAny(exit, Task.Delay(250));
            }
            await exit;
            bool success = process.ExitCode is 0 or 3010 or 1641;
            keepLog = !success && File.Exists(log);
            if (success) progress.Report(new(1, "Установка завершена"));
            return new(process.ExitCode, keepLog ? log : null);
        }
        finally
        {
            try
            {
                File.Delete(package);
                if (!keepLog) { File.Delete(log); Directory.Delete(temp); }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine(ex.Message);
            }
        }
    }

    // The MSI writes action names to a flushed Unicode log. Advance on real
    // milestones and leave the bar in place while Windows completes each action.
    private sealed class LogMonitor(string path) : IDisposable
    {
        private StreamReader? _reader;
        private string _tail = "";
        private double _last;

        internal InstallStage? ReadStage()
        {
            try
            {
                _reader ??= new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete), Encoding.Unicode, true);
                var chunk = _reader.ReadToEnd();
                if (chunk.Length == 0) return null;
                var text = _tail + chunk;
                _tail = text.Length > 64 ? text[^64..] : text;
                InstallStage? stage = null;
                if (text.Contains("InstallFinalize", StringComparison.Ordinal))
                    stage = new(.92, "Завершение установки…");
                else if (text.Contains("CreateShortcuts", StringComparison.Ordinal) || text.Contains("WriteRegistryValues", StringComparison.Ordinal))
                    stage = new(.77, "Настройка ярлыков и автозапуска…");
                else if (text.Contains("InstallFiles", StringComparison.Ordinal))
                    stage = new(.52, "Установка компонентов…");
                if (stage == null || stage.Fraction <= _last) return null;
                _last = stage.Fraction;
                return stage;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }

        public void Dispose() => _reader?.Dispose();
    }

    internal static string InstalledExecutable(string folder)
    {
        // On maintenance installs Windows Installer can retain the original directory.
        var path = new StringBuilder(32768);
        uint length = (uint)path.Capacity;
        if (MsiLocateComponent("{B2C3D4E5-F6A7-8901-BCDE-F23456789012}", path, ref length) == 3 && File.Exists(path.ToString()))
            return path.ToString();
        return Path.Combine(folder, "GammaToggleApp.exe");
    }

    [DllImport("msi.dll", CharSet = CharSet.Unicode)]
    private static extern int MsiLocateComponent(string component, StringBuilder path, ref uint length);
}
