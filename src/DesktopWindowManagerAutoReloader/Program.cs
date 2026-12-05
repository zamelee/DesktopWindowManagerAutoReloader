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
using DesktopWindowManagerAutoReloader.Startup;
using DesktopWindowManagerAutoReloader.UI;
using System.IO.Pipes;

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

    /// <summary>用于唤醒已运行实例的命名管道名称。</summary>
    private const string PipeName = "DesktopWindowManagerAutoReloader.Pipe";

    /// <summary>
    /// 程序入口。
    /// </summary>
    [STAThread]
    private static void Main(string[] args)
    {
        // 命令行开关：不启动界面，只调整开机自启设置后退出。
        // 这样用户可以在不打开界面的情况下管理自启，也便于脚本调用。
        if (HandleCommandLine(args))
        {
            return;
        }

        // 单实例检查：已有实例时激活其窗口并退出，避免两个进程同时监控。
        using var mutex = new Mutex(true, MutexName, out bool isFirstInstance);

        if (!isFirstInstance)
        {
            RequestExistingInstanceToShow();
            return;
        }

        ApplicationConfiguration.Initialize();

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => HandleException(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            HandleException(e.ExceptionObject as Exception);

        var context = new AppContext();

        // 主窗体是托盘常驻的载体，启动时隐藏，关闭时也隐藏。
        // 用真实窗体驱动消息循环，Show() 与 BeginInvoke 才能正常工作。
        Application.Run(context.MainForm!);
    }

    /// <summary>
    /// 处理命令行开关。
    /// </summary>
    /// <remarks>
    /// 支持 <c>--autostart-on</c> 与 <c>--autostart-off</c>。
    /// 这类调用不进入监控流程，调整完注册表立即退出。
    /// </remarks>
    /// <param name="args">命令行参数。</param>
    /// <returns>已处理该调用则返回 true。</returns>
    private static bool HandleCommandLine(string[] args)
    {
        // 记录收到的原始参数，便于排查单文件发布时的参数传递问题。
        try
        {
            Directory.CreateDirectory(ConfigPaths.LogDirectory);
            File.AppendAllText(
                Path.Combine(ConfigPaths.LogDirectory, "app.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} 收到命令行参数："
                + $"[{string.Join(" ", args)}]{Environment.NewLine}");
        }
        catch
        {
            // 日志失败不影响功能。
        }

        bool? desired = null;

        foreach (string arg in args)
        {
            switch (arg.ToLowerInvariant())
            {
                case "--autostart-on":
                    desired = true;
                    break;

                case "--autostart-off":
                    desired = false;
                    break;
            }
        }

        if (desired is null)
        {
            return false;
        }

        bool ok = AutoStart.Set(desired.Value);

        // 程序是 WinExe，标准输出不可见，
        // 因此把结果写进日志，命令行调用者可以去日志里确认。
        try
        {
            Directory.CreateDirectory(ConfigPaths.LogDirectory);
            File.AppendAllText(
                Path.Combine(ConfigPaths.LogDirectory, "app.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} "
                + $"命令行设置开机自启为{(desired.Value ? "开启" : "关闭")}，"
                + $"结果：{(ok ? "成功" : "失败")}{Environment.NewLine}");
        }
        catch
        {
            // 日志写入失败不影响设置本身。
        }

        return true;
    }

    /// <summary>
    /// 通知已运行的实例显示主窗口。
    /// </summary>
    /// <remarks>
    /// 主窗口以托盘方式常驻，启动时并不显示，因此没有窗口句柄可以枚举。
    /// 改用命名管道做进程间通信：第一实例监听管道，第二实例发一条消息即可。
    /// </remarks>
    private static void RequestExistingInstanceToShow()
    {
        try
        {
            using var client = new NamedPipeClientStream(
                ".", PipeName, PipeDirection.Out);

            client.Connect(timeout: 3000);

            byte[] message = "show"u8.ToArray();
            client.Write(message, 0, message.Length);
            client.Flush();
        }
        catch (Exception ex)
        {
            // 通知失败时直接退出即可，不影响第一个实例的运行。
            try
            {
                File.AppendAllText(
                    Path.Combine(ConfigPaths.LogDirectory, "app.log"),
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} 通知已有实例失败：{ex.Message}{Environment.NewLine}");
            }
            catch
            {
                // 日志写入失败时不能再次抛出。
            }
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
        private readonly CheckScheduler _scheduler = new();
        private readonly CancellationTokenSource _pipeShutdown = new();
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
            _mainForm.CheckRequested += () => StartCheck(manual: true);
            _mainForm.RestartRequested += () => RunRestart();
            _mainForm.SettingsRequested += () => OpenSettings();
            _mainForm.ExportRequested += () => ExportEvents();
            _mainForm.ClearEventsRequested += () => _mainForm.ClearEvents();
            _mainForm.AutoStartChanged += SetAutoStart;

            _tray.OpenMain += () => ShowMainForm();
            _tray.CheckNow += () => StartCheck(manual: true);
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

            _timer.Tick += (_, _) => StartCheck(manual: false);
            _timer.Start();

            StartPipeListener();

            _mainForm.ApplyLocalization();
            _mainForm.UpdateStatistics(_recoveryCount, _lastRecovery);

            // 启动后先做一次检测，让用户立刻看到真实占用。
            StartCheck(manual: false);

            // 消息循环启动后，WindowsFormsSynchronizationContext 才会绑定到 UI 线程。
            // 用一次性 Idle 事件捕获它，供管道监听等后台任务调度使用。
            Application.Idle += CaptureUiContext;
        }

        /// <summary>是否已经捕获过 UI 同步上下文。</summary>
        private bool _uiContextCaptured;

        /// <summary>UI 同步上下文，消息循环启动后可用。</summary>
        private SynchronizationContext? _uiContext;

        /// <summary>消息循环启动前收到的显示请求。</summary>
        private bool _pendingShowRequest;

        /// <summary>
        /// 捕获 UI 同步上下文。
        /// </summary>
        private void CaptureUiContext(object? sender, EventArgs e)
        {
            if (_uiContextCaptured)
            {
                return;
            }

            _uiContextCaptured = true;
            Application.Idle -= CaptureUiContext;

            _uiContext = SynchronizationContext.Current
                ?? new WindowsFormsSynchronizationContext();

            if (_pendingShowRequest)
            {
                _pendingShowRequest = false;
                _uiContext.Post(_ => ShowMainFormCore(), null);
            }
        }

        /// <summary>
        /// 启动命名管道监听，用于接收其他实例"显示主窗口"的请求。
        /// </summary>
        private void StartPipeListener()
        {
            _ = Task.Run(async () =>
            {
                while (!_pipeShutdown.IsCancellationRequested)
                {
                    try
                    {
                        using var server = new NamedPipeServerStream(
                            PipeName,
                            PipeDirection.In,
                            NamedPipeServerStream.MaxAllowedServerInstances,
                            PipeTransmissionMode.Byte,
                            PipeOptions.Asynchronous);

                        await server.WaitForConnectionAsync(_pipeShutdown.Token);

                        var buffer = new byte[16];
                        int read = await server.ReadAsync(buffer, _pipeShutdown.Token);

                        if (read > 0)
                        {
                            // 通过 UI 同步上下文回到界面线程操作窗口。
                            var context = _uiContext;

                            if (context is not null)
                            {
                                context.Post(_ => ShowMainFormCore(), null);
                            }
                            else
                            {
                                // 消息循环尚未启动，先记下请求，
                                // 由首次空闲事件补上。
                                _pendingShowRequest = true;
                            }
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        Log("管道监听异常：" + ex.Message);
                        await Task.Delay(1000);
                    }
                }
            });
        }

        /// <summary>
        /// 发起一次检测。
        /// </summary>
        /// <remarks>
        /// 检测必须放在后台线程执行：采样要连续等待几秒，
        /// 若占用 UI 线程，界面、托盘菜单与图表会在这段时间里完全无响应。
        /// 同一时刻只允许一次检测，手动请求会排队补做而不是被丢弃。
        /// </remarks>
        /// <param name="manual">是否为用户手动触发。</param>
        private void StartCheck(bool manual)
        {
            if (!_scheduler.TryAcquire(manual))
            {
                return;
            }

            _ = Task.Run(() => RunCheckLoop(manual));
        }

        /// <summary>
        /// 检测循环，直到没有排队的手动请求为止。
        /// </summary>
        /// <param name="manual">本次是否为手动触发。</param>
        private void RunCheckLoop(bool manual)
        {
            bool runManual = manual;

            while (true)
            {
                RunCheck(runManual);

                // Release 返回 true 表示期间收到过手动请求，
                // 执行权仍在手上，接着补做一次手动检测。
                if (!_scheduler.Release())
                {
                    return;
                }

                runManual = true;
            }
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

                // 主窗口各更新方法内部已处理线程切换，此处直接调用即可。
                void ApplyToUi()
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
                }

                ApplyToUi();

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
                PostToUi(() => _tray.Notify(
                    _i18n.Get("app.name"),
                    _i18n.Get("tray.notify.recovered")));
            }
            else
            {
                PostToUi(() => _tray.Notify(
                    _i18n.Get("app.name"),
                    _i18n.Get("tray.notify.failed", watchdogEvent.CpuPercent),
                    isError: true));
            }
        }

        /// <summary>
        /// 把操作切换到界面线程执行。
        /// </summary>
        /// <remarks>
        /// 检测跑在后台线程上，而托盘气泡提示属于界面操作，
        /// 必须回到 UI 线程才能安全调用。
        /// 消息循环尚未启动时没有可用的同步上下文，直接执行。
        /// </remarks>
        /// <param name="action">要执行的操作。</param>
        private void PostToUi(Action action)
        {
            if (_uiContext is not null)
            {
                _uiContext.Post(_ => action(), null);
                return;
            }

            if (_mainForm.IsHandleCreated)
            {
                _mainForm.BeginInvoke(action);
                return;
            }

            action();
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

            // 重启要等新的 DWM 进程起来，期间还伴随一次黑屏，
            // 放在后台线程执行，界面才不会假死。
            _ = Task.Run(() =>
            {
                bool success = _host.RestartTarget();

                PostToUi(() => _tray.Notify(
                    _i18n.Get("app.name"),
                    success
                        ? _i18n.Get("tray.notify.recovered")
                        : _i18n.Get("tray.notify.failed", _engine.LastSamplePercent),
                    isError: !success));
            });
        }

        /// <summary>
        /// 打开设置对话框。
        /// </summary>
        private void OpenSettings()
        {
            Log("打开设置对话框");

            // 避免重复点击打开多个设置窗口。
            foreach (Form existing in Application.OpenForms)
            {
                if (existing is SettingsForm existingSettings)
                {
                    existingSettings.BringToFront();
                    existingSettings.Focus();
                    return;
                }
            }

            SettingsForm form;

            try
            {
                form = new SettingsForm(_i18n, _config);
            }
            catch (Exception ex)
            {
                // 界面构建失败时必须能看到原因，
                // 否则表现为"点了没反应"。
                Log("创建设置对话框失败：" + ex);
                MessageBox.Show(ex.Message, _i18n.Get("error.title"));
                return;
            }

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

                form.Close();
            };

            form.AutoStartChanged += SetAutoStart;

            // 用非模态显示：主窗口常驻托盘、状态为隐藏，
            // 模态对话框以隐藏窗口为 owner 时不会正确呈现。
            // 非模态还避免阻塞 UI 线程上的消息处理，
            // 否则对话框打开期间定时采样无法更新界面。
            form.FormClosed += (_, _) => form.Dispose();
            form.Show();
            form.BringToFront();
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
            Log("ShowMainForm 被调用");

            // 管道监听在后台线程上，窗体操作必须回到 UI 线程。
            // 用主窗体做调度器不可靠——它被隐藏后句柄可能尚未创建，
            // 此时 BeginInvoke 会抛异常。
            // 统一走 UI 同步上下文，它在消息循环启动后自动可用。
            var context = _uiContext;

            if (context is not null)
            {
                context.Post(_ => ShowMainFormCore(), null);
                return;
            }

            ShowMainFormCore();
        }

        /// <summary>
        /// 在 UI 线程上真正显示主窗口。
        /// </summary>
        private void ShowMainFormCore()
        {

            if (!_mainForm.Visible)
            {
                _mainForm.Show();
            }

            Log($"窗口可见={_mainForm.Visible} 句柄={_mainForm.Handle}");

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
            _pipeShutdown.Cancel();
            _tray.Hide();
            _mainForm.AllowClose = true;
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
