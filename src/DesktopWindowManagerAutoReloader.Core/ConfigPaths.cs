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
