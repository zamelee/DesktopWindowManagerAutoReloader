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
using System.Text.Json;

namespace DesktopWindowManagerAutoReloader.Core;

/// <summary>
/// 配置的读写与持久化。
/// </summary>
// 备注：写入采用"先写临时文件再替换"的原子方式，
// 避免程序在写盘过程中崩溃留下半截 JSON，导致下次启动读不出配置。
public sealed class ConfigStore
{
    private readonly string _configPath;
    private readonly Action<string>? _log;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// 构造配置存储。
    /// </summary>
    /// <param name="configPath">配置文件路径。</param>
    /// <param name="log">日志输出回调，可为空。</param>
    public ConfigStore(string? configPath = null, Action<string>? log = null)
    {
        _configPath = configPath ?? ConfigPaths.ConfigFile;
        _log = log;
    }

    /// <summary>最近一次读取配置时是否发生了损坏回退。</summary>
    public bool LastLoadWasCorrupted { get; private set; }

    /// <summary>最近一次读取配置时损坏文件的备份路径。</summary>
    public string? LastCorruptedBackupPath { get; private set; }

    /// <summary>
    /// 读取配置。
    /// </summary>
    /// <returns>配置对象；文件不存在或损坏时返回带默认值的配置。</returns>
    public AppConfig Load()
    {
        LastLoadWasCorrupted = false;
        LastCorruptedBackupPath = null;

        try
        {
            if (!File.Exists(_configPath))
            {
                return new AppConfig();
            }

            string json = File.ReadAllText(_configPath);
            var config = JsonSerializer.Deserialize<AppConfig>(json, SerializerOptions);

            if (config is null)
            {
                return new AppConfig();
            }

            return config.Sanitize();
        }
        catch (Exception ex)
        {
            LastLoadWasCorrupted = true;
            _log?.Invoke($"配置文件读取失败：{ex.Message}");

            // 备份损坏文件，既保留现场也避免下次启动再次读到同一份坏文件。
            try
            {
                string backup = _configPath + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                File.Copy(_configPath, backup, overwrite: true);
                LastCorruptedBackupPath = backup;
                _log?.Invoke($"损坏的配置已备份到 {backup}。");
            }
            catch (Exception backupEx)
            {
                _log?.Invoke($"备份损坏配置失败：{backupEx.Message}");
            }

            return new AppConfig();
        }
    }

    /// <summary>
    /// 保存配置。
    /// </summary>
    /// <param name="config">要保存的配置。</param>
    /// <returns>是否保存成功。</returns>
    public bool Save(AppConfig config)
    {
        try
        {
            string? directory = Path.GetDirectoryName(_configPath);

            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // 先写临时文件，再整体替换，保证任何时刻磁盘上的正式文件都是完整的。
            string tempPath = _configPath + ".tmp";
            string json = JsonSerializer.Serialize(config, SerializerOptions);
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, _configPath, overwrite: true);

            return true;
        }
        catch (Exception ex)
        {
            _log?.Invoke($"配置保存失败：{ex.Message}");
            return false;
        }
    }
}
