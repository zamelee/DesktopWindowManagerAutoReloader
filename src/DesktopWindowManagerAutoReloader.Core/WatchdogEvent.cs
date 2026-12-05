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
/// 一次看护事件的记录。
/// </summary>
/// <remarks>
/// 记录在"确认劣化"以及后续处置完成时写入，供界面事件列表与日志使用。
/// </remarks>
public sealed class WatchdogEvent
{
    /// <summary>事件发生时间。</summary>
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.Now;

    /// <summary>触发时的占用百分比。</summary>
    public double CpuPercent { get; init; }

    /// <summary>触发时使用的阈值。</summary>
    public double ThresholdPercent { get; init; }

    /// <summary>抓取到的 ETW 证据文件路径，没有则为空。</summary>
    public string? TraceFilePath { get; init; }

    /// <summary>是否已执行恢复并成功。</summary>
    public bool Recovered { get; init; }

    /// <summary>是否因未开启自动恢复或处于冷却期而跳过恢复。</summary>
    public bool Skipped { get; init; }

    /// <summary>事件说明。</summary>
    public string Detail { get; init; } = string.Empty;
}
