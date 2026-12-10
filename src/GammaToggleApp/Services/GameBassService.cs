using System.Runtime.InteropServices;

namespace GammaToggleApp.Services;

// All hardware operations run on a single worker, including endpoint changes and final restore.
internal sealed class GameBassService : IDisposable
{
    private readonly AutoResetEvent _wake = new(false);
    private readonly Task _worker;
    private volatile int _requested;
    private volatile bool _stopping;
    private CoreAudioBass.IBass? _bass;
    private WindowsBassEffect? _effect;
    private float[]? _original;
    private string? _endpoint;
    private int _applied = -1;
    private readonly Dictionary<string, (float[]? Levels, WindowsBassEffect? Effect)> _pending = new();
    internal event Action<string>? Status;

    internal GameBassService() => _worker = Task.Factory.StartNew(Run, CancellationToken.None,
        TaskCreationOptions.LongRunning, TaskScheduler.Default);

    internal void Request(int db)
    {
        if (_requested == db) return;
        _requested = db;
        _wake.Set();
    }

    private void Run()
    {
        while (!_stopping)
        {
            int db = _requested;
            try
            {
                RetryRestores();
                if (db == 0)
                {
                    Restore();
                    Status?.Invoke(_pending.Count == 0 ? "Обычный звук" : "Восстановление ожидает подключения устройства.");
                }
                else Update(db);
            }
            catch (Exception ex) when (IsDeviceError(ex))
            {
                Status?.Invoke("Регулятор баса устройства недоступен.");
            }
            _wake.WaitOne(db == 0 && _pending.Count == 0 ? Timeout.Infinite : 2000);
        }
        try
        {
            Restore();
            RetryRestores();
            if (_pending.Count > 0) Utils.FileLogger.Instance.Info("Не все отключённые аудиоустройства доступны для восстановления.");
        }
        catch (Exception ex) when (IsDeviceError(ex)) { Utils.FileLogger.Instance.Error("Не удалось восстановить бас устройства", ex); }
    }

    private static bool IsDeviceError(Exception ex) => ex is COMException or InvalidCastException or
        UnauthorizedAccessException or System.IO.IOException or ArgumentException or NotSupportedException or
        NotImplementedException or System.Security.SecurityException or InvalidOperationException;

    private void Update(int db)
    {
        CoreAudioBass.IDevice device;
        try { device = CoreAudioBass.Output(); }
        catch (Exception ex) when (IsDeviceError(ex))
        {
            Restore();
            throw;
        }
        try
        {
            device.GetId(out var id);
            if (_pending.ContainsKey(id))
            {
                Status?.Invoke("Ожидается восстановление исходного уровня НЧ.");
                return;
            }
            if (id != _endpoint || (_bass == null && _applied != db))
            {
                Restore();
                try { _bass = CoreAudioBass.Find(device); }
                catch (Exception ex) when (IsDeviceError(ex)) { _bass = null; }
                _endpoint = id;
            }
            if (_applied == db) return;
            if (_bass == null)
            {
                ApplyEffect(device, id, db);
                _applied = db;
                return;
            }
            _bass.GetChannelCount(out var count);
            if (count == 0 || count > 256) throw new COMException();
            var original = _original ?? new float[count];
            var target = new float[count];
            for (uint i = 0; i < count; i++)
            {
                if (_original == null) _bass.GetLevel(i, out original[i]);
                _bass.GetLevelRange(i, out var min, out var max, out var step);
                target[i] = original[i] + db;
                if (target[i] > max + 0.01 || target[i] < min ||
                    (step > 0 && Math.Abs(min + Math.Round((target[i]-min)/step)*step - target[i]) > 0.05))
                {
                    Restore();
                    _endpoint = id;
                    ApplyEffect(device, id, db);
                    _applied = db;
                    return;
                }
            }
            _original = original;
            try { _bass.SetLevelAllChannels(target, count, IntPtr.Zero); }
            catch { Restore(); throw; }
            _applied = db;
            Status?.Invoke($"Активно усиление НЧ +{db} дБ");
        }
        finally { Marshal.ReleaseComObject(device); }
    }

    private void ApplyEffect(CoreAudioBass.IDevice device, string id, int db)
    {
        _effect ??= WindowsBassEffect.Find(device, id);
        if (_effect == null)
        {
            Status?.Invoke("Устройство не предоставляет доступного регулятора НЧ. Доступны системные настройки звука.");
            return;
        }
        try
        {
            var applied = _effect.Apply(db);
            Status?.Invoke(applied == db ? $"Активно усиление НЧ +{db} дБ" :
                $"Запрошено +{db} дБ. Windows Bass Boost применил +{applied} дБ (шаг 3 дБ).");
        }
        catch { Restore(); throw; }
    }

    private void Restore()
    {
        try
        {
            if (_original != null && _bass != null)
                _bass.SetLevelAllChannels(_original, (uint)_original.Length, IntPtr.Zero);
            _effect?.Restore();
        }
        catch (Exception ex) when (_endpoint != null && IsDeviceError(ex))
        {
            _pending[_endpoint] = (_original, _effect);
        }
        _effect = null;
        _original = null;
        _bass = null;
        _endpoint = null;
        _applied = -1;
    }

    private void RetryRestores()
    {
        foreach (var (id, saved) in _pending.ToArray())
        {
            try
            {
                if (saved.Levels is { } levels)
                {
                    var device = CoreAudioBass.Output(id);
                    try
                    {
                        var bass = CoreAudioBass.Find(device);
                        if (bass == null) continue;
                        bass.SetLevelAllChannels(levels, (uint)levels.Length, IntPtr.Zero);
                    }
                    finally { Marshal.ReleaseComObject(device); }
                }
                saved.Effect?.Restore();
                _pending.Remove(id);
            }
            catch (Exception ex) when (IsDeviceError(ex)) { /* Disconnected endpoint. */ }
        }
    }

    public void Dispose()
    {
        _stopping = true;
        _wake.Set();
        _worker.GetAwaiter().GetResult();
        _wake.Dispose();
    }
}
