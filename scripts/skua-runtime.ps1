[CmdletBinding()]
param([string]$Destination, [string]$VerifyZip, [switch]$FullPackage,
      [string]$Archive, [string]$Source, [string]$DotnetRoot = $env:DOTNET_ROOT)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
if (!$DotnetRoot) { $DotnetRoot = "$env:ProgramFiles\dotnet" }
$vendor = Join-Path $PSScriptRoot '..\vendor\skua'
$files = Get-Content "$vendor\files.json" -Raw | ConvertFrom-Json
$zip = $null
$bundle = $null
function Open-Asset($container, $path) {
    $entry = $container.GetEntry($path)
    if (!$entry) { $entry = $container.GetEntry($path.Replace('/', '\')) }
    if (!$entry) { throw "Missing asset: $path" }
    return $entry.Open()
}
try {
    if ($VerifyZip) {
        $zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $VerifyZip).Path)
    } else {
        if (!$Destination) { throw 'Specify Destination or VerifyZip' }
        $bundle = [IO.Compression.ZipFile]::OpenRead("$vendor\bootstrap.zip")
        if ($Archive) {
            $zip = [IO.Compression.ZipFile]::Open([IO.Path]::GetFullPath($Archive), [IO.Compression.ZipArchiveMode]::Create)
        }
    }
    foreach ($file in $files) {
        $name = $file.path
        if ($name -notmatch '^(runtime/skua-runner/[\w.-]+\.(dll|exe|json)|Skua/Bundled/scripts\.json)$') { throw "Unexpected file $name" }
        if ($VerifyZip) {
            if ($FullPackage) { $name = 'GrimCodex Ruffle/' + $name }
            $stream = Open-Asset $zip $name
        } else {
            $target = Join-Path $Destination $name
            if ($Source) {
                $stream = [IO.File]::OpenRead((Join-Path $Source $name))
            } elseif (!$file.dotnet) {
                # The original bootstrap archive uses the old catalog path.
                $entryName = if ($name -eq 'Skua/Bundled/scripts.json') { 'Scripts/Skua/scripts.json' } else { $name }
                $stream = Open-Asset $bundle $entryName
            } else {
                $frameworkFile = Join-Path $DotnetRoot $file.dotnet
                if (!(Test-Path -LiteralPath $frameworkFile)) {
                    if (!(Test-Path -LiteralPath $target)) { throw "Install x64 .NET SDK 8.0.413 or set DOTNET_ROOT. Missing $frameworkFile" }
                    $frameworkFile = $target
                }
                $stream = [IO.File]::OpenRead($frameworkFile)
            }
        }
        $buf = New-Object IO.MemoryStream
        try {
            try { $stream.CopyTo($buf) } finally { $stream.Dispose() }
            $buf.Position = 0
            if ($buf.Length -ne $file.size -or (Get-FileHash -InputStream $buf -Algorithm SHA256).Hash -ne $file.sha256) {
                throw "Skua SHA-256 mismatch: $name"
            }
            if (!$VerifyZip) {
                if (!(Test-Path -LiteralPath $target) -or (Get-FileHash -LiteralPath $target).Hash -ne $file.sha256) {
                    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
                    [IO.File]::WriteAllBytes($target, $buf.ToArray())
                }
                if ($zip) {
                    $output = $zip.CreateEntry($name).Open()
                    try { $buf.WriteTo($output) } finally { $output.Dispose() }
                }
            }
        } finally { $buf.Dispose() }
    }
    Write-Host "Skua: verified $($files.Count) files"
} finally {
    if ($bundle) { $bundle.Dispose() }
    if ($zip) { $zip.Dispose() }
}
