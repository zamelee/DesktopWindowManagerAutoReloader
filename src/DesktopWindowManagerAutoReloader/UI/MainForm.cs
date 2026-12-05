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
        TimeSpan uptime = DateTimeOffset.Now - _startTime;
        _uptimeLabel.Text = $"{(int)uptime.TotalHours:D2}:{uptime.Minutes:D2}:{uptime.Seconds:D2}";
    }

    /// <summary>
    /// 追加一条事件记录。
    /// </summary>
    /// <param name="watchdogEvent">事件。</param>
    public void AddEvent(WatchdogEvent watchdogEvent)
    {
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
        _valueLabel.Text = _valueLabel.Text;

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
            Size = new Size(688, 118),
            BackColor = Theme.Surface,
            Padding = new Padding(18),
        };

        var statusTitle = new Label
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
            Location = new Point(18, 38),
            AutoSize = true,
        };

        _stateLabel = new Label
        {
            Text = "正常",
            Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold),
            ForeColor = Theme.Healthy,
            Location = new Point(175, 52),
            AutoSize = true,
        };

        _detailLabel = new Label
        {
            Text = string.Empty,
            ForeColor = Theme.TextSecondary,
            Location = new Point(18, 84),
            AutoSize = true,
        };

        var statsPanel = new TableLayoutPanel
        {
            Location = new Point(330, 16),
            Size = new Size(340, 86),
            ColumnCount = 3,
            RowCount = 2,
            BackColor = Theme.Surface,
        };

        statsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        statsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        statsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));

        _uptimeLabel = new Label { AutoSize = true, ForeColor = Theme.TextPrimary };
        _recoveryCountLabel = new Label { AutoSize = true, ForeColor = Theme.TextPrimary };
        _lastRecoveryLabel = new Label { AutoSize = true, ForeColor = Theme.TextPrimary };

        AddStat(statsPanel, 0, 0, "已运行", _uptimeLabel);
        AddStat(statsPanel, 0, 1, "累计恢复", _recoveryCountLabel);
        AddStat(statsPanel, 1, 1, "上次恢复", _lastRecoveryLabel);

        // 趋势图卡片
        var chartPanel = new Panel
        {
            Location = new Point(16, 146),
            Size = new Size(688, 190),
            BackColor = Theme.Surface,
            Padding = new Padding(10),
        };

        _chart = new CpuChart
        {
            Dock = DockStyle.Fill,
            Location = new Point(10, 10),
        };

        chartPanel.Controls.Add(_chart);

        // 事件列表
        var listPanel = new Panel
        {
            Location = new Point(16, 348),
            Size = new Size(688, 150),
            BackColor = Theme.Surface,
        };

        _eventList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = false,
            BorderStyle = BorderStyle.None,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
        };

        _eventList.Columns.Add("时间", 150);
        _eventList.Columns.Add("占用", 80);
        _eventList.Columns.Add("证据", 130);
        _eventList.Columns.Add("结果", 300);

        listPanel.Controls.Add(_eventList);

        // 底部按钮栏
        var buttonPanel = new FlowLayoutPanel
        {
            Location = new Point(16, 508),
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

        statusPanel.Controls.Add(statusTitle);
        statusPanel.Controls.Add(_valueLabel);
        statusPanel.Controls.Add(_stateLabel);
        statusPanel.Controls.Add(_detailLabel);
        statusPanel.Controls.Add(statsPanel);
    }

    /// <summary>
    /// 在统计表格中添加一个条目。
    /// </summary>
    private static void AddStat(
        TableLayoutPanel panel,
        int column,
        int row,
        string caption,
        Label value)
    {
        var captionLabel = new Label
        {
            Text = caption,
            ForeColor = Theme.TextSecondary,
            AutoSize = true,
            Dock = DockStyle.Top,
            Height = 18,
        };

        value.Dock = DockStyle.Top;
        value.Height = 22;

        panel.Controls.Add(captionLabel, column, row);
        panel.Controls.Add(value, column, row);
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
