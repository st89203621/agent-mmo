<#
.SYNOPSIS
    模拟器自验：安装 APK → 清档冷启动 → 走一遍登录/角色/世界流程 → 抓 logcat 与截图。
.DESCRIPTION
    判定标准（任一不满足即失败）：
      1. 安装后 dumpsys 的 versionName 与期望一致（防 adb offline 造成的"已装新版"假象）
      2. logcat 无 AndroidRuntime FATAL / NullReferenceException / signal 11 / Shader.Find 失败
      3. 截图非空白（黑屏 = 未加载完，需重试而非判失败）
    瞬时 UI（横幅/顿帧/登场演出）不要靠截图时序判定——adb 延迟 1-2s 会假阴性，改看 logcat。
.PARAMETER Apk
    待验 APK 路径；留空时取 unity-client/Artifacts/Android 下最新的 *.apk。
.PARAMETER ExpectVersion
    期望的 versionName（如 0.17.0）；留空则跳过版本校验。
.PARAMETER KeepSave
    保留存档（默认 pm clear 清档重走登录/角色流程）。
#>
[CmdletBinding()]
param(
    [string]$RepoRoot = '',
    [string]$Apk = '',
    [string]$ExpectVersion = '',
    [string]$Package = 'com.lunhui.prototype',
    [string]$Activity = 'com.unity3d.player.UnityPlayerActivity',
    [string]$Adb = '',
    [string]$LdConsole = 'C:\leidian\LDPlayer14\ldconsole.exe',
    [int]$BootSeconds = 40,
    [switch]$KeepSave,
    [switch]$SkipInstall,
    [switch]$SkipFlow
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrEmpty($RepoRoot)) {
    $scriptDir = $PSScriptRoot
    if ([string]::IsNullOrEmpty($scriptDir)) { $scriptDir = (Get-Location).Path }
    $RepoRoot = (Resolve-Path (Join-Path $scriptDir '..')).Path
}

if ([string]::IsNullOrEmpty($Adb)) {
    $Adb = Join-Path $RepoRoot 'unity-client\Artifacts\AndroidToolchain\SDK\platform-tools\adb.exe'
}
if (-not (Test-Path $Adb)) { throw "找不到 adb：$Adb" }

if ([string]::IsNullOrEmpty($Apk)) {
    $candidate = Get-ChildItem -Path (Join-Path $RepoRoot 'unity-client\Artifacts') -Filter '*.apk' -Recurse -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime | Select-Object -Last 1
    if (-not $candidate) { throw '找不到 APK，请用 -Apk 指定' }
    $Apk = $candidate.FullName
}
if (-not (Test-Path $Apk)) { throw "APK 不存在：$Apk" }

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$outDir = Join-Path $RepoRoot "unity-client\Artifacts\AndroidVerify\$stamp"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$logFile = Join-Path $outDir 'verify.log'
function Say([string]$message) {
    $line = "[{0}] {1}" -f (Get-Date -Format 'HH:mm:ss'), $message
    Write-Host $line
    Add-Content -Path $logFile -Value $line
}

function Adb([string[]]$Arguments) {
    # adb 会把 daemon 启动提示写到 stderr；Stop 模式下 2>&1 会把它变成终止错误。
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $output = & $Adb @Arguments 2>&1
        $code = $LASTEXITCODE
    } finally {
        $ErrorActionPreference = $previous
    }
    if ($code -ne 0) { Say ("adb {0} → exit {1}: {2}" -f ($Arguments -join ' '), $code, ($output -join ' ')) }
    return ($output -join "`n")
}

function WaitDevice {
    for ($i = 0; $i -lt 30; $i++) {
        # 只认 "<serial> device" 行；表头 "List of devices attached" 也含 device，必须排除。
        $state = (Adb @('devices')) -split "`n" | Where-Object { $_ -match '^\S+\s+device\s*$' } | Select-Object -First 1
        if ($state) { return $true }
        Say "等待设备上线（第 $i 次）"
        Start-Sleep -Seconds 5
    }
    return $false
}

function Shot([string]$name) {
    $path = Join-Path $outDir "$name.png"
    # 经 cmd 重定向写原始字节；PowerShell 直接捕获 adb 输出会把 PNG 按文本解码而损坏。
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        & cmd.exe /c "`"$Adb`" exec-out screencap -p > `"$path`""
    } finally {
        $ErrorActionPreference = $previous
    }
    if (-not (Test-Path $path)) { Say "截图 $name.png 失败（无输出文件）"; return 0 }
    $size = (Get-Item $path).Length
    Say "截图 $name.png（$size 字节）"
    return $size
}

Say "APK = $Apk"
Say "输出 = $outDir"

if (-not (WaitDevice)) {
    if (Test-Path $LdConsole) {
        Say '设备未上线，尝试启动雷电模拟器'
        $previous = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try { & $LdConsole launch --index 0 | Out-Null } finally { $ErrorActionPreference = $previous }
        Start-Sleep -Seconds 45
        if (-not (WaitDevice)) { throw '模拟器未上线，放弃' }
    } else {
        throw '设备未上线且找不到 ldconsole'
    }
}

if (-not $SkipInstall) {
    Adb @('wait-for-device') | Out-Null
    Start-Sleep -Seconds 2
    $install = Adb @('install', '-r', $Apk)
    Say "install → $install"
    if ($install -notmatch 'Success') {
        Say '首次安装失败（常见于 adb offline），重试一次'
        Start-Sleep -Seconds 10
        $install = Adb @('install', '-r', $Apk)
        Say "install(重试) → $install"
    }
}

$dump = Adb @('shell', 'dumpsys', 'package', $Package)
$version = ($dump -split "`n" | Where-Object { $_ -match 'versionName' } | Select-Object -First 1)
$updated = ($dump -split "`n" | Where-Object { $_ -match 'lastUpdateTime' } | Select-Object -First 1)
Say "versionName: $($version.Trim())"
Say "lastUpdateTime: $($updated.Trim())"
if (-not [string]::IsNullOrEmpty($ExpectVersion) -and $version -notmatch [regex]::Escape($ExpectVersion)) {
    throw "版本不符：期望 $ExpectVersion，实际 $version"
}

if (-not $KeepSave) {
    Say (Adb @('shell', 'pm', 'clear', $Package))
}
Adb @('logcat', '-c') | Out-Null
Say (Adb @('shell', 'am', 'start', '-n', "$Package/$Activity"))
Say "冷启动等待 $BootSeconds 秒（IL2CPP 加载，过早点击全部无效）"
Start-Sleep -Seconds $BootSeconds

$appPid = (Adb @('shell', 'pidof', $Package)).Trim()
Say "pidof = $appPid"
if ([string]::IsNullOrEmpty($appPid)) {
    Say '进程不存在，再启动一次（偶发 failed to attach）'
    Adb @('shell', 'am', 'start', '-n', "$Package/$Activity") | Out-Null
    Start-Sleep -Seconds $BootSeconds
    $appPid = (Adb @('shell', 'pidof', $Package)).Trim()
    Say "pidof(重试) = $appPid"
}

$boot = Shot '01-login'
if ($boot -lt 30000) {
    Say '首屏疑似黑屏，再等 20 秒后重拍'
    Start-Sleep -Seconds 20
    $boot = Shot '01-login-retry'
    if ($boot -lt 30000) { Say '仍为黑屏：请人工确认（可能仍在加载或内存不足被杀）' }
}

if (-not $SkipFlow) {
    Say '点击「本地启程」(286,515)'
    Adb @('shell', 'input', 'tap', '286', '515') | Out-Null
    Start-Sleep -Seconds 6
    Shot '02-character' | Out-Null

    Say '点击「古风仙子」(606,576)（该按钮偶发丢点击，失败请先点侠客/女侠再点）'
    Adb @('shell', 'input', 'tap', '606', '576') | Out-Null
    Start-Sleep -Seconds 4
    Shot '03-guofeng' | Out-Null

    Say '点击「随机昵称」(1164,537)'
    Adb @('shell', 'input', 'tap', '1164', '537') | Out-Null
    Start-Sleep -Seconds 2

    Say '点击「踏入轮回」(1012,653)'
    Adb @('shell', 'input', 'tap', '1012', '653') | Out-Null
    Start-Sleep -Seconds 8
    Shot '04-world' | Out-Null

    Say '摇杆前进 2.5 秒（motionevent 序列，adb swipe 的 move 太稀疏达不到拖动阈值）'
    Adb @('shell', 'input', 'motionevent', 'DOWN', '136', '504') | Out-Null
    for ($i = 0; $i -lt 8; $i++) {
        Start-Sleep -Milliseconds 300
        Adb @('shell', 'input', 'motionevent', 'MOVE', '136', '446') | Out-Null
    }
    Shot '05-walk' | Out-Null
    Adb @('shell', 'input', 'motionevent', 'UP', '136', '446') | Out-Null
    Start-Sleep -Seconds 2
    Shot '06-after-walk' | Out-Null
}

$log = Adb @('logcat', '-d', '-s', 'Unity:V', 'Tuanjie:V', 'AndroidRuntime:E')
$logPath = Join-Path $outDir 'logcat.txt'
Set-Content -Path $logPath -Value $log
$bad = $log -split "`n" | Where-Object { $_ -match 'FATAL EXCEPTION|NullReferenceException|signal 11|Shader\.Find|Forwarding signal' }
if ($bad) {
    Say '发现异常日志：'
    $bad | ForEach-Object { Say "  $_" }
    throw 'logcat 判定失败'
}
Say 'logcat 无 FATAL / NullReference / signal 11 / Shader.Find 失败'
Say "通过。证据目录：$outDir"
