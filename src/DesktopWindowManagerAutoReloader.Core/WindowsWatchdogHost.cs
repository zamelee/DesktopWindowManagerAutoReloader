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
using System.Diagnostics;

namespace DesktopWindowManagerAutoReloader.Core;

/// <summary>
/// 基于真实 Windows 进程的看护宿主实现。
/// </summary>
/// <remarks>
/// <para>
/// 采样使用进程 CPU 时间增量而非性能计数器，原因有二：
/// 性能计数器的 <c>\Process(dwm)\% Processor Time</c> 在多实例场景下按名字聚合，
/// 需要额外映射到 PID 才能确定归属，而进程时间增量天然绑定具体 PID；
/// 同时进程时间增量的口径与性能计数器一致，都约等于逻辑处理器当量。
/// </para>
/// <para>
/// 取证调用 Windows 自带的 WPR（Windows Performance Recorder），
/// 不引入任何第三方采集工具。
/// </para>
/// </remarks>
public sealed class WindowsWatchdogHost : IWatchdogHost
{
    private readonly MonitorTarget _target;
    private readonly Func<AppConfig> _configProvider;
    private readonly Func<string?> _traceDirectoryProvider;
    private readonly Action<string>? _log;

    /// <summary>
    /// 构造宿主。
    /// </summary>
    /// <param name="target">监控目标。</param>
    /// <param name="configProvider">配置提供者。</param>
    /// <param name="traceDirectoryProvider">ETW 证据目录提供者。</param>
    /// <param name="log">日志输出回调，可为空。</param>
    public WindowsWatchdogHost(
        MonitorTarget target,
        Func<AppConfig> configProvider,
        Func<string?> traceDirectoryProvider,
        Action<string>? log = null)
    {
        _target = target;
        _configProvider = configProvider;
        _traceDirectoryProvider = traceDirectoryProvider;
        _log = log;
    }

    /// <inheritdoc />
    public double SampleCpuPercent(int seconds)
    {
        var process = FindTargetProcess();

        if (process is null)
        {
            _log?.Invoke("未找到目标进程，无法采样。");
            return 0;
        }

        double before = process.TotalProcessorTime.TotalSeconds;
        var stopwatch = Stopwatch.StartNew();

        // 等待采样窗口结束。用 sleep 而非忙等，避免占用一个核心。
        Thread.Sleep(TimeSpan.FromSeconds(seconds));

        stopwatch.Stop();

        // 进程可能在采样期间被系统重建（例如刚执行过恢复），
        // 此时重新取一次 CPU 时间会得到 0，需要丢弃这次结果。
        process.Refresh();
        double after = process.TotalProcessorTime.TotalSeconds;

        double delta = after - before;

        if (delta < 0)
        {
            return 0;
        }

        // 换算为逻辑处理器当量的百分比：100 表示占满一个逻辑处理器。
        return Math.Round(100.0 * delta / stopwatch.Elapsed.TotalSeconds, 1);
    }

    /// <inheritdoc />
    public string? CollectTrace(int seconds)
    {
        string? directory = _traceDirectoryProvider();

        if (string.IsNullOrWhiteSpace(directory))
        {
            _log?.Invoke("未配置证据目录，跳过取证。");
            return null;
        }

        Directory.CreateDirectory(directory);

        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        string traceFile = Path.Combine(directory, $"DWM-{stamp}.etl");

        string wpr = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System), "wpr.exe");

        if (!File.Exists(wpr))
        {
            _log?.Invoke("未找到 wpr.exe，无法取证。");
            return null;
        }

        _log?.Invoke($"开始抓取 ETW 证据（{seconds} 秒）…");

        var stopwatch = Stopwatch.StartNew();

        // WPR 是全局单实例，会话未干净结束时新的 -start 会直接失败。
        // 先探测并清理残留会话，避免取证永远无法进行。
        if (!EnsureWprIdle())
        {
            _log?.Invoke("WPR 存在未结束的会话，本次跳过取证。");
            return null;
        }

        var startInfo = new ProcessStartInfo(wpr)
        {
            Arguments = "-start CPU -filemode",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        using (var startProcess = Process.Start(startInfo))
        {
            if (startProcess is null)
            {
                _log?.Invoke("启动 wpr.exe 失败。");
                return null;
            }

            if (!startProcess.WaitForExit(30_000))
            {
                _log?.Invoke("wpr 启动超时，强制结束。");
                startProcess.Kill(entireProcessTree: true);
                return null;
            }

            if (startProcess.ExitCode != 0)
            {
                _log?.Invoke($"wpr 启动失败，退出码 {startProcess.ExitCode}。");
                return null;
            }
        }

        Thread.Sleep(TimeSpan.FromSeconds(seconds));

        var stopInfo = new ProcessStartInfo(wpr)
        {
            Arguments = $"-stop \"{traceFile}\" \"DWM sustained high CPU\" -compress",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        using (var stopProcess = Process.Start(stopInfo))
        {
            if (stopProcess is null)
            {
                _log?.Invoke("停止 wpr.exe 失败。");
                return null;
            }

            // WPR 的 -stop 阶段要合并与压缩 trace，实测可能耗时数十秒。
            // 给它一个上限，避免看护线程被无限期占用。
            if (!stopProcess.WaitForExit(StopTimeoutMs))
            {
                _log?.Invoke("wpr 停止超时，强制结束。");
                stopProcess.Kill(entireProcessTree: true);
                return null;
            }

            if (stopProcess.ExitCode != 0)
            {
                _log?.Invoke($"wpr 停止失败，退出码 {stopProcess.ExitCode}。");
                return null;
            }
        }

        if (!File.Exists(traceFile))
        {
            _log?.Invoke("取证结束但未生成证据文件。");
            return null;
        }

        stopwatch.Stop();
        _log?.Invoke(
            $"证据已保存：{traceFile}（耗时 {stopwatch.Elapsed.TotalSeconds:F0} 秒，"
            + $"{new FileInfo(traceFile).Length / 1024 / 1024} MB）");

        CleanupOldTraces(directory);
        return traceFile;
    }

    /// <inheritdoc />
    public bool RestartTarget()
    {
        var process = FindTargetProcess();

        if (process is null)
        {
            _log?.Invoke("未找到目标进程，无需重启。");
            return true;
        }

        int pid = process.Id;
        _log?.Invoke($"准备重启目标进程 PID={pid}。");

        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex)
        {
            _log?.Invoke($"结束进程失败：{ex.Message}");
            return false;
        }

        // Windows 会自动重建桌面窗口管理器，等待新进程出现。
        for (int i = 0; i < 20; i++)
        {
            Thread.Sleep(500);

            var recreated = FindTargetProcess();

            if (recreated is not null && recreated.Id != pid)
            {
                _log?.Invoke($"目标进程已重建，新 PID={recreated.Id}。");
                return true;
            }
        }

        _log?.Invoke("等待目标进程重建超时。");
        return false;
    }

    /// <inheritdoc />
    public bool IsInCooldown()
    {
        string? marker = CooldownMarker.Path;

        if (!File.Exists(marker))
        {
            return false;
        }

        try
        {
            var last = DateTimeOffset.Parse(File.ReadAllText(marker).Trim());
            var config = _configProvider();
            return DateTimeOffset.Now - last < TimeSpan.FromHours(config.CooldownHours);
        }
        catch
        {
            // 标记文件损坏时视为不在冷却期，避免永久卡住。
            return false;
        }
    }

    /// <summary>
    /// 记录一次活动的时间，作为冷却期的起点。
    /// </summary>
    public void MarkActivity()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(CooldownMarker.Path)!);
        File.WriteAllText(CooldownMarker.Path, DateTimeOffset.Now.ToString("o"));
    }

    /// <summary>
    /// 清理过旧的证据文件。
    /// </summary>
    /// <remarks>
    /// 单次 ETW 约 124 MB，不做限制长期运行会占满磁盘。
    /// 按配置的份数上限与单文件体积上限双重约束。
    /// </remarks>
    private void CleanupOldTraces(string directory)
    {
        try
        {
            var config = _configProvider();

            var files = new DirectoryInfo(directory)
                .GetFiles("*.etl")
                .OrderByDescending(f => f.LastWriteTime)
                .ToList();

            // 超出单文件体积上限的直接删除，避免留下无用的超大文件。
            long maxBytes = (long)config.MaxTraceFileSizeMb * 1024 * 1024;

            for (int i = 0; i < files.Count; i++)
            {
                bool tooLarge = files[i].Length > maxBytes;
                bool beyondCount = i >= config.MaxTraceFiles;

                if (tooLarge || beyondCount)
                {
                    files[i].Delete();
                }
            }
        }
        catch (Exception ex)
        {
            _log?.Invoke($"清理旧证据失败：{ex.Message}");
        }
    }

    /// <summary>
    /// 确保没有残留的 WPR 录制会话。
    /// </summary>
    /// <remarks>
    /// WPR 是全局单实例，上一次会话若没有正常结束，
    /// 后续的 <c>-start</c> 会直接失败（实测退出码 -984076287），
    /// 表现为取证静默失效。这里先用 <c>-status</c> 探测，
    /// 发现有会话就把它停掉。
    /// </remarks>
    /// <returns>WPR 处于空闲状态返回 true。</returns>
    private bool EnsureWprIdle()
    {
        string wpr = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System), "wpr.exe");

        try
        {
            var statusInfo = new ProcessStartInfo(wpr)
            {
                Arguments = "-status",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            string statusOutput;

            using (var statusProcess = Process.Start(statusInfo))
            {
                if (statusProcess is null)
                {
                    return true;
                }

                // 先等待退出再读输出，
                // 否则 ReadToEnd 会在进程不退出时一直阻塞。
                if (!statusProcess.WaitForExit(10_000))
                {
                    statusProcess.Kill(entireProcessTree: true);
                    return true;
                }

                statusOutput = statusProcess.StandardOutput.ReadToEnd();
            }

            // WPR 空闲时输出 "WPR is not recording"，
            // 录制中输出 "WPR recording is in progress..."。
            // 注意前者也含 "recording" 字样，必须先判 "not recording"。
            bool idle =
                statusOutput.Contains("is not recording", StringComparison.OrdinalIgnoreCase)
                || statusOutput.Contains("未在记录", StringComparison.OrdinalIgnoreCase);

            if (idle)
            {
                return true;
            }

            _log?.Invoke("检测到残留的 WPR 会话，正在清理…");

            // wpr -cancel 会直接丢弃当前录制，不需要输出文件。
            var cleanupInfo = new ProcessStartInfo(wpr)
            {
                Arguments = "-cancel",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            using (var cleanupProcess = Process.Start(cleanupInfo))
            {
                cleanupProcess?.WaitForExit(30_000);
            }

            _log?.Invoke("残留的 WPR 会话已清理。");
            return true;
        }
        catch (Exception ex)
        {
            _log?.Invoke($"检查 WPR 状态失败：{ex.Message}");
            return true;
        }
    }

    /// <summary>
    /// 定位目标进程。
    /// </summary>
    /// <remarks>
    /// 只取当前交互会话中的进程。Session 0 的系统进程不是我们要监控的对象，
    /// 而多会话环境下同名进程可能不止一个。
    /// </remarks>
    private Process? FindTargetProcess()
    {
        int sessionId = Process.GetCurrentProcess().SessionId;

        foreach (var process in Process.GetProcessesByName(_target.ProcessName))
        {
            try
            {
                if (process.SessionId == sessionId)
                {
                    return process;
                }
            }
            catch
            {
                // 进程可能在枚举期间退出，忽略。
            }
        }

        return null;
    }

    /// <summary>冷却期标记文件的位置。</summary>
    private static class CooldownMarker
    {
        /// <summary>标记文件完整路径。</summary>
        public static string Path { get; } = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DesktopWindowManagerAutoReloader",
            "last-recovery.txt");
    }

    /// <summary>WPR 停止阶段的最长等待时间（毫秒）。</summary>
    private const int StopTimeoutMs = 120_000;
}
