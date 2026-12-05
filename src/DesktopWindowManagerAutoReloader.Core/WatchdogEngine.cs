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
namespace DesktopWindowManagerAutoReloader.Core;

/// <summary>
/// 看护状态机。
/// </summary>
/// <remarks>
/// <para>
/// 状态机是整个工具的心脏，逻辑直接来自 2026-12-05 在真机上验证过的处置脚本
/// （<c>C:\ProgramData\DwmWatch\Dwm-Recover.ps1</c>）。
/// </para>
/// <para>
/// 完整流程：正常监控 →（单次采样超阈值）→ 待确认 →（连续 N 次都超阈值）
/// → 取证中 →（取证后仍然劣化）→ 恢复执行 → 回到正常监控。
/// </para>
/// <para>
/// 两条关键设计约束：
/// 一是确认环节的存在，全屏视频与动画窗口会瞬间拉高占用，那是正常负载，
/// 任一次采样低于阈值就放弃处理，避免误杀；
/// 二是取证必须发生在恢复之前，DWM 一旦被杀，热点线程的调用栈随之消失，
/// 先存 ETW 是唯一能定位根因的顺序。
/// </para>
/// </remarks>
public sealed class WatchdogEngine
{
    private readonly IWatchdogHost _host;
    private readonly Func<AppConfig> _configProvider;

    /// <summary>当前状态。</summary>
    public WatchdogState State { get; private set; } = WatchdogState.Healthy;

    /// <summary>确认阶段已连续超阈值的次数。</summary>
    public int ConsecutiveAboveThreshold { get; private set; }

    /// <summary>最近一次采样得到的占用百分比。</summary>
    public double LastSamplePercent { get; private set; }

    /// <summary>最近一次确认劣化时记录的事件，可为空。</summary>
    public WatchdogEvent? LastEvent { get; private set; }

    /// <summary>
    /// 历史事件列表，按时间倒序。
    /// </summary>
    /// <remarks>
    /// 供界面事件列表与 CSV 导出使用。数量上限由 <see cref="MaxEventHistory"/> 控制，
    /// 避免长时间运行后无限增长。
    /// </remarks>
    public IReadOnlyList<WatchdogEvent> LastEvents => _events;

    /// <summary>保留的历史事件数量上限。</summary>
    public const int MaxEventHistory = 200;

    private readonly List<WatchdogEvent> _events = new();

    /// <summary>状态发生变化时触发，参数为新状态。</summary>
    public event Action<WatchdogState>? StateChanged;

    /// <summary>
    /// 构造看护引擎。
    /// </summary>
    /// <param name="host">外部能力实现。</param>
    /// <param name="configProvider">配置提供者，每次读取以获取最新设置。</param>
    public WatchdogEngine(IWatchdogHost host, Func<AppConfig> configProvider)
    {
        _host = host;
        _configProvider = configProvider;
    }

    /// <summary>
    /// 执行一次完整的采样与判定。
    /// </summary>
    /// <param name="manual">是否为用户手动触发的检测。</param>
    /// <returns>本次判定的结果说明。</returns>
    public string Tick(bool manual = false)
    {
        var config = _configProvider();

        // 冷却期内不采样、不动作，避免在刚恢复后立刻再次介入。
        if (!manual && _host.IsInCooldown())
        {
            // 仍然做一次轻量采样，让界面能显示当前占用。
            // 冷却期的目的是不执行处置动作，不是停止观察。
            // 用常规窗口，冷却期内同样按真实占用显示。
            LastSamplePercent = _host.SampleCpuPercent(
                Math.Min(config.SampleWindowSeconds, config.ConfirmSampleSeconds));

            return $"处于冷却期，当前占用 {LastSamplePercent:F1}%，本次不检测。";
        }

        switch (State)
        {
        case WatchdogState.Healthy:
                return TickHealthy(config);

            case WatchdogState.Confirming:
                return TickConfirming(config);

            case WatchdogState.CollectingTrace:
                // 取证态是确认流程内部的一环，正常不会从这里开始。
                // 若确实停在这个状态（例如上次运行中途退出），继续走完取证与复测。
                return CollectAndDecide(config);

            default:
                return "未知状态。";
        }
    }

    /// <summary>
    /// 正常监控状态下的采样。
    /// </summary>
    private string TickHealthy(AppConfig config)
    {
        // 采样窗口与采样间隔是两个独立参数：
        // 前者决定一次读数覆盖多长的时间，后者决定多久读一次。
        LastSamplePercent = _host.SampleCpuPercent(config.SampleWindowSeconds);

        if (LastSamplePercent < config.ThresholdPercent)
        {
            ConsecutiveAboveThreshold = 0;
            return $"占用 {LastSamplePercent:F1}%，健康。";
        }

        // 首次达到阈值，进入确认阶段。
        ConsecutiveAboveThreshold = 1;
        SetState(WatchdogState.Confirming);
        return $"占用 {LastSamplePercent:F1}% 达到阈值，进入确认阶段。";
    }

    /// <summary>
    /// 确认阶段：需要连续 N 次都超过阈值才认定为劣化。
    /// </summary>
    private string TickConfirming(AppConfig config)
    {
        LastSamplePercent = _host.SampleCpuPercent(config.ConfirmSampleSeconds);

        if (LastSamplePercent < config.ThresholdPercent)
        {
            // 任一次低于阈值即判定为瞬时负载，放弃处理。
            ConsecutiveAboveThreshold = 0;
            SetState(WatchdogState.Healthy);
            return $"占用回落到 {LastSamplePercent:F1}%，判定为瞬时负载，不做处理。";
        }

        ConsecutiveAboveThreshold++;

        if (ConsecutiveAboveThreshold < config.ConfirmCount)
        {
            return $"占用 {LastSamplePercent:F1}%，确认中 {ConsecutiveAboveThreshold}/{config.ConfirmCount}。";
        }

        // 连续超阈值，认定为劣化，进入取证。
        SetState(WatchdogState.CollectingTrace);
        return CollectAndDecide(config);
    }

    /// <summary>
    /// 取证并决策：先抓 ETW，再判断是否仍需恢复。
    /// </summary>
    /// <remarks>
    /// 这一步与确认过程在同一次 Tick 内连续完成，
    /// 与已验证脚本的行为一致（确认 → 取证 → 复测 → 恢复，不留空转周期）。
    /// </remarks>
    private string CollectAndDecide(AppConfig config)
    {
        string? tracePath;

        if (config.CaptureTrace)
        {
            // 取证必须在重启之前，否则热点线程的调用栈会随之消失。
            tracePath = _host.CollectTrace(config.TraceSeconds);
        }
        else
        {
            tracePath = null;
        }

        // 取证期间目标有可能自行恢复，再确认一次再决定是否动手。
        LastSamplePercent = _host.SampleCpuPercent(config.ConfirmSampleSeconds);

        if (LastSamplePercent < config.ThresholdPercent)
        {
            ConsecutiveAboveThreshold = 0;
            SetState(WatchdogState.Healthy);
            Record(config, LastSamplePercent, tracePath, recovered: false, skipped: true,
                "取证期间占用自行回落，未执行恢复。");
            return $"取证期间占用回落到 {LastSamplePercent:F1}%，未执行恢复。";
        }

        if (!config.AutoRecover)
        {
            // 只取证不干预：这是默认模式，交给用户判断。
            ConsecutiveAboveThreshold = 0;
            SetState(WatchdogState.Healthy);

            // 只取证不恢复时同样要记入冷却，
            // 否则每轮采样都会重复抓一次 160MB 的 ETW，把磁盘占满。
            _host.MarkActivity();

            Record(config, LastSamplePercent, tracePath, recovered: false, skipped: true,
                "已自动取证，未开启自动恢复，等待用户处理。");
            return $"占用仍为 {LastSamplePercent:F1}%，已取证，自动恢复未开启。";
        }

        if (_host.IsInCooldown())
        {
            ConsecutiveAboveThreshold = 0;
            SetState(WatchdogState.Healthy);
            Record(config, LastSamplePercent, tracePath, recovered: false, skipped: true,
                "处于冷却期，未执行恢复。");
            return "处于冷却期，未执行恢复。";
        }

        // 需要执行恢复：先完成取证阶段的复测，再进入恢复动作。
        SetState(WatchdogState.Recovering);

        bool success = _host.RestartTarget();

        // 恢复动作同样要记入冷却，避免刚恢复就被再次判定为劣化。
        _host.MarkActivity();

        ConsecutiveAboveThreshold = 0;
        SetState(WatchdogState.Healthy);

        Record(config, LastSamplePercent, tracePath, success, skipped: false,
            success ? "已重启 DWM，卡顿解除。" : "重启 DWM 失败。");

        return success ? "已重启 DWM。" : "重启 DWM 失败，请人工处理。";
    }

    /// <summary>
    /// 记录一次事件。
    /// </summary>
    private void Record(
        AppConfig config,
        double percent,
        string? tracePath,
        bool recovered,
        bool skipped,
        string detail)
    {
        var watchEvent = new WatchdogEvent
        {
            Timestamp = DateTimeOffset.Now,
            CpuPercent = percent,
            ThresholdPercent = config.ThresholdPercent,
            TraceFilePath = tracePath,
            Recovered = recovered,
            Skipped = skipped,
            Detail = detail,
        };

        LastEvent = watchEvent;
        _events.Insert(0, watchEvent);

        if (_events.Count > MaxEventHistory)
        {
            _events.RemoveRange(MaxEventHistory, _events.Count - MaxEventHistory);
        }
    }

    /// <summary>
    /// 切换状态并触发状态变更事件。
    /// </summary>
    private void SetState(WatchdogState state)
    {
        if (State == state)
        {
            return;
        }

        State = state;
        StateChanged?.Invoke(state);
    }

    /// <summary>
    /// 强制回到正常监控状态，用于用户手动重置。
    /// </summary>
    public void Reset()
    {
        ConsecutiveAboveThreshold = 0;
        SetState(WatchdogState.Healthy);
    }
}
