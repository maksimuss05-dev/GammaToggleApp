using System.Diagnostics;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace GammaToggleApp.Utils;

public sealed class FileLogger
{
    private readonly object _syncRoot = new();
    private readonly string _filePath;
    private static FileLogger? _instance;

    public static FileLogger Instance => _instance ??= new FileLogger();

    public static void Initialize()
    {
        _instance = new FileLogger();
        _instance.LogStartup();
    }

    public static string ResolveLogPath()
    {
        var baseDir = AppContext.BaseDirectory;
        var portableMarker = Path.Combine(baseDir, "portable.txt");
        var localSettings = Path.Combine(baseDir, "settings.json");

        if (File.Exists(portableMarker) || File.Exists(localSettings))
        {
            return Path.Combine(baseDir, "app.log");
        }

        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GammaToggleApp");
        Directory.CreateDirectory(appData);
        return Path.Combine(appData, "app.log");
    }

    public static bool IsPortableMode()
    {
        var baseDir = AppContext.BaseDirectory;
        var portableMarker = Path.Combine(baseDir, "portable.txt");
        var localSettings = Path.Combine(baseDir, "settings.json");
        return File.Exists(portableMarker) || File.Exists(localSettings);
    }

    private FileLogger()
    {
        _filePath = ResolveLogPath();
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
    }

    private void LogStartup()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "unknown";
        var mode = IsPortableMode() ? "Portable" : "Installed";
        Info($"=== Gamma Toggle v{version} started ({mode} mode) ===");
        Info($"Log path: {_filePath}");
        Info($"Base directory: {AppContext.BaseDirectory}");
        Info($"OS: {Environment.OSVersion}");
        Info($"Runtime: {RuntimeInformation.FrameworkDescription}");
    }

    public void Info(string message) => Write("INFO", message);

    public void Error(string message, Exception? ex = null)
    {
        var details = ex is null ? message : $"{message}. Exception: {ex}";
        Write("ERROR", details);
    }

    public void Warn(string message) => Write("WARN", message);

    public void Debug(string message) => Write("DEBUG", message);

    private void Write(string level, string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";
        lock (_syncRoot)
        {
            File.AppendAllText(_filePath, line + Environment.NewLine, Encoding.UTF8);
        }
    }

    public string GetLogPath() => _filePath;
}