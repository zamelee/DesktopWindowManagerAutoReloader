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
/// 应用数据目录。
/// </summary>
// 备注：配置放在漫游目录（%APPDATA%），日志与证据放在本地目录（%LOCALAPPDATA%），
// 后者不会随用户配置漫游到其他机器。
public static class ConfigPaths
{
    /// <summary>应用数据根目录名。</summary>
    public const string AppFolderName = "DesktopWindowManagerAutoReloader";

    /// <summary>配置文件完整路径。</summary>
    public static string ConfigFile { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        AppFolderName,
        "config.json");

    /// <summary>日志目录。</summary>
    public static string LogDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        AppFolderName,
        "logs");

    /// <summary>ETW 证据目录。</summary>
    public static string TraceDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        AppFolderName,
        "traces");

    /// <summary>语言资源目录，位于可执行文件同级。</summary>
    public static string LocaleDirectory { get; } = Path.Combine(
        AppContext.BaseDirectory,
        "i18n");
}
