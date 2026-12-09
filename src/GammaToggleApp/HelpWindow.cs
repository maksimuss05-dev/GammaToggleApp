using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using WpfApplication = System.Windows.Application;
using WpfBrush = System.Windows.Media.Brush;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfButton = System.Windows.Controls.Button;
using WpfColor = System.Windows.Media.Color;
using WpfCursors = System.Windows.Input.Cursors;
using WpfHorizontalAlignment = System.Windows.HorizontalAlignment;
using WpfVerticalAlignment = System.Windows.VerticalAlignment;
using WpfRectangle = System.Windows.Shapes.Rectangle;
using WpfEllipse = System.Windows.Shapes.Ellipse;
using WpfPath = System.Windows.Shapes.Path;
using WpfGeometry = System.Windows.Media.Geometry;
using WpfSolidColorBrush = System.Windows.Media.SolidColorBrush;
using WpfLinearGradientBrush = System.Windows.Media.LinearGradientBrush;
using WpfRadialGradientBrush = System.Windows.Media.RadialGradientBrush;
using WpfGradientStop = System.Windows.Media.GradientStop;
using WpfGradientStopCollection = System.Windows.Media.GradientStopCollection;
using WpfDropShadowEffect = System.Windows.Media.Effects.DropShadowEffect;
using WpfRotateTransform = System.Windows.Media.RotateTransform;
using WpfStretch = System.Windows.Media.Stretch;
using WpfDoubleAnimation = System.Windows.Media.Animation.DoubleAnimation;
using WpfDuration = System.Windows.Duration;
using WpfTimeSpan = System.TimeSpan;
using WpfRepeatBehavior = System.Windows.Media.Animation.RepeatBehavior;
using WpfSineEase = System.Windows.Media.Animation.SineEase;
using WpfEasingMode = System.Windows.Media.Animation.EasingMode;
using WpfRandom = System.Random;

namespace GammaToggleApp;

public sealed class HelpWindow : Window
{
    private readonly StackContentManager _contentManager = new();

    public HelpWindow()
    {
        Title = "Gamma Toggle - Справочное руководство";
        Width = 860;
        Height = 720;
        MinHeight = 650;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = WpfBrushes.Transparent;

        var border = new Border
        {
            Background = (WpfBrush)WpfApplication.Current.Resources["BgPanelBrush"],
            BorderBrush = (WpfBrush)WpfApplication.Current.Resources["BorderSubtleBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16)
        };

        var rootGrid = new Grid();
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // Title Bar
        var titleBar = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var headerText = new TextBlock
        {
            Text = "Справочное руководство Gamma Toggle",
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Foreground = (WpfBrush)WpfApplication.Current.Resources["TextPrimaryBrush"],
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(headerText, 0);
        titleBar.Children.Add(headerText);

        var closeBtn = new WpfButton
        {
            Style = (Style)WpfApplication.Current.Resources["TitleBarButton"],
            Content = "✕",
            ToolTip = "Закрыть"
        };
        closeBtn.Click += (_, _) => Close();
        Grid.SetColumn(closeBtn, 1);
        titleBar.Children.Add(closeBtn);

        rootGrid.Children.Add(titleBar);

        // Content Body (Sidebar + Scrollable Section Content)
        var bodyGrid = new Grid();
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(235) });
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(bodyGrid, 1);

        // Sidebar Navigation
        var sidebarBorder = new Border
        {
            Background = (WpfBrush)WpfApplication.Current.Resources["BgElevatedBrush"],
            BorderBrush = (WpfBrush)WpfApplication.Current.Resources["BorderSubtleBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8)
        };

        var navStack = new StackPanel();
        var btnQuickStart = CreateNavButton("🚀  Быстрый старт", 0);
        var btnImageSetup = CreateNavButton("🎨  Настройка картинки", 1);
        var btnAutoProfiles = CreateNavButton("⚡  Авто-профили и Lock", 2);
        var btnSafety = CreateNavButton("🛡️  Управление и Безопасность", 3);

        navStack.Children.Add(btnQuickStart);
        navStack.Children.Add(btnImageSetup);
        navStack.Children.Add(btnAutoProfiles);
        navStack.Children.Add(btnSafety);
        sidebarBorder.Child = navStack;
        Grid.SetColumn(sidebarBorder, 0);
        bodyGrid.Children.Add(sidebarBorder);

        // Section Content ScrollViewer
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Margin = new Thickness(14, 0, 0, 0)
        };
        Grid.SetColumn(scroll, 1);

        var contentHost = new StackPanel();
        scroll.Content = contentHost;
        bodyGrid.Children.Add(scroll);

        rootGrid.Children.Add(bodyGrid);
        border.Child = rootGrid;
        Content = border;

        _contentManager.Initialize(contentHost, new WpfButton[] { btnQuickStart, btnImageSetup, btnAutoProfiles, btnSafety });
        _contentManager.SwitchSection(0);
    }

    private WpfButton CreateNavButton(string text, int index)
    {
        var btn = new WpfButton
        {
            Content = text,
            HorizontalContentAlignment = WpfHorizontalAlignment.Left,
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 0, 4),
            Background = WpfBrushes.Transparent,
            Foreground = (WpfBrush)WpfApplication.Current.Resources["TextPrimaryBrush"],
            BorderThickness = new Thickness(0),
            Cursor = WpfCursors.Hand,
            FontSize = 13,
            FontWeight = FontWeights.Medium
        };

        var template = new ControlTemplate(typeof(WpfButton));
        var borderFactory = new FrameworkElementFactory(typeof(Border), "border");
        borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(WpfButton.BackgroundProperty));
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));

        var contentPresenter = new FrameworkElementFactory(typeof(ContentPresenter));
        contentPresenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, WpfHorizontalAlignment.Left);
        contentPresenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        contentPresenter.SetValue(ContentPresenter.MarginProperty, new Thickness(12, 10, 12, 10));
        borderFactory.AppendChild(contentPresenter);

        template.VisualTree = borderFactory;

        var mouseOverTrigger = new Trigger { Property = WpfButton.IsMouseOverProperty, Value = true };
        mouseOverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(System.Windows.Media.Color.FromRgb(42, 40, 62)), "border"));
        mouseOverTrigger.Setters.Add(new Setter(WpfButton.ForegroundProperty, WpfBrushes.White));
        template.Triggers.Add(mouseOverTrigger);

        btn.Template = template;
        btn.Click += (_, _) => _contentManager.SwitchSection(index);
        return btn;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        DragMove();
    }
}

internal sealed class StackContentManager
{
    private StackPanel? _host;
    private WpfButton[] _navButtons = Array.Empty<WpfButton>();
    private int _currentIndex = -1;

    public void Initialize(StackPanel host, WpfButton[] navButtons)
    {
        _host = host;
        _navButtons = navButtons;
    }

        public void SwitchSection(int index)
        {
            if (_host is null || _currentIndex == index) return;
            _currentIndex = index;

            for (int i = 0; i < _navButtons.Length; i++)
            {
                _navButtons[i].Background = (i == index)
                    ? (WpfBrush)WpfApplication.Current.Resources["AccentAmberDimBrush"]
                    : WpfBrushes.Transparent;
            }

        _host.Children.Clear();

        switch (index)
        {
            case 0:
                BuildQuickStart(_host);
                break;
            case 1:
                BuildImageSetup(_host);
                break;
            case 2:
                BuildAutoProfiles(_host);
                break;
            case 3:
                BuildSafety(_host);
                break;
        }
    }

    private void BuildQuickStart(StackPanel host)
    {
        host.Children.Add(CreateSectionHeader("🚀 Пошаговая схема настройки за 3 шага"));
        host.Children.Add(CreateCard("Шаг 1: Настройка рабочего стола", "Создайте или выберите профиль для повседневной работы в Windows и отметьте галочкой пункт «Профиль по умолчанию (Рабочий стол)». Это избавит вас от жесткого сброса в 1.0 при сворачивании игр.", "Базовый шаг"));
        host.Children.Add(CreateCard("Шаг 2: Создание игрового профиля", "Нажмите кнопку «+», задайте удобное имя (например, «Тарков / CS2»). Настройте значения Гамма 1 и Гамма 2 под темные карты и привяжите горячую клавишу (например, F9).", "Игры"));
        host.Children.Add(CreateCard("Шаг 3: Автоматизация через .exe", "В поле привязанных процессов укажите исполняемый файл игры (например, cs2.exe) или используйте кнопки «Обзор...» и «Из запущенных...». Теперь гамма будет переключаться сама при входе и выходе из игры!", "Автоматизация"));
    }

    private void BuildImageSetup(StackPanel host)
    {
        host.Children.Add(CreateSectionHeader("🎨 Настройка картинки и эквалайзер теней"));
        host.Children.Add(CreateCard("Шкала Гаммы (Интуитивная логика NVIDIA)", "• Значение 1.00 — стандартная нейтральная картинка Windows.\n• Значение > 1.00 (например, 1.20 – 2.50) — делает экран светлее.\n• Значение < 1.00 (например, 0.50 – 0.90) — делает экран темнее.", "Важно"));
        host.Children.Add(CreateCard("Dark Corner Boost (Black Equalizer)", "Специальный игровой режим, работающий аналогично технологии Black Equalizer в мониторах Zowie/ASUS. Плавная кривая поднимает видимость исключительно в глубоких тенях (входные значения 0.0 – 0.3), помогая замечать противников в темных углах.", "Совет для CS2 / Tarkov"));
        host.Children.Add(CreateCard("Shadow Boost интенсивность (0–100%)", "Позволяет точно дозировать силу осветления теней. Начиная с середины диапазона (0.48), кривая плавно возвращается к стандартной прямой, благодаря чему средние тона, небо и яркие фонари вообще не засвечиваются.", "Тонкая настройка"));

        host.Children.Add(CreateBeforeAfterDemoCard());
    }

    private void BuildAutoProfiles(StackPanel host)
    {
        host.Children.Add(CreateSectionHeader("⚡ Авто-профили, Alt+Tab и Gamma Lock"));
        host.Children.Add(CreateCard("Авто-переключение по процессам (.exe)", "Фоновый трекер отслеживает активное окно системы. Когда игра выходит на передний план, активируется её профиль. При сворачивании (Alt+Tab) программа мгновенно возвращает «Профиль по умолчанию (Рабочий стол)».", "Автоматика"));
        host.Children.Add(CreateCard("Защита ручного выбора (Manual Override)", "Если вы переключили профиль вручную кнопкой или хоткеем прямо во время игры, авто-трекер не станет перебивать ваш выбор до тех пор, пока вы не переключитесь на другое окно.", "Умный алгоритм"));
        host.Children.Add(CreateCard("Gamma Lock (Защита от сброса игр)", "Многие полноэкранные игры сбрасывают системную гамму Windows при старте или смене разрешений. Сторожевой таймер с интервалом 400 мс непрерывно удерживает и повторно применяет вашу гамму.", "Абсолютная стабильность"));
    }

    private void BuildSafety(StackPanel host)
    {
        host.Children.Add(CreateSectionHeader("🛡️ Управление, Безопасность и Античиты"));
        host.Children.Add(CreateCard("Управление из трея и горячие клавиши", "Программа работает в системном трее. Закрытие окна сворачивает приложение в трей. Быстрое переключение доступно по глобальному хоткею или через контекстное меню трея.", "Удобство"));
        host.Children.Add(CreateCard("Безопасность для античитов (VAC / Easy Anti-Cheat)", "⚠️ 100% безопасно: программа использует исключительно легальные системные функции Windows (GetForegroundWindow для определения активного окна и SetDeviceGammaRamp для управления гаммой видеокарты). Никаких DLL-инъекций, хуков в память или модификации игровых файлов!", "Важно"));
        host.Children.Add(CreateCard("Хранение настроек", "Все профили, горячие клавиши и привязки автоматически сохраняются в %AppData%\\GammaToggleApp\\settings.json. Программа полностью готова к работе как в портативном виде, так и через установщик.", "Система"));
    }

        private Border CreateSectionHeader(string text)
        {
            return new Border
            {
                Margin = new Thickness(0, 0, 0, 10),
                Child = new TextBlock
                {
                    Text = text,
                    FontSize = 16,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (WpfBrush)WpfApplication.Current.Resources["AccentAmberBrush"]
                }
            };
        }

    private Border CreateCard(string title, string description, string badge)
    {
        var card = new Border
        {
            Background = (WpfBrush)WpfApplication.Current.Resources["BgElevatedBrush"],
            BorderBrush = (WpfBrush)WpfApplication.Current.Resources["BorderSubtleBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 0, 10)
        };

        var stack = new StackPanel();

        var topRow = new Grid();
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleBlock = new TextBlock
        {
            Text = title,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = (WpfBrush)WpfApplication.Current.Resources["TextPrimaryBrush"],
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(titleBlock, 0);
        topRow.Children.Add(titleBlock);

        var badgeBorder = new Border
        {
            Background = (WpfBrush)WpfApplication.Current.Resources["BgPanelBrush"],
            BorderBrush = (WpfBrush)WpfApplication.Current.Resources["BorderSubtleBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(8, 3, 8, 3)
        };
        badgeBorder.Child = new TextBlock
        {
            Text = badge,
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = (WpfBrush)WpfApplication.Current.Resources["AccentAmberBrush"]
        };
        Grid.SetColumn(badgeBorder, 1);
        topRow.Children.Add(badgeBorder);

        stack.Children.Add(topRow);

        stack.Children.Add(new TextBlock
        {
            Text = description,
            FontSize = 12,
            Foreground = (WpfBrush)WpfApplication.Current.Resources["TextMutedBrush"],
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0)
        });

        card.Child = stack;
        return card;
    }

    private Border CreateBeforeAfterDemoCard()
    {
        var card = new Border
        {
            Background = (WpfBrush)WpfApplication.Current.Resources["BgElevatedBrush"],
            BorderBrush = (WpfBrush)WpfApplication.Current.Resources["BorderSubtleBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 0, 10)
        };

        var stack = new StackPanel();

        var topRow = new Grid();
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleBlock = new TextBlock
        {
            Text = "Демонстрация эффекта (До / После)",
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = (WpfBrush)WpfApplication.Current.Resources["TextPrimaryBrush"],
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(titleBlock, 0);
        topRow.Children.Add(titleBlock);

        var badgeBorder = new Border
        {
            Background = (WpfBrush)WpfApplication.Current.Resources["BgPanelBrush"],
            BorderBrush = (WpfBrush)WpfApplication.Current.Resources["BorderSubtleBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(8, 3, 8, 3)
        };
        badgeBorder.Child = new TextBlock
        {
            Text = "Интерактивно",
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = (WpfBrush)WpfApplication.Current.Resources["AccentAmberBrush"]
        };
        Grid.SetColumn(badgeBorder, 1);
        topRow.Children.Add(badgeBorder);

        stack.Children.Add(topRow);

        // Before/After visual container with two layered canvases
        var visualContainer = new Border
        {
            Height = 140,
            Margin = new Thickness(0, 10, 0, 0),
            Background = WpfBrushes.Transparent,
            ClipToBounds = true,
            CornerRadius = new CornerRadius(8)
        };

        var grid = new Grid();
        visualContainer.Child = grid;

        var canvasBefore = new Canvas { ClipToBounds = true };
        var canvasAfter = new Canvas { ClipToBounds = true };

        grid.Children.Add(canvasBefore);
        grid.Children.Add(canvasAfter);

        var clipRect = new RectangleGeometry();
        canvasAfter.Clip = clipRect;

        double curtainX = 0;
        var curtainTransform = new TranslateTransform();
        var curtain = new Border
        {
            Width = 3,
            Height = 140,
            Background = new System.Windows.Media.LinearGradientBrush
            {
                StartPoint = new System.Windows.Point(0, 0),
                EndPoint = new System.Windows.Point(0, 1),
                GradientStops = new System.Windows.Media.GradientStopCollection()
            },
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 8,
                ShadowDepth = 0,
                Opacity = 0.9
            },
            RenderTransform = curtainTransform
        };
        grid.Children.Add(curtain);

        var handle = new System.Windows.Shapes.Ellipse
        {
            Width = 16,
            Height = 16,
            Fill = WpfBrushes.White,
            StrokeThickness = 2,
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 6,
                ShadowDepth = 0,
                Opacity = 0.7
            }
        };
        Canvas.SetLeft(handle, -8);
        Canvas.SetTop(handle, 62);
        curtain.Child = handle;

        var timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        DateTime startTime = DateTime.Now;
        bool isLoaded = false;

        RoutedEventHandler onLoaded = null;
        onLoaded = (_, _) =>
        {
            visualContainer.Loaded -= onLoaded;
            isLoaded = true;
            startTime = DateTime.Now;
            timer.Start();
        };
        visualContainer.Loaded += onLoaded;

        RoutedEventHandler onUnloaded = null;
        onUnloaded = (_, _) =>
        {
            visualContainer.Unloaded -= onUnloaded;
            timer.Stop();
            isLoaded = false;
        };
        visualContainer.Unloaded += onUnloaded;

        timer.Tick += (_, _) =>
        {
            if (!isLoaded) return;
            double elapsedSeconds = (DateTime.Now - startTime).TotalSeconds;
            double phase = 0.5 - 0.5 * Math.Cos(elapsedSeconds * 1.4);
            double w = visualContainer.ActualWidth;
            if (w <= 0) return;
            curtainX = w * 0.15 + phase * (w * 0.7);
            curtainTransform.X = curtainX;
            UpdateClip(clipRect, curtainX, visualContainer.ActualHeight);
        };

        visualContainer.SizeChanged += (s, e) =>
        {
            var w = e.NewSize.Width;
            var h = e.NewSize.Height;

            canvasBefore.Width = w;
            canvasBefore.Height = h;
            canvasAfter.Width = w;
            canvasAfter.Height = h;
            curtain.Height = h;
            Canvas.SetTop(handle, h / 2 - 8);

            BuildSceneLayer(canvasBefore, w, h, isBefore: true);
            BuildSceneLayer(canvasAfter, w, h, isBefore: false);

            UpdateCurtainBrush(curtain);
            UpdateClip(clipRect, curtainX, h);
        };

        stack.Children.Add(visualContainer);

        // Labels row - shortened with TextWrapping
        var labelsGrid = new Grid
        {
            Margin = new Thickness(0, 8, 0, 0)
        };
        labelsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        labelsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var beforeLabel = new TextBlock
        {
            Text = "До: стандартная гамма — тени потеряны",
            FontSize = 11,
            Foreground = (WpfBrush)WpfApplication.Current.Resources["TextMutedBrush"],
            HorizontalAlignment = WpfHorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
        Grid.SetColumn(beforeLabel, 0);
        labelsGrid.Children.Add(beforeLabel);

        var afterLabel = new TextBlock
        {
            Text = "После: Gamma + Shadow Boost — детали в тенях, свет не засвечен",
            FontSize = 11,
            Foreground = (WpfBrush)WpfApplication.Current.Resources["AccentAmberBrush"],
            HorizontalAlignment = WpfHorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = FontWeights.Medium,
            TextWrapping = TextWrapping.Wrap
        };
        Grid.SetColumn(afterLabel, 1);
        labelsGrid.Children.Add(afterLabel);

        stack.Children.Add(labelsGrid);

        card.Child = stack;
        return card;
    }

    private void BuildSceneLayer(Canvas canvas, double width, double height, bool isBefore)
    {
        canvas.Children.Clear();

        if (width <= 0 || height <= 0) return;

        var accentAmberColor = (WpfColor)WpfApplication.Current.Resources["AccentAmber"];
        var accentAmberDimColor = (WpfColor)WpfApplication.Current.Resources["AccentAmberDim"];

        // Background - dark corridor/shelter scene
        var bgRect = new System.Windows.Shapes.Rectangle
        {
            Width = width,
            Height = height,
            Fill = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x0E, 0x0E, 0x14))
        };
        canvas.Children.Add(bgRect);

        // Atmospheric gradient overlay
        var gradientRect = new System.Windows.Shapes.Rectangle
        {
            Width = width,
            Height = height,
            Fill = new System.Windows.Media.LinearGradientBrush
            {
                StartPoint = new System.Windows.Point(0, 0),
                EndPoint = new System.Windows.Point(1, 1),
                GradientStops = new System.Windows.Media.GradientStopCollection
                {
                    new System.Windows.Media.GradientStop(System.Windows.Media.Color.FromArgb(0x30, 0xE5, 0xA9, 0x3C), 0),
                    new System.Windows.Media.GradientStop(System.Windows.Media.Color.FromArgb(0x00, 0x00, 0x00, 0x00), 0.5),
                    new System.Windows.Media.GradientStop(System.Windows.Media.Color.FromArgb(0x20, 0xF0, 0xB8, 0x4A), 1)
                }
            }
        };
        canvas.Children.Add(gradientRect);

        // Dark corner gradient (bottom-left area) - DIFFERENT for Before vs After
        var cornerRect = new System.Windows.Shapes.Rectangle
        {
            Width = width * 0.55,
            Height = height * 0.65,
            Fill = new System.Windows.Media.LinearGradientBrush
            {
                StartPoint = new System.Windows.Point(0, 1),
                EndPoint = new System.Windows.Point(1, 0),
                GradientStops = new System.Windows.Media.GradientStopCollection
                {
                    new System.Windows.Media.GradientStop(
                        isBefore ? System.Windows.Media.Color.FromRgb(0x03, 0x03, 0x05) : System.Windows.Media.Color.FromRgb(0x14, 0x12, 0x1A), 0),
                    new System.Windows.Media.GradientStop(
                        isBefore ? System.Windows.Media.Color.FromRgb(0x0A, 0x08, 0x0C) : System.Windows.Media.Color.FromRgb(0x1E, 0x1A, 0x24), 0.4),
                    new System.Windows.Media.GradientStop(
                        isBefore ? System.Windows.Media.Color.FromRgb(0x14, 0x10, 0x18) : System.Windows.Media.Color.FromRgb(0x2A, 0x24, 0x33), 0.7),
                    new System.Windows.Media.GradientStop(System.Windows.Media.Color.FromArgb(0x00, 0x00, 0x00, 0x00), 1)
                }
            }
        };
        Canvas.SetLeft(cornerRect, 0);
        Canvas.SetTop(cornerRect, height * 0.35);
        canvas.Children.Add(cornerRect);

        // Light source (lantern) - top right, SAME on both layers
        var lightSource = new System.Windows.Shapes.Ellipse
        {
            Width = 50,
            Height = 50,
            Fill = new System.Windows.Media.RadialGradientBrush
            {
                Center = new System.Windows.Point(0.5, 0.5),
                GradientOrigin = new System.Windows.Point(0.5, 0.5),
                RadiusX = 0.5,
                RadiusY = 0.5,
                GradientStops = new System.Windows.Media.GradientStopCollection
                {
                    new System.Windows.Media.GradientStop(System.Windows.Media.Color.FromArgb(0xFF, 0xFF, 0xF5, 0xE0), 0),
                    new System.Windows.Media.GradientStop(System.Windows.Media.Color.FromArgb(0xCC, 0xFF, 0xE0, 0xA0), 0.25),
                    new System.Windows.Media.GradientStop(System.Windows.Media.Color.FromArgb(0x80, 0xFF, 0xC0, 0x60), 0.5),
                    new System.Windows.Media.GradientStop(System.Windows.Media.Color.FromArgb(0x00, 0xFF, 0xA0, 0x20), 1)
                }
            },
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = System.Windows.Media.Color.FromRgb(0xFF, 0xD8, 0x80),
                BlurRadius = 25,
                ShadowDepth = 0,
                Opacity = 0.7
            }
        };
        Canvas.SetLeft(lightSource, width - 75);
        Canvas.SetTop(lightSource, 15);
        canvas.Children.Add(lightSource);

        // Light rays from lantern
        for (int i = 0; i < 5; i++)
        {
            var ray = new System.Windows.Shapes.Rectangle
            {
                Width = 2,
                Height = height * 1.4,
                Fill = new System.Windows.Media.LinearGradientBrush
                {
                    StartPoint = new System.Windows.Point(0.5, 0),
                    EndPoint = new System.Windows.Point(0.5, 1),
                    GradientStops = new System.Windows.Media.GradientStopCollection
                    {
                        new System.Windows.Media.GradientStop(System.Windows.Media.Color.FromArgb(0x30, 0xFF, 0xD8, 0x80), 0),
                        new System.Windows.Media.GradientStop(System.Windows.Media.Color.FromArgb(0x00, 0xFF, 0xD8, 0x80), 1)
                    }
                },
                RenderTransformOrigin = new System.Windows.Point(0.5, 0)
            };
            ray.RenderTransform = new System.Windows.Media.RotateTransform(-22 + i * 11, 1, 0);
            Canvas.SetLeft(ray, width - 50 + i * 10);
            Canvas.SetTop(ray, 45);
            canvas.Children.Add(ray);
        }

        // Silhouette in dark corner (bottom left) - SAME geometry, DIFFERENT visibility
        var silhouette = new System.Windows.Shapes.Path
        {
            Data = System.Windows.Media.Geometry.Parse("M 0,100 L 18,55 L 28,70 L 38,45 L 48,65 L 58,40 L 68,75 L 78,35 L 95,100 Z"),
            Fill = new System.Windows.Media.SolidColorBrush(
                isBefore
                    ? System.Windows.Media.Color.FromArgb(0x25, 0x30, 0x28, 0x40)
                    : System.Windows.Media.Color.FromArgb(0xD0, 0xE5, 0xA9, 0x3C)),
            Width = 95,
            Height = 65,
            Stretch = System.Windows.Media.Stretch.Fill
        };
        Canvas.SetLeft(silhouette, width * 0.08);
        Canvas.SetTop(silhouette, height - 75);
        canvas.Children.Add(silhouette);

        // Subtle detail particles in shadows (only visible on After layer)
        if (!isBefore)
        {
            var rnd = new Random(42);
            for (int i = 0; i < 12; i++)
            {
                var particle = new System.Windows.Shapes.Ellipse
                {
                    Width = rnd.Next(2, 4),
                    Height = rnd.Next(2, 4),
                    Fill = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb((byte)rnd.Next(100, 200), 0xE5, 0xA9, 0x3C))
                };
                Canvas.SetLeft(particle, width * 0.15 + rnd.NextDouble() * (width * 0.35));
                Canvas.SetTop(particle, height * 0.5 + rnd.NextDouble() * (height * 0.35));
                canvas.Children.Add(particle);
            }
        }

        // Wall texture lines (vertical) - subtle, same on both
        for (int i = 0; i < 6; i++)
        {
            var line = new System.Windows.Shapes.Rectangle
            {
                Width = 1,
                Height = height * 0.8,
                Fill = new System.Windows.Media.SolidColorBrush(
                    isBefore
                        ? System.Windows.Media.Color.FromArgb(0x15, 0x30, 0x28, 0x40)
                        : System.Windows.Media.Color.FromArgb(0x30, 0x50, 0x48, 0x60))
            };
            Canvas.SetLeft(line, width * 0.15 + i * (width * 0.12));
            Canvas.SetTop(line, height * 0.15);
            canvas.Children.Add(line);
        }
    }

    private void UpdateCurtainBrush(Border curtain)
    {
        var accentAmberColor = (WpfColor)WpfApplication.Current.Resources["AccentAmber"];
        var accentAmberDimColor = (WpfColor)WpfApplication.Current.Resources["AccentAmberDim"];
        curtain.Background = new System.Windows.Media.LinearGradientBrush
        {
            StartPoint = new System.Windows.Point(0, 0),
            EndPoint = new System.Windows.Point(0, 1),
            GradientStops = new System.Windows.Media.GradientStopCollection
            {
                new System.Windows.Media.GradientStop(accentAmberColor, 0),
                new System.Windows.Media.GradientStop(accentAmberDimColor, 0.5),
                new System.Windows.Media.GradientStop(accentAmberColor, 1)
            }
        };
        if (curtain.Effect is System.Windows.Media.Effects.DropShadowEffect dse)
            dse.Color = accentAmberColor;
        if (curtain.Child is System.Windows.Shapes.Ellipse handle)
            handle.Stroke = new System.Windows.Media.SolidColorBrush(accentAmberColor);
    }

    private void UpdateClip(RectangleGeometry clipRect, double x, double height)
    {
        // Clip at the center of the 3px-wide curtain line (x + 1.5)
        clipRect.Rect = new System.Windows.Rect(0, 0, Math.Max(0, x + 1.5), height);
    }
}