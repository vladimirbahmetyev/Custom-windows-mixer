# Сборка установщика Windows: dist\SoundControl-Setup.exe
# Нужны: .NET 8 SDK и Inno Setup 6 (winget install Microsoft.DotNet.SDK.8 JRSoftware.InnoSetup)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$stage = Join-Path $root 'build\stage'
$csproj = Join-Path $root 'SoundControl\SoundControl.csproj'
$version = ([xml](Get-Content $csproj -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw 'Не нашёл <Version> в SoundControl.csproj' }

Write-Host "Сборка SoundControl $version"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }

# framework-dependent: нужен .NET Desktop Runtime 8+, зато установщик ~1 МБ
& dotnet publish $csproj -c Release -r win-x64 --self-contained false -o $stage -p:DebugType=none
if ($LASTEXITCODE) { throw "dotnet publish завершился с кодом $LASTEXITCODE" }

# компиляция установщика
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
  Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Не найден Inno Setup 6 (winget install JRSoftware.InnoSetup)' }
& $iscc /Q "/DAppVersion=$version" "/DStage=$stage" (Join-Path $root 'installer\windows\setup.iss')
if ($LASTEXITCODE) { throw "ISCC завершился с кодом $LASTEXITCODE" }

$out = Join-Path $root 'dist\SoundControl-Setup.exe'
Write-Host ("Готово: {0} ({1:N1} МБ)" -f $out, ((Get-Item $out).Length / 1MB))
