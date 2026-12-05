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
/// 检测任务的调度器，保证同一时刻只有一次检测在执行。
/// </summary>
/// <remarks>
/// 一次检测包含数秒到数十秒的采样等待，如果允许多个检测并行，
/// 状态机会被并发改写，界面上的占用百分比也会互相覆盖。
/// 这里把"能不能开始"与"手动请求如何排队"收敛到一个线程安全的小对象里，
/// 使界面层只需发起与收尾，不必自己管理并发细节。
/// </remarks>
public sealed class CheckScheduler
{
    /// <summary>保护调度状态的锁。</summary>
    private readonly object _gate = new();

    /// <summary>当前是否已有检测在执行。</summary>
    private bool _running;

    /// <summary>检测执行期间收到的手动请求，待当前检测结束后补做。</summary>
    private bool _pendingManual;

    /// <summary>当前是否有检测正在执行。</summary>
    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _running;
            }
        }
    }

    /// <summary>
    /// 申请执行一次检测。
    /// </summary>
    /// <param name="manual">是否为用户手动触发。手动请求不会被丢弃，会排队补做。</param>
    /// <returns>
    /// 取得执行权时返回 true，此时调用方必须在检测结束后调用 <see cref="Release"/>；
    /// 已有检测在执行时返回 false。
    /// </returns>
    public bool TryAcquire(bool manual)
    {
        lock (_gate)
        {
            if (_running)
            {
                // 手动请求排队补做，避免用户点了按钮却没有任何反应。
                // 定时触发的请求直接丢弃，下一个周期自然会再来一次。
                if (manual)
                {
                    _pendingManual = true;
                }

                return false;
            }

            _running = true;
            return true;
        }
    }

    /// <summary>
    /// 结束一次检测并交还执行权。
    /// </summary>
    /// <returns>
    /// 若在本次检测期间收到过手动请求，返回 true，
    /// 此时执行权仍被占用，调用方应当立即再执行一次手动检测；
    /// 否则返回 false，执行权已交还。
    /// </returns>
    public bool Release()
    {
        lock (_gate)
        {
            if (_pendingManual)
            {
                _pendingManual = false;
                return true;
            }

            _running = false;
            return false;
        }
    }
}
