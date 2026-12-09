# GammaToggleApp - Project Document

## 1) Architecture

The solution is split into focused modules:

- `MainWindow` - WPF UI (Russian), orchestration, validation, app state.
- `GammaController` - WinAPI gamma ramp generation and `SetDeviceGammaRamp` application.
- `HotkeyManager` - global system-wide hotkey via `RegisterHotKey` and `WM_HOTKEY`.
- `TrayManager` - system tray icon (`NotifyIcon`), context menu, app visibility and exit flow.
- `AutostartManager` - optional startup registration via `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
- `FileLogger` - basic file logging to `%LOCALAPPDATA%\GammaToggleApp\app.log`.

This keeps platform-specific logic isolated from the UI and simplifies maintenance/testing.

## 2) Key Technical Decisions

- Native Windows API only for gamma handling:
  - `SetDeviceGammaRamp` (`gdi32.dll`)
  - 256-entry LUT per channel (R/G/B), same ramp for all channels.
- Input model:
  - User values are `80..260`.
  - Converted to gamma with `gamma = value / 100.0`.
  - Ramp generation formula uses `corrected = pow(input, gamma)`.
- Robustness in games/fullscreen:
  - periodic auto-reapply timer (750 ms) to re-assert gamma when apps reset it.
- Safe shutdown:
  - restore default gamma (`1.0`) on explicit exit/dispose.
- Global hotkey:
  - default `F9`, customizable key + modifiers.
- Tray-first behavior:
  - close button minimizes to tray;
  - tray menu controls `Enable/Disable` and `Exit`.

## 3) Feature Coverage

- [x] Global hotkey (`RegisterHotKey`)
- [x] WinAPI gamma control (`SetDeviceGammaRamp`) with proper LUT
- [x] Toggle between two presets
- [x] Tray mode with enable/disable + exit
- [x] Russian UI (WPF)
- [x] Auto-reapply timer for game resilience
- [x] Restore default gamma on exit
- [x] Optional autostart
- [x] Basic file logging

## 4) Build & Run

Requirements:

- Windows 10/11
- Visual Studio 2022+ with `.NET Desktop Development` workload
- .NET SDK 8.0+

Steps:

1. Open `GammaToggleApp.sln` in Visual Studio.
2. Build solution (`Build -> Build Solution`).
3. Run project (`F5` or `Ctrl+F5`).

CLI alternative:

```powershell
dotnet build .\GammaToggleApp.sln -c Release
dotnet run --project .\GammaToggleApp\GammaToggleApp.csproj
```

## 5) Notes

- Gamma APIs can behave differently across GPU drivers and multi-monitor configurations.
- The auto-reapply mechanism is enabled by design to improve reliability in games.
- If a hotkey fails to register, choose another key/modifier combination and re-apply.
