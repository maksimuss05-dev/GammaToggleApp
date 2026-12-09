# GammaToggleApp — Архитектурная карта проекта

> Автоматически подгружается в каждую новую сессию Kilo Code.  
> Последнее обновление: 2026-12-08

---

## 📁 Структура репозитория

```
GammaToggleApp/
├── .kilocode/
│   └── rules/
│       └── architecture.md        # Этот файл
├── assets/
│   └── screenshot.png             # Скриншот для README (генерируется через --verify-ui)
├── build/
│   ├── installer/                 # WiX-источники установщика (.wxs)
│   │   ├── Components.wxs
│   │   ├── Folders.wxs
│   │   └── Package.wxs
│   └── scripts/                   # Сборочные скрипты PowerShell
│       ├── build-release.ps1      # Полная сборка релиза (portable .exe + .msi)
│       └── publish-singlefile.ps1 # Сборка портативного однофайлового .exe
├── publish/
│   └── singlefile/                # Выходная папка для publish-singlefile.ps1
│       └── GammaToggleApp.exe     # Портативный исполняемый файл
├── release/                       # Выходная папка для build-release.ps1
│   ├── GammaToggleApp-Portable.exe
│   └── GammaToggleApp-Setup.msi
├── src/
│   └── GammaToggleApp/            # Проект исходного кода (WPF + WinForms)
│       ├── Controls/              # Пользовательские WPF-контролы
│       │   └── ...
│       ├── Converters/            # Value Converters для XAML-биндинга
│       │   └── ...
│       ├── Models/                # Доменные модели (Profile, Settings и т.д.)
│       │   └── ...
│       ├── Properties/
│       │   └── PublishProfiles/
│       │       └── win-x64-singlefile.pubxml  # Профиль публикации для single-file
│       ├── Services/              # Бизнес-логика и системные сервисы
│       │   ├── AutostartManager.cs          # Управление автозапуском в реестре
│       │   ├── GammaController.cs           # Низкоуровневое управление гаммой (P/Invoke)
│       │   ├── GammaReapplyScheduler.cs     # Переприменение гаммы при смене режима
│       │   ├── HotkeyManager.cs             # Глобальные горячие клавиши (RegisterHotKey)
│       │   ├── SettingsService.cs           # Загрузка/сохранение JSON-настроек
│       │   ├── SingleInstanceManager.cs     # Одиночный экземпляр приложения
│       │   ├── ThemeManager.cs              # Смена тем (5 тем), DynamicResource
│       │   └── TrayManager.cs               # Системный трей, контекстное меню
│       ├── Utils/                 # Вспомогательные утилиты
│       │   ├── FileLogger.cs                # Логирование в файл
│       │   └── TrayIconFactory.cs           # Создание иконки трея
│       ├── ViewModels/            # MVVM ViewModels
│       │   ├── MainViewModel.cs             # Основная VM окна настроек
│       │   └── ProfileItemViewModel.cs      # VM элемента профиля в списке
│       ├── App.xaml               # Все стили, шаблоны, динамические кисти тем
│       ├── App.xaml.cs            # Точка входа, инициализация DI, SingleInstance
│       ├── GammaToggleApp.csproj  # Файл проекта
│       ├── HelpWindow.cs          # Окно справки (WPF + WinForms алиасы)
│       ├── MainWindow.xaml        # Главное окно настроек
│       ├── MainWindow.xaml.cs     # Code-behind главного окна
│       └── RunningProcessPickerDialog.cs  # Диалог выбора процесса
├── GammaToggleApp.sln             # Solution-файл (указывает на src/GammaToggleApp/)
├── LICENSE
├── PROJECT_DOCUMENT.md
└── README.md
```

---

## ⚙️ Строгие правила проекта

### 1. Стили и темы — только в `App.xaml`
- Все стили (`Style`), шаблоны (`ControlTemplate`, `DataTemplate`) и **динамические кисти** тем (`SolidColorBrush` с `x:Key`) находятся **исключительно** в `src\GammaToggleApp\App.xaml`.
- Файла `Styles.xaml` **не существует** и не должен создаваться.

### 2. Цвета интерфейса — только `DynamicResource`
- Во всем XAML и коде для цветов используются **только** `{DynamicResource ResourceKey}`.
- **Запрещено** замораживать (`Freeze`) кисти в `ThemeManager.cs` или где-либо ещё — это ломает смену тем в runtime.

### 3. `HelpWindow.cs` — сохранять верхний блок `using`
- В `src\GammaToggleApp\HelpWindow.cs` **не менять** верхний блок `using`.
- Использовать существующие алиасы (`WpfBrush`, `WpfButton`, `WpfWindow` и т.д.) или полные имена пространств (`System.Windows.Media.Brush`, `System.Windows.Controls.Button`).
- Причина: совместное подключение WPF (`PresentationFramework`) и WinForms (`System.Windows.Forms`) — конфликт типов (`Brush`, `Button`, `Window` и др.).

### 4. Сборка портативного `.exe`
```powershell
powershell -ExecutionPolicy Bypass -File build\scripts\publish-singlefile.ps1
```
- Скрипт **сам завершает** процесс `GammaToggleApp` (если запущен) перед публикацией, чтобы избежать file lock.
- Результат: `publish\singlefile\GammaToggleApp.exe` + маркер `portable.txt`.

### 5. UI-верификация (скриншот для README)
```powershell
publish\singlefile\GammaToggleApp.exe --verify-ui
```
- Запускает приложение в headless-режиме верификации UI.
- Скриншот рендерится через `RenderTargetBitmap` (только визуальное дерево окна, с учётом DPI через `VisualTreeHelper.GetDpi`, формат `PixelFormats.Pbgra32`), **не через `Graphics.CopyFromScreen`**.
- Результат сохраняется **только в `verify_ui.png` рядом с исполняемым файлом** (в `AppContext.BaseDirectory`).
- **Никогда не перезаписывается автоматически `assets\screenshot.png` / `assets\preview.png`** — эти файлы обновляются вручную при необходимости.
- Используется для проверки корректности рендеринга UI в CI/тестах.

---

## 🔑 Ключевые архитектурные решения

| Компонент | Назначение | Важно |
|-----------|------------|-------|
| `ThemeManager.cs` | Управляет 5 темами (SKELP Amber, Soft Violet, Arctic Cyan, Emerald Stealth, Crimson Obsidian). Меняет `Application.Current.Resources.MergedDictionaries`. | Не фризить кисти! Только `DynamicResource`. |
| `GammaController.cs` | P/Invoke к `gdi32.dll` (`SetDeviceGammaRamp`, `GetDeviceGammaRamp`). Работает с физическими мониторами. | Требует запуска от имени пользователя (не SYSTEM). |
| `HotkeyManager.cs` | `RegisterHotKey` / `UnregisterHotKey` (user32.dll). Глобальные хоткеи для переключения профилей. | Обрабатывает `WM_HOTKEY` в `WndProc` скрытого окна. |
| `TrayManager.cs` | `NotifyIcon` (WinForms) + контекстное меню. Показывает/скрывает главное окно. | Использует `TrayIconFactory` для генерации иконки. |
| `SettingsService.cs` | JSON-сериализация настроек в `%AppData%\GammaToggleApp\settings.json`. | Автосохранение при изменении свойств VM. |
| `SingleInstanceManager.cs` | Mutex + именованный канал (IPC) для передачи аргументов второму экземпляру. | Гарантирует один экземпляр приложения. |

---

## 🧪 Команды разработчика

```powershell
# Обычная сборка (Debug/Release)
dotnet build GammaToggleApp.sln -c Release

# Портативный .exe (self-contained, single-file, win-x64)
powershell -ExecutionPolicy Bypass -File build\scripts\publish-singlefile.ps1

# Полный релиз (portable.exe + .msi через WiX v4)
powershell -ExecutionPolicy Bypass -File build\scripts\build-release.ps1

# UI-верификация и скриншот
publish\singlefile\GammaToggleApp.exe --verify-ui
```

---

## 📌 Примечания для AI-агентов

1. **Не создавайте** `Styles.xaml` — всё в `App.xaml`.
2. **Не используйте** `StaticResource` для цветов тем — только `DynamicResource`.
3. **Не трогайте** `using` в `HelpWindow.cs` — работайте через алиасы `Wpf*`.
4. Пути в скриптах уже обновлены под структуру `src/` + `build/`.
5. Solution-файл указывает на `src\GammaToggleApp\GammaToggleApp.csproj`.