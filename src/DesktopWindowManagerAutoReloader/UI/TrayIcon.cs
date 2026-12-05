// 桌面防卡 / Desktop Window Manager Auto Reloader
// Copyright (C) 2026 zamelee
//
// 本程序是自由软件：你可以按自由软件基础许可证的条款重新分发和/或修改它。
// 本程序依 GNU Affero 通用公共许可证第 3 版发布。
//
// 本程序发布的版本带有明示的版权声明与许可证声明。
// 若分发本程序的修改版，你必须向使用者提供修改版的完整对应源码。
//
// 许可证全文见仓库根目录的 LICENSE 文件。
using System.Drawing;
using System.Windows.Forms;
using DesktopWindowManagerAutoReloader.Core;

namespace DesktopWindowManagerAutoReloader.UI;

/// <summary>
/// 托盘图标。
/// </summary>
// 备注：图标用状态色区分健康状况，是这个工具最关键的可视化反馈，
// 用户不需要打开窗口就能知道桌面是否正常。
public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu = new();
    private readonly I18n _i18n;

    private readonly ToolStripMenuItem _statusItem = new();
    private readonly ToolStripMenuItem _checkItem = new();
    private readonly ToolStripMenuItem _openItem = new();
    private readonly ToolStripMenuItem _settingsItem = new();
    private readonly ToolStripMenuItem _restartItem = new();
    private readonly ToolStripMenuItem _autoStartItem = new();
    private readonly ToolStripMenuItem _exitItem = new();

    private Bitmap? _currentIcon;
    private Color _currentColor = Theme.Healthy;

    /// <summary>
    /// 构造托盘图标。
    /// </summary>
    /// <param name="i18n">本地化资源。</param>
    public TrayIcon(I18n i18n)
    {
        _i18n = i18n;

        _notifyIcon = new NotifyIcon
        {
            Visible = false,
            Text = "Desktop Window Manager Auto Reloader",
        };

        BuildMenu();
        ApplyIcon(Theme.Healthy);

        _notifyIcon.DoubleClick += (_, _) => OpenMain?.Invoke();
        _notifyIcon.ContextMenuStrip = _menu;
    }

    /// <summary>点击"打开主窗口"时触发。</summary>
    public event Action? OpenMain;

    /// <summary>点击"立即检测"时触发。</summary>
    public event Action? CheckNow;

    /// <summary>点击"设置"时触发。</summary>
    public event Action? OpenSettings;

    /// <summary>点击"立即重启 DWM"时触发。</summary>
    public event Action? RestartNow;

    /// <summary>开机自启开关变化时触发。</summary>
    public event Action<bool>? AutoStartChanged;

    /// <summary>点击"退出"时触发。</summary>
    public event Action? Exit;

    /// <summary>显示托盘图标。</summary>
    public void Show()
    {
        _notifyIcon.Visible = true;
    }

    /// <summary>隐藏托盘图标。</summary>
    public void Hide()
    {
        _notifyIcon.Visible = false;
    }

    /// <summary>
    /// 按状态更新图标颜色。
    /// </summary>
    /// <param name="state">看护状态。</param>
    public void UpdateState(WatchdogState state)
    {
        Color color = state switch
        {
            WatchdogState.Healthy => Theme.Healthy,
            WatchdogState.Confirming => Theme.Observing,
            WatchdogState.CollectingTrace => Theme.Triggered,
            WatchdogState.Recovering => Theme.Triggered,
            _ => Theme.Error,
        };

        ApplyIcon(color);
    }

    /// <summary>
    /// 更新菜单里的状态文本。
    /// </summary>
    /// <param name="stateText">状态文字。</param>
    public void UpdateStatusText(string stateText)
    {
        _statusItem.Text = _i18n.Get("tray.menu.status", stateText);
    }

    /// <summary>
    /// 设置开机自启菜单项的勾选状态。
    /// </summary>
    /// <param name="enabled">是否开启。</param>
    public void SetAutoStartChecked(bool enabled)
    {
        _autoStartItem.Checked = enabled;
    }

    /// <summary>
    /// 弹出气泡通知。
    /// </summary>
    /// <param name="title">标题。</param>
    /// <param name="message">内容。</param>
    /// <param name="isError">是否为错误提示。</param>
    public void Notify(string title, string message, bool isError = false)
    {
        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = message;
        _notifyIcon.BalloonTipIcon = isError
            ? ToolTipIcon.Error
            : ToolTipIcon.Info;

        _notifyIcon.ShowBalloonTip(5000);
    }

    /// <summary>
    /// 重新应用本地化文本。
    /// </summary>
    public void ApplyLocalization()
    {
        _notifyIcon.Text = _i18n.Get("tray.tooltip");

        _checkItem.Text = _i18n.Get("tray.menu.checkNow");
        _openItem.Text = _i18n.Get("tray.menu.openMain");
        _settingsItem.Text = _i18n.Get("tray.menu.settings");
        _restartItem.Text = _i18n.Get("tray.menu.restartNow");
        _autoStartItem.Text = _i18n.Get("tray.menu.autoStart");
        _exitItem.Text = _i18n.Get("tray.menu.exit");
    }

    /// <summary>
    /// 构建右键菜单。
    /// </summary>
    private void BuildMenu()
    {
        _statusItem.Enabled = false;

        _checkItem.Click += (_, _) => CheckNow?.Invoke();
        _openItem.Click += (_, _) => OpenMain?.Invoke();
        _settingsItem.Click += (_, _) => OpenSettings?.Invoke();
        _restartItem.Click += (_, _) => RestartNow?.Invoke();
        _autoStartItem.CheckOnClick = false;
        _autoStartItem.Click += (_, _) => AutoStartChanged?.Invoke(!_autoStartItem.Checked);
        _exitItem.Click += (_, _) => Exit?.Invoke();

        _menu.Items.AddRange(new ToolStripItem[]
        {
            _statusItem,
            new ToolStripSeparator(),
            _checkItem,
            _openItem,
            _settingsItem,
            new ToolStripSeparator(),
            _restartItem,
            _autoStartItem,
            new ToolStripSeparator(),
            _exitItem,
        });
    }

    /// <summary>
    /// 应用指定颜色的图标。
    /// </summary>
    /// <param name="color">状态色。</param>
    private void ApplyIcon(Color color)
    {
        if (_currentColor == color && _currentIcon is not null)
        {
            return;
        }

        _currentIcon?.Dispose();
        _currentColor = color;
        _currentIcon = Theme.CreateTrayIcon(color);

        _notifyIcon.Icon = Icon.FromHandle(_currentIcon.GetHicon());
    }

    /// <summary>
    /// 释放托盘图标占用的资源。
    /// </summary>
    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _currentIcon?.Dispose();
    }
}
