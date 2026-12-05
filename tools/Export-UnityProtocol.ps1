param(
    [string]$MavenPath = 'C:\Program Files\apache-maven-3.9.8-bin\apache-maven-3.9.8\bin\mvn.cmd',
    [string]$JavaHome = 'C:\Program Files\Java\jdk-21',
    [string]$ProtocPath = '',
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
Set-Location $repo

if (-not $ProtocPath) { $ProtocPath = Join-Path $repo 'one-application\target\protoc-28.3.exe' }
if (-not (Test-Path $ProtocPath)) {
    Write-Host "protoc not found, downloading 28.3 -> $ProtocPath"
    New-Item -ItemType Directory -Force -Path (Split-Path $ProtocPath) | Out-Null
    Invoke-WebRequest -Uri 'https://repo.maven.apache.org/maven2/com/google/protobuf/protoc/4.28.3/protoc-4.28.3-windows-x86_64.exe' -OutFile $ProtocPath
}

$env:JAVA_HOME = $JavaHome
$java = Join-Path $JavaHome 'bin\java.exe'

if (-not $SkipBuild) {
    Write-Host 'Building backend (install, skip tests)...'
    & $MavenPath -q -DskipTests -T 4 install
    if ($LASTEXITCODE -ne 0) { throw "maven install failed ($LASTEXITCODE)" }
}

$cpFile = 'one-application\target\unity-cp.txt'
& $MavenPath -q -pl one-application dependency:build-classpath '-Dmdep.outputFile=target/unity-cp.txt'
if ($LASTEXITCODE -ne 0) { throw "classpath export failed ($LASTEXITCODE)" }
if (-not (Test-Path $cpFile)) { throw "classpath file missing: $cpFile" }

$outDir = 'one-application\target\unity-protocol'
if (Test-Path $outDir) { Remove-Item -Recurse -Force $outDir }
$cp = 'one-application\target\test-classes;one-application\target\classes;' + (Get-Content $cpFile -Raw).Trim()

# The root pom sets maven-compiler-plugin <skip>true</skip>, so test sources are never
# compiled by the normal lifecycle. Compile the generator explicitly instead.
$javac = Join-Path $JavaHome 'bin\javac.exe'
$testClasses = 'one-application\target\test-classes'
New-Item -ItemType Directory -Force -Path $testClasses | Out-Null
& $javac -nowarn -proc:none -cp $cp -d $testClasses 'one-application\src\test\java\com\iohao\mmo\UnityProtocolGenerate.java'
if ($LASTEXITCODE -ne 0) { throw "javac UnityProtocolGenerate failed ($LASTEXITCODE)" }

& $java -cp $cp com.iohao.mmo.UnityProtocolGenerate $outDir
if ($LASTEXITCODE -ne 0) { throw "UnityProtocolGenerate failed ($LASTEXITCODE)" }

$protoDir = 'docs\unity-prototype\protocol'
$genDir = 'unity-client\Assets\_Game\Runtime\Network\Generated'
Copy-Item (Join-Path $outDir 'lunhui.proto') (Join-Path $protoDir 'lunhui.proto') -Force

& $ProtocPath "--csharp_out=$genDir" "--proto_path=$protoDir" (Join-Path $protoDir 'lunhui.proto')
if ($LASTEXITCODE -ne 0) { throw "protoc failed ($LASTEXITCODE)" }
Copy-Item (Join-Path $outDir 'ServerRoutes.cs') (Join-Path $genDir 'ServerRoutes.cs') -Force

$configSrc = 'config\gameplay'
if (Test-Path $configSrc) {
    $configDst = 'unity-client\Assets\_Game\Resources\Config'
    New-Item -ItemType Directory -Force -Path $configDst | Out-Null
    Copy-Item (Join-Path $configSrc '*.json') $configDst -Force
    Write-Host "config copied: $((Get-ChildItem $configSrc -Filter *.json).Count) file(s)"
}

$routes = (Select-String -Path (Join-Path $genDir 'ServerRoutes.cs') -Pattern 'public const int' -AllMatches).Count
Write-Host "routes=$routes"
Write-Host '--- changed paths (expect only protocol/ + Generated/ + Resources/Config/) ---'
git status --short -- $protoDir $genDir 'unity-client/Assets/_Game/Resources/Config'
