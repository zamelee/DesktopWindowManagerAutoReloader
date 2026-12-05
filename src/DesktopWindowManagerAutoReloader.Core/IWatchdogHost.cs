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
/// 状态机依赖的外部能力。
/// </summary>
/// <remarks>
/// 把采样、取证与重启抽成接口，使 WatchdogEngine 成为一个纯逻辑对象，
/// 可以在单元测试中用假实现完整驱动状态机的每一条迁移路径。
/// </remarks>
public interface IWatchdogHost
{
    /// <summary>
    /// 测量目标当前的 CPU 占用。
    /// </summary>
    /// <param name="seconds">采样窗口长度（秒）。</param>
    /// <returns>占用百分比，约等于逻辑处理器当量。</returns>
    double SampleCpuPercent(int seconds);

    /// <summary>
    /// 抓取 ETW 现场证据。
    /// </summary>
    /// <param name="seconds">抓取时长（秒）。</param>
    /// <returns>证据文件路径；未生成则返回 null。</returns>
    string? CollectTrace(int seconds);

    /// <summary>
    /// 重启目标进程以恢复其状态。
    /// </summary>
    /// <returns>重启是否成功。</returns>
    bool RestartTarget();

    /// <summary>
    /// 判断当前是否处于冷却期。
    /// </summary>
    /// <returns>处于冷却期则返回 true。</returns>
    bool IsInCooldown();

    /// <summary>
    /// 记录一次需要进入冷却期的活动。
    /// </summary>
    /// <remarks>
    /// 恢复动作与取证动作都要调用它。
    /// 只恢复不记录会导致恢复后立刻再次触发；
    /// 只取证不记录会导致每轮采样都重复抓取 ETW，把磁盘占满。
    /// </remarks>
    void MarkActivity();
}
