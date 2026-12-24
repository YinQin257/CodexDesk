param()
$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $compiler /nologo /target:winexe /codepage:65001 /win32icon:Packaging\CodexDesk.ico /out:CodexDesk.exe /r:System.Net.Http.dll /r:System.Web.Extensions.dll Desk.cs Location.cs Dashboard.cs Tray.cs Commands.cs
if($LASTEXITCODE){throw "UI build failed"}
& $compiler /nologo /target:exe /define:CLI /codepage:65001 /win32icon:Packaging\CodexDesk.ico /out:codexdesk-cli.exe /r:System.Net.Http.dll /r:System.Web.Extensions.dll Desk.cs Location.cs Dashboard.cs Tray.cs Commands.cs
exit $LASTEXITCODE
