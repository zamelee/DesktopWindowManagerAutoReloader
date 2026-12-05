using DesktopWindowManagerAutoReloader.Core;

namespace DesktopWindowManagerAutoReloader.Tests;

/// <summary>
/// 用于驱动状态机的假外部能力。
/// </summary>
/// <remarks>
/// 让测试可以精确控制每次采样返回的数值、取证结果与重启结果，
/// 从而覆盖状态机的每一条迁移路径，而不必真的操作 DWM 或抓 ETW。
/// </remarks>
internal sealed class FakeWatchdogHost : IWatchdogHost
{
    /// <summary>依次返回的采样值，取完最后一个则重复使用最后一个。</summary>
    /// <remarks>
    /// 注意一次判定可能消耗多次采样：确认阶段每 Tick 采样一次，
    /// 确认达标后的取证阶段还会再采样一次做复测。
    /// </remarks>
    public Queue<double> Samples { get; } = new();

    /// <summary>最后一次采样返回的值。</summary>
    public double LastSample { get; private set; } = 0;

    /// <summary>取证返回的路径。</summary>
    public string? TraceResult { get; set; } = @"C:\fake\trace.etl";

    /// <summary>重启是否成功。</summary>
    public bool RestartResult { get; set; } = true;

    /// <summary>是否处于冷却期。</summary>
    public bool Cooldown { get; set; }

    /// <summary>记录活动的调用次数。</summary>
    public int MarkActivityCallCount { get; private set; }

    /// <summary>取证的调用次数。</summary>
    public int TraceCallCount { get; private set; }

    /// <summary>重启的调用次数。</summary>
    public int RestartCallCount { get; private set; }

    /// <summary>采样的调用次数。</summary>
    public int SampleCallCount { get; private set; }

    /// <summary>各次采样的时间窗口长度，用于验证采样时长是否符合配置。</summary>
    public List<int> SampleWindows { get; } = new();

    /// <inheritdoc />
    public double SampleCpuPercent(int seconds)
    {
        SampleCallCount++;
        SampleWindows.Add(seconds);

        double value = Samples.Count > 0 ? Samples.Dequeue() : LastSample;
        LastSample = value;
        return value;
    }

    /// <inheritdoc />
    public string? CollectTrace(int seconds)
    {
        TraceCallCount++;
        return TraceResult;
    }

    /// <inheritdoc />
    public bool RestartTarget()
    {
        RestartCallCount++;
        return RestartResult;
    }

    /// <inheritdoc />
    public bool IsInCooldown() => Cooldown;

    /// <inheritdoc />
    public void MarkActivity()
    {
        MarkActivityCallCount++;
    }
}
