# Builds KeyClickPro.exe from source (Windows + .NET Framework 4 required)
# Usage: powershell -ExecutionPolicy Bypass -File build.ps1
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $repo 'src'
$out = Join-Path $repo 'build'
New-Item -ItemType Directory -Force -Path $out | Out-Null

# .NET Framework 4 C# compiler (ships with Windows)
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'C# compiler (csc.exe) not found' }

# 1) resource packer
& $csc /nologo /target:exe /out:"$out\MakeRes.exe" "$src\MakeRes.cs"
if ($LASTEXITCODE -ne 0) { throw 'MakeRes compile failed' }

# 2) embed all sounds from sounds/ into packs.resources
& "$out\MakeRes.exe" (Join-Path $repo 'sounds') (Join-Path $out 'packs.resources')
if ($LASTEXITCODE -ne 0) { throw 'Resource packing failed' }

# 3) main app
$iconPath = Join-Path $repo 'keyclick.ico'
$iconArg = @()
if (Test-Path $iconPath) { $iconArg = @('/win32icon:' + $iconPath) }
$resArg = "/resource:$out\packs.resources,KeyClickPro.packs.resources"
& $csc /nologo /target:winexe /out:"$out\KeyClickPro.exe" @iconArg /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Drawing.dll $resArg "$src\KeyClickPro.cs"
if ($LASTEXITCODE -ne 0) { throw 'KeyClickPro compile failed' }

# 4) smoke test (prints results to %TEMP%\keyclickpro-test.txt)
# Start-Process -Wait is required because this is a GUI-subsystem exe.
$testProc = Start-Process -FilePath "$out\KeyClickPro.exe" -ArgumentList '--test' -Wait -PassThru
if ($testProc.ExitCode -ne 0) { throw "Smoke test failed with exit code $($testProc.ExitCode)" }
$logPath = Join-Path $env:TEMP 'keyclickpro-test.txt'
if (-not (Test-Path $logPath)) { throw "Smoke test log not found: $logPath" }
Get-Content $logPath
Write-Output "BUILD OK -> $out\KeyClickPro.exe"
