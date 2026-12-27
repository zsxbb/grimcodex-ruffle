[CmdletBinding()]
param(
    [switch]$Build,
    [string]$Destination,
    [string]$VerifyZip,
    [switch]$FullPackage,
    [string]$Archive,
    [string]$Source
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$repoRoot = Split-Path $PSScriptRoot -Parent
$vendor = Join-Path $repoRoot 'vendor\skua'
$filesJsonPath = Join-Path $vendor 'files.json'
$catalogSrc = Join-Path $vendor 'scripts.json'
$runnerProj = Join-Path $repoRoot 'skua-runner\CodexSkuaRunner\CodexSkuaRunner.csproj'
$allowedPattern = '^(runtime/skua-runner/[\w.-]+\.(dll|exe|json)|Skua/Bundled/scripts\.json)$'

function Open-Asset($container, $path) {
    $entry = $container.GetEntry($path)
    if (!$entry) { $entry = $container.GetEntry($path.Replace('/', '\')) }
    if (!$entry) { throw "Missing asset: $path" }
    return $entry.Open()
}

if ($Build) {
    if (!$Destination) { throw 'Specify -Destination with -Build' }
    if (!(Test-Path -LiteralPath $runnerProj)) { throw "Missing Skua runner project: $runnerProj" }
    if (!(Test-Path -LiteralPath $catalogSrc)) { throw "Missing bundled Skua catalog: $catalogSrc" }

    $stage = Join-Path ([IO.Path]::GetTempPath()) ("skua-pub-" + [Guid]::NewGuid().ToString('N'))
    try {
        Write-Host '=== Building CodexSkuaRunner (net8.0-windows win-x64 self-contained) ==='
        & dotnet publish $runnerProj -c Release -r win-x64 --self-contained true -o $stage -v q --nologo
        if ($LASTEXITCODE -ne 0) { throw "dotnet publish CodexSkuaRunner failed ($LASTEXITCODE)" }

        $runnerDest = Join-Path $Destination 'runtime\skua-runner'
        if (Test-Path -LiteralPath $runnerDest) { Remove-Item -Recurse -Force -LiteralPath $runnerDest }
        New-Item -ItemType Directory -Force -Path $runnerDest | Out-Null

        $published = Get-ChildItem -LiteralPath $stage -File |
            Where-Object { $_.Extension -in @('.dll', '.exe', '.json') } |
            Sort-Object Name

        $inventory = New-Object System.Collections.Generic.List[object]
        foreach ($item in $published) {
            $relPath = "runtime/skua-runner/$($item.Name)"
            if ($relPath -notmatch $allowedPattern) { throw "Unexpected runner file: $relPath" }
            $targetPath = Join-Path $runnerDest $item.Name
            Copy-Item -LiteralPath $item.FullName -Destination $targetPath -Force
            $hash = (Get-FileHash -LiteralPath $targetPath -Algorithm SHA256).Hash
            $inventory.Add([ordered]@{
                path   = $relPath
                size   = $item.Length
                sha256 = $hash
            })
        }

        $catalogDest = Join-Path $Destination 'Skua\Bundled\scripts.json'
        New-Item -ItemType Directory -Force -Path (Split-Path $catalogDest -Parent) | Out-Null
        Copy-Item -LiteralPath $catalogSrc -Destination $catalogDest -Force
        $catItem = Get-Item -LiteralPath $catalogDest
        $catHash = (Get-FileHash -LiteralPath $catalogDest -Algorithm SHA256).Hash
        $inventory.Add([ordered]@{
            path   = 'Skua/Bundled/scripts.json'
            size   = $catItem.Length
            sha256 = $catHash
        })

        $sorted = @($inventory | Sort-Object { $_.path })
        $json = ($sorted | ConvertTo-Json -Depth 4).Replace("`r`n", "`n") + "`n"
        $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
        $existing = if (Test-Path -LiteralPath $filesJsonPath) { [IO.File]::ReadAllText($filesJsonPath) } else { $null }
        if ($existing -ne $json) {
            [IO.File]::WriteAllText($filesJsonPath, $json, $utf8NoBom)
        }
        Write-Host "Skua: built and indexed $($sorted.Count) files"
    } finally {
        if (Test-Path -LiteralPath $stage) { Remove-Item -Recurse -Force -LiteralPath $stage }
    }
    return
}

$files = Get-Content -LiteralPath $filesJsonPath -Raw | ConvertFrom-Json
$zip = $null
try {
    if ($VerifyZip) {
        $zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $VerifyZip).Path)
        if (!$FullPackage -and $zip.Entries.Count -ne $files.Count) {
            throw "Skua archive entry count mismatch: expected $($files.Count), got $($zip.Entries.Count)"
        }
    } else {
        if (!$Destination -or !$Source) { throw 'Specify -Build, -VerifyZip, or both -Destination and -Source' }
        if ($Archive) {
            $archivePath = [IO.Path]::GetFullPath($Archive)
            if (Test-Path -LiteralPath $archivePath) { Remove-Item -Force -LiteralPath $archivePath }
            $zip = [IO.Compression.ZipFile]::Open($archivePath, [IO.Compression.ZipArchiveMode]::Create)
        }
    }

    foreach ($file in $files) {
        $name = $file.path
        if ($name -notmatch $allowedPattern) { throw "Unexpected file $name" }
        if ($VerifyZip) {
            $entryName = if ($FullPackage) { 'GrimCodex Ruffle/' + $name } else { $name }
            $stream = Open-Asset $zip $entryName
        } else {
            $srcPath = Join-Path $Source $name
            if (!(Test-Path -LiteralPath $srcPath)) { throw "Missing source Skua asset: $srcPath" }
            $stream = [IO.File]::OpenRead($srcPath)
        }

        $buf = New-Object IO.MemoryStream
        try {
            try { $stream.CopyTo($buf) } finally { $stream.Dispose() }
            $buf.Position = 0
            if ($buf.Length -ne $file.size -or (Get-FileHash -InputStream $buf -Algorithm SHA256).Hash -ne $file.sha256) {
                throw "Skua SHA-256 mismatch: $name"
            }
            if (!$VerifyZip) {
                $target = Join-Path $Destination $name
                if (!(Test-Path -LiteralPath $target) -or (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $file.sha256) {
                    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
                    [IO.File]::WriteAllBytes($target, $buf.ToArray())
                }
                if ($zip) {
                    $output = $zip.CreateEntry($name).Open()
                    try { $buf.WriteTo($output) } finally { $output.Dispose() }
                }
            }
        } finally {
            $buf.Dispose()
        }
    }
    Write-Host "Skua: verified $($files.Count) files"
} finally {
    if ($zip) { $zip.Dispose() }
}
