# DWM 高 CPU 看护与恢复脚本
#
# 由 Windows PLA / logman 告警在 DWM CPU 持续超阈值时触发（通过计划任务 DwmWatchdog）。
# 必须运行在与桌面用户相同的交互会话中，否则定位不到该会话里的 dwm.exe。
#
# 处理流程：
#   1. 找到当前会话的 dwm.exe
#   2. 连续采样确认 CPU 真的持续超阈值（任一次低于阈值即判定为瞬时负载，取消处理）
#   3. 用 WPR 抓 30 秒 CPU 采样堆栈，保留异常现场
#   4. 再次确认 DWM 仍处于高占用（有可能在抓 trace 期间自行恢复）
#   5. 满足条件才重启 DWM，并写入冷却时间戳
#
# $AutoRestart 默认为 $false：先只采集证据不自动重启，验证一轮真实异常后再改为 $true。

$ErrorActionPreference = 'Continue'

# 看护脚本的工作根目录，ETL 与日志都落在这里
$Root = 'C:\ProgramData\DwmWatch'
$LogFile = Join-Path $Root 'DwmWatch.log'
$LastRestartFile = Join-Path $Root 'last-restart.txt'

# 触发阈值。性能计数器中的 100% 约等于 1 个逻辑处理器的满负荷，
# 而非整台 8 线程 CPU 的 100%。本次实测：正常 17%–24%，异常 115%–123%。
$Threshold = 90

# 确认条件：连续 $SampleCount 次、每次间隔 $SampleSeconds 秒都超过阈值
$SampleCount = 6
$SampleSeconds = 10

# 是否在采集证据后真的重启 DWM。$false = 只采集 ETL 不重启。
$AutoRestart = $false

# 冷却时间：同一台机器 6 小时内最多恢复一次，避免反复重启刷屏
$CooldownHours = 6

New-Item -ItemType Directory -Path $Root -Force | Out-Null

# 往看护日志追加一行，带本地时区时间戳
function Write-Log {
    param([string]$Message)
    Add-Content -Path $LogFile -Value (
        "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') $Message"
    )
}

# 测量指定进程在一段时间内的 CPU 占用，返回"逻辑处理器当量"百分比。
# 用 TotalProcessorTime 的增量而非瞬时采样，避免单次采样抖动误判。
function Get-ProcessCpuRate {
    param(
        [int]$ProcessId,
        [int]$Seconds
    )

    $before = Get-Process -Id $ProcessId -ErrorAction Stop
    $cpuBefore = $before.TotalProcessorTime.TotalSeconds

    $sw = [Diagnostics.Stopwatch]::StartNew()
    Start-Sleep -Seconds $Seconds

    $after = Get-Process -Id $ProcessId -ErrorAction Stop
    $sw.Stop()

    $cpuDelta = $after.TotalProcessorTime.TotalSeconds - $cpuBefore

    return [math]::Round(
        100.0 * $cpuDelta / $sw.Elapsed.TotalSeconds, 1
    )
}

# 只在当前会话里找 DWM。Session 0 的系统进程不是我们要看的那个。
$SessionId = (Get-Process -Id $PID).SessionId

$dwm = Get-Process -Name dwm -ErrorAction SilentlyContinue |
    Where-Object { $_.SessionId -eq $SessionId } |
    Select-Object -First 1

if ($null -eq $dwm) {
    Write-Log "No DWM found in session $SessionId"
    exit 0
}

$TargetDwmPid = $dwm.Id

# 冷却期检查：距上次自动恢复不足 $CooldownHours 小时则直接跳过
if (Test-Path $LastRestartFile) {
    try {
        $last = [datetime]::Parse(
            (Get-Content $LastRestartFile -Raw)
        )

        if ((Get-Date) - $last -lt [timespan]::FromHours($CooldownHours)) {
            Write-Log "Cooldown active; skip PID $TargetDwmPid"
            exit 0
        }
    }
    catch {}
}

Write-Log "Triggered for DWM PID=$TargetDwmPid"

# 连续采样确认。任意一次低于阈值，说明只是瞬时负载（例如全屏动画），不做任何处理。
$rates = @()

for ($i = 1; $i -le $SampleCount; $i++) {
    try {
        $rate = Get-ProcessCpuRate `
            -ProcessId $TargetDwmPid `
            -Seconds $SampleSeconds
    }
    catch {
        Write-Log "DWM PID changed or exited during sampling"
        exit 0
    }

    $rates += $rate
    Write-Log "PID=$TargetDwmPid Sample=$i CPU=$rate%"

    if ($rate -lt $Threshold) {
        Write-Log "CPU returned below threshold; no recovery"
        exit 0
    }
}

$average = [math]::Round(
    (($rates | Measure-Object -Average).Average), 1
)

Write-Log "Confirmed sustained CPU. Average=$average%"

# 抓取 CPU 采样 trace。必须在重启 DWM 之前停掉并保存，
# 否则 DWM 一死，最需要的异常线程调用栈就随之消失。
$WprExe = Join-Path $env:WINDIR 'System32\wpr.exe'
$TraceFile = Join-Path $Root (
    "DWM-{0:yyyyMMdd-HHmmss}.etl" -f (Get-Date)
)

$wprOutput = & $WprExe -start CPU -filemode 2>&1
$wprStarted = ($LASTEXITCODE -eq 0)

if ($wprStarted) {
    Write-Log "WPR recording started"

    Start-Sleep -Seconds 30

    $stopOutput = & $WprExe -stop $TraceFile `
        "DWM sustained high CPU before recovery" -compress 2>&1

    Write-Log "WPR stopped. Trace=$TraceFile Exit=$LASTEXITCODE"
}
else {
    Write-Log "WPR start failed: $wprOutput"
}

# 抓 trace 期间 DWM 有可能自己恢复，再确认一次再决定是否动手
try {
    $postRate = Get-ProcessCpuRate `
        -ProcessId $TargetDwmPid `
        -Seconds 10
}
catch {
    Write-Log "DWM exited while recording; no kill required"
    exit 0
}

Write-Log "Post-trace CPU=$postRate%"

if ($postRate -lt $Threshold) {
    Write-Log "DWM recovered naturally; skip restart"
    exit 0
}

if (-not $AutoRestart) {
    Write-Log "AutoRestart disabled; trace only"
    exit 0
}

# 先写冷却时间戳，保证即使重启失败也不会陷入反复触发
Set-Content -Path $LastRestartFile -Value (
    (Get-Date).ToString('o')
)

try {
    Stop-Process -Id $TargetDwmPid -Force -ErrorAction Stop
    Write-Log "Stop-Process issued for PID=$TargetDwmPid"
}
catch {
    Write-Log "DWM termination failed: $($_.Exception.Message)"
    exit 1
}

Start-Sleep -Seconds 5

# Windows 会自动重建 dwm.exe，这里确认新进程确实起来了
$newDwm = Get-Process -Name dwm -ErrorAction SilentlyContinue |
    Where-Object { $_.SessionId -eq $SessionId } |
    Select-Object -First 1

if ($newDwm -and $newDwm.Id -ne $TargetDwmPid) {
    Write-Log "DWM recreated successfully. NewPID=$($newDwm.Id)"
}
else {
    Write-Log "WARNING: New DWM PID not detected"
}

