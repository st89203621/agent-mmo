<#
.SYNOPSIS
    同步玩法规则：生成双端 DTO，并把 config/gameplay/*.json 复制到 Unity Resources 与后端 classpath。
.DESCRIPTION
    规则单一真源是 config/gameplay/*.json（Java 与 C# 读同一份）。
    1. node tools/gen-rules-dto.mjs  -> GameplayConfig.cs / GameplayConfig.java
    2. 复制到 unity-client/Assets/_Game/Resources/Config/（运行时 Resources.Load<TextAsset>("Config/xxx")）
    3. 复制到 one-application/src/main/resources/gameplay/（后端 classpath /gameplay/xxx.json）
#>
[CmdletBinding()]
param(
    [string]$RepoRoot = ''
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrEmpty($RepoRoot)) {
    $scriptDir = $PSScriptRoot
    if ([string]::IsNullOrEmpty($scriptDir)) { $scriptDir = (Get-Location).Path }
    $RepoRoot = (Resolve-Path (Join-Path $scriptDir '..')).Path
}

$configDir = Join-Path $RepoRoot 'config\gameplay'
$unityDir = Join-Path $RepoRoot 'unity-client\Assets\_Game\Resources\Config'
$javaDir = Join-Path $RepoRoot 'one-application\src\main\resources\gameplay'

if (-not (Test-Path $configDir)) { throw "缺少规则目录 $configDir" }

& node (Join-Path $RepoRoot 'tools\gen-rules-dto.mjs')
if ($LASTEXITCODE -ne 0) { throw "gen-rules-dto 失败 ($LASTEXITCODE)" }

New-Item -ItemType Directory -Force -Path $unityDir | Out-Null
New-Item -ItemType Directory -Force -Path $javaDir | Out-Null

$files = Get-ChildItem -Path $configDir -Filter *.json
foreach ($file in $files) {
    Copy-Item $file.FullName (Join-Path $unityDir $file.Name) -Force
    Copy-Item $file.FullName (Join-Path $javaDir $file.Name) -Force
}

Write-Host "rules synced: $($files.Count) file(s) -> Resources/Config + src/main/resources/gameplay"
