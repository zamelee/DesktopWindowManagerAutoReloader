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
/// 检测调度器的行为测试。
/// </summary>
/// <remarks>
/// 采样要连续等待数秒，检测必然在后台线程执行，
/// 因此必须保证同一时刻只有一次检测在跑，且用户手动点击不会被悄悄丢掉。
/// </remarks>
public class CheckSchedulerTests
{
    [Fact]
    public void 同一时刻只允许一次检测取得执行权()
    {
        var scheduler = new CheckScheduler();

        Assert.True(scheduler.TryAcquire(manual: false));
        Assert.False(scheduler.TryAcquire(manual: false));
        Assert.True(scheduler.IsRunning);
    }

    [Fact]
    public void 检测结束后可以再次取得执行权()
    {
        var scheduler = new CheckScheduler();

        Assert.True(scheduler.TryAcquire(manual: false));
        Assert.False(scheduler.Release());

        Assert.False(scheduler.IsRunning);
        Assert.True(scheduler.TryAcquire(manual: false));
    }

    [Fact]
    public void 检测期间的手动请求被保留并在结束后补做()
    {
        var scheduler = new CheckScheduler();

        Assert.True(scheduler.TryAcquire(manual: false));

        // 用户在检测进行中点了"立即检测"。
        Assert.False(scheduler.TryAcquire(manual: true));

        // 当前检测结束时提示还有手动请求，执行权仍在手上。
        Assert.True(scheduler.Release());
        Assert.True(scheduler.IsRunning);

        // 补做的手动检测结束后才真正交还执行权。
        Assert.False(scheduler.Release());
        Assert.False(scheduler.IsRunning);
    }

    [Fact]
    public void 检测期间的定时请求被丢弃不影响后续检测()
    {
        var scheduler = new CheckScheduler();

        Assert.True(scheduler.TryAcquire(manual: false));
        Assert.False(scheduler.TryAcquire(manual: false));

        // 定时请求不排队，结束时不触发补做。
        Assert.False(scheduler.Release());
        Assert.False(scheduler.IsRunning);
    }
}
