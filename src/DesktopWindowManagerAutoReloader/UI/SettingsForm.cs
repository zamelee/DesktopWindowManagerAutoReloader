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
    private readonly NumericUpDown _confirmCountInput = new();
    private readonly NumericUpDown _confirmSampleInput = new();
    private readonly NumericUpDown _traceSecondsInput = new();
    private readonly NumericUpDown _cooldownInput = new();
    private readonly NumericUpDown _maxTraceFilesInput = new();
    private readonly NumericUpDown _maxTraceSizeInput = new();

    private readonly ComboBox _languageBox = new();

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
        ClientSize = new Size(520, 470);
        BackColor = Theme.Background;
        Font = new Font("Microsoft YaHei UI", 9f);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            ColumnCount = 2,
            RowCount = 15,
            BackColor = Theme.Background,
        };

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

        AddNumber(layout, 5, _thresholdInput, "settings.label.threshold", 10, 1000);
        AddNumber(layout, 6, _sampleIntervalInput, "settings.label.sampleInterval", 1, 3600);
        AddNumber(layout, 7, _confirmCountInput, "settings.label.confirmCount", 1, 100);
        AddNumber(layout, 8, _confirmSampleInput, "settings.label.confirmSample", 1, 600);
        AddNumber(layout, 9, _cooldownInput, "settings.label.cooldown", 0, 720);

        // 证据区
        AddSection(layout, 10, "settings.section.evidence");

        AddCheck(layout, 11, _captureTraceBox, "settings.check.captureTrace");
        AddHint(layout, 12, "settings.check.captureTrace.hint");

        // 语言区
        AddSection(layout, 13, "settings.section.language");

        var languageLabel = new Label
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

        layout.Controls.Add(languageLabel, 0, 14);
        layout.Controls.Add(_languageBox, 1, 14);

        // 按钮栏
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(12),
            BackColor = Theme.Background,
        };

        var saveButton = new Button { Text = "Save", AutoSize = true, Height = 30, Width = 84 };
        saveButton.Click += (_, _) => Commit();

        var cancelButton = new Button { Text = "Cancel", AutoSize = true, Height = 30, Width = 84 };
        cancelButton.Click += (_, _) => DialogResult = DialogResult.Cancel;

        var resetButton = new Button { Text = "Reset", AutoSize = true, Height = 30, Width = 84 };
        resetButton.Click += (_, _) =>
        {
            var defaults = new AppConfig();
            ApplyToInputs(defaults);
        };

        buttons.Controls.Add(saveButton);
        buttons.Controls.Add(cancelButton);
        buttons.Controls.Add(resetButton);

        Controls.Add(layout);
        Controls.Add(buttons);
    }

    /// <summary>
    /// 添加一个分区标题。
    /// </summary>
    private static void AddSection(TableLayoutPanel layout, int row, string text)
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
    private static void AddHint(TableLayoutPanel layout, int row, string text)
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
    }

    /// <summary>
    /// 添加一个数值输入项。
    /// </summary>
    private static void AddNumber(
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

        input.Minimum = min;
        input.Maximum = max;
        input.Dock = DockStyle.Left;
        input.Width = 100;

        layout.Controls.Add(label, 0, row);
        layout.Controls.Add(input, 1, row);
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

        _thresholdInput.Value = Clamp(config.ThresholdPercent, 10, 1000);
        _sampleIntervalInput.Value = Clamp(config.SampleIntervalSeconds, 1, 3600);
        _confirmCountInput.Value = Clamp(config.ConfirmCount, 1, 100);
        _confirmSampleInput.Value = Clamp(config.ConfirmSampleSeconds, 1, 600);
        _traceSecondsInput.Value = Clamp(config.TraceSeconds, 0, 600);
        _cooldownInput.Value = Clamp(config.CooldownHours, 0, 720);
        _maxTraceFilesInput.Value = Clamp(config.MaxTraceFiles, 0, 100);
        _maxTraceSizeInput.Value = Clamp(config.MaxTraceFileSizeMb, 1, 4096);

        int index = I18n.SupportedLanguages.ToList().IndexOf(config.Language);
        _languageBox.SelectedIndex = index >= 0 ? index : 0;
    }

    /// <summary>
    /// 把界面控件的值收集成配置并通知保存。
    /// </summary>
    private void Commit()
    {
        var updated = new AppConfig
        {
            ThresholdPercent = (int)_thresholdInput.Value,
            SampleIntervalSeconds = (int)_sampleIntervalInput.Value,
            ConfirmCount = (int)_confirmCountInput.Value,
            ConfirmSampleSeconds = (int)_confirmSampleInput.Value,
            TraceSeconds = (int)_traceSecondsInput.Value,
            CooldownHours = (int)_cooldownInput.Value,
            MaxTraceFiles = (int)_maxTraceFilesInput.Value,
            MaxTraceFileSizeMb = (int)_maxTraceSizeInput.Value,
            CaptureTrace = _captureTraceBox.Checked,
            AutoRecover = _autoRecoverBox.Checked,
            RunAtStartup = _runAtStartupBox.Checked,
            Language = I18n.SupportedLanguages[_languageBox.SelectedIndex],
        };

        Saved?.Invoke(updated);
        DialogResult = DialogResult.OK;
    }

    /// <summary>
    /// 重新应用本地化文本。
    /// </summary>
    public void ApplyLocalization()
    {
        Text = _i18n.Get("settings.title");

        _autoRecoverBox.Text = _i18n.Get("settings.check.autoRecover");
        _runAtStartupBox.Text = _i18n.Get("tray.menu.autoStart");
        _captureTraceBox.Text = _i18n.Get("settings.check.captureTrace");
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
    /// 把数值夹取到控件允许的区间。
    /// </summary>
    /// <param name="value">原值。</param>
    /// <param name="min">下限。</param>
    /// <param name="max">上限。</param>
    /// <returns>夹取后的值。</returns>
    private static int Clamp(int value, int min, int max) => Math.Clamp(value, min, max);
}
