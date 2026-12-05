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
/// 看护状态机的状态。
/// </summary>
/// <remarks>
/// 状态迁移严格对应已验证的处置流程：
/// 正常监控 →（单次采样超阈值）→ 待确认 →（连续超阈值）→ 取证中
/// →（仍然劣化）→ 恢复执行 → 回到正常监控。
/// 任一环节发现占用已回落，都直接回到正常监控，不做任何干预。
/// </remarks>
public enum WatchdogState
{
    /// <summary>正常监控中。</summary>
    Healthy,

    /// <summary>有采样达到阈值，正在连续确认是否真的劣化。</summary>
    Confirming,

    /// <summary>已确认劣化，正在抓取 ETW 现场证据。</summary>
    CollectingTrace,

    /// <summary>正在执行恢复动作（重启 DWM）。</summary>
    Recovering,
}

/// <summary>
/// 状态机的状态迁移结果。
/// </summary>
public sealed class WatchdogTransition
{
    /// <summary>迁移后的状态。</summary>
    public WatchdogState State { get; init; }

    /// <summary>是否需要执行恢复动作。</summary>
    public bool ShouldRecover { get; init; }

    /// <summary>迁移原因，用于日志与事件记录。</summary>
    public string Reason { get; init; } = string.Empty;
}
