@echo off
setlocal
set DOTNET=%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe
if not exist "%DOTNET%" set DOTNET=dotnet

echo Building Teluza Pets...
"%DOTNET%" build "%~dp0TeluzaPets.csproj" -c Release
if errorlevel 1 (
    echo.
    echo Build failed.
    pause
    exit /b 1
)
echo.
echo Built: %~dp0bin\Release\net6.0-windows\TeluzaPets.exe
