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
/// 应用配置。
/// </summary>
/// <remarks>
/// 默认值来自 2026-12-05 的真机实测：正常状态 DWM 占用 17%–24%，
/// 劣化状态 115%–123%，故阈值取 90% 有充分余量。
/// </remarks>
public sealed class AppConfig
{
    /// <summary>触发阈值（%）。约等于 1 个逻辑处理器满负荷。</summary>
    public int ThresholdPercent { get; set; } = 90;

    /// <summary>采样间隔（秒）。</summary>
    public int SampleIntervalSeconds { get; set; } = 15;

    /// <summary>
    /// 每次采样占用的时间窗口（秒）。
    /// </summary>
    /// <remarks>
    /// 采样必须在一段连续时间内统计进程 CPU 时间才能得到可信的百分比，
    /// 但这个等待过程不应阻塞界面，因此检测在后台线程执行，
    /// 窗口长度与采样间隔解耦：窗口越短，界面上的数字越贴近当前真实占用。
    /// 默认 5 秒是个折中——既能反映瞬时占用，又不至于让曲线因窗口过短而抖动。
    /// </remarks>
    public int SampleWindowSeconds { get; set; } = 5;

    /// <summary>确认阶段需要连续超阈值的次数。</summary>
    public int ConfirmCount { get; set; } = 6;

    /// <summary>确认阶段每次采样的时间窗口（秒）。</summary>
    public int ConfirmSampleSeconds { get; set; } = 10;

    /// <summary>抓取 ETW 证据的时长（秒）。</summary>
    public int TraceSeconds { get; set; } = 30;

    /// <summary>两次自动恢复之间的冷却时间（小时）。</summary>
    public int CooldownHours { get; set; } = 6;

    /// <summary>是否在恢复前抓取 ETW 证据。</summary>
    public bool CaptureTrace { get; set; } = true;

    /// <summary>是否在确认劣化后自动执行恢复。</summary>
    public bool AutoRecover { get; set; }

    /// <summary>是否随系统启动自动运行。</summary>
    public bool RunAtStartup { get; set; }

    /// <summary>界面语言。</summary>
    public string Language { get; set; } = "zh-CN";

    /// <summary>保留的 ETW 证据文件数量上限。</summary>
    public int MaxTraceFiles { get; set; } = 5;

    /// <summary>
    /// 单个 ETW 证据文件的体积上限（MB）。超过则不再保留。
    /// </summary>
    /// <remarks>
    /// 实测一次 WPR CPU 采样约产生 124 MB，因此这个上限必须存在，
    /// 否则长期运行会占满磁盘。
    /// </remarks>
    public int MaxTraceFileSizeMb { get; set; } = 200;

    /// <summary>把配置重置为出厂默认值。</summary>
    public AppConfig Clone() => (AppConfig)MemberwiseClone();

    /// <summary>
    /// 校正配置中的非法值，使所有字段落在允许区间内。
    /// </summary>
    /// <remarks>
    /// 配置文件可能被手工编辑或损坏，读取后必须做一次夹取，
    /// 避免非法阈值导致状态机永不触发或误触发。
    /// </remarks>
    public AppConfig Sanitize()
    {
        ThresholdPercent = Math.Clamp(ThresholdPercent, 10, 1000);
        SampleIntervalSeconds = Math.Clamp(SampleIntervalSeconds, 1, 3600);
        SampleWindowSeconds = Math.Clamp(SampleWindowSeconds, 1, 600);
        ConfirmCount = Math.Clamp(ConfirmCount, 1, 100);
        ConfirmSampleSeconds = Math.Clamp(ConfirmSampleSeconds, 1, 600);
        TraceSeconds = Math.Clamp(TraceSeconds, 0, 600);
        CooldownHours = Math.Clamp(CooldownHours, 0, 24 * 30);
        MaxTraceFiles = Math.Clamp(MaxTraceFiles, 0, 100);
        MaxTraceFileSizeMb = Math.Clamp(MaxTraceFileSizeMb, 1, 4096);

        if (string.IsNullOrWhiteSpace(Language))
        {
            Language = "zh-CN";
        }

        return this;
    }
}
