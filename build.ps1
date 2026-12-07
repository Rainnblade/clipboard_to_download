# Builds bin\ClipboardToDownload.exe using the C# compiler that ships with Windows.
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$root = $PSScriptRoot
New-Item -ItemType Directory -Force -Path (Join-Path $root 'bin') | Out-Null
& $csc /nologo /target:winexe /optimize+ `
    /out:"$(Join-Path $root 'bin\ClipboardToDownload.exe')" `
    /reference:System.Windows.Forms.dll /reference:System.Drawing.dll `
    (Join-Path $root 'src\ClipboardToDownload.cs')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "Built bin\ClipboardToDownload.exe"
