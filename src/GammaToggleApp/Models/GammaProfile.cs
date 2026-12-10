namespace GammaToggleApp.Models;

public sealed class GammaProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "Новый профиль";

    public int GammaOne { get; set; } = GammaValues.DefaultGammaOne;

    public int GammaTwo { get; set; } = GammaValues.DefaultGammaTwo;

    /// <summary>true = активна гамма 1, false = гамма 2.</summary>
    public bool UseFirstGamma { get; set; } = true;

    /// <summary>Режим Dark Corner Boost (поднятие теней без выжигания светлых участков).</summary>
    public bool DarkCornerBoost { get; set; }

    /// <summary>Интенсивность Shadow Boost (0-100%).</summary>
    public int ShadowBoostLevel { get; set; } = 50;

    public int BassLevel { get; set; }

    public int Red { get; set; } = 100;

    public int Green { get; set; } = 100;

    public int Blue { get; set; } = 100;

    public int ShadowContrast { get; set; }

    // Legacy single-gamma profiles (migration only)
    public int GammaValue { get; set; }

    public int ActiveGammaValue => UseFirstGamma ? GammaOne : GammaTwo;

    /// <summary>Является ли профилем рабочего стола по умолчанию.</summary>
    public bool IsDefaultDesktop { get; set; }

    /// <summary>Привязанные процессы (.exe), разделенные запятой.</summary>
    public string AttachedProcesses { get; set; } = string.Empty;

    public GammaProfile Clone() =>
        new()
        {
            Id = Id,
            BassLevel = BassLevel,
            Name = Name,
            GammaOne = GammaOne,
            GammaTwo = GammaTwo,
            UseFirstGamma = UseFirstGamma,
            DarkCornerBoost = DarkCornerBoost,
            ShadowBoostLevel = ShadowBoostLevel,
            Red = Red,
            Green = Green,
            Blue = Blue,
            ShadowContrast = ShadowContrast,
            IsDefaultDesktop = IsDefaultDesktop,
            AttachedProcesses = AttachedProcesses
        };
}
