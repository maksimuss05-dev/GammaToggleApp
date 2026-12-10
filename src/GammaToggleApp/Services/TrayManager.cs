using System.Drawing;
using System.Windows.Forms;
using GammaToggleApp.Utils;
using GammaToggleApp.ViewModels;

namespace GammaToggleApp.Services;

public sealed class TrayManager : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _enabledMenuItem;
    private readonly ToolStripMenuItem _nextProfileMenuItem;
    private readonly int _profileInsertIndex;
    private readonly List<ToolStripMenuItem> _dynamicProfileItems = new();
    private readonly Icon _idleIcon = TrayIconFactory.Create(false);
    private readonly Icon _activeIcon = TrayIconFactory.Create(true);
    private bool _disposed;

    public event EventHandler? ExitRequested;
    public event EventHandler<bool>? EnabledChanged;
    public event EventHandler? OpenRequested;
    public event EventHandler<Guid>? ProfileSelected;
    public event EventHandler? NextProfileRequested;
    public event EventHandler? ResetGammaRequested;

    public TrayManager()
    {
        _menu = new ContextMenuStrip
        {
            Renderer = new DarkMenuRenderer(),
            ShowImageMargin = false
        };

        _menu.Items.Add(CreateMenuItem("Открыть", (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty)));
        _menu.Items.Add(new ToolStripSeparator());
        _profileInsertIndex = _menu.Items.Count;
        _nextProfileMenuItem = CreateMenuItem("Гамма 1 ⇄ 2", (_, _) => NextProfileRequested?.Invoke(this, EventArgs.Empty));
        _menu.Items.Add(_nextProfileMenuItem);
        _menu.Items.Add(CreateMenuItem("Сброс γ = 1.0", (_, _) => ResetGammaRequested?.Invoke(this, EventArgs.Empty)));
        _menu.Items.Add(new ToolStripSeparator());

        _enabledMenuItem = CreateMenuItem("Включено");
        _enabledMenuItem.Checked = true;
        _enabledMenuItem.CheckOnClick = true;
        _enabledMenuItem.Click += (_, _) => EnabledChanged?.Invoke(this, _enabledMenuItem.Checked);

        _menu.Items.Add(_enabledMenuItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(CreateMenuItem("Выход", (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty)));

        _notifyIcon = new NotifyIcon
        {
            Icon = _idleIcon,
            Visible = true,
            Text = "Gamma Toggle",
            ContextMenuStrip = _menu
        };
        _notifyIcon.DoubleClick += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
    }

    public void SetEnabled(bool enabled, bool gammaTwoActive)
    {
        _enabledMenuItem.Checked = enabled;
        _notifyIcon.Icon = enabled && gammaTwoActive ? _activeIcon : _idleIcon;
    }

    public void RebuildProfileMenu(IReadOnlyList<ProfileTrayInfo> profiles)
    {
        foreach (var item in _dynamicProfileItems)
        {
            _menu.Items.Remove(item);
            item.Dispose();
        }

        _dynamicProfileItems.Clear();

        var insertIndex = _profileInsertIndex;
        foreach (var profile in profiles)
        {
            var slot = profile.UseFirstGamma ? "1" : "2";
            var label = profile.IsActive
                ? $"● {profile.Name} [{profile.GammaOne}/{profile.GammaTwo}] γ{slot}"
                : $"   {profile.Name} [{profile.GammaOne}/{profile.GammaTwo}]";
            var id = profile.Id;
            var item = CreateMenuItem(label, (_, _) => ProfileSelected?.Invoke(this, id));
            _menu.Items.Insert(insertIndex++, item);
            _dynamicProfileItems.Add(item);
        }
    }

    public void UpdateTrayText(string? statusHint = null)
    {
        var text = string.IsNullOrWhiteSpace(statusHint)
            ? "Gamma Toggle"
            : statusHint;
        var tooltip = text.Length > 63 ? text[..63] : text;
        if (_notifyIcon.Text != tooltip)
        {
            _notifyIcon.Text = tooltip;
        }
    }

    public void ShowBalloon(string title, string text)
    {
        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = text;
        _notifyIcon.ShowBalloonTip(1500);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _notifyIcon.Visible = false;
        _notifyIcon.Icon = null;
        _activeIcon.Dispose();
        _idleIcon.Dispose();
        _notifyIcon.Dispose();
        _menu.Dispose();
        _disposed = true;
    }

    private static ToolStripMenuItem CreateMenuItem(string text, EventHandler? onClick = null)
    {
        var item = new ToolStripMenuItem(text);
        if (onClick is not null)
        {
            item.Click += onClick;
        }

        return item;
    }

    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkMenuColorTable())
        {
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = Color.FromArgb(0xE8, 0xE6, 0xF0);
            base.OnRenderItemText(e);
        }
    }

    private sealed class DarkMenuColorTable : ProfessionalColorTable
    {
        public override Color MenuItemSelected => Color.FromArgb(0x33, 0xB3, 0x88, 0xFF);
        public override Color MenuItemBorder => Color.FromArgb(0x3A, 0x35, 0x52);
        public override Color MenuBorder => Color.FromArgb(0x3A, 0x35, 0x52);
        public override Color ToolStripDropDownBackground => Color.FromArgb(0x1A, 0x1A, 0x26);
        public override Color ImageMarginGradientBegin => Color.FromArgb(0x1A, 0x1A, 0x26);
        public override Color ImageMarginGradientMiddle => Color.FromArgb(0x1A, 0x1A, 0x26);
        public override Color ImageMarginGradientEnd => Color.FromArgb(0x1A, 0x1A, 0x26);
        public override Color SeparatorDark => Color.FromArgb(0x3A, 0x35, 0x52);
        public override Color SeparatorLight => Color.FromArgb(0x3A, 0x35, 0x52);
    }
}
