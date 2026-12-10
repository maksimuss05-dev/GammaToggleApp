using System.Buffers.Binary;
using System.Numerics;
using GammaToggleApp.Models;
using static GammaToggleApp.Models.ReticleShape;

namespace GammaToggleApp.Services;

internal sealed record CrosshairPreset(string Category, string Name, Reticle Design);

internal static class CrosshairLibrary
{
    // Archived player share codes. Game-specific designs below are local presets.
    internal static readonly CrosshairPreset[] All =
    [
        new("Кастомные и Фигурные", "Большая точка", new(BigDot, 6, Outline: 1)),
        new("Кастомные и Фигурные", "Квадрат", new(Square, 9, Color: "#75D8FF")),
        new("Кастомные и Фигурные", "Квадрат с дыркой", new(HollowSquare, Thickness: 2, Gap: 5)),
        new("Кастомные и Фигурные", "Круг с дыркой", new(HollowCircle, Thickness: 2, Gap: 6, Color: "#FFC658")),
        new("Кастомные и Фигурные", "Кружок в квадрате", new(CircleInSquare, Thickness: 2, Gap: 7, Color: "#75D8FF")),
        new("Кастомные и Фигурные", "Сердечко", new(Heart, 16, Outline: 0.5, Color: "#FF6696")),
        new("Кастомные и Фигурные", "Ромб", new(Diamond, 14, Color: "#CEAAFF")),
        new("Кастомные и Фигурные", "Полый ромб", new(Diamond, 20, Thickness: 2, HollowDiamond: true)),
        Pro("s1mple", "CSGO-UseJt-3oTvn-47wPX-hEyER-WZfiK"),
        Pro("NiKo", "CSGO-m89VO-6zPDr-53TJ9-OySAJ-V8Y2Q"),
        Pro("Donk", "CSGO-2uZLz-jXPTZ-SUkJx-dmJyv-UxQRO"),
        Pro("ZywOo", "CSGO-KDOkV-jUpoE-GdhAh-YzbZL-MYXTB"),
        Pro("m0NESY", "CSGO-JV6Rw-9sfQB-UzokG-SHqBx-sbK5O"),
        new("CS2 Pro", "Компактный крест", new(Крест, 3, 1, 2, 0)),
        new("Rust", "Точка с обводкой", new(Точка, Thickness: 3)),
        new("Rust", "Крест для лука/арбалета", new(Крест, 10, 1, 5)),
        new("Rust", "Голограф", new(Круг, 10, 1, Color: "#FF614E", Dot: true)),
        new("Rust", "Точный прицел", new(Крест, 3, 1, 2)),
        new("Rust", "Янтарный шеврон", new(Шеврон, 6, 2, 1, 1, "#FFB545")),
        new("Rust", "Снежная карта", new(Крест, 6, 2, 3, 2, "#DC396B")),
        new("Rust", "Ночной круг", new(Круг, 5, 1, 1, 0, "#7EF4D8")),
        new("Escape from Tarkov", "Точка от бедра", new(Точка, Thickness: 2, Color: "#FF5454")),
        new("Escape from Tarkov", "Т-образный", new(Т, 7, 2, 3)),
        new("Escape from Tarkov", "Тонкая сетка", new(Крест, 13, 1, 3, 0)),
        new("Escape from Tarkov", "Кольцо с точкой", new(Круг, 6, 1, Dot: true)),
        new("Escape from Tarkov", "Белая метка", new(Шеврон, 4, 1, 0, 1, "#FFFFFF")),
        new("Escape from Tarkov", "Контрастный Т", new(Т, 4, 2, 2, 2, "#FFC844")),
        new("Valorant", "TenZ", new(Крест, 4, 2, 2, 0, "#00FFFF")),
        new("Valorant", "Demon1", new(Крест, 3, 1, 2, 1, "#FFFFFF")),
        new("Valorant", "Фиолетовая точка", new(Точка, Thickness: 4, Color: "#C681FF")),
        new("Valorant", "Компактный Т", new(Т, 3, 2, 2, 0, "#A2FF72")),
        new("Valorant", "Бирюзовое кольцо", new(Круг, 4, 2, 0, 0, "#3DF2EE")),
        new("Valorant", "Розовый крест", new(Крест, 4, 1, 2, 1, "#FF72B5")),
        new("Apex Legends", "Открытый шеврон", new(Шеврон, 9, 2, 3, 1, "#FF6552")),
        new("Apex Legends", "Следящий круг", new(Круг, 12, 1, 2, 1, "#89FF68")),
        new("Apex Legends", "Дальний крест", new(Крест, 8, 1, 2, 1, "#F9EA65")),
        new("Apex Legends", "Голубая точка", new(Точка, Thickness: 3, Color: "#7CEEFF")),
        new("Apex Legends", "Открытый Т", new(Т, 8, 2, 5, 0, "#FFFFFF")),
        new("Apex Legends", "Импульс", new(Крест, 5, 2, 6, 1, "#F58FFF", true)),
        new("Apex Legends", "Малый голограф", new(Круг, 7, 2, 0, 1, "#FFB557", true))
    ];

    private static CrosshairPreset Pro(string name, string code) => new("CS2 Pro", name, Decode(code));

    internal static Reticle Decode(string text)
    {
        const string alphabet = "ABCDEFGHJKLMNOPQRSTUVWXYZabcdefhijkmnopqrstuvwxyz23456789";
        var groups = text.Trim().Split('-');
        if (groups.Length != 6 || groups[0] != "CSGO" || groups.Skip(1).Any(g => g.Length != 5))
            throw new FormatException();
        BigInteger number = 0;
        foreach (var c in string.Concat(groups.Skip(1)).Reverse())
        {
            var digit = alphabet.IndexOf(c);
            if (digit < 0) throw new FormatException();
            number = number * 57 + digit;
        }
        var data = number.ToByteArray(isUnsigned: true, isBigEndian: true);
        if (data.Length > 18) throw new FormatException();
        var b = new byte[18];
        data.CopyTo(b, 18 - data.Length);
        if ((b.Skip(1).Sum(x => x) & 255) != b[0]) throw new FormatException();
        if (b[1] == 1)
        {
            string[] palette = ["#FF0000", "#00FF00", "#FFFF00", "#0000FF", "#00FFFF"];
            int index = b[10] & 7;
            var color = index < palette.Length ? palette[index] : $"#{b[4]:X2}{b[5]:X2}{b[6]:X2}";
            // Classic CS units are relative to a 480-line viewport; render at a nominal 960 lines.
            return new Reticle((b[13] & 128) == 0 ? Крест : Т,
                (((b[15] & 31) << 8) + b[14]) / 5.0, b[12] / 5.0,
                4 + (sbyte)b[2] / 5.0, (b[10] & 8) == 0 ? 0 : b[3] / 2.0,
                color, (b[13] & 16) != 0, (b[13] & 64) == 0 ? 1 : b[7] / 255.0).Normalize();
        }
        if (b[1] is not (3 or 4)) throw new FormatException();
        var bits = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(10));
        double outline = b[1] == 3 ? ((b[2] >> 5) & 1) : ((bits >> 28) & 3) switch { 1 => 1, 2 => 0.5, _ => 0 };
        return new Reticle((b[2] & 128) == 0 ? Крест : Т, b[8], (bits >> 23) & 31,
            b[7], outline, $"#{b[3]:X2}{b[4]:X2}{b[5]:X2}", (b[2] & 64) != 0, b[6] / 255.0).Normalize();
    }
}
