@echo off
setlocal
cd /d "%~dp0"
if not defined NADEVLAW_OPEN_BROWSER set "NADEVLAW_OPEN_BROWSER=1"
dotnet run --project "src\NaDevLaw.Editor\NaDevLaw.Editor.csproj" -- --urls http://127.0.0.1:5185 %*
endlocal
