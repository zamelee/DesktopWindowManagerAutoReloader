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
/// 设置对话框。
/// </summary>
// 备注：改动即时写入配置文件，关闭对话框即生效，无需额外的"应用"按钮。
public sealed class SettingsForm : Form
{
    private readonly I18n _i18n;
    private readonly AppConfig _config;

    private readonly CheckBox _autoRecoverBox = new();
    private readonly CheckBox _runAtStartupBox = new();
    private readonly CheckBox _captureTraceBox = new();

    private readonly NumericUpDown _thresholdInput = new();
    private readonly NumericUpDown _sampleIntervalInput = new();
    private readonly NumericUpDown _sampleWindowInput = new();
    private readonly NumericUpDown _confirmCountInput = new();
    private readonly NumericUpDown _confirmSampleInput = new();
    private readonly NumericUpDown _traceSecondsInput = new();
    private readonly NumericUpDown _cooldownInput = new();
    private readonly NumericUpDown _maxTraceFilesInput = new();
    private readonly NumericUpDown _maxTraceSizeInput = new();

    private readonly ComboBox _languageBox = new();

    // 需要本地化的标签，按用途分组保存。
    private readonly List<(Label Label, string Key)> _sectionLabels = new();
    private readonly List<(Label Label, string Key)> _hintLabels = new();
    private readonly List<(Label Label, string Key)> _numberLabels = new();
    private Label _languageLabel = new();
    private Button _saveButton = new();
    private Button _cancelButton = new();
    private Button _resetButton = new();

    /// <summary>
    /// 构造设置对话框。
    /// </summary>
    /// <param name="i18n">本地化资源。</param>
    /// <param name="config">当前配置。</param>
    public SettingsForm(I18n i18n, AppConfig config)
    {
        _i18n = i18n;
        _config = config;

        BuildLayout();
        LoadValues();
        ApplyLocalization();
    }

    /// <summary>用户确认保存时触发，参数为新配置。</summary>
    public event Action<AppConfig>? Saved;

    /// <summary>用户修改开机自启开关时触发。</summary>
    public event Action<bool>? AutoStartChanged;

    /// <summary>
    /// 构建界面布局。
    /// </summary>
    private void BuildLayout()
    {
        Text = "Settings";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(520, 530);
        BackColor = Theme.Background;
        Font = new Font("Microsoft YaHei UI", 9f);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            ColumnCount = 2,
            RowCount = 18,
            BackColor = Theme.Background,
        };

        // 所有行按内容撑开高度，否则提示文字会被裁掉。
        for (int i = 0; i < 18; i++)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        // 常规区
        AddSection(layout, 0, "settings.section.general");

        AddCheck(layout, 1, _autoRecoverBox, "settings.check.autoRecover");
        AddHint(layout, 2, "settings.check.autoRecover.hint");

        AddCheck(layout, 3, _runAtStartupBox, "settings.check.runAtStartup");
        _runAtStartupBox.CheckedChanged += (_, _) => AutoStartChanged?.Invoke(_runAtStartupBox.Checked);

        // 阈值区
        AddSection(layout, 4, "settings.section.threshold");

        AddNumber(layout, 5, _thresholdInput, "settings.label.threshold",
            SettingsModel.ThresholdMin, SettingsModel.ThresholdMax);
        AddNumber(layout, 6, _sampleIntervalInput, "settings.label.sampleInterval",
            SettingsModel.SampleIntervalMin, SettingsModel.SampleIntervalMax);
        AddNumber(layout, 7, _sampleWindowInput, "settings.label.sampleWindow",
            SettingsModel.SampleWindowMin, SettingsModel.SampleWindowMax);
        AddNumber(layout, 8, _confirmCountInput, "settings.label.confirmCount",
            SettingsModel.ConfirmCountMin, SettingsModel.ConfirmCountMax);
        AddNumber(layout, 9, _confirmSampleInput, "settings.label.confirmSample",
            SettingsModel.ConfirmSampleMin, SettingsModel.ConfirmSampleMax);
        AddNumber(layout, 10, _cooldownInput, "settings.label.cooldown",
            SettingsModel.CooldownMin, SettingsModel.CooldownMax);

        // 证据保留策略：份数与单份体积上限。
        AddNumber(layout, 11, _maxTraceFilesInput, "settings.label.maxTraceFiles",
            SettingsModel.MaxTraceFilesMin, SettingsModel.MaxTraceFilesMax);
        AddNumber(layout, 12, _maxTraceSizeInput, "settings.label.maxTraceSize",
            SettingsModel.MaxTraceSizeMin, SettingsModel.MaxTraceSizeMax);

        // 证据区
        AddSection(layout, 13, "settings.section.evidence");

        AddCheck(layout, 14, _captureTraceBox, "settings.check.captureTrace");
        AddHint(layout, 15, "settings.check.captureTrace.hint");

        // 语言区
        AddSection(layout, 16, "settings.section.language");

        _languageLabel = new Label
        {
            Text = "settings.label.language",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
        };

        _languageBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _languageBox.Dock = DockStyle.Fill;

        foreach (string lang in I18n.SupportedLanguages)
        {
            _languageBox.Items.Add(LanguageDisplayName(lang));
        }

        layout.Controls.Add(_languageLabel, 0, 17);
        layout.Controls.Add(_languageBox, 1, 17);

        // 按钮栏
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(12),
            BackColor = Theme.Background,
        };

        _saveButton = new Button { Text = "Save", AutoSize = true, Height = 30, Width = 84 };
        _saveButton.Click += (_, _) => Commit();

        _cancelButton = new Button { Text = "Cancel", AutoSize = true, Height = 30, Width = 84 };
        _cancelButton.Click += (_, _) => Close();

        _resetButton = new Button { Text = "Reset", AutoSize = true, Height = 30, Width = 84 };
        _resetButton.Click += (_, _) =>
        {
            var defaults = new AppConfig();
            ApplyToInputs(defaults);
        };

        buttons.Controls.Add(_saveButton);
        buttons.Controls.Add(_cancelButton);
        buttons.Controls.Add(_resetButton);

        Controls.Add(layout);
        Controls.Add(buttons);
    }

    /// <summary>
    /// 添加一个分区标题。
    /// </summary>
    private void AddSection(TableLayoutPanel layout, int row, string text)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = true,
            Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold),
            ForeColor = Theme.TextPrimary,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, row == 0 ? 0 : 12, 0, 4),
        };

        layout.Controls.Add(label, 0, row);
        layout.SetColumnSpan(label, 2);

        _sectionLabels.Add((label, text));
    }

    /// <summary>
    /// 添加一个复选框。
    /// </summary>
    private static void AddCheck(TableLayoutPanel layout, int row, CheckBox box, string text)
    {
        box.Text = text;
        box.AutoSize = true;
        box.Anchor = AnchorStyles.Left;
        layout.Controls.Add(box, 0, row);
        layout.SetColumnSpan(box, 2);
    }

    /// <summary>
    /// 添加一行提示文字。
    /// </summary>
    private void AddHint(TableLayoutPanel layout, int row, string text)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = Theme.TextSecondary,
            Font = new Font("Microsoft YaHei UI", 8f),
            Margin = new Padding(18, 0, 0, 6),
        };

        layout.Controls.Add(label, 0, row);
        layout.SetColumnSpan(label, 2);

        _hintLabels.Add((label, text));
    }

    /// <summary>
    /// 添加一个数值输入项。
    /// </summary>
    private void AddNumber(
        TableLayoutPanel layout,
        int row,
        NumericUpDown input,
        string text,
        int min,
        int max)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
        };

        // 先设上限再设下限：NumericUpDown 在调整 Minimum 时会把当前值夹进新范围，
        // 顺序反了可能把值夹到一个不期望的中间状态。
        input.Maximum = max;
        input.Minimum = min;
        input.Dock = DockStyle.Left;
        input.Width = 100;

        layout.Controls.Add(label, 0, row);
        layout.Controls.Add(input, 1, row);

        _numberLabels.Add((label, text));
    }

    /// <summary>
    /// 把配置值填入界面控件。
    /// </summary>
    private void LoadValues()
    {
        ApplyToInputs(_config);
    }

    /// <summary>
    /// 把配置值写入界面控件。
    /// </summary>
    /// <param name="config">配置。</param>
    private void ApplyToInputs(AppConfig config)
    {
        _autoRecoverBox.Checked = config.AutoRecover;
        _runAtStartupBox.Checked = config.RunAtStartup;
        _captureTraceBox.Checked = config.CaptureTrace;

        SetNumber(_thresholdInput, config.ThresholdPercent);
        SetNumber(_sampleIntervalInput, config.SampleIntervalSeconds);
        SetNumber(_sampleWindowInput, config.SampleWindowSeconds);
        SetNumber(_confirmCountInput, config.ConfirmCount);
        SetNumber(_confirmSampleInput, config.ConfirmSampleSeconds);
        SetNumber(_traceSecondsInput, config.TraceSeconds);
        SetNumber(_cooldownInput, config.CooldownHours);
        SetNumber(_maxTraceFilesInput, config.MaxTraceFiles);
        SetNumber(_maxTraceSizeInput, config.MaxTraceFileSizeMb);

        int index = I18n.SupportedLanguages.ToList().IndexOf(config.Language);
        _languageBox.SelectedIndex = index >= 0 ? index : 0;
    }

    /// <summary>
    /// 把界面控件的值收集成配置并通知保存。
    /// </summary>
    private void Commit()
    {
        var updated = SettingsModel.Create(
            _config,
            autoRecover: _autoRecoverBox.Checked,
            runAtStartup: _runAtStartupBox.Checked,
            captureTrace: _captureTraceBox.Checked,
            threshold: (int)_thresholdInput.Value,
            sampleInterval: (int)_sampleIntervalInput.Value,
            sampleWindow: (int)_sampleWindowInput.Value,
            confirmCount: (int)_confirmCountInput.Value,
            confirmSample: (int)_confirmSampleInput.Value,
            traceSeconds: (int)_traceSecondsInput.Value,
            cooldownHours: (int)_cooldownInput.Value,
            maxTraceFiles: (int)_maxTraceFilesInput.Value,
            maxTraceSizeMb: (int)_maxTraceSizeInput.Value,
            language: I18n.SupportedLanguages[_languageBox.SelectedIndex]);

        Saved?.Invoke(updated);
        DialogResult = DialogResult.OK;
    }

    /// <summary>
    /// 重新应用本地化文本。
    /// </summary>
    public void ApplyLocalization()
    {
        Text = _i18n.Get("settings.title");

        // 分区标题、提示、数值项标签统一按资源键替换。
        foreach (var (label, key) in _sectionLabels)
        {
            label.Text = _i18n.Get(key);
        }

        foreach (var (label, key) in _hintLabels)
        {
            label.Text = _i18n.Get(key);
        }

        foreach (var (label, key) in _numberLabels)
        {
            label.Text = _i18n.Get(key);
        }

        _languageLabel.Text = _i18n.Get("settings.label.language");

        _autoRecoverBox.Text = _i18n.Get("settings.check.autoRecover");
        _runAtStartupBox.Text = _i18n.Get("settings.check.runAtStartup");
        _captureTraceBox.Text = _i18n.Get("settings.check.captureTrace");

        _saveButton.Text = _i18n.Get("settings.button.save");
        _cancelButton.Text = _i18n.Get("settings.button.cancel");
        _resetButton.Text = _i18n.Get("settings.button.reset");
    }

    /// <summary>
    /// 语言代码对应的显示名。
    /// </summary>
    /// <param name="language">语言代码。</param>
    /// <returns>显示名。</returns>
    private static string LanguageDisplayName(string language) => language switch
    {
        "zh-CN" => "简体中文",
        "en-US" => "English",
        "zh-TW" => "繁體中文",
        _ => language,
    };

    /// <summary>
    /// 给数值控件赋值，值超出控件范围时夹取到范围内。
    /// </summary>
    /// <remarks>
    /// NumericUpDown 在值越界时会直接抛异常，
    /// 而配置文件可能被手工编辑成越界值，因此这里必须自行夹取。
    /// </remarks>
    /// <param name="input">数值控件。</param>
    /// <param name="value">目标值。</param>
    private static void SetNumber(NumericUpDown input, int value)
    {
        input.Value = Math.Clamp(value, (int)input.Minimum, (int)input.Maximum);
    }
}
