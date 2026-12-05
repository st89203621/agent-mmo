<#
.SYNOPSIS
    规则双端一致性门禁：同一批随机入参分别跑 Java 与 C# 的 CombatMath/LootTable，逐位比对输出。
.DESCRIPTION
    1. Java：javac 编译 logic/adventure-logic/.../rules/*.java + tools/rules-dump/RulesDump.java（仅依赖 fastjson2）
    2. C#：Tuanjie 批处理执行 Lunhui.Prototype.RulesDump.Run
    3. 比对 name|caseIndex|value（double 以 64 位位模式比较），任何差异即失败
    新增 .cs 首轮批处理可能因 Bee 清单过期整片报 CS 错误，第二轮通常自愈——脚本会提示重跑。
#>
[CmdletBinding()]
param(
    [string]$RepoRoot = '',
    [string]$JavaHome = 'C:\Program Files\Java\jdk-21',
    [string]$TuanjiePath = 'C:\Program Files\Tuanjie\Hub\Editor\2022.3.62t14\Editor\Tuanjie.exe',
    [int]$Cases = 200,
    [switch]$SkipUnity,
    [switch]$SkipJava
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrEmpty($RepoRoot)) {
    $scriptDir = $PSScriptRoot
    if ([string]::IsNullOrEmpty($scriptDir)) { $scriptDir = (Get-Location).Path }
    $RepoRoot = (Resolve-Path (Join-Path $scriptDir '..')).Path
}

$outDir = Join-Path $RepoRoot 'one-application\target\rules-verify'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$javaOut = Join-Path $outDir 'java-rules.txt'
$csOut = Join-Path $outDir 'cs-rules.txt'
$unityLog = Join-Path $outDir 'unity.log'
$configDir = Join-Path $RepoRoot 'config\gameplay'

if (-not $SkipJava) {
    $javac = Join-Path $JavaHome 'bin\javac.exe'
    $java = Join-Path $JavaHome 'bin\java.exe'
    $fastjson = Get-ChildItem -Path (Join-Path $env:USERPROFILE '.m2\repository\com\alibaba\fastjson2\fastjson2') -Filter 'fastjson2-*.jar' -Recurse -ErrorAction SilentlyContinue |
        Sort-Object FullName | Select-Object -Last 1
    if (-not $fastjson) { throw '找不到 fastjson2 jar（先执行一次 mvn install）' }

    $classes = Join-Path $outDir 'classes'
    if (Test-Path $classes) { Remove-Item $classes -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $classes | Out-Null

    $sources = @(Get-ChildItem -Path (Join-Path $RepoRoot 'logic\adventure-logic\src\main\java\com\iohao\mmo\adventure\rules') -Filter '*.java' | ForEach-Object { $_.FullName })
    $sources += (Join-Path $RepoRoot 'tools\rules-dump\RulesDump.java')

    & $javac -nowarn -proc:none -encoding UTF-8 -cp $fastjson.FullName -d $classes @sources
    if ($LASTEXITCODE -ne 0) { throw "Java 规则编译失败 ($LASTEXITCODE)" }

    & $java -cp "$classes;$($fastjson.FullName)" RulesDump $configDir $javaOut $Cases
    if ($LASTEXITCODE -ne 0) { throw "Java 规则 dump 失败 ($LASTEXITCODE)" }
}

if (-not $SkipUnity) {
    if (-not (Test-Path $TuanjiePath)) { throw "找不到 Tuanjie：$TuanjiePath" }
    if (Test-Path $csOut) { Remove-Item $csOut -Force }
    if (Test-Path $unityLog) { Remove-Item $unityLog -Force }

    $arguments = @(
        '-batchmode',
        '-projectPath', (Join-Path $RepoRoot 'unity-client'),
        '-executeMethod', 'Lunhui.Prototype.RulesDump.Run',
        '-lunhuiRulesConfig', $configDir,
        '-lunhuiRulesOut', $csOut,
        '-lunhuiRulesCases', "$Cases",
        '-logFile', $unityLog
    )
    $process = Start-Process -FilePath $TuanjiePath -ArgumentList $arguments -PassThru -NoNewWindow

    $deadline = (Get-Date).AddMinutes(12)
    $done = $false
    while ((Get-Date) -lt $deadline) {
        if (Test-Path $unityLog) {
            $log = Get-Content $unityLog -Raw -ErrorAction SilentlyContinue
            if ($log -match 'rules dump:') { $done = $true; break }
            if ($log -match 'error CS\d+') { break }
        }
        if ($process.HasExited) { break }
        Start-Sleep -Seconds 5
    }

    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }

    $log = if (Test-Path $unityLog) { Get-Content $unityLog -Raw } else { '' }
    $errors = ([regex]::Matches($log, 'error CS\d+')).Count
    if ($errors -gt 0) {
        Write-Host "Unity 编译报错 $errors 处。若是新增 .cs 首轮，请原样重跑一次（第二轮 Tundra 通常自愈）。" -ForegroundColor Yellow
        ($log -split "`n" | Select-String 'error CS' | Select-Object -First 10) | ForEach-Object { Write-Host $_.Line }
        exit 2
    }
    if (-not $done) { throw 'Unity 规则 dump 未完成（见 ' + $unityLog + '）' }
}

if (-not (Test-Path $javaOut) -or -not (Test-Path $csOut)) { throw '缺少 dump 输出，无法比对' }

function Read-Rows([string]$path) {
    $rows = @{}
    $signatures = @{}
    foreach ($line in Get-Content $path) {
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        if ($line.StartsWith('#')) {
            $parts = $line.Substring(1).Split('|')
            $signatures[$parts[0]] = $parts[1]
            continue
        }
        $parts = $line.Split('|')
        $rows["$($parts[0])|$($parts[1])"] = $parts[2]
    }
    return @{ Rows = $rows; Signatures = $signatures }
}

$java = Read-Rows $javaOut
$cs = Read-Rows $csOut

$problems = New-Object System.Collections.Generic.List[string]

foreach ($name in $java.Signatures.Keys) {
    if (-not $cs.Signatures.ContainsKey($name)) { $problems.Add("C# 缺少方法 $name"); continue }
    if ($java.Signatures[$name] -ne $cs.Signatures[$name]) {
        $problems.Add("签名不一致 $name：java=$($java.Signatures[$name]) cs=$($cs.Signatures[$name])")
    }
}
foreach ($name in $cs.Signatures.Keys) {
    if (-not $java.Signatures.ContainsKey($name)) { $problems.Add("Java 缺少方法 $name") }
}

$mismatch = 0
foreach ($key in $java.Rows.Keys) {
    if (-not $cs.Rows.ContainsKey($key)) { $problems.Add("C# 缺少用例 $key"); continue }
    if ($java.Rows[$key] -ne $cs.Rows[$key]) {
        $mismatch++
        if ($mismatch -le 20) { $problems.Add("值不一致 $key：java=$($java.Rows[$key]) cs=$($cs.Rows[$key])") }
    }
}
foreach ($key in $cs.Rows.Keys) {
    if (-not $java.Rows.ContainsKey($key)) { $problems.Add("Java 缺少用例 $key") }
}

$total = $java.Rows.Count
if ($problems.Count -gt 0) {
    Write-Host "规则比对失败：$($problems.Count) 处问题（比对 $total 行，值不一致 $mismatch 处）" -ForegroundColor Red
    $problems | Select-Object -First 30 | ForEach-Object { Write-Host "  $_" }
    exit 1
}

Write-Host "规则比对通过：$($java.Signatures.Count) 个方法 / $total 组用例双端逐位一致" -ForegroundColor Green
exit 0
