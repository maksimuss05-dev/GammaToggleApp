using System.IO;
using System.Media;

namespace GammaToggleApp.Services;

internal sealed class HotkeySounds : IDisposable
{
    private SoundPlayer[] _players = [];
    private (int Style, int Volume) _config;

    internal void Configure(int style, int volume)
    {
        if (_players.Length > 0 && (style, volume) == _config) return;
        Dispose();
        _config = (style, volume);
        _players = [Build(style, volume, false), Build(style, volume, true)];
    }

    private static SoundPlayer Build(int style, int volume, bool enabled)
    {
        const int rate = 22050;
        var samples = rate * (style == 1 ? 145 : style == 0 ? 45 : 80) / 1000;
        var stream = new MemoryStream(44 + samples * 2);
        using (var w = new BinaryWriter(stream, System.Text.Encoding.ASCII, true))
        {
            w.Write("RIFF"u8); w.Write(36 + samples*2); w.Write("WAVEfmt "u8);
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate);
            w.Write(rate*2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(samples*2);
            for (var i = 0; i < samples; i++)
            {
                double t = (double)i / rate;
                bool second = style == 1 && t >= 0.075;
                var local = second ? t - 0.075 : t;
                var frequency = style switch { 0 => 480, 1 => enabled != second ? 510 : 760, _ => 880 };
                var env = Math.Min(1, local / 0.003) * Math.Exp(-local * (style == 0 ? 105 : 55));
                env *= Math.Min(1, (samples-i) / (0.004*rate));
                w.Write((short)(Math.Sin(2*Math.PI*frequency*local) * env * volume / 100 * 16000));
            }
        }
        stream.Position = 0;
        var player = new SoundPlayer(stream);
        player.Load();
        return player;
    }

    internal void Play(bool enabled)
    {
        if (_players.Length == 2) _players[enabled ? 1 : 0].Play();
    }

    public void Dispose()
    {
        foreach (var player in _players)
        {
            var stream = player.Stream;
            player.Dispose();
            stream?.Dispose();
        }
        _players = [];
    }
}
