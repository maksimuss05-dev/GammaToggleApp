using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using GammaToggleApp.Controls;
using GammaToggleApp.Services;

namespace GammaToggleApp;

public sealed partial class HelpWindow : Window
{
    private sealed record Tip(string Title, string Body);
    private sealed record Section(string Name, GuideScene Scene, params Tip[] Cards);

    private static readonly Section[] Guide =
    [
        new("Быстрый старт и переключение гаммы", GuideScene.Gamma,
            new("1. Выберите профиль", "В модуле «Профили и Хоткеи» выберите профиль или создайте новый кнопкой «+»."),
            new("Обмен профилями", "«Копировать код» помещает пресет в буфер обмена. «Вставить код» добавляет его как отдельный профиль."),
            new("Плавный переход", "При переключении гамма меняется за 180 мс. Снимите флажок для мгновенного перехода."),
            new("2. Настройте Гамму 1 и Гамму 2", "Попробуйте 1.00 для рабочего стола и 1.85 для ночной карты. Значения выше 1.00 осветляют полутона, ниже 1.00 делают их темнее."),
            new("3. Назначьте хоткей", "Выберите свободную комбинацию и нажмите «Применить». Каждое нажатие переключает два значения текущего профиля, в том числе когда приложение в трее. В примере используется F10.")),
        new("Цветокоррекция и ночной Rust", GuideScene.Night,
            new("Dark Corner Boost · Black Equalizer", "Поднимает тёмные углы. Интенсивность задаёт силу подъёма, а плавный переход сохраняет яркие участки."),
            new("Каналы RGB", "В пресете «Rust (Дальние тени / NVG)» зелёный усилен до 115%, синий снижен до 82%. Так синий шум менее заметен. Для тёплого оттенка уменьшите синий канал."),
            new("Anti-Haze · детализация дальних теней", "Начало S-кривой разводит близкие тёмные градации, сохраняя абсолютный чёрный. К уровню 32 из 255 кривая возвращается к основной гамме. Потяните шторку, чтобы сравнить силуэт на фоне леса.")),
        new("Автопрофили по .exe и Gamma Lock", GuideScene.Profiles,
            new("Привязка к игре", "Укажите RustClient.exe в привязках профиля. При переходе в окно игры приложение применит её профиль."),
            new("Рабочий стол и Alt + Tab", "Назначьте повседневный профиль профилем рабочего стола. Он вернётся при переходе из игры в непривязанное окно."),
            new("Gamma Lock", "Включите защиту в настройках, если игра сбрасывает гамму. Пока игровое окно активно, приложение периодически повторно применяет выбранную LUT.")),
        new("Прицел и конструктор", GuideScene.None,
            new("Библиотека и импорт", "Выберите категорию и пресет, вставьте код CSGO-… или загрузите свой PNG. Цвет, обводка и размеры видны в предпросмотре."),
            new("Положение и видимость", "Смещения X/Y задаются в пикселях от центра целевого монитора. Для показа только в игре привяжите её .exe к профилю. Опция ПКМ скрывает прицел, пока кнопка удерживается."),
            new("Хоткей прицела", "Нажмите кнопку назначения и сочетание клавиш. Delete удаляет назначение, Esc отменяет ввод.")),
        new("Звук и игровой бас", GuideScene.None,
            new("Бас по профилю", "Выберите игровой профиль на первой вкладке. Включите привязку на вкладке «Звук и OSD» и задайте уровень. При выходе из игры возвращается исходное звучание."),
            new("Совместимость", "Статус под переключателем показывает доступность усиления и фактическое значение в дБ для устройства вывода."),
            new("Звуки хоткеев", "Выберите стиль и громкость, нажмите «Проверить звук». Для отклика при переключении включите «Звуковое подтверждение действий».")),
        new("Игровой OSD и мультимонитор", GuideScene.Osd,
            new("Положение и внешний вид", "На вкладке «Звук и OSD» включите уведомления, выберите позицию, длительность (0.5–4 с), размер и прозрачность. Нажмите «Тест OSD» для проверки на экране."),
            new("Целевой монитор", "В настройках укажите отдельный экран или «Все мониторы». Во втором случае гамма применяется ко всем, а OSD появляется на экране активного окна."),
            new("Оконный без рамки · Borderless", "OSD — отдельное прозрачное окно Windows. В эксклюзивном полноэкранном режиме игра может перекрывать его. Режим без рамки позволяет диспетчеру окон показать плашку поверх игры.")),
        new("Темы, акценты и раскладка", GuideScene.Layout,
            new("16 тем и цвет акцента", "На вкладке «Оформление и Система» выберите тему оформления и цвет акцента. Акцент выделяет активные элементы и используется в OSD."),
            new("Перетаскивание модулей", "На вкладке «Гамма и Профили» захватите заголовок карточки и потяните внутри колонки или в соседнюю. Остальные карточки освободят место. Отпустите кнопку мыши, чтобы сохранить порядок."),
            new("Масштаб и частицы", "Регулируйте масштаб интерфейса от 80% до 130% с шагом 5%. Для частиц выберите форму, размер и частоту до 540 Гц или отключите эффект.")),
        new("Решение проблем (FAQ)", GuideScene.None,
            new("Игра сбрасывает гамму", "Проверьте имя .exe активного окна, целевой монитор и привязку профиля. Включите Gamma Lock. Кнопка «Сброс γ=1» возвращает нейтральную гамму."),
            new("OSD не видно поверх игры", "Включите уведомления, проверьте выбранный экран кнопкой «Тест OSD» и переключите игру в оконный режим без рамки (Borderless)."),
            new("Как вернуть исходную раскладку?", "Нажмите «Сбросить раскладку» в настройках. Профили и горячие клавиши сохранятся."),
            new("Как сбросить все настройки?", "Откройте папку настроек кнопкой внизу. Завершите приложение через меню трея, переименуйте settings.json в settings.backup.json и запустите приложение. Для восстановления верните прежнее имя при закрытом приложении."))
    ];

    private GuideDemo? _demo;
    private Section? _displayed;
    private bool _filtering;

    public HelpWindow()
    {
        InitializeComponent();
        Filter();
    }

    private void SearchChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => Filter();

    private void Filter()
    {
        if (Sections is null) return;
        var previous = Sections.SelectedItem as Section;
        var matches = Guide.Where(s => MatchingTips(s).Any()).ToArray();
        _filtering = true;
        Sections.ItemsSource = matches;
        Sections.SelectedItem = previous != null && matches.Contains(previous) ? previous : matches.FirstOrDefault();
        _filtering = false;
        ShowPage();
    }

    private IEnumerable<Tip> MatchingTips(Section section)
    {
        var terms = Search.Text.Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return section.Cards.Where(t => terms.All(term =>
            $"{section.Name} {t.Title} {t.Body}".Contains(term, StringComparison.OrdinalIgnoreCase)));
    }

    private void SectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_filtering) ShowPage();
    }

    private void ShowPage()
    {
        var section = Sections.SelectedItem as Section;
        Heading.Text = section?.Name ?? "Ничего не найдено";
        Tips.ItemsSource = section == null ? null : MatchingTips(section).ToArray();
        if (_displayed != section)
        {
            _demo?.Stop();
            _demo = section is { Scene: not GuideScene.None } ? new GuideDemo(section.Scene) : null;
            DemoHost.Content = _demo;
            _displayed = section;
        }
        PageScroll.ScrollToTop();
    }

    protected override void OnClosed(EventArgs e)
    {
        _demo?.Stop();
        base.OnClosed(e);
    }

    private void OpenSettings(object sender, RoutedEventArgs e) =>
        OpenLocation(() => Path.GetDirectoryName(SettingsService.ResolveSettingsPath())!);

    private void OpenProject(object sender, RoutedEventArgs e) =>
        OpenLocation(() => UpdateService.ProjectUrl);

    private void OpenLocation(Func<string> location)
    {
        try { using var process = Process.Start(new ProcessStartInfo(location()) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            System.Windows.MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
