param(
    [ValidateSet("release", "dist")]
    [string]$Profile = "release",
    [string]$Version = "",
    [switch]$SyncReleaseDate,
    [switch]$UsePgo,
    [switch]$PackageRelease,
    [switch]$SkipEngine,
    [switch]$SkipApp
)

$ErrorActionPreference = 'Stop'
$repoRoot = $PSScriptRoot
$versionFile = Join-Path $repoRoot 'VERSION'
$engineDir = Join-Path $repoRoot 'engine'
$ruffleDir = Join-Path $engineDir 'ruffle'
$targetDir = Join-Path $engineDir 'target'
$distDir = Join-Path $repoRoot 'dist'
$distRuntime = Join-Path $distDir 'runtime'
$grimRelease = Join-Path $repoRoot 'grim\bin\x64\Release'

function Update-FileIfChanged {
    param([string]$Path, [string]$NewContent)
    if (-not (Test-Path $Path)) { return $false }
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    $oldContent = [System.IO.File]::ReadAllText($Path, $utf8NoBom)
    if ($oldContent -ceq $NewContent) { return $false }
    [System.IO.File]::WriteAllText($Path, $NewContent, $utf8NoBom)
    return $true
}

# 0. Resolve & sync single-source version across C#, Rust engine, PE metadata, and manifest
if ([string]::IsNullOrWhiteSpace($Version)) {
    if (-not (Test-Path $versionFile)) {
        throw "VERSION file not found at $versionFile. Pass -Version X.Y.Z or create VERSION."
    }
    $Version = (Get-Content $versionFile -Raw).Trim()
}
$cleanVer = $Version.Trim().TrimStart('v', 'V')
if ($cleanVer -notmatch '^\d+\.\d+\.\d+$') {
    throw "Invalid version '$Version'. Expected semantic version X.Y.Z (e.g. 1.0.0)."
}
$assemblyVer = "$cleanVer.0"
$todayDate = (Get-Date).ToString('dd-MM-yyyy')

Write-Host "=== Syncing GrimCodex Ruffle version -> v$cleanVer ==="
$null = Update-FileIfChanged $versionFile "$cleanVer`n"

$assemblyInfoPath = Join-Path $repoRoot 'grim\Properties\AssemblyInfo.cs'
if (Test-Path $assemblyInfoPath) {
    $c = [System.IO.File]::ReadAllText($assemblyInfoPath)
    $c = $c -replace '\[assembly: AssemblyVersion\("[^"]+"\)', "[assembly: AssemblyVersion(`"$assemblyVer`")"
    $c = $c -replace '\[assembly: AssemblyFileVersion\("[^"]+"\)', "[assembly: AssemblyFileVersion(`"$assemblyVer`")"
    $null = Update-FileIfChanged $assemblyInfoPath $c
}

$codexMgrPath = Join-Path $repoRoot 'grim\Grimoire\Tools\CodexBankManager.cs'
if (Test-Path $codexMgrPath) {
    $c = [System.IO.File]::ReadAllText($codexMgrPath)
    $c = $c -replace 'public const string CURRENT_APP_VERSION = "[^"]+";', "public const string CURRENT_APP_VERSION = `"$cleanVer`";"
    $null = Update-FileIfChanged $codexMgrPath $c
}

$programCsPath = Join-Path $repoRoot 'grim\Grimoire\Program.cs'
if (Test-Path $programCsPath) {
    $c = [System.IO.File]::ReadAllText($programCsPath)
    $c = $c -replace 'public static readonly string Version = "[^"]+";', "public static readonly string Version = `"v$cleanVer`";"
    if ($SyncReleaseDate -or $PSBoundParameters.ContainsKey('Version')) {
        $c = $c -replace 'public static readonly string ReleaseDate = "[^"]+";', "public static readonly string ReleaseDate = `"$todayDate`";"
    }
    $null = Update-FileIfChanged $programCsPath $c
}

$grimcodexRsPath = Join-Path $ruffleDir 'desktop\src\grimcodex.rs'
if (Test-Path $grimcodexRsPath) {
    $c = [System.IO.File]::ReadAllText($grimcodexRsPath)
    $c = $c -replace 'pub const VERSION: &str = "[^"]+";', "pub const VERSION: &str = `"$cleanVer`";"
    $null = Update-FileIfChanged $grimcodexRsPath $c
}

$desktopCargoPath = Join-Path $ruffleDir 'desktop\Cargo.toml'
if (Test-Path $desktopCargoPath) {
    $c = [System.IO.File]::ReadAllText($desktopCargoPath)
    $c = $c -replace 'ProductVersion = "[^"]+"', "ProductVersion = `"$cleanVer`""
    $c = $c -replace 'FileVersion = "[^" ]+ \(([^)]+)\)"', "FileVersion = `"$cleanVer (`$1)`""
    $null = Update-FileIfChanged $desktopCargoPath $c
}

# Note: grim\CodexBank\manifest.json's `app_version` is intentionally NOT bumped here.
# GitHub Actions (release.yml) updates `app_version` together with the newly built
# `engine_dll_sha256` ONLY after GitHub Release artifacts are published, preventing
# users from receiving a premature update prompt while CI is still building.

Get-Process -Name "GrimCodex Ruffle", "grimcodex-engine", "ruffle-engine" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

# 1. Build Ruffle runtime engine (x64 Rust) -> runtime\grimcodex-engine.exe
if (-not $SkipEngine) {
    if (-not (Test-Path $ruffleDir)) {
        throw "Engine source not found at $ruffleDir."
    }

    $rustVersion = (Get-Content (Join-Path $engineDir 'RUST_VERSION') -Raw).Trim()

    $portableJdk = Join-Path $env:LOCALAPPDATA 'Programs\temurin-21'
    if (Test-Path (Join-Path $portableJdk 'bin\javac.exe')) {
        $env:JAVA_HOME = $portableJdk
        $env:PATH = "$(Join-Path $portableJdk 'bin');$env:PATH"
    }

    $flags = @(
        '-Ctarget-feature=+crt-static',
        '-Ctarget-cpu=x86-64',
        "--remap-path-prefix=$ruffleDir=ruffle",
        "--remap-path-prefix=$env:USERPROFILE=home"
    )
    if ($env:CARGO_HOME) { $flags += "--remap-path-prefix=$env:CARGO_HOME=cargo" }
    if ($UsePgo) {
        $pgoOut = Join-Path $engineDir 'pgo-extracted'
        Expand-Archive -Force (Join-Path $engineDir 'pgo\aqw.profdata.zip') $pgoOut
        $flags += "-Cprofile-use=$(Join-Path $pgoOut 'aqw.profdata')"
    }

    Remove-Item Env:RUSTFLAGS -ErrorAction SilentlyContinue
    $env:CARGO_ENCODED_RUSTFLAGS = $flags -join ([char]0x1f)
    $env:CARGO_TARGET_DIR = $targetDir

    Write-Host "=== Building GrimCodex Ruffle Engine DLL v$cleanVer (toolchain=$rustVersion, profile=$Profile) ==="
    Push-Location $ruffleDir
    try {
        & cargo "+$rustVersion" build --locked --package ruffle_desktop --lib --profile $Profile
        if ($LASTEXITCODE -ne 0) { throw "cargo build failed ($LASTEXITCODE)" }
    } finally {
        Pop-Location
    }
}

$builtEngine = Join-Path $targetDir "$Profile\grimcodex_engine.dll"
if (-not (Test-Path $builtEngine)) {
    throw "Built engine DLL not found at $builtEngine."
}

# 2. Build Loader SWF (if AdobeAIRSDK + Java present) and Skua runner before Grimoire embeds them
$skuaTool = Join-Path $repoRoot 'scripts\skua-runtime.ps1'
$loaderTool = Join-Path $repoRoot 'scripts\build-loader.ps1'
$mxmlcJar = Join-Path $repoRoot 'AdobeAIRSDK\apache-flex-sdk-4.16.1-bin\lib\mxmlc.jar'
if (-not $SkipApp) {
    if ((Test-Path $loaderTool) -and (Test-Path $mxmlcJar)) {
        Write-Host "=== Building Loader\grimoire.swf from AS3 source ==="
        & powershell -ExecutionPolicy Bypass -File $loaderTool
        if ($LASTEXITCODE -ne 0) { throw "loader SWF build failed ($LASTEXITCODE)" }
    }

    & $skuaTool -Build -Destination $distDir
    if ($LASTEXITCODE -ne 0) { throw "skua-runtime build failed ($LASTEXITCODE)" }

    Write-Host "=== Building GrimCodex Ruffle.exe (x64) v$cleanVer ==="
    & powershell -ExecutionPolicy Bypass -File (Join-Path $repoRoot 'grim\build.ps1') -Configuration Release -Platform x64
    if ($LASTEXITCODE -ne 0) { throw "grim build failed ($LASTEXITCODE)" }
}

# 3. Assemble unified 1-folder distribution in dist\
Write-Host "=== Assembling unified app in $distDir ==="
New-Item -ItemType Directory -Force $distDir, $distRuntime, (Join-Path $distDir 'Loader'), (Join-Path $distDir 'Resources') | Out-Null

Copy-Item -Force $builtEngine (Join-Path $distRuntime 'grimcodex_engine.dll')
Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $distRuntime 'grimcodex-engine.exe')
Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $distRuntime 'ruffle-engine.exe')
New-Item -ItemType Directory -Force (Join-Path $grimRelease 'runtime') | Out-Null
Copy-Item -Force $builtEngine (Join-Path $grimRelease 'runtime\grimcodex_engine.dll')
Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $grimRelease 'runtime\grimcodex-engine.exe')
Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $grimRelease 'runtime\ruffle-engine.exe')

$appFiles = @(
    'GrimCodex Ruffle.exe',
    'GrimCodex Ruffle.exe.config',
    'ClientConfig.cfg',
    'config.cfg',
    'PinnedQuests.json'
)
foreach ($f in $appFiles) {
    $src = Join-Path $grimRelease $f
    if (Test-Path $src) { Copy-Item -Force $src (Join-Path $distDir $f) }
}
Copy-Item -Force (Join-Path $grimRelease 'Loader\*') (Join-Path $distDir 'Loader') -Recurse -ErrorAction SilentlyContinue
Copy-Item -Force (Join-Path $grimRelease 'Resources\*') (Join-Path $distDir 'Resources') -Recurse -ErrorAction SilentlyContinue

# Bundle AutoAttackRules JSON presets into dist\AutoAttackRules\
$autoRulesSrc = Join-Path $repoRoot 'grim\AutoAttackRules'
$autoRulesDest = Join-Path $distDir 'AutoAttackRules'
if (Test-Path $autoRulesSrc) {
    if (Test-Path $autoRulesDest) { Remove-Item -Recurse -Force $autoRulesDest }
    New-Item -ItemType Directory -Force $autoRulesDest | Out-Null
    Copy-Item -Path (Join-Path $autoRulesSrc '*') -Destination $autoRulesDest -Recurse -Force
}

# Bundle CodexBank bot scripts into dist\Bots\CodexBank\ (excluding manifest.json)
$codexBankSrc = Join-Path $repoRoot 'grim\CodexBank'
$codexBankDest = Join-Path $distDir 'Bots\CodexBank'
if (Test-Path $codexBankSrc) {
    if (Test-Path $codexBankDest) { Remove-Item -Recurse -Force $codexBankDest }
    New-Item -ItemType Directory -Force $codexBankDest | Out-Null
    Get-ChildItem -Path $codexBankSrc -Force | Where-Object { $_.Name -ne 'manifest.json' } | ForEach-Object {
        Copy-Item -Path $_.FullName -Destination $codexBankDest -Recurse -Force
    }
}

# Bundle in-game chat emojis into dist\data\emoji\ (and keep data\emoji\index.json synced)
$emojiSrc = Join-Path $repoRoot 'data\emoji'
$emojiDest = Join-Path $distDir 'data\emoji'
if (Test-Path $emojiSrc) {
    $emojiFiles = Get-ChildItem -Path $emojiSrc -File | Where-Object { $_.Extension -in '.gif', '.png' } | Sort-Object Name
    $indexEntries = @()
    foreach ($ef in $emojiFiles) {
        $hash = (Get-FileHash -Algorithm SHA256 -Path $ef.FullName).Hash.ToLowerInvariant()
        $indexEntries += [ordered]@{
            name   = $ef.Name
            sha256 = $hash
            size   = $ef.Length
        }
    }
    $indexJson = ([ordered]@{ files = $indexEntries } | ConvertTo-Json -Depth 4).Replace("`r`n", "`n") + "`n"
    $indexPath = Join-Path $emojiSrc 'index.json'
    if (Test-Path $indexPath) {
        $null = Update-FileIfChanged $indexPath $indexJson
    } else {
        $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
        [System.IO.File]::WriteAllText($indexPath, $indexJson, $utf8NoBom)
    }

    New-Item -ItemType Directory -Force $emojiDest | Out-Null
    foreach ($ef in $emojiFiles) {
        Copy-Item -Path $ef.FullName -Destination (Join-Path $emojiDest $ef.Name) -Force
    }
    Copy-Item -Path $indexPath -Destination (Join-Path $emojiDest 'index.json') -Force
}

# 4. Optional: package GitHub Release artifacts (1-folder zip + standalone exe + engine zip)
if ($PackageRelease) {
    $outDir = Join-Path $repoRoot 'release-artifacts'
    $stageRoot = Join-Path $outDir '_stage'
    $stageAppDir = Join-Path $stageRoot 'GrimCodex Ruffle'
    if (Test-Path $outDir) { Remove-Item -Recurse -Force $outDir }
    New-Item -ItemType Directory -Force $stageAppDir | Out-Null

    Write-Host "=== Packaging release artifacts in $outDir ==="
    foreach ($f in $appFiles) {
        $src = Join-Path $distDir $f
        if (Test-Path $src) { Copy-Item -Force $src (Join-Path $stageAppDir $f) }
    }
    foreach ($dirName in @('Loader', 'Resources', 'AutoAttackRules')) {
        $srcDir = Join-Path $distDir $dirName
        if (Test-Path $srcDir) { Copy-Item -Path $srcDir -Destination (Join-Path $stageAppDir $dirName) -Recurse -Force }
    }
    if (Test-Path $codexBankDest) {
        New-Item -ItemType Directory -Force (Join-Path $stageAppDir 'Bots') | Out-Null
        Copy-Item -Path $codexBankDest -Destination (Join-Path $stageAppDir 'Bots\CodexBank') -Recurse -Force
    }
    if (Test-Path $emojiDest) {
        New-Item -ItemType Directory -Force (Join-Path $stageAppDir 'data') | Out-Null
        Copy-Item -Path $emojiDest -Destination (Join-Path $stageAppDir 'data\emoji') -Recurse -Force
    }

    # Never include the user's runtime folder, caches or old runner backups wholesale.
    New-Item -ItemType Directory -Force "$stageAppDir\runtime" | Out-Null
    Copy-Item -LiteralPath "$distRuntime\grimcodex_engine.dll" -Destination "$stageAppDir\runtime"
    & $skuaTool -Destination $stageAppDir -Source $distDir -Archive "$outDir\Updater-Only-Skua.zip"

    $fullZip = Join-Path $outDir "GrimCodex-Ruffle-v$cleanVer-win64.zip"
    Compress-Archive -Path $stageAppDir -DestinationPath $fullZip -CompressionLevel Optimal -Force

    $standaloneExe = Join-Path $outDir 'Updater-Only-App.exe'
    Copy-Item -Force (Join-Path $distDir 'GrimCodex Ruffle.exe') $standaloneExe

    $engineDll = Join-Path $distRuntime 'grimcodex_engine.dll'
    $engineZip = Join-Path $outDir 'Updater-Only-Engine.zip'
    Compress-Archive -Path $engineDll -DestinationPath $engineZip -CompressionLevel Optimal -Force

    $engineHash = (Get-FileHash -Algorithm SHA256 -Path $engineDll).Hash
    Set-Content -Path (Join-Path $outDir 'engine-sha256.txt') -Value $engineHash -NoNewline -Encoding ASCII

    Remove-Item -Recurse -Force $stageRoot
    Write-Host "Packaged:"
    Write-Host "  - $fullZip"
    Write-Host "  - $standaloneExe"
    Write-Host "  - $engineZip (SHA256: $engineHash)"
}

Write-Host ""
Write-Host "Build complete (v$cleanVer)! Run:"
Write-Host "  $(Join-Path $distDir 'GrimCodex Ruffle.exe')"
