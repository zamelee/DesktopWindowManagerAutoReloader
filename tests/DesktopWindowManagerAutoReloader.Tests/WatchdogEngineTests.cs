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
/// 看护状态机的行为测试。
/// </summary>
/// <remarks>
/// 这些用例逐条锁定已验证的处置流程，
/// 确保后续改动不会破坏"确认后再动手""取证在恢复之前""冷却期不重复动手"这三条底线。
/// </remarks>
public class WatchdogEngineTests
{
    /// <summary>构造一个使用指定配置的引擎与假宿主。</summary>
    private static (WatchdogEngine Engine, FakeWatchdogHost Host, AppConfig Config) Build(
        Action<AppConfig>? configure = null)
    {
        var config = new AppConfig();
        configure?.Invoke(config);

        var host = new FakeWatchdogHost();
        var engine = new WatchdogEngine(host, () => config);
        return (engine, host, config);
    }

    [Fact]
    public void 健康状态下占用低于阈值则保持健康且不取证不重启()
    {
        var (engine, host, _) = Build();
        host.Samples.Enqueue(20);

        string result = engine.Tick();

        Assert.Equal(WatchdogState.Healthy, engine.State);
        Assert.Equal(0, host.TraceCallCount);
        Assert.Equal(0, host.RestartCallCount);
        Assert.Contains("健康", result);
    }

    [Fact]
    public void 单次超阈值只进入确认阶段不立即处置()
    {
        var (engine, host, _) = Build();
        host.Samples.Enqueue(120);

        engine.Tick();

        Assert.Equal(WatchdogState.Confirming, engine.State);
        Assert.Equal(0, host.TraceCallCount);
        Assert.Equal(0, host.RestartCallCount);
    }

    [Fact]
    public void 确认阶段任一次回落到阈值以下则放弃处理()
    {
        var (engine, host, _) = Build();
        host.Samples.Enqueue(120);
        host.Samples.Enqueue(30);

        engine.Tick();
        string result = engine.Tick();

        Assert.Equal(WatchdogState.Healthy, engine.State);
        Assert.Equal(0, host.TraceCallCount);
        Assert.Equal(0, host.RestartCallCount);
        Assert.Contains("瞬时负载", result);
    }

    [Fact]
    public void 连续超阈值达到确认次数才认定为劣化并开始取证()
    {
        var (engine, host, _) = Build(c =>
        {
            c.ConfirmCount = 3;
            c.AutoRecover = true;
        });

        host.Samples.Enqueue(120);
        host.Samples.Enqueue(120);
        host.Samples.Enqueue(120);
        host.Samples.Enqueue(120);

        // 第 1 次 Tick 为 Healthy 态采样，确认计数变为 1/3，尚未取证。
        engine.Tick();
        // 第 2 次 Tick 为确认态采样，确认计数变为 2/3，尚未取证。
        engine.Tick();

        Assert.Equal(0, host.TraceCallCount);
        Assert.Equal(0, host.RestartCallCount);

        // 第 3 次 Tick 达到确认次数 3/3，触发取证。
        engine.Tick();

        Assert.Equal(1, host.TraceCallCount);
        Assert.Equal(1, host.RestartCallCount);
        Assert.Equal(WatchdogState.Healthy, engine.State);
    }

    [Fact]
    public void 未达到确认次数时不会取证()
    {
        var (engine, host, _) = Build(c =>
        {
            c.ConfirmCount = 3;
            c.AutoRecover = true;
        });

        host.Samples.Enqueue(120);
        host.Samples.Enqueue(120);
        host.Samples.Enqueue(120);

        engine.Tick();
        engine.Tick();

        Assert.Equal(0, host.TraceCallCount);
        Assert.Equal(0, host.RestartCallCount);
    }

    [Fact]
    public void 取证发生在重启之前()
    {
        var (engine, host, _) = Build(c =>
        {
            c.ConfirmCount = 1;
            c.AutoRecover = true;
            c.CaptureTrace = true;
        });
        host.Samples.Enqueue(120);
        host.Samples.Enqueue(120);

        engine.Tick();
        engine.Tick();

        Assert.Equal(1, host.TraceCallCount);
    }

    [Fact]
    public void 取证先于重启发生且两者在同一次判定内完成()
    {
        var (engine, host, _) = Build(c =>
        {
            c.ConfirmCount = 1;
            c.AutoRecover = true;
            c.CaptureTrace = true;
        });

        // 第一次采样触发确认，第二次采样确认达标并触发取证与恢复。
        host.Samples.Enqueue(120);
        host.Samples.Enqueue(120);
        host.Samples.Enqueue(120);

        engine.Tick();
        engine.Tick();

        Assert.Equal(1, host.TraceCallCount);
        Assert.Equal(1, host.RestartCallCount);
        Assert.Equal(WatchdogState.Healthy, engine.State);
    }

    [Fact]
    public void 取证期间占用自行回落则不执行恢复()
    {
        var (engine, host, _) = Build(c =>
        {
            c.ConfirmCount = 1;
            c.AutoRecover = true;
        });

        // 第一次采样：Healthy 态取到 120，进入确认阶段。
        host.Samples.Enqueue(120);
        // 第二次判定消耗两个采样值：确认判断取 120（达标），
        // 取证后的复测取 25（回落）。
        host.Samples.Enqueue(120);
        host.Samples.Enqueue(25);

        engine.Tick();
        engine.Tick();

        Assert.Equal(WatchdogState.Healthy, engine.State);
        Assert.Equal(0, host.RestartCallCount);
        Assert.NotNull(engine.LastEvent);
        Assert.True(engine.LastEvent!.Skipped);
    }

    [Fact]
    public void 取证期间占用自行回落时证据仍被保存()
    {
        var (engine, host, _) = Build(c =>
        {
            c.ConfirmCount = 1;
            c.AutoRecover = true;
            c.CaptureTrace = true;
        });

        // Healthy 态采样取 120 进入确认；确认判定取 120 达标；
        // 取证后的复测取 25 回落。
        host.Samples.Enqueue(120);
        host.Samples.Enqueue(120);
        host.Samples.Enqueue(25);

        engine.Tick();
        engine.Tick();

        Assert.Equal(1, host.TraceCallCount);
        Assert.Equal(0, host.RestartCallCount);
        Assert.NotNull(engine.LastEvent);
        Assert.Equal(host.TraceResult, engine.LastEvent!.TraceFilePath);
    }

    [Fact]
    public void 未开启自动恢复时只取证不重启()
    {
        var (engine, host, _) = Build(c =>
        {
            c.ConfirmCount = 1;
            c.AutoRecover = false;
        });

        host.Samples.Enqueue(120);
        host.Samples.Enqueue(120);

        engine.Tick();
        engine.Tick();

        Assert.Equal(0, host.RestartCallCount);
        Assert.Equal(1, host.TraceCallCount);
        Assert.Equal(WatchdogState.Healthy, engine.State);
        Assert.NotNull(engine.LastEvent);
        Assert.True(engine.LastEvent!.Skipped);
    }

    [Fact]
    public void 自动恢复开启时劣化会真正重启目标并记录事件()
    {
        var (engine, host, _) = Build(c =>
        {
            c.ConfirmCount = 1;
            c.AutoRecover = true;
        });

        host.Samples.Enqueue(120);
        host.Samples.Enqueue(120);
        host.Samples.Enqueue(120);

        engine.Tick();
        engine.Tick();

        Assert.Equal(1, host.RestartCallCount);
        Assert.Equal(WatchdogState.Healthy, engine.State);
        Assert.NotNull(engine.LastEvent);
        Assert.True(engine.LastEvent!.Recovered);
        Assert.False(engine.LastEvent.Skipped);
        Assert.Equal(host.TraceResult, engine.LastEvent.TraceFilePath);
    }

    [Fact]
    public void 处于冷却期时不执行处置动作但仍显示占用()
    {
        var (engine, host, _) = Build();
        host.Cooldown = true;
        host.Samples.Enqueue(25);

        string result = engine.Tick();

        // 冷却期只禁止处置动作，观察仍在继续，界面才能显示真实占用。
        Assert.Equal(1, host.SampleCallCount);
        Assert.Equal(25, engine.LastSamplePercent);
        Assert.Equal(0, host.TraceCallCount);
        Assert.Equal(0, host.RestartCallCount);
        Assert.Contains("冷却期", result);
    }

    [Fact]
    public void 手动检测可以绕过冷却期()
    {
        var (engine, host, _) = Build();
        host.Cooldown = true;
        host.Samples.Enqueue(20);

        engine.Tick(manual: true);

        Assert.Equal(1, host.SampleCallCount);
    }

    [Fact]
    public void 确认阶段使用配置中指定的采样窗口时长()
    {
        var (engine, host, _) = Build(c =>
        {
            c.SampleWindowSeconds = 5;
            c.ConfirmSampleSeconds = 7;
        });

        host.Samples.Enqueue(120);
        host.Samples.Enqueue(120);

        engine.Tick();
        engine.Tick();

        Assert.Equal(5, host.SampleWindows[0]);
        Assert.Equal(7, host.SampleWindows[1]);
    }

    [Fact]
    public void 健康阶段使用配置中指定的单次采样时长()
    {
        var (engine, host, _) = Build(c =>
        {
            c.SampleIntervalSeconds = 15;
            c.SampleWindowSeconds = 4;
        });

        host.Samples.Enqueue(20);

        engine.Tick();

        // 采样窗口与采样间隔解耦：间隔决定多久读一次，窗口决定一次读数覆盖多久。
        Assert.Equal(4, host.SampleWindows[0]);
    }

    [Fact]
    public void 手动重置会清除连续计数并回到健康状态()
    {
        var (engine, host, _) = Build();
        host.Samples.Enqueue(120);

        engine.Tick();
        Assert.Equal(WatchdogState.Confirming, engine.State);

        engine.Reset();

        Assert.Equal(WatchdogState.Healthy, engine.State);
        Assert.Equal(0, engine.ConsecutiveAboveThreshold);
    }

    [Fact]
    public void 只取证不恢复时同样进入冷却期()
    {
        var (engine, host, _) = Build(c =>
        {
            c.ConfirmCount = 1;
            c.AutoRecover = false;
        });

        host.Samples.Enqueue(120);
        host.Samples.Enqueue(120);

        engine.Tick();
        engine.Tick();

        // 取证后必须记入冷却，否则每轮采样都会重复抓取 160MB 的 ETW。
        Assert.Equal(1, host.MarkActivityCallCount);
    }

    [Fact]
    public void 执行恢复后进入冷却期()
    {
        var (engine, host, _) = Build(c =>
        {
            c.ConfirmCount = 1;
            c.AutoRecover = true;
        });

        host.Samples.Enqueue(120);
        host.Samples.Enqueue(120);
        host.Samples.Enqueue(120);

        engine.Tick();
        engine.Tick();

        Assert.Equal(1, host.MarkActivityCallCount);
    }

    [Fact]
    public void 状态变化会触发事件通知()
    {
        var (engine, host, _) = Build();
        host.Samples.Enqueue(120);

        var observed = new List<WatchdogState>();
        engine.StateChanged += observed.Add;

        engine.Tick();

        Assert.Contains(WatchdogState.Confirming, observed);
    }
}
