param(
    [string]$Output = ""
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$srcRoot = Join-Path $repoRoot 'grim\Loader\src'
$entryAs = Join-Path $srcRoot 'grimoire\Root.as'
if ([string]::IsNullOrWhiteSpace($Output)) {
    $Output = Join-Path $repoRoot 'grim\Loader\grimoire.swf'
}

$mxmlcJar = Join-Path $repoRoot 'AdobeAIRSDK\apache-flex-sdk-4.16.1-bin\lib\mxmlc.jar'
$flexLib = Join-Path $repoRoot 'AdobeAIRSDK\apache-flex-sdk-4.16.1-bin\frameworks'
$coreSwc = Join-Path $flexLib 'libs\core.swc'
$frameworkSwc = Join-Path $flexLib 'libs\framework.swc'
$playerGlobal = Join-Path $repoRoot 'AdobeAIRSDK\frameworks\libs\player\32.0\playerglobal.swc'

if (-not (Test-Path $mxmlcJar)) { throw "mxmlc.jar not found at $mxmlcJar" }
if (-not (Test-Path $playerGlobal)) { throw "playerglobal.swc not found at $playerGlobal" }
if (-not (Test-Path $entryAs)) { throw "Loader entry not found at $entryAs" }

$portableJdk = Join-Path $env:LOCALAPPDATA 'Programs\temurin-21'
if (Test-Path (Join-Path $portableJdk 'bin\java.exe')) {
    $env:JAVA_HOME = $portableJdk
    $env:PATH = "$(Join-Path $portableJdk 'bin');$env:PATH"
}

$javaCmd = Get-Command java -ErrorAction SilentlyContinue
if (-not $javaCmd) { throw "Java runtime not found. Install Temurin JDK 21 or add java to PATH." }

$outDir = Split-Path -Parent $Output
if (-not [string]::IsNullOrEmpty($outDir)) {
    New-Item -ItemType Directory -Force $outDir | Out-Null
}

& java -Xmx512m -jar $mxmlcJar `
    "+flexlib=$flexLib" `
    "-source-path=$srcRoot" `
    "-output=$Output" `
    "-target-player=32.0" `
    "-swf-version=43" `
    "-static-link-runtime-shared-libraries=true" `
    "-optimize=true" `
    "-debug=false" `
    "-library-path=$coreSwc,$frameworkSwc" `
    "-external-library-path=$playerGlobal" `
    $entryAs

if ($LASTEXITCODE -ne 0) {
    throw "mxmlc failed with exit code $LASTEXITCODE"
}
