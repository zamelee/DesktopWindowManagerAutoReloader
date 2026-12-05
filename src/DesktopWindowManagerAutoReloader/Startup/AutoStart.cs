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
using Microsoft.Win32;

namespace DesktopWindowManagerAutoReloader.Startup;

/// <summary>
/// 开机自启的注册与查询。
/// </summary>
// 备注：使用 HKCU 而非 HKLM，用户态即可读写，不需要管理员权限，
// 不会触发 UAC 提示，也不在系统级启动项列表里造成干扰。
public static class AutoStart
{
    /// <summary>注册表项路径。</summary>
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>值名。</summary>
    public const string ValueName = "DesktopWindowManagerAutoReloader";

    /// <summary>
    /// 判断当前是否已注册开机自启。
    /// </summary>
    /// <returns>已注册返回 true。</returns>
    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
            return key?.GetValue(ValueName) is not null;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 读取已注册的可执行文件路径。
    /// </summary>
    /// <returns>路径；未注册时返回 null。</returns>
    public static string? GetExecutablePath()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
            return key?.GetValue(ValueName) as string;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 注册或取消开机自启。
    /// </summary>
    /// <param name="enabled">是否开启。</param>
    /// <returns>操作是否成功。</returns>
    public static bool Set(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);

            if (key is null)
            {
                return false;
            }

            if (enabled)
            {
                // 路径加引号，避免包含空格时注册表按错误路径解析。
                string exePath = $"\"{Environment.ProcessPath ?? string.Empty}\"";
                key.SetValue(ValueName, exePath, RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 启动时同步注册表状态。
    /// </summary>
    // 备注：程序每次启动都核对一次。用户如果在注册表里手动删掉了这一项，
    // 这里不会把它加回来——是否开启完全以配置文件的开关为准；
    // 但如果程序路径发生了变化（移动了位置），则更新注册表中的路径，
    // 避免开机后启动的还是旧路径。
    /// <param name="desired">配置中记录的期望状态。</param>
    /// <returns>实际注册状态。</returns>
    public static bool Sync(bool desired)
    {
        bool registered = IsEnabled();
        string? currentPath = GetExecutablePath();
        string actualPath = $"\"{Environment.ProcessPath ?? string.Empty}\"";

        if (!desired)
        {
            // 配置说不开启，但注册表里还留着，属于不一致，清掉。
            if (registered)
            {
                Set(false);
            }

            return false;
        }

        // 配置说开启但注册表里没有，或者路径已经变了，都重新写入。
        if (!registered || !string.Equals(currentPath, actualPath, StringComparison.OrdinalIgnoreCase))
        {
            Set(true);
            return true;
        }

        return true;
    }
}
