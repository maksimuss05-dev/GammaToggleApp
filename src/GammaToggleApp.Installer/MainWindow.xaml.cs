using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;

namespace GammaToggleApp.Installer;

public partial class MainWindow : Window
{
    private bool _busy;
    private string? _installedExe;

    public MainWindow()
    {
        InitializeComponent();
        MaxWidth = SystemParameters.WorkArea.Width;
        MaxHeight = SystemParameters.WorkArea.Height;
        VersionText.Text = $"v{typeof(MainWindow).Assembly.GetName().Version!.ToString(3)}";
        Folder.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Gamma Toggle");
    }

    private void DragWindow(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed || e.OriginalSource is not DependencyObject source) return;
        // Leave text selection, buttons and check boxes to their own input handlers.
        for (var node = source; node != null; node = node is Visual ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node))
            if (node is ButtonBase or TextBoxBase) return;
        DragMove();
    }

    private void Browse(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFolderDialog { Title = "Папка установки Gamma Toggle" };
        if (Directory.Exists(Folder.Text)) picker.InitialDirectory = Folder.Text;
        if (picker.ShowDialog(this) == true) Folder.Text = picker.FolderName;
    }

    private async void Install(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        SetupError.Text = "";
        try
        {
            var options = new SetupOptions(PackageInstaller.LocalFolder(Folder.Text),
                DesktopShortcut.IsChecked == true, StartShortcut.IsChecked == true, Autostart.IsChecked == true);
            _busy = true;
            ExitButton.IsEnabled = false;
            ShowScreen(Installing);
            ProgressScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, null);
            ProgressScale.ScaleX = 0;
            InstallStatus.Text = "Распаковка пакета…";
            var progress = new Progress<InstallStage>(stage =>
            {
                if (!_busy) return;
                InstallStatus.Text = stage.Text;
                ProgressScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty,
                    new DoubleAnimation(ProgressScale.ScaleX, stage.Fraction, TimeSpan.FromMilliseconds(220)));
            });
            var result = await Task.Run(() => PackageInstaller.RunAsync(options, progress));
            if (result.ExitCode is not (0 or 3010 or 1641))
            {
                var reason = result.ExitCode switch
                {
                    1602 => "Установка отменена.",
                    1618 => "Дождитесь завершения другой установки и повторите попытку.",
                    1638 => "В Windows уже зарегистрирована другая версия Gamma Toggle.",
                    _ => "Windows Installer не завершил установку."
                };
                SetupError.Text = $"{reason} Код {result.ExitCode}." + (result.Log == null ? "" : $" Журнал: {result.Log}");
                ShowScreen(Setup);
                return;
            }
            await Task.Delay(240);
            _installedExe = PackageInstaller.InstalledExecutable(options.Folder);
            DoneStatus.Text = result.ExitCode == 0 ? "Gamma Toggle готов к запуску." :
                "Gamma Toggle установлен. Для завершения требуется перезагрузка Windows.";
            ShowScreen(Done);
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or InvalidDataException)
        {
            SetupError.Text = ex is Win32Exception { NativeErrorCode: 1223 }
                ? "Запрос прав администратора отменён. Можно повторить установку." : ex.Message;
            ShowScreen(Setup);
        }
        finally
        {
            _busy = false;
            ExitButton.IsEnabled = true;
        }
    }

    private void ShowScreen(Grid screen)
    {
        foreach (var page in new[] { Setup, Installing, Done })
            page.Visibility = page == screen ? Visibility.Visible : Visibility.Collapsed;
        screen.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        if (screen == Done) LaunchButton.Focus();
    }

    private void Launch(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_installedExe == null || !File.Exists(_installedExe))
                throw new FileNotFoundException("Исполняемый файл Gamma Toggle не найден.");
            Process.Start(new ProcessStartInfo(_installedExe) { UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(_installedExe)! })?.Dispose();
            Close();
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException)
        {
            DoneStatus.Text = $"Не удалось запустить Gamma Toggle. {ex.Message}";
        }
    }

    private void CloseWindow(object sender, RoutedEventArgs e) => Close();
    private void WindowClosing(object? sender, CancelEventArgs e) => e.Cancel = _busy;
}
