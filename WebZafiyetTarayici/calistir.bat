@echo off
cd /d "%~dp0"
dotnet build TestSitesi || goto son
dotnet build WebZafiyetTarayici || goto son
start "TestSitesi" dotnet run --project TestSitesi --no-launch-profile --urls http://localhost:3000
set sayac=0
:bekle
timeout /t 2 >nul
set /a sayac+=1
if %sayac% gtr 30 goto son
curl -s -o nul http://localhost:3000 || goto bekle
dotnet run --project WebZafiyetTarayici -- http://localhost:3000
:son
pause
