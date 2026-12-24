param([Parameter(Mandatory=$true)][string]$WixBin)
$ErrorActionPreference='Stop'
$WixBin=(Resolve-Path -LiteralPath $WixBin).Path
Set-Location $PSScriptRoot
$stage=Join-Path $env:TEMP ('CodexDesk-'+[guid]::NewGuid())
New-Item -ItemType Directory -Path $stage | Out-Null
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $compiler /nologo /target:winexe /codepage:65001 /define:INSTALLED /win32icon:CodexDesk.ico "/out:$stage\CodexDesk.exe" /r:System.Net.Http.dll /r:System.Web.Extensions.dll ..\Desk.cs ..\Location.cs ..\Dashboard.cs ..\Tray.cs ..\Commands.cs
if($LASTEXITCODE){throw "UI build failed"}
& $compiler /nologo /target:exe /define:CLI /codepage:65001 /define:INSTALLED /win32icon:CodexDesk.ico "/out:$stage\codexdesk-cli.exe" /r:System.Net.Http.dll /r:System.Web.Extensions.dll ..\Desk.cs ..\Location.cs ..\Dashboard.cs ..\Tray.cs ..\Commands.cs
if($LASTEXITCODE){throw 'C# compile failed'}
& "$WixBin\candle.exe" -nologo "-dStage=$stage" -out "$stage\Setup.wixobj" Setup.wxs
if($LASTEXITCODE){throw 'WiX compile failed'}
& "$WixBin\light.exe" -nologo -sval -spdb -out ..\CodexDesk-1.3.0.msi "$stage\Setup.wixobj"
if($LASTEXITCODE){throw 'WiX link failed'}
Write-Output $stage
