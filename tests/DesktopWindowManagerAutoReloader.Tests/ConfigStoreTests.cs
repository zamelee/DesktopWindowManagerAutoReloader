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
using DesktopWindowManagerAutoReloader.Core;

namespace DesktopWindowManagerAutoReloader.Tests;

/// <summary>
/// 配置存储的读写测试。
/// </summary>
public class ConfigStoreTests : IDisposable
{
    private readonly string _tempDirectory;
    private readonly string _configPath;

    /// <summary>为每个用例准备独立的临时目录。</summary>
    public ConfigStoreTests()
    {
        _tempDirectory = Path.Combine(
            Path.GetTempPath(),
            "dwmg-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
        _configPath = Path.Combine(_tempDirectory, "config.json");
    }

    /// <summary>清理临时目录。</summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
        catch
        {
            // 清理失败不影响测试结论。
        }
    }

    [Fact]
    public void 文件不存在时返回默认配置()
    {
        var store = new ConfigStore(_configPath);

        AppConfig config = store.Load();

        Assert.Equal(90, config.ThresholdPercent);
        Assert.Equal(15, config.SampleIntervalSeconds);
        Assert.Equal(5, config.SampleWindowSeconds);
        Assert.Equal("zh-CN", config.Language);
        Assert.False(store.LastLoadWasCorrupted);
    }

    [Fact]
    public void 保存后读取得到相同内容()
    {
        var store = new ConfigStore(_configPath);
        var original = new AppConfig
        {
            ThresholdPercent = 75,
            SampleIntervalSeconds = 20,
            ConfirmCount = 4,
            AutoRecover = true,
            RunAtStartup = true,
            Language = "en-US",
        };

        Assert.True(store.Save(original));

        AppConfig loaded = store.Load();

        Assert.Equal(75, loaded.ThresholdPercent);
        Assert.Equal(20, loaded.SampleIntervalSeconds);
        Assert.Equal(4, loaded.ConfirmCount);
        Assert.True(loaded.AutoRecover);
        Assert.True(loaded.RunAtStartup);
        Assert.Equal("en-US", loaded.Language);
    }

    [Fact]
    public void 写入采用原子方式不留临时文件()
    {
        var store = new ConfigStore(_configPath);

        store.Save(new AppConfig());

        Assert.True(File.Exists(_configPath));
        Assert.False(File.Exists(_configPath + ".tmp"));
    }

    [Fact]
    public void 配置文件损坏时回退到默认值并备份原文件()
    {
        File.WriteAllText(_configPath, "{ this is not valid json ");
        var store = new ConfigStore(_configPath);

        AppConfig config = store.Load();

        Assert.Equal(90, config.ThresholdPercent);
        Assert.True(store.LastLoadWasCorrupted);
        Assert.NotNull(store.LastCorruptedBackupPath);
        Assert.True(File.Exists(store.LastCorruptedBackupPath!));
    }

    [Fact]
    public void 非法数值被夹取到合法区间()
    {
        File.WriteAllText(_configPath, """
        {
          "thresholdPercent": 99999,
          "sampleIntervalSeconds": -5,
          "confirmCount": 0,
          "language": ""
        }
        """);
        var store = new ConfigStore(_configPath);

        AppConfig config = store.Load();

        Assert.InRange(config.ThresholdPercent, 10, 1000);
        Assert.InRange(config.SampleIntervalSeconds, 1, 3600);
        Assert.InRange(config.ConfirmCount, 1, 100);
        Assert.Equal("zh-CN", config.Language);
    }

    [Fact]
    public void 配置文件的字段名使用驼峰命名()
    {
        var store = new ConfigStore(_configPath);

        store.Save(new AppConfig { ThresholdPercent = 66 });

        string json = File.ReadAllText(_configPath);
        Assert.Contains("thresholdPercent", json);
    }
}
