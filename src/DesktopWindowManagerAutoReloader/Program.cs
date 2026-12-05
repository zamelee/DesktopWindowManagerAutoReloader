using DesktopWindowManagerAutoReloader.Core;
using DesktopWindowManagerAutoReloader.Startup;
using DesktopWindowManagerAutoReloader.UI;

namespace DesktopWindowManagerAutoReloader;

/// <summary>
/// 程序入口。
/// </summary>
// 备注：使用 WinForms 的 ApplicationContext 而非 Application.Run(Form)，
// 因为主界面在启动时是隐藏的，程序以托盘方式常驻，
// 需要自己管理"关闭主窗口时隐藏而不是退出"的逻辑。
internal static class Program
{
    /// <summary>单实例互斥体名称。</summary>
    private const string MutexName = "Global\\DesktopWindowManagerAutoReloader";

    /// <summary>
    /// 程序入口。
    /// </summary>
    [STAThread]
    private static void Main()
    {
        // 单实例检查：已有实例时激活其窗口并退出，避免两个进程同时监控。
        using var mutex = new Mutex(true, MutexName, out bool isFirstInstance);

        if (!isFirstInstance)
        {
            ActivateExistingInstance();
            return;
        }

        ApplicationConfiguration.Initialize();

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => HandleException(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            HandleException(e.ExceptionObject as Exception);

        var context = new AppContext();
        Application.Run(context);
    }

    /// <summary>
    /// 尝试激活已运行实例的主窗口。
    /// </summary>
    private static void ActivateExistingInstance()
    {
        try
        {
            // 通过枚举窗口找到已运行实例的主窗体并前置。
            foreach (var process in System.Diagnostics.Process.GetProcessesByName(
                System.IO.Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? "app")))
            {
                if (process.Id == Environment.ProcessId)
                {
                    continue;
                }

                if (process.MainWindowHandle != IntPtr.Zero)
                {
                    NativeMethods.ShowWindow(process.MainWindowHandle, 9);
                    NativeMethods.SetForegroundWindow(process.MainWindowHandle);
                    break;
                }
            }
        }
        catch
        {
            // 激活失败不影响本次启动，直接退出即可。
        }
    }

    /// <summary>
    /// 全局异常处理。
    /// </summary>
    /// <param name="exception">异常对象。</param>
    private static void HandleException(Exception? exception)
    {
        if (exception is null)
        {
            return;
        }

        try
        {
            string logPath = Path.Combine(ConfigPaths.LogDirectory, "error.log");
            Directory.CreateDirectory(ConfigPaths.LogDirectory);
            File.AppendAllText(
                logPath,
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {exception}{Environment.NewLine}");
        }
        catch
        {
            // 日志写入失败时不能再次抛出，否则会陷入异常循环。
        }
    }

    /// <summary>
    /// 应用程序上下文，负责串联托盘、主窗口与看护引擎。
    /// </summary>
    private sealed class AppContext : ApplicationContext
    {
        private readonly ConfigStore _configStore;
        private readonly I18n _i18n;
        private readonly WindowsWatchdogHost _host;
        private readonly WatchdogEngine _engine;
        private readonly TrayIcon _tray;
        private readonly MainForm _mainForm;
        private readonly System.Windows.Forms.Timer _timer;

        private AppConfig _config;
        private int _recoveryCount;
        private DateTimeOffset? _lastRecovery;

        /// <summary>
        /// 构造应用上下文。
        /// </summary>
        public AppContext()
        {
            _configStore = new ConfigStore(log: Log);
            _config = _configStore.Load();

            _i18n = I18n.Load(language: _config.Language);

            _host = new WindowsWatchdogHost(
                MonitorTarget.Dwm,
                () => _config,
                () => ConfigPaths.TraceDirectory,
                Log);

            _engine = new WatchdogEngine(_host, () => _config);
            _engine.StateChanged += OnStateChanged;

            _tray = new TrayIcon(_i18n);
            _tray.Show();
            _tray.ApplyLocalization();
            _tray.UpdateState(WatchdogState.Healthy);

            _mainForm = new MainForm(_i18n, () => _config, SaveConfig, Log);
            _mainForm.CheckRequested += () => RunCheck(manual: true);
            _mainForm.RestartRequested += () => RunRestart();
            _mainForm.SettingsRequested += () => OpenSettings();
            _mainForm.ExportRequested += () => ExportEvents();
            _mainForm.ClearEventsRequested += () => _mainForm.ClearEvents();
            _mainForm.AutoStartChanged += SetAutoStart;

            _tray.OpenMain += () => ShowMainForm();
            _tray.CheckNow += () => RunCheck(manual: true);
            _tray.OpenSettings += () => OpenSettings();
            _tray.RestartNow += () => RunRestart();
            _tray.AutoStartChanged += SetAutoStart;
            _tray.Exit += () => ExitApplication();

            // 开机自启状态与配置保持一致。
            SetAutoStart(_config.RunAtStartup);
            _tray.SetAutoStartChecked(_config.RunAtStartup);

            _timer = new System.Windows.Forms.Timer
            {
                // 采样间隔由配置决定，定时器按配置重设。
                Interval = Math.Max(1, _config.SampleIntervalSeconds) * 1000,
            };

            _timer.Tick += (_, _) => RunCheck(manual: false);
            _timer.Start();

            _mainForm.ApplyLocalization();
            _mainForm.UpdateStatistics(_recoveryCount, _lastRecovery);

            // 启动后先做一次检测，让用户立刻看到真实占用。
            _ = Task.Run(() => RunCheck(manual: false));
        }

        /// <summary>
        /// 执行一次检测。
        /// </summary>
        /// <param name="manual">是否为手动触发。</param>
        private void RunCheck(bool manual)
        {
            try
            {
                string result = _engine.Tick(manual);

                _mainForm.BeginInvoke(() =>
                {
                    _mainForm.UpdateUsage(_engine.LastSamplePercent);
                    _mainForm.UpdateState(_engine.State);
                    _mainForm.UpdateUptime();

                    if (_engine.LastEvent is not null && _engine.LastEvent.Timestamp > _lastEventTime)
                    {
                        _lastEventTime = _engine.LastEvent.Timestamp;
                        _mainForm.AddEvent(_engine.LastEvent);

                        NotifyForEvent(_engine.LastEvent);
                    }
                });

                Log($"检测：{result}");
            }
            catch (Exception ex)
            {
                Log("检测失败：" + ex.Message);
            }
        }

        /// <summary>已通知过的最后事件时间。</summary>
        private DateTimeOffset _lastEventTime = DateTimeOffset.MinValue;

        /// <summary>
        /// 根据事件类型弹出通知。
        /// </summary>
        /// <param name="watchdogEvent">事件。</param>
        private void NotifyForEvent(WatchdogEvent watchdogEvent)
        {
            if (watchdogEvent.Skipped)
            {
                return;
            }

            if (watchdogEvent.Recovered)
            {
                _recoveryCount++;
                _lastRecovery = watchdogEvent.Timestamp;

                _mainForm.UpdateStatistics(_recoveryCount, _lastRecovery);
                _tray.Notify(
                    _i18n.Get("app.name"),
                    _i18n.Get("tray.notify.recovered"));
            }
            else
            {
                _tray.Notify(
                    _i18n.Get("app.name"),
                    _i18n.Get("tray.notify.failed", watchdogEvent.CpuPercent),
                    isError: true);
            }
        }

        /// <summary>
        /// 手动重启 DWM。
        /// </summary>
        private void RunRestart()
        {
            var result = MessageBox.Show(
                _i18n.Get("confirm.restart.message"),
                _i18n.Get("confirm.restart.title"),
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Warning);

            if (result != DialogResult.OK)
            {
                return;
            }

            bool success = _host.RestartTarget();

            _tray.Notify(
                _i18n.Get("app.name"),
                success
                    ? _i18n.Get("tray.notify.recovered")
                    : _i18n.Get("tray.notify.failed", _engine.LastSamplePercent),
                isError: !success);
        }

        /// <summary>
        /// 打开设置对话框。
        /// </summary>
        private void OpenSettings()
        {
            using var form = new SettingsForm(_i18n, _config);

            form.Saved += updated =>
            {
                bool languageChanged = updated.Language != _config.Language;

                _config = updated;
                SaveConfig(updated);

                if (languageChanged)
                {
                    _i18n.SetLanguage(updated.Language);
                    _tray.ApplyLocalization();
                    _mainForm.ApplyLocalization();
                }

                _timer.Interval = Math.Max(1, updated.SampleIntervalSeconds) * 1000;
                _mainForm.UpdateUsage(_engine.LastSamplePercent);
            };

            form.AutoStartChanged += SetAutoStart;

            form.ShowDialog(_mainForm);
        }

        /// <summary>
        /// 设置开机自启。
        /// </summary>
        /// <param name="enabled">是否开启。</param>
        private void SetAutoStart(bool enabled)
        {
            _config.RunAtStartup = enabled;
            AutoStart.Set(enabled);
            SaveConfig(_config);
            _tray.SetAutoStartChecked(enabled);
        }

        /// <summary>
        /// 保存配置。
        /// </summary>
        /// <param name="config">配置。</param>
        private void SaveConfig(AppConfig config)
        {
            _configStore.Save(config);
        }

        /// <summary>
        /// 显示主窗口。
        /// </summary>
        private void ShowMainForm()
        {
            if (!_mainForm.Visible)
            {
                _mainForm.Show();
            }

            if (_mainForm.WindowState == FormWindowState.Minimized)
            {
                _mainForm.WindowState = FormWindowState.Normal;
            }

            _mainForm.Activate();
            _mainForm.BringToFront();
        }

        /// <summary>
        /// 导出事件列表为 CSV。
        /// </summary>
        private void ExportEvents()
        {
            using var dialog = new SaveFileDialog
            {
                Filter = "CSV (*.csv)|*.csv",
                FileName = "dwm-events-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv",
            };

            if (dialog.ShowDialog() != DialogResult.OK)
            {
                return;
            }

            try
            {
                using var writer = new StreamWriter(dialog.FileName, false, System.Text.Encoding.UTF8);
                writer.WriteLine("时间,占用,阈值,证据,结果");

                foreach (var item in _engine.LastEvents)
                {
                    writer.WriteLine(
                        $"{item.Timestamp.ToLocalTime():yyyy-MM-dd HH:mm:ss}," +
                        $"{item.CpuPercent:F1}," +
                        $"{item.ThresholdPercent:F0}," +
                        $"\"{item.TraceFilePath ?? string.Empty}\"," +
                        $"\"{item.Detail}\"");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, _i18n.Get("error.title"));
            }
        }

        /// <summary>
        /// 退出程序。
        /// </summary>
        private void ExitApplication()
        {
            _timer.Stop();
            _tray.Hide();
            _mainForm.Close();
            ExitThread();
        }

        /// <summary>
        /// 写日志。
        /// </summary>
        /// <param name="message">日志内容。</param>
        private void Log(string message)
        {
            try
            {
                Directory.CreateDirectory(ConfigPaths.LogDirectory);

                File.AppendAllText(
                    Path.Combine(ConfigPaths.LogDirectory, "app.log"),
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
            }
            catch
            {
                // 日志写入失败不影响主流程。
            }
        }

        /// <summary>
        /// 状态变化时的处理。
        /// </summary>
        /// <param name="state">新状态。</param>
        private void OnStateChanged(WatchdogState state)
        {
            _tray.UpdateState(state);
        }
    }
}
