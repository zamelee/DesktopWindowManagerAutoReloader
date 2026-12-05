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
/// 占用趋势曲线控件。
/// </summary>
// 备注：自绘而非使用图表控件，是为了省资源。
// 一个常驻工具里嵌入重量级图表控件会明显抬高内存占用，
// 而这里只需要一条折线、一条阈值线和一个网格。
public sealed class CpuChart : Control
{
    private readonly List<(DateTimeOffset Time, double Value)> _points = new();
    private double _threshold = 90;
    private string _emptyText = "正在采集数据…";

    /// <summary>
    /// 构造曲线控件。
    /// </summary>
    public CpuChart()
    {
        SetStyle(ChartStyles, true);
        BackColor = Theme.Surface;
    }

    /// <summary>
    /// 控件的绘制样式组合。
    /// </summary>
    // 备注：单独提取为常量，避免在构造调用里写多行样式，
    // 那样的写法在不同补丁工具下容易被误解析。
    private const ControlStyles ChartStyles =
        ControlStyles.AllPaintingInWmPaint
        | ControlStyles.UserPaint
        | ControlStyles.OptimizedDoubleBuffer
        | ControlStyles.ResizeRedraw;

    /// <summary>显示的时间窗口长度。</summary>
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>纵轴上限。</summary>
    public double MaxValue { get; set; } = 140;

    /// <summary>
    /// 追加一个数据点。
    /// </summary>
    /// <param name="value">占用百分比。</param>
    /// <param name="timestamp">时间戳，默认为当前时间。</param>
    public void AddPoint(double value, DateTimeOffset? timestamp = null)
    {
        _points.Add((timestamp ?? DateTimeOffset.Now, value));

        // 只保留窗口内的数据，避免长时间运行后内存无限增长。
        DateTimeOffset cutoff = DateTimeOffset.Now - Window;
        int removeCount = _points.FindIndex(p => p.Time >= cutoff);

        if (removeCount > 0)
        {
            _points.RemoveRange(0, removeCount);
        }

        Invalidate();
    }

    /// <summary>清空所有数据点。</summary>
    public void ClearPoints()
    {
        _points.Clear();
        Invalidate();
    }

    /// <summary>
    /// 设置阈值线的位置。
    /// </summary>
    /// <param name="threshold">阈值百分比。</param>
    public void SetThreshold(double threshold)
    {
        _threshold = threshold;
        Invalidate();
    }

    /// <summary>
    /// 设置无数据时显示的提示文字。
    /// </summary>
    /// <param name="text">提示文字。</param>
    public void SetEmptyText(string text)
    {
        _emptyText = text;
        Invalidate();
    }

    /// <summary>
    /// 重绘控件。
    /// </summary>
    /// <param name="e">绘制事件参数。</param>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        Graphics graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(BackColor);

        // 右侧留出 34 像素给阈值标注，避免数字被裁掉。
        var plot = new RectangleF(38, 10, Width - 72, Height - 24);

        if (plot.Width <= 0 || plot.Height <= 0)
        {
            return;
        }

        DrawGrid(graphics, plot);

        if (_points.Count < 2)
        {
            DrawEmptyState(graphics, plot);
            return;
        }

        DrawThresholdLine(graphics, plot);
        DrawSeries(graphics, plot);
    }

    /// <summary>
    /// 绘制网格与纵轴刻度。
    /// </summary>
    private void DrawGrid(Graphics graphics, RectangleF plot)
    {
        using var gridPen = new Pen(Theme.ChartGrid);
        using var textBrush = new SolidBrush(Theme.TextSecondary);
        using var font = new Font("Segoe UI", 8f);

        for (int i = 0; i <= 4; i++)
        {
            double value = MaxValue * i / 4.0;
            float y = (float)(plot.Bottom - plot.Height * i / 4.0);

            graphics.DrawLine(gridPen, plot.Left, y, plot.Right, y);
            graphics.DrawString(
                ((int)value).ToString(),
                font,
                textBrush,
                plot.Left - 34,
                y - 7);
        }
    }

    /// <summary>
    /// 绘制阈值虚线。
    /// </summary>
    private void DrawThresholdLine(Graphics graphics, RectangleF plot)
    {
        if (_threshold > MaxValue)
        {
            return;
        }

        float y = (float)(plot.Bottom - plot.Height * _threshold / MaxValue);

        using var pen = new Pen(Theme.Triggered, 1.4f) { DashStyle = DashStyle.Dash };
        graphics.DrawLine(pen, plot.Left, y, plot.Right, y);

        using var font = new Font("Segoe UI", 8f);
        using var brush = new SolidBrush(Theme.Triggered);
        graphics.DrawString(
            ((int)_threshold).ToString(),
            font,
            brush,
            plot.Right + 2,
            y - 7);
    }

    /// <summary>
    /// 绘制占用折线。
    /// </summary>
    private void DrawSeries(Graphics graphics, RectangleF plot)
    {
        DateTimeOffset now = DateTimeOffset.Now;
        DateTimeOffset start = now - Window;

        var points = new List<PointF>();

        foreach (var point in _points)
        {
            float x = (float)(plot.Left + plot.Width * (point.Time - start).TotalSeconds / Window.TotalSeconds);

            if (x < plot.Left)
            {
                continue;
            }

            float y = (float)(plot.Bottom - plot.Height * Math.Min(point.Value, MaxValue) / MaxValue);
            points.Add(new PointF(x, y));
        }

        if (points.Count >= 2)
        {
            using var pen = new Pen(Theme.ChartLine, 2f);
            graphics.DrawLines(pen, points.ToArray());
        }
    }

    /// <summary>
    /// 绘制无数据时的占位提示。
    /// </summary>
    private void DrawEmptyState(Graphics graphics, RectangleF plot)
    {
        using var font = new Font("Microsoft YaHei UI", 9f);
        using var brush = new SolidBrush(Theme.TextSecondary);

        SizeF size = graphics.MeasureString(_emptyText, font);
        graphics.DrawString(
            _emptyText,
            font,
            brush,
            plot.Left + (plot.Width - size.Width) / 2,
            plot.Top + (plot.Height - size.Height) / 2);
    }
}
