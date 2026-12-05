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
using DesktopWindowManagerAutoReloader.Core;

namespace DesktopWindowManagerAutoReloader.UI;

/// <summary>
/// 主窗口。
/// </summary>
// 备注：窗口只负责展示与收集交互，所有决策逻辑都在 Core 的状态机里，
// 这里不重复实现任何判定规则。
public sealed class MainForm : Form
{
    private readonly I18n _i18n;
    private readonly Func<AppConfig> _configProvider;
    private readonly Action<AppConfig> _configSaver;
    private readonly Action<string> _log;

    // 这些控件在 BuildLayout 中创建并赋值，因此不能声明为 readonly。
    private Label _valueLabel = new();
    private Label _stateLabel = new();
    private Label _detailLabel = new();
    private Label _uptimeLabel = new();
    private Label _recoveryCountLabel = new();
    private Label _lastRecoveryLabel = new();
    private CpuChart _chart = new();
    private ListView _eventList = new();
    private Button _checkButton = new();
    private Button _settingsButton = new();
    private Button _restartButton = new();
    private Button _exportButton = new();
    private Button _clearButton = new();
    private CheckBox _autoStartBox = new();

    // 统计区的三个标题，切换语言时需要重新设置文本。
    private Label _uptimeCaption = new();
    private Label _recoveryCaption = new();
    private Label _lastRecoveryCaption = new();

    // 分区标题与表格列标题，同样需要本地化。
    private Label _statusTitle = new();
    private Label _chartTitle = new();
    private Label _eventsTitle = new();

    private readonly List<WatchdogEvent> _events = new();
    private DateTimeOffset _startTime = DateTimeOffset.Now;

    /// <summary>
    /// 构造主窗口。
    /// </summary>
    /// <param name="i18n">本地化资源。</param>
    /// <param name="configProvider">配置读取。</param>
    /// <param name="configSaver">配置保存。</param>
    /// <param name="log">日志输出。</param>
    public MainForm(
        I18n i18n,
        Func<AppConfig> configProvider,
        Action<AppConfig> configSaver,
        Action<string> log)
    {
        _i18n = i18n;
        _configProvider = configProvider;
        _configSaver = configSaver;
        _log = log;

        BuildLayout();
        ApplyLocalization();
    }

    /// <summary>
    /// 窗口关闭时改为隐藏到托盘，而不是退出程序。
    /// </summary>
    /// <remarks>
    /// 用户从窗口标题栏关闭按钮退出是常见预期，
    /// 但对一个常驻守护工具来说，误关掉等于失去保护，
    /// 因此关闭即隐藏，真正的退出放在托盘菜单里。
    /// </remarks>
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && !AllowClose)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        base.OnFormClosing(e);
    }

    /// <summary>
    /// 是否允许真正关闭窗口。
    /// </summary>
    /// <remarks>
    /// 只有从托盘菜单选择"退出"时才会置为 true，
    /// 普通的标题栏关闭按钮仍然只是隐藏到托盘。
    /// </remarks>
    public bool AllowClose { get; set; }

    /// <summary>
    /// 窗口首次显示时保持隐藏状态。
    /// </summary>
    /// <remarks>
    /// 窗体是 Application.Run 的主窗体，会在启动时自动显示。
    /// 这里在首次显示事件里立即隐藏，实现"以托盘方式启动"。
    /// </remarks>
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Hide();
    }

    /// <summary>触发一次手动检测。</summary>
    public event Action? CheckRequested;

    /// <summary>触发立即重启 DWM。</summary>
    public event Action? RestartRequested;

    /// <summary>触发打开设置对话框。</summary>
    public event Action? SettingsRequested;

    /// <summary>触发导出事件列表。</summary>
    public event Action? ExportRequested;

    /// <summary>触发清空事件列表。</summary>
    public event Action? ClearEventsRequested;

    /// <summary>触发开机自启开关变更。</summary>
    public event Action<bool>? AutoStartChanged;

    /// <summary>
    /// 更新当前占用显示。
    /// </summary>
    /// <param name="percent">占用百分比。</param>
    public void UpdateUsage(double percent)
    {
        // 后台线程调用时切回 UI 线程，避免跨线程访问控件。
        // 句柄尚未创建时 InvokeRequired 恒为 false，此时直接更新是安全的。
        if (IsHandleCreated && InvokeRequired)
        {
            BeginInvoke(new Action(() => UpdateUsage(percent)));
            return;
        }

        _valueLabel.Text = percent.ToString("F1") + "%";

        _chart.AddPoint(percent);
        _detailLabel.Text = _i18n.Get("status.healthyDetail", percent);
    }

    /// <summary>
    /// 更新状态显示。
    /// </summary>
    /// <param name="state">当前状态。</param>
    public void UpdateState(WatchdogState state)
    {
        if (IsHandleCreated && InvokeRequired)
        {
            BeginInvoke(new Action(() => UpdateState(state)));
            return;
        }

        string key = state switch
        {
            WatchdogState.Healthy => "state.healthy",
            WatchdogState.Confirming => "state.confirming",
            WatchdogState.CollectingTrace => "state.collecting",
            WatchdogState.Recovering => "state.recovering",
            _ => "state.error",
        };

        _stateLabel.Text = _i18n.Get(key);
        _stateLabel.ForeColor = state switch
        {
            WatchdogState.Healthy => Theme.Healthy,
            WatchdogState.Confirming => Theme.Observing,
            WatchdogState.CollectingTrace => Theme.Triggered,
            WatchdogState.Recovering => Theme.Triggered,
            _ => Theme.Error,
        };
    }

    /// <summary>
    /// 更新统计信息。
    /// </summary>
    /// <param name="recoveryCount">累计恢复次数。</param>
    /// <param name="lastRecovery">上次恢复时间，可为空。</param>
    public void UpdateStatistics(int recoveryCount, DateTimeOffset? lastRecovery)
    {
        if (IsHandleCreated && InvokeRequired)
        {
            BeginInvoke(new Action(() => UpdateStatistics(recoveryCount, lastRecovery)));
            return;
        }

        _recoveryCountLabel.Text = recoveryCount.ToString();
        _lastRecoveryLabel.Text = lastRecovery is null
            ? _i18n.Get("main.label.never")
            : lastRecovery.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
    }

    /// <summary>
    /// 更新已运行时长。
    /// </summary>
    public void UpdateUptime()
    {
        if (IsHandleCreated && InvokeRequired)
        {
            BeginInvoke(new Action(UpdateUptime));
            return;
        }

        TimeSpan uptime = DateTimeOffset.Now - _startTime;
        _uptimeLabel.Text = $"{(int)uptime.TotalHours:D2}:{uptime.Minutes:D2}:{uptime.Seconds:D2}";
    }

    /// <summary>
    /// 追加一条事件记录。
    /// </summary>
    /// <param name="watchdogEvent">事件。</param>
    public void AddEvent(WatchdogEvent watchdogEvent)
    {
        if (IsHandleCreated && InvokeRequired)
        {
            BeginInvoke(new Action(() => AddEvent(watchdogEvent)));
            return;
        }

        _events.Insert(0, watchdogEvent);
        RefreshEventList();
    }

    /// <summary>清空事件列表。</summary>
    public void ClearEvents()
    {
        _events.Clear();
        RefreshEventList();
    }

    /// <summary>
    /// 重新应用本地化文本。
    /// </summary>
    public void ApplyLocalization()
    {
        Text = _i18n.Get("app.name");

        _uptimeCaption.Text = _i18n.Get("main.label.uptime");
        _recoveryCaption.Text = _i18n.Get("main.label.recoveryCount");
        _lastRecoveryCaption.Text = _i18n.Get("main.label.lastRecovery");

        _statusTitle.Text = _i18n.Get("main.section.status");
        _chartTitle.Text = _i18n.Get("main.section.chart");
        _eventsTitle.Text = _i18n.Get("main.section.events");

        // 事件列表的列标题。
        if (_eventList.Columns.Count >= 4)
        {
            _eventList.Columns[0].Text = _i18n.Get("main.events.colTime");
            _eventList.Columns[1].Text = _i18n.Get("main.events.colUsage");
            _eventList.Columns[2].Text = _i18n.Get("main.events.colEvidence");
            _eventList.Columns[3].Text = _i18n.Get("main.events.colResult");
        }

        _chart.SetEmptyText(_i18n.Get("main.chart.empty"));
        _checkButton.Text = _i18n.Get("main.button.checkNow");
        _settingsButton.Text = _i18n.Get("main.button.settings");
        _restartButton.Text = _i18n.Get("tray.menu.restartNow");
        _exportButton.Text = _i18n.Get("main.button.export");
        _clearButton.Text = _i18n.Get("main.button.clearEvents");

        _autoStartBox.Text = _i18n.Get("tray.menu.autoStart");

        RefreshEventList();
    }

    /// <summary>
    /// 构建界面布局。
    /// </summary>
    private void BuildLayout()
    {
        Text = "Desktop Window Manager Auto Reloader";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(720, 560);
        MinimumSize = new Size(620, 480);
        BackColor = Theme.Background;
        Font = new Font("Microsoft YaHei UI", 9f);

        // 顶部状态卡片
        var statusPanel = new Panel
        {
            Location = new Point(16, 16),
            Size = new Size(688, 132),
            BackColor = Theme.Surface,
        };

        _statusTitle = new Label
        {
            Text = "状态",
            ForeColor = Theme.TextSecondary,
            Location = new Point(18, 14),
            AutoSize = true,
        };

        _valueLabel = new Label
        {
            Text = "0.0%",
            Font = new Font("Segoe UI", 30f, FontStyle.Bold),
            ForeColor = Theme.TextPrimary,
            Location = new Point(18, 32),
            AutoSize = true,
        };

        _stateLabel = new Label
        {
            Text = "正常",
            Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold),
            ForeColor = Theme.Healthy,
            Location = new Point(172, 46),
            AutoSize = true,
        };

        _detailLabel = new Label
        {
            Text = string.Empty,
            ForeColor = Theme.TextSecondary,
            Location = new Point(18, 82),
            AutoSize = true,
        };

        // 统计区用三列一行的网格，每个格子里标题在上、数值在下。
        var statsPanel = new TableLayoutPanel
        {
            Location = new Point(326, 20),
            Size = new Size(344, 48),
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Theme.Surface,
        };

        statsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        statsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
        statsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));

        // 行高必须显式指定，否则单元格里放 Dock=Fill 的容器会得到 0 高度。
        statsPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // 这些标签用 Dock=Fill 填充单元格，因此必须关闭 AutoSize，
        // 否则控件高度为 0，文字不可见。
        _uptimeLabel = new Label { AutoSize = false, ForeColor = Theme.TextPrimary };
        _recoveryCountLabel = new Label { AutoSize = false, ForeColor = Theme.TextPrimary };
        _lastRecoveryLabel = new Label { AutoSize = false, ForeColor = Theme.TextPrimary };

        // 初始值，避免启动瞬间出现空白。
        _uptimeLabel.Text = "00:00:00";
        _recoveryCountLabel.Text = "0";
        _lastRecoveryLabel.Text = "-";

        _uptimeCaption = AddStat(statsPanel, 0, 0, "已运行", _uptimeLabel);
        _recoveryCaption = AddStat(statsPanel, 1, 0, "累计恢复", _recoveryCountLabel);
        _lastRecoveryCaption = AddStat(statsPanel, 2, 0, "上次恢复", _lastRecoveryLabel);

        // 趋势图卡片
        var chartPanel = new Panel
        {
            Location = new Point(16, 160),
            Size = new Size(688, 196),
            BackColor = Theme.Surface,
        };

        _chartTitle = new Label
        {
            Text = "占用趋势",
            ForeColor = Theme.TextSecondary,
            Location = new Point(14, 8),
            AutoSize = true,
        };

        _chart = new CpuChart
        {
            Location = new Point(10, 30),
            Size = new Size(668, 158),
        };

        chartPanel.Controls.Add(_chart);
        chartPanel.Controls.Add(_chartTitle);

        // 事件列表
        var listPanel = new Panel
        {
            Location = new Point(16, 368),
            Size = new Size(688, 138),
            BackColor = Theme.Surface,
        };

        _eventsTitle = new Label
        {
            Text = "事件记录",
            ForeColor = Theme.TextSecondary,
            Location = new Point(14, 8),
            AutoSize = true,
        };

        _eventList = new ListView
        {
            Location = new Point(10, 28),
            Size = new Size(668, 102),
            View = View.Details,
            FullRowSelect = true,
            GridLines = false,
            BorderStyle = BorderStyle.None,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
        };

        _eventList.Columns.Add("时间", 150);
        _eventList.Columns.Add("占用", 80);
        _eventList.Columns.Add("证据", 130);
        _eventList.Columns.Add("结果", 320);

        listPanel.Controls.Add(_eventList);
        listPanel.Controls.Add(_eventsTitle);

        // 底部按钮栏
        var buttonPanel = new FlowLayoutPanel
        {
            Location = new Point(16, 516),
            Size = new Size(688, 40),
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Theme.Background,
        };

        _checkButton = new Button { AutoSize = true, Height = 30 };
        _checkButton.Click += (_, _) => CheckRequested?.Invoke();

        _settingsButton = new Button { AutoSize = true, Height = 30 };
        _settingsButton.Click += (_, _) => SettingsRequested?.Invoke();

        _restartButton = new Button { AutoSize = true, Height = 30 };
        _restartButton.Click += (_, _) => RestartRequested?.Invoke();

        _exportButton = new Button { AutoSize = true, Height = 30 };
        _exportButton.Click += (_, _) => ExportRequested?.Invoke();

        _clearButton = new Button { AutoSize = true, Height = 30 };
        _clearButton.Click += (_, _) => ClearEventsRequested?.Invoke();

        _autoStartBox = new CheckBox { AutoSize = true, Margin = new Padding(12, 6, 0, 0) };
        _autoStartBox.CheckedChanged += (_, _) =>
        {
            AutoStartChanged?.Invoke(_autoStartBox.Checked);
        };

        buttonPanel.Controls.Add(_checkButton);
        buttonPanel.Controls.Add(_settingsButton);
        buttonPanel.Controls.Add(_restartButton);
        buttonPanel.Controls.Add(_exportButton);
        buttonPanel.Controls.Add(_clearButton);
        buttonPanel.Controls.Add(_autoStartBox);

        Controls.Add(statusPanel);
        Controls.Add(chartPanel);
        Controls.Add(listPanel);
        Controls.Add(buttonPanel);

        statusPanel.Controls.Add(_statusTitle);
        statusPanel.Controls.Add(_valueLabel);
        statusPanel.Controls.Add(_stateLabel);
        statusPanel.Controls.Add(_detailLabel);
        statusPanel.Controls.Add(statsPanel);
    }

    /// <summary>
    /// 在统计表格中添加一个条目。
    /// </summary>
    /// <returns>标题标签，调用方保存它以便切换语言时更新文本。</returns>
    private static Label AddStat(
        TableLayoutPanel panel,
        int column,
        int row,
        string caption,
        Label value)
    {
        // 标题与数值放进同一个容器再入格，
        // 直接 Add 到同一格会互相覆盖。
        var cell = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Surface,
            Margin = new Padding(0),
            Height = 44,
        };

        var captionLabel = new Label
        {
            Text = caption,
            ForeColor = Theme.TextSecondary,
            Dock = DockStyle.Top,
            Height = 17,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
        };

        value.Dock = DockStyle.Fill;
        value.TextAlign = ContentAlignment.MiddleLeft;
        value.AutoSize = false;

        cell.Controls.Add(value);
        cell.Controls.Add(captionLabel);

        panel.Controls.Add(cell, column, row);

        return captionLabel;
    }

    /// <summary>
    /// 重建事件列表内容。
    /// </summary>
    private void RefreshEventList()
    {
        _eventList.BeginUpdate();
        _eventList.Items.Clear();

        foreach (var item in _events)
        {
            string trace = item.TraceFilePath is null
                ? "-"
                : Path.GetFileName(item.TraceFilePath);

            var row = new ListViewItem(
                item.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"));
            row.SubItems.Add(item.CpuPercent.ToString("F1") + "%");
            row.SubItems.Add(trace);
            row.SubItems.Add(item.Detail);
            _eventList.Items.Add(row);
        }

        _eventList.EndUpdate();
    }
}
