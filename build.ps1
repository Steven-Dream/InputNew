[CmdletBinding()]
param(
    [switch]$Test,
    [switch]$Package,
    [switch]$VerifyPackage
)

$ErrorActionPreference = 'Stop'

function Test-InputNewPackage {
    param([string]$Archive, [string]$Binary, [string]$Version)
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $filename = Split-Path -Leaf $Archive
    $digest = (Get-FileHash -LiteralPath $Archive -Algorithm SHA256).Hash.ToLowerInvariant()
    $checksum = (Get-Content -Raw -LiteralPath "$Archive.sha256").Trim()
    if ($checksum -ne "$digest  $filename") { throw 'ZIP checksum or filename mismatch' }
    $expected = @{
        'InputNew.exe' = $Binary
        'LICENSE' = Join-Path $PSScriptRoot 'LICENSE'
        'GUIDE.md' = Join-Path $PSScriptRoot 'docs\GUIDE.md'
    }
    $guide = Get-Content -LiteralPath $expected['GUIDE.md'] -TotalCount 1 -Encoding UTF8
    $fileInfo = (Get-Item -LiteralPath $Binary).VersionInfo
    if ($guide -ne "# InputNew $Version" -or $fileInfo.FileVersion -ne "$Version.0" -or
        $fileInfo.ProductVersion -ne $Version -or $filename -cne "InputNew-$Version-win-x64.zip") {
        throw 'Guide, binary and package versions must match'
    }
    $reader = [IO.Compression.ZipFile]::OpenRead($Archive)
    try {
        if ($reader.Entries.Count -ne $expected.Count) { throw 'Unexpected ZIP entry count' }
        foreach ($key in $expected.Keys) {
            $entry = $reader.GetEntry($key)
            $source = Get-Item -LiteralPath $expected[$key]
            if (!$entry -or $entry.Length -ne $source.Length) { throw "Missing or invalid entry: $key" }
            $stream = $entry.Open()
            try { $inside = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
            finally { $stream.Dispose() }
            if ($inside -ne (Get-FileHash -LiteralPath $source.FullName).Hash) {
                throw "Packaged file differs from build: $key"
            }
        }
    } finally { $reader.Dispose() }
    Write-Host "Verified $filename (SHA256 $digest)"
}

if ($VerifyPackage -and ($Test -or $Package)) { throw 'Use -VerifyPackage alone' }
Push-Location -LiteralPath $PSScriptRoot
try {
    $output = Join-Path $PSScriptRoot 'dist'
    $exe = Join-Path $output 'InputNew.exe'
    $dest = Join-Path $PSScriptRoot 'artifacts'
    if ($VerifyPackage) {
        $version = (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
        Test-InputNewPackage (Join-Path $dest "InputNew-$version-win-x64.zip") $exe $version
        return
    }
    $net = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $compiler = Join-Path $net 'csc.exe'
    if (!(Test-Path -LiteralPath $compiler)) {
        throw 'Install the Windows x64 .NET Framework 4.8 runtime before building.'
    }
    $refs = 'PresentationCore','PresentationFramework','WindowsBase' |
        ForEach-Object { "/r:$net\WPF\$_.dll" }
    $sources = Get-ChildItem -Path 'src\*.cs','tests\*.cs' |
        Sort-Object Name | ForEach-Object { $_.FullName }
    New-Item -ItemType Directory -Path $output -Force | Out-Null
    & $compiler /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ "/out:$exe" `
        /win32manifest:src\app.manifest /win32icon:assets\InputNew.ico /resource:src\Main.xaml,Main.xaml `
        /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.dll /r:System.Core.dll $refs $sources
    if ($LASTEXITCODE -ne 0) { throw 'C# compilation failed' }
    Write-Host "Built $exe"
    if ($Test -or $Package) {
        $process = Start-Process -FilePath $exe -WindowStyle Hidden -ArgumentList '--test' -PassThru
        if (!$process.WaitForExit(90000)) { throw 'Test timeout' }
        $report = Join-Path $output 'tests\result.txt'
        if ($process.ExitCode -ne 0) {
            if (Test-Path -LiteralPath $report) { Get-Content $report -Encoding UTF8 }
            throw 'Self-tests failed'
        }
        Write-Host "Tests passed. Report: $report"
    }
    if ($Package) {
        $version = (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
        $stage = Join-Path $output 'package'
        New-Item -ItemType Directory -Path $stage,$dest -Force | Out-Null
        $zip = Join-Path $stage "InputNew-$version-win-x64.zip"
        # Explicit allowlist: never ship live configuration, captures, or backups.
        Compress-Archive -LiteralPath @($exe,'LICENSE','docs\GUIDE.md') -DestinationPath $zip -Force
        $digest = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
        "$digest  $(Split-Path -Leaf $zip)" | Set-Content -Encoding ASCII -LiteralPath "$zip.sha256"
        Test-InputNewPackage $zip $exe $version
        $final = Join-Path $dest (Split-Path -Leaf $zip)
        Copy-Item -LiteralPath $zip -Destination $final -Force
        Copy-Item -LiteralPath "$zip.sha256" -Destination "$final.sha256" -Force
        Test-InputNewPackage $final $exe $version
        Write-Host "Created $final"
    }
} finally {
    Pop-Location
}