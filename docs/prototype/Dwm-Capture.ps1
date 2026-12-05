# DWM 高 CPU 现场手动采集脚本
#
# 用途：DWM 已经明显劣化、但还没重启时，由管理员运行本脚本抓取 ETW 证据。
# 与 Dwm-Recover.ps1 的自动流程不同，这里做的是一次完整的、有人值守的取证：
# 记录 CPU 采样堆栈、句柄/堆/内核池使用情况，并导出相关事件日志。
#
# 采集完成后用 WPA 打开 ETL，重点看：
#   Computation → CPU Usage (Sampled) → Process(dwm.exe) → Thread ID → Stack
#   关注热点线程的调用栈最终落在 dwmcore.dll / win32kfull.sys / dxgi.dll /
#   dxgkrnl.sys / nvwgf2umx.dll 还是某个第三方 DLL。

$ErrorActionPreference = 'Continue'

$Root = 'C:\ProgramData\DwmWatch'
$TraceDir = Join-Path $Root 'traces'

New-Item -ItemType Directory -Path $TraceDir -Force | Out-Null

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$TraceFile = Join-Path $TraceDir "DWM-manual-$stamp.etl"

# 记录采集开始时 DWM 的状态，方便与 ETL 里的时间轴对齐
$dwm = Get-Process -Name dwm -ErrorAction SilentlyContinue |
    Select-Object -First 1

Write-Host "=== DWM 现场采集开始 $stamp ==="
if ($dwm) {
    Write-Host ("DWM PID={0}  累计CPU={1:N0}s  句柄={2}  线程={3}  私有内存={4:N1}MB" -f `
        $dwm.Id, $dwm.CPU, $dwm.HandleCount, $dwm.Threads.Count, ($dwm.PrivateMemorySize64 / 1MB))
}
else {
    Write-Host "警告：当前会话未找到 dwm.exe"
}

# --- 1. CPU 采样堆栈 ---
# 抓 30 秒。WPR 处于运行状态时不要退出本脚本。
Write-Host "`n[1/4] 启动 WPR CPU 采样（30 秒）..."
$wpr = Join-Path $env:WINDIR 'System32\wpr.exe'

& $wpr -start CPU -filemode
if ($LASTEXITCODE -ne 0) {
    Write-Host "WPR 启动失败，退出码 $LASTEXITCODE。请确认以管理员身份运行。"
    exit 1
}

Start-Sleep -Seconds 30

& $wpr -stop $TraceFile "DWM sustained high CPU (manual capture)" -compress
Write-Host "ETL 已保存: $TraceFile"

# --- 2. 记录 DWM 各项计数器现状 ---
$metricsFile = Join-Path $TraceDir "dwm-metrics-$stamp.txt"

Write-Host "`n[2/4] 采集 DWM 性能计数器..."

$counterPaths = @(
    '\Process(dwm)\% Processor Time'
    '\Process(dwm)\ID Process'
    '\Process(dwm)\Private Bytes'
    '\Process(dwm)\Handle Count'
    '\Process(dwm)\Thread Count'
    '\Processor(_Total)\% Processor Time'
)

try {
    $samples = Get-Counter -Counter $counterPaths `
        -SampleInterval 2 -MaxSamples 15 -ErrorAction Stop

    $samples | ForEach-Object { $_.CounterSamples } |
        Where-Object { $_.Status -eq 0 } |
        Group-Object Path |
        ForEach-Object {
            $avg = ($_.Group | Measure-Object CookedValue -Average).Average
            $max = ($_.Group | Measure-Object CookedValue -Maximum).Maximum
            "{0}`r`n    avg={1:N2}  max={2:N2}" -f `
                $_.Name, $avg, $max
        } |
        Out-File -FilePath $metricsFile -Encoding utf8

    Write-Host "计数器快照已保存: $metricsFile"
}
catch {
    Write-Host "计数器采集失败: $($_.Exception.Message)"
}

# --- 3. 导出显卡驱动相关事件 ---
# nvlddmkm 的 14 / 153 事件只出现 ProviderName + EventId 无法判断实际发生了什么，
# 必须导出完整 XML EventData。同时检查运行期有没有显示驱动重置（4101）。
$eventsFile = Join-Path $TraceDir "nvlddmkm-$stamp.xml"

Write-Host "`n[3/4] 导出 nvlddmkm / Display 事件..."

try {
    Get-WinEvent -FilterHashtable @{
        LogName = 'System'
        ProviderName = 'nvlddmkm', 'Display'
    } -MaxEvents 50 -ErrorAction Stop |
        ForEach-Object { $_.ToXml() } |
        Out-File -FilePath $eventsFile -Encoding utf8

    Write-Host "事件 XML 已保存: $eventsFile"
}
catch {
    Write-Host "事件导出失败（可能没有权限或无匹配事件）: $($_.Exception.Message)"
}

# --- 4. 检查是否留下 LiveKernelEvent 记录 ---
# GPU reset 会在 C:\Windows\LiveKernelReports\WATCHDOG 下留记录
$watchdogDir = 'C:\Windows\LiveKernelReports\WATCHDOG'

Write-Host "`n[4/4] 检查 LiveKernelEvent 记录..."

if (Test-Path $watchdogDir) {
    $reports = Get-ChildItem $watchdogDir -Filter '*.dmp' -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 5

    if ($reports) {
        Write-Host "发现 LiveKernelEvent 记录（最新 5 个）:"
        $reports | ForEach-Object {
            "    {0}  {1:N0} bytes  {2}" -f `
                $_.Name, $_.Length, $_.LastWriteTime
        }
    }
    else {
        Write-Host "无 LiveKernelEvent 记录（未发生过运行期 GPU reset）"
    }
}
else {
    Write-Host "无 WATCHDOG 目录，未发生过运行期 GPU reset"
}

Write-Host "`n=== 采集完成 ==="
Write-Host "ETL:        $TraceFile"
Write-Host "计数器:      $metricsFile"
Write-Host "事件 XML:   $eventsFile"
Write-Host ""
Write-Host "下一步：装 Windows ADK 的 Windows Performance Toolkit，用 WPA 打开 ETL 分析。"
Write-Host "务必在重启 DWM 之前完成采集——DWM 一死，热点线程的调用栈就没了。"
