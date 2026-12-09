namespace GammaToggleApp.Models;

public sealed class AppSettings
{
    /// <summary>2 = шкала UI 1–400 → γ 0.24–4.0; ниже — старая шкала value÷100.</summary>
    public int SettingsSchemaVersion { get; set; }

    public List<GammaProfile> Profiles { get; set; } = new();

    public Guid ActiveProfileId { get; set; }

    public string HotkeyKey { get; set; } = "F9";

    public bool UseCtrl { get; set; }

    public bool UseAlt { get; set; }

    public bool UseShift { get; set; }

    public bool UseWin { get; set; }

    public bool Autostart { get; set; }

    /// <summary>При сворачивании — в трей; иначе — на панель задач.</summary>
    public bool MinimizeToTray { get; set; } = true;

    /// <summary>Gamma Lock: агрессивный постоянный фоновый пересчет и применение рампы гаммы для защиты от игр.</summary>
    public bool GammaLockEnabled { get; set; } = true;

    /// <summary>Текущая тема оформления (один из ключей ThemeManager).</summary>
    public string Theme { get; set; } = "SKELP Amber";

    /// <summary>Частота обновления анимации снега (Выкл, 60 Гц, 120 Гц, 144 Гц, 165 Гц, 240 Гц).</summary>
    public string SnowRefreshRate { get; set; } = "60 Гц";

    /// <summary>Цвет снега (Белый, Голубой лед, Золотой, Фиолетовый, Малиновый, Изумрудный).</summary>
    public string SnowColor { get; set; } = "Белый";

    /// <summary>Хоткей для переключения Dark Corner Boost (клавиша, например F10).</summary>
    public string CornerBoostHotkeyKey { get; set; } = "None";

    /// <summary>Модификатор Ctrl для хоткея Corner Boost.</summary>
    public bool CornerBoostUseCtrl { get; set; }

    /// <summary>Модификатор Alt для хоткея Corner Boost.</summary>
    public bool CornerBoostUseAlt { get; set; }

    /// <summary>Модификатор Shift для хоткея Corner Boost.</summary>
    public bool CornerBoostUseShift { get; set; }

    /// <summary>Модификатор Win для хоткея Corner Boost.</summary>
    public bool CornerBoostUseWin { get; set; }

    /// <summary>Форма падающих частиц снега (Снежинки, Сердечки, Звездочки, Искры).</summary>
    public string SnowShape { get; set; } = "Снежинки";

    /// <summary>Масштаб размера частиц снега (0.5 – 2.5, по умолчанию 1.0).</summary>
    public double SnowScale { get; set; } = 1.0;

    // Legacy (migration from older settings.json)
    public int GammaOne { get; set; } = 10;

    public int GammaTwo { get; set; } = 400;

    public bool IsFirstProfileActive { get; set; } = true;
}
