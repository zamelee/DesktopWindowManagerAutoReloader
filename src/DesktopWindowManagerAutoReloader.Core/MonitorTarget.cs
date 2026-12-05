namespace DesktopWindowManagerAutoReloader.Core;

/// <summary>
/// 监控目标的描述。
/// </summary>
/// <remarks>
/// v1 只支持 DWM，但刻意把"被监控的东西"抽象成这个类型，
/// 以便日后扩展到任意进程时不需要重构监控引擎与配置模型。
/// </remarks>
public sealed class MonitorTarget
{
    /// <summary>目标类型。</summary>
    public enum TargetKind
    {
        /// <summary>Windows 桌面窗口管理器（dwm.exe）。</summary>
        DesktopWindowManager,
    }

    /// <summary>目标种类。</summary>
    public TargetKind Kind { get; init; } = TargetKind.DesktopWindowManager;

    /// <summary>进程名，不含扩展名。</summary>
    public string ProcessName { get; init; } = "dwm";

    /// <summary>面向用户的显示名称，出现在界面与日志中。</summary>
    public string DisplayName { get; init; } = "Desktop Window Manager";

    /// <summary>
    /// 判断给定的进程是否为该监控目标。
    /// </summary>
    /// <param name="processName">进程名，不含扩展名。</param>
    /// <returns>匹配则返回 true。</returns>
    public bool Matches(string processName) =>
        string.Equals(processName, ProcessName, StringComparison.OrdinalIgnoreCase);

    /// <summary>默认的 DWM 监控目标。</summary>
    public static MonitorTarget Dwm { get; } = new();
}
