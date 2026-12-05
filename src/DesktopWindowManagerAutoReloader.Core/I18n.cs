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
/// 本地化资源加载与查找。
/// </summary>
// 备注：资源键在代码中统一使用英文语义名，显示文本来自 JSON 文件。
// 某语言缺少某个键时回退到 en-US，再缺失则返回键名本身，
// 保证任何情况下界面都能显示内容而不是崩溃。
public sealed class I18n
{
    /// <summary>可用语言。</summary>
    public static readonly IReadOnlyList<string> SupportedLanguages = new[]
    {
        "zh-CN",
        "en-US",
        "zh-TW",
    };

    /// <summary>回退语言。</summary>
    public const string FallbackLanguage = "en-US";

    private readonly Dictionary<string, Dictionary<string, string>> _resources;

    private I18n(Dictionary<string, Dictionary<string, string>> resources, string current)
    {
        _resources = resources;
        Current = current;
    }

    /// <summary>当前语言。</summary>
    public string Current { get; private set; }

    /// <summary>
    /// 从指定目录加载语言资源。
    /// </summary>
    /// <param name="localeDirectory">语言资源目录。</param>
    /// <param name="language">初始语言。</param>
    /// <returns>本地化实例；目录不存在时返回空实例。</returns>
    public static I18n Load(string? localeDirectory = null, string? language = null)
    {
        string directory = localeDirectory ?? ConfigPaths.LocaleDirectory;
        var resources = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        foreach (string lang in SupportedLanguages)
        {
            resources[lang] = LoadLanguageFile(directory, lang);
        }

        string current = language ?? "zh-CN";

        if (!resources.ContainsKey(current))
        {
            current = FallbackLanguage;
        }

        return new I18n(resources, current);
    }

    /// <summary>
    /// 读取单个语言文件。
    /// </summary>
    private static Dictionary<string, string> LoadLanguageFile(string directory, string language)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            string path = Path.Combine(directory, language + ".json");

            if (!File.Exists(path))
            {
                return result;
            }

            string json = File.ReadAllText(path);
            var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(json);

            if (parsed is not null)
            {
                foreach (var pair in parsed)
                {
                    result[pair.Key] = pair.Value;
                }
            }
        }
        catch
        {
            // 语言文件损坏时返回空字典，查找时回退到其他语言。
        }

        return result;
    }

    /// <summary>
    /// 切换语言。
    /// </summary>
    /// <param name="language">语言代码。</param>
    public void SetLanguage(string language)
    {
        if (_resources.ContainsKey(language))
        {
            Current = language;
        }
    }

    /// <summary>
    /// 查找一条文本。
    /// </summary>
    /// <param name="key">资源键。</param>
    /// <param name="args">格式化参数。</param>
    /// <returns>对应的显示文本。</returns>
    public string Get(string key, params object?[] args)
    {
        string? text = Lookup(Current, key) ?? Lookup(FallbackLanguage, key);

        if (text is null)
        {
            // 键完全缺失时返回键名本身，便于在日志中定位缺失的资源。
            return key;
        }

        if (args.Length == 0)
        {
            return text;
        }

        try
        {
            return string.Format(System.Globalization.CultureInfo.CurrentCulture, text, args);
        }
        catch (FormatException)
        {
            return text;
        }
    }

    /// <summary>
    /// 在指定语言中查找资源键。
    /// </summary>
    private string? Lookup(string language, string key)
    {
        if (_resources.TryGetValue(language, out var table)
            && table.TryGetValue(key, out string? value))
        {
            return value;
        }

        return null;
    }
}
