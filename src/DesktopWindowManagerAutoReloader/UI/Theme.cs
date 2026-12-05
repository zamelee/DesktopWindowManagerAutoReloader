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
using System.Drawing.Drawing2D;

namespace DesktopWindowManagerAutoReloader.UI;

/// <summary>
/// 界面配色。
/// </summary>
// 备注：状态色同时用于托盘图标与主窗口徽章，保证两处视觉一致。
// 灰色表示正常、黄色表示观察中、红色表示已触发、橙色表示错误。
public static class Theme
{
    /// <summary>窗口背景色。</summary>
    public static readonly Color Background = Color.FromArgb(0xF5, 0xF6, 0xF8);

    /// <summary>卡片背景色。</summary>
    public static readonly Color Surface = Color.White;

    /// <summary>主要文字色。</summary>
    public static readonly Color TextPrimary = Color.FromArgb(0x1F, 0x23, 0x28);

    /// <summary>次要文字色。</summary>
    public static readonly Color TextSecondary = Color.FromArgb(0x6B, 0x72, 0x80);

    /// <summary>分隔线颜色。</summary>
    public static readonly Color Border = Color.FromArgb(0xE2, 0xE5, 0xEA);

    /// <summary>正常状态色。</summary>
    public static readonly Color Healthy = Color.FromArgb(0x6B, 0x72, 0x80);

    /// <summary>观察中状态色。</summary>
    public static readonly Color Observing = Color.FromArgb(0xD9, 0x8E, 0x04);

    /// <summary>已触发状态色。</summary>
    public static readonly Color Triggered = Color.FromArgb(0xDC, 0x26, 0x26);

    /// <summary>错误状态色。</summary>
    public static readonly Color Error = Color.FromArgb(0xEA, 0x58, 0x0C);

    /// <summary>曲线颜色。</summary>
    public static readonly Color ChartLine = Color.FromArgb(0x25, 0x63, 0xEB);

    /// <summary>图表网格颜色。</summary>
    public static readonly Color ChartGrid = Color.FromArgb(0xEC, 0xEF, 0xF3);

    /// <summary>
    /// 生成指定状态的托盘图标。
    /// </summary>
    /// <param name="state">状态颜色。</param>
    /// <returns>16x16 的位图图标。</returns>
    /// <remarks>
    /// 用一个实心圆加内圈缺口表示"守护中的窗口"，颜色区分状态。
    /// 比多色 PNG 图标更容易在托盘的小尺寸下辨认。
    /// </remarks>
    public static Bitmap CreateTrayIcon(Color state)
    {
        var bitmap = new Bitmap(16, 16);

        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(Color.Transparent);

        using var brush = new SolidBrush(state);

        // 外圈圆环，象征持续监控。
        using var pen = new Pen(brush, 2.2f);
        graphics.DrawEllipse(pen, 2.5f, 2.5f, 11f, 11f);

        // 中心实心点，表示被守护的目标。
        graphics.FillEllipse(brush, 6f, 6f, 4f, 4f);

        return bitmap;
    }

    /// <summary>
    /// 生成应用图标。
    /// </summary>
    /// <returns>32x32 的位图图标。</returns>
    public static Bitmap CreateAppIcon()
    {
        var bitmap = new Bitmap(32, 32);

        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(Color.Transparent);

        using var brush = new SolidBrush(Color.FromArgb(0x25, 0x63, 0xEB));

        // 盾牌轮廓。
        using var path = new GraphicsPath();
        path.AddPolygon(new[]
        {
            new PointF(16f, 3f),
            new PointF(27f, 8f),
            new PointF(27f, 17f),
            new PointF(16f, 29f),
            new PointF(5f, 17f),
            new PointF(5f, 8f),
        });

        graphics.FillPath(brush, path);

        // 盾牌内的窗口缺口，表示被守护的桌面窗口。
        using var inner = new SolidBrush(Color.White);
        graphics.FillRectangle(inner, 11f, 11f, 10f, 9f);

        return bitmap;
    }
}
