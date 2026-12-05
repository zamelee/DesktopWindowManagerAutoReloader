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
/// 设置项转换逻辑的测试。
/// </summary>
/// <remarks>
/// 设置界面的控件取值要经过这里转成配置，
/// 因此越界值必须被夹取，不能写进配置文件。
/// </remarks>
public class SettingsModelTests
{
    /// <summary>按正常值构造配置。</summary>
    private static AppConfig Create(
        bool autoRecover = false,
        bool runAtStartup = false,
        bool captureTrace = true,
        int threshold = 90,
        int sampleInterval = 15,
        int sampleWindow = 5,
        int confirmCount = 6,
        int confirmSample = 10,
        int traceSeconds = 30,
        int cooldownHours = 6,
        int maxTraceFiles = 5,
        int maxTraceSizeMb = 200,
        string language = "zh-CN")
    {
        return SettingsModel.Create(
            new AppConfig(),
            autoRecover,
            runAtStartup,
            captureTrace,
            threshold,
            sampleInterval,
            sampleWindow,
            confirmCount,
            confirmSample,
            traceSeconds,
            cooldownHours,
            maxTraceFiles,
            maxTraceSizeMb,
            language);
    }

    [Fact]
    public void 正常值被原样保留()
    {
        var config = Create(
            autoRecover: true,
            runAtStartup: true,
            threshold: 75,
            sampleInterval: 20,
            confirmCount: 3,
            language: "en-US");

        Assert.True(config.AutoRecover);
        Assert.True(config.RunAtStartup);
        Assert.True(config.CaptureTrace);
        Assert.Equal(75, config.ThresholdPercent);
        Assert.Equal(20, config.SampleIntervalSeconds);
        Assert.Equal(3, config.ConfirmCount);
        Assert.Equal("en-US", config.Language);
    }

    [Theory]
    [InlineData(-100, SettingsModel.ThresholdMin)]
    [InlineData(0, SettingsModel.ThresholdMin)]
    [InlineData(99999, SettingsModel.ThresholdMax)]
    public void 阈值越界时被夹取(int input, int expected)
    {
        Assert.Equal(expected, Create(threshold: input).ThresholdPercent);
    }

    [Fact]
    public void 采样间隔越界时被夹取()
    {
        Assert.Equal(
            SettingsModel.SampleIntervalMin,
            Create(sampleInterval: 0).SampleIntervalSeconds);
        Assert.Equal(
            SettingsModel.SampleIntervalMax,
            Create(sampleInterval: 999999).SampleIntervalSeconds);
    }

    [Fact]
    public void 采样窗口越界时被夹取()
    {
        Assert.Equal(
            SettingsModel.SampleWindowMin,
            Create(sampleWindow: 0).SampleWindowSeconds);
        Assert.Equal(
            SettingsModel.SampleWindowMax,
            Create(sampleWindow: 999999).SampleWindowSeconds);
    }

    [Fact]
    public void 确认次数越界时被夹取()
    {
        Assert.Equal(
            SettingsModel.ConfirmCountMin,
            Create(confirmCount: 0).ConfirmCount);
        Assert.Equal(
            SettingsModel.ConfirmCountMax,
            Create(confirmCount: 1000).ConfirmCount);
    }

    [Fact]
    public void 冷却期允许为0表示不冷却()
    {
        Assert.Equal(0, Create(cooldownHours: 0).CooldownHours);
        Assert.Equal(
            SettingsModel.CooldownMax,
            Create(cooldownHours: 99999).CooldownHours);
    }

    [Fact]
    public void 证据份数允许为0表示不保留()
    {
        Assert.Equal(0, Create(maxTraceFiles: 0).MaxTraceFiles);
    }

    [Fact]
    public void 不支持的语言代码被忽略并沿用原值()
    {
        var current = new AppConfig { Language = "zh-TW" };

        var config = SettingsModel.Create(
            current,
            autoRecover: false,
            runAtStartup: false,
            captureTrace: true,
            threshold: 90,
            sampleInterval: 15,
            sampleWindow: 5,
            confirmCount: 6,
            confirmSample: 10,
            traceSeconds: 30,
            cooldownHours: 6,
            maxTraceFiles: 5,
            maxTraceSizeMb: 200,
            language: "fr-FR");

        Assert.Equal("zh-TW", config.Language);
    }

    [Fact]
    public void 三种受支持语言都被接受()
    {
        foreach (string lang in I18n.SupportedLanguages)
        {
            Assert.Equal(lang, Create(language: lang).Language);
        }
    }
}
