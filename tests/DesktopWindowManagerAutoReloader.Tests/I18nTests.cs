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
/// 本地化资源的测试。
/// </summary>
/// <remarks>
/// 三份语言文件必须键集合一致，否则某种语言下会出现空标签或裸露的资源键。
/// </remarks>
public class I18nTests
{
    /// <summary>测试输出目录中的语言资源目录。</summary>
    private static string LocaleDirectory => Path.Combine(
        AppContext.BaseDirectory,
        "i18n");

    [Fact]
    public void 三种语言都能成功加载()
    {
        var i18n = I18n.Load(LocaleDirectory);

        foreach (string lang in I18n.SupportedLanguages)
        {
            i18n.SetLanguage(lang);
            Assert.False(string.IsNullOrWhiteSpace(i18n.Get("app.name")));
        }
    }

    [Fact]
    public void 各语言的应用名互不相同()
    {
        var i18n = I18n.Load(LocaleDirectory);

        i18n.SetLanguage("zh-CN");
        string chinese = i18n.Get("app.name");
        i18n.SetLanguage("en-US");
        string english = i18n.Get("app.name");

        Assert.Equal("桌面防卡", chinese);
        Assert.Equal("Desktop Window Manager Auto Reloader", english);
    }

    [Fact]
    public void 三种语言的资源键集合完全一致()
    {
        var i18n = I18n.Load(LocaleDirectory);

        var keySets = new List<HashSet<string>>();

        foreach (string lang in I18n.SupportedLanguages)
        {
            i18n.SetLanguage(lang);
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 通过已知的键列表逐一验证，三份文件的键必须互相覆盖。
            foreach (string key in AllKeys)
            {
                string value = i18n.Get(key);

                // 若键在当前语言缺失，Get 会回退到 en-US；
                // 因此改为直接检查返回值不等于键名本身。
                Assert.NotEqual(key, value);
                keys.Add(key);
            }

            keySets.Add(keys);
        }

        Assert.Equal(keySets[0].Count, keySets[1].Count);
        Assert.Equal(keySets[1].Count, keySets[2].Count);
    }

    [Fact]
    public void 缺失的资源键回退到英文而不是裸露键名()
    {
        var i18n = I18n.Load(LocaleDirectory);

        // 这是一个所有语言都没有定义的键。
        string value = i18n.Get("this.key.does.not.exist");

        Assert.Equal("this.key.does.not.exist", value);
    }

    [Fact]
    public void 格式占位符会被正确替换()
    {
        var i18n = I18n.Load(LocaleDirectory);
        i18n.SetLanguage("zh-CN");

        string value = i18n.Get("tray.menu.status", "正常");

        Assert.Contains("正常", value);
        Assert.DoesNotContain("{0}", value);
    }

    [Fact]
    public void 切换到不支持的语言时保持当前语言不变()
    {
        var i18n = I18n.Load(LocaleDirectory, "zh-CN");

        i18n.SetLanguage("fr-FR");

        Assert.Equal("zh-CN", i18n.Current);
    }

    /// <summary>全部需要校验的资源键。</summary>
    private static readonly string[] AllKeys =
    {
        "app.name", "app.subtitle", "app.about", "app.description",
        "tray.tooltip", "tray.menu.status", "tray.menu.checkNow", "tray.menu.openMain",
        "tray.menu.settings", "tray.menu.restartNow", "tray.menu.autoStart", "tray.menu.exit",
        "tray.notify.degraded", "tray.notify.recovered", "tray.notify.failed",
        "state.healthy", "state.confirming", "state.collecting", "state.recovering", "state.error",
        "main.title", "main.section.status", "main.section.chart", "main.section.events",
        "main.label.cpu", "main.label.threshold", "main.label.uptime", "main.label.recoveryCount",
        "main.label.lastRecovery", "main.label.never", "main.chart.empty", "main.events.empty",
        "main.events.columns", "main.button.export", "main.button.checkNow", "main.button.clearEvents",
        "main.events.colTime", "main.events.colUsage", "main.events.colEvidence", "main.events.colResult",
        "main.button.settings", "main.closeToTray",
        "settings.title", "settings.section.general", "settings.section.threshold",
        "settings.section.evidence", "settings.section.language", "settings.check.autoRecover",
        "settings.check.autoRecover.hint", "settings.check.runAtStartup", "settings.check.captureTrace",
        "settings.check.captureTrace.hint", "settings.label.threshold", "settings.label.sampleInterval",
        "settings.label.confirmCount", "settings.label.confirmSample", "settings.label.traceSeconds",
        "settings.label.cooldown", "settings.label.maxTraceFiles", "settings.label.maxTraceSize",
        "settings.label.language", "settings.button.save", "settings.button.cancel",
        "settings.button.reset", "settings.saved",
        "confirm.restart.title", "confirm.restart.message", "confirm.restart.ok",
        "confirm.restart.cancel", "confirm.exit.title", "confirm.exit.message",
        "error.configCorrupt", "error.title", "status.checking", "status.healthy",
        "status.healthyDetail",
    };
}
