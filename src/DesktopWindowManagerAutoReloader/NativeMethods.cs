using System.Runtime.InteropServices;

namespace DesktopWindowManagerAutoReloader;

/// <summary>
/// 需要的原生窗口 API。
/// </summary>
// 备注：仅用于激活已运行实例的窗口，范围极小。
internal static class NativeMethods
{
    /// <summary>恢复窗口并前置。</summary>
    [DllImport("user32.dll")]
    internal static extern bool SetForegroundWindow(IntPtr hWnd);

    /// <summary>显示窗口，9 表示 SW_RESTORE。</summary>
    [DllImport("user32.dll")]
    internal static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
}
