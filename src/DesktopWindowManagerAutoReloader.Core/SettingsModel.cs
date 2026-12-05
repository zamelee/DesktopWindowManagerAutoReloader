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
/// 设置项的取值域与转换。
/// </summary>
/// <remarks>
/// 把设置界面上的"控件取值 ↔ 配置对象"转换逻辑放在核心库里，
/// 使它可以被单元测试覆盖，而不必在测试中启动 WinForms 窗口。
/// </remarks>
public static class SettingsModel
{
    /// <summary>触发阈值的取值范围。</summary>
    public const int ThresholdMin = 10;

    /// <summary>触发阈值的上限。</summary>
    public const int ThresholdMax = 1000;

    /// <summary>采样间隔的取值范围（秒）。</summary>
    public const int SampleIntervalMin = 1;

    /// <summary>采样间隔的上限（秒）。</summary>
    public const int SampleIntervalMax = 3600;

    /// <summary>采样窗口时长的取值范围（秒）。</summary>
    public const int SampleWindowMin = 1;

    /// <summary>采样窗口时长的上限（秒）。</summary>
    public const int SampleWindowMax = 600;

    /// <summary>确认次数的取值范围。</summary>
    public const int ConfirmCountMin = 1;

    /// <summary>确认次数的上限。</summary>
    public const int ConfirmCountMax = 100;

    /// <summary>确认采样时长的取值范围（秒）。</summary>
    public const int ConfirmSampleMin = 1;

    /// <summary>确认采样时长的上限（秒）。</summary>
    public const int ConfirmSampleMax = 600;

    /// <summary>取证时长的取值范围（秒）。</summary>
    public const int TraceSecondsMin = 0;

    /// <summary>取证时长的上限（秒）。</summary>
    public const int TraceSecondsMax = 600;

    /// <summary>冷却期的取值范围（小时）。</summary>
    public const int CooldownMin = 0;

    /// <summary>冷却期的上限（小时）。</summary>
    public const int CooldownMax = 720;

    /// <summary>证据份数的取值范围。</summary>
    public const int MaxTraceFilesMin = 0;

    /// <summary>证据份数的上限。</summary>
    public const int MaxTraceFilesMax = 100;

    /// <summary>单份证据体积上限的取值范围（MB）。</summary>
    public const int MaxTraceSizeMin = 1;

    /// <summary>单份证据体积上限的上限（MB）。</summary>
    public const int MaxTraceSizeMax = 4096;

    /// <summary>
    /// 按界面控件的取值构造配置。
    /// </summary>
    /// <remarks>
    /// 所有数值都会被夹取到合法区间，因此界面上的输入即使越界也不会产生非法配置。
    /// </remarks>
    /// <param name="current">当前配置，用作未涉及的字段的来源。</param>
    /// <param name="autoRecover">是否自动恢复。</param>
    /// <param name="runAtStartup">是否开机自启。</param>
    /// <param name="captureTrace">是否抓取证据。</param>
    /// <param name="threshold">触发阈值。</param>
    /// <param name="sampleInterval">采样间隔。</param>
    /// <param name="sampleWindow">单次采样的时间窗口。</param>
    /// <param name="confirmCount">确认次数。</param>
    /// <param name="confirmSample">确认采样时长。</param>
    /// <param name="traceSeconds">取证时长。</param>
    /// <param name="cooldownHours">冷却期。</param>
    /// <param name="maxTraceFiles">保留证据份数。</param>
    /// <param name="maxTraceSizeMb">单份证据体积上限。</param>
    /// <param name="language">界面语言。</param>
    /// <returns>新的配置对象。</returns>
    public static AppConfig Create(
        AppConfig current,
        bool autoRecover,
        bool runAtStartup,
        bool captureTrace,
        int threshold,
        int sampleInterval,
        int sampleWindow,
        int confirmCount,
        int confirmSample,
        int traceSeconds,
        int cooldownHours,
        int maxTraceFiles,
        int maxTraceSizeMb,
        string language)
    {
        return new AppConfig
        {
            AutoRecover = autoRecover,
            RunAtStartup = runAtStartup,
            CaptureTrace = captureTrace,
            ThresholdPercent = Math.Clamp(threshold, ThresholdMin, ThresholdMax),
            SampleIntervalSeconds = Math.Clamp(sampleInterval, SampleIntervalMin, SampleIntervalMax),
            SampleWindowSeconds = Math.Clamp(sampleWindow, SampleWindowMin, SampleWindowMax),
            ConfirmCount = Math.Clamp(confirmCount, ConfirmCountMin, ConfirmCountMax),
            ConfirmSampleSeconds = Math.Clamp(confirmSample, ConfirmSampleMin, ConfirmSampleMax),
            TraceSeconds = Math.Clamp(traceSeconds, TraceSecondsMin, TraceSecondsMax),
            CooldownHours = Math.Clamp(cooldownHours, CooldownMin, CooldownMax),
            MaxTraceFiles = Math.Clamp(maxTraceFiles, MaxTraceFilesMin, MaxTraceFilesMax),
            MaxTraceFileSizeMb = Math.Clamp(maxTraceSizeMb, MaxTraceSizeMin, MaxTraceSizeMax),
            Language = I18n.SupportedLanguages.Contains(language) ? language : current.Language,
        };
    }
}
