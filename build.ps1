[CmdletBinding()]
param(
    [switch]$Test,
    [switch]$Package
)

$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $net = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $compiler = Join-Path $net 'csc.exe'
    if (!(Test-Path -LiteralPath $compiler)) {
        throw 'Install the Windows x64 .NET Framework 4.8 runtime before building.'
    }
    $refs = 'PresentationCore','PresentationFramework','WindowsBase' |
        ForEach-Object { "/r:$net\WPF\$_.dll" }
    $sources = Get-ChildItem -Path 'src\*.cs','tests\*.cs' |
        Sort-Object Name | ForEach-Object { $_.FullName }
    $output = Join-Path $PSScriptRoot 'dist'
    New-Item -ItemType Directory -Path $output -Force | Out-Null
    $exe = Join-Path $output 'InputNew.exe'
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
        $dest = Join-Path $PSScriptRoot 'artifacts'
        New-Item -ItemType Directory -Path $dest -Force | Out-Null
        $zip = Join-Path $dest "InputNew-$version-win-x64.zip"
        # Explicit allowlist: never ship live configuration, captures, or backups.
        Compress-Archive -LiteralPath @($exe,'LICENSE','docs\GUIDE.md') -DestinationPath $zip -Force
        $digest = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
        "$digest  $(Split-Path -Leaf $zip)" | Set-Content -Encoding ASCII -LiteralPath "$zip.sha256"
        Write-Host "Created $zip"
    }
} finally {
    Pop-Location
}