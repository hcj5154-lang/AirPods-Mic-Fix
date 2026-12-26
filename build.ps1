#requires -Version 5.1
param([switch] $SkipTests)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The 64-bit .NET Framework C# compiler is required. Build on 64-bit Windows with .NET Framework 4.x installed.'
}

function Invoke-CSharpBuild {
    param([string[]] $Arguments)
    & $compiler /nologo /langversion:5 /optimize+ /codepage:65001 /r:System.Drawing.dll /r:System.Windows.Forms.dll @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "The C# compiler exited with code $LASTEXITCODE."
    }
}

Push-Location -LiteralPath $PSScriptRoot
try {
    New-Item -ItemType Directory -Path 'dist' -Force | Out-Null
    $app = 'dist\AirPodsMicFix.exe'
    $archive = 'dist\AirPodsMicFix-windows.zip'

    Invoke-CSharpBuild -Arguments @(
        '/target:winexe', '/main:AirPodsTray', '/win32icon:assets\app.ico', "/out:$app",
        'src\*.cs'
    )

    if (-not $SkipTests) {
        $tests = 'dist\AirPodsMicFix.Tests.exe'
        Invoke-CSharpBuild -Arguments @(
            '/target:exe', '/main:Tests', "/out:$tests", 'src\*.cs', 'tests\*.cs'
        )
        try {
            & ".\$tests"
            if ($LASTEXITCODE -ne 0) {
                throw "Tests failed with exit code $LASTEXITCODE."
            }
        }
        finally {
            Remove-Item -LiteralPath $tests -Force
        }
    }

    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $file = [IO.File]::Open((Join-Path $PSScriptRoot $archive), [IO.FileMode]::Create)
    try {
        $zip = New-Object IO.Compression.ZipArchive($file, [IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($item in @($app, 'LICENSE', 'README.md', 'README.en.md', 'assets/icon.png')) {
                $name = if ($item -eq $app) { 'AirPodsMicFix.exe' } else { $item }
                [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                    $zip, (Join-Path $PSScriptRoot $item), $name) | Out-Null
            }
        } finally { $zip.Dispose() }
    } finally { $file.Dispose() }
    $checksums = foreach ($path in @($app, $archive)) {
        $digest = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
        '{0}  {1}' -f $digest, (Split-Path -Leaf $path)
    }
    Set-Content -LiteralPath 'dist\SHA256SUMS.txt' -Value $checksums -Encoding ASCII
    Write-Host 'Build complete. Files are in dist.'
    $checksums
}
finally {
    Pop-Location
}
