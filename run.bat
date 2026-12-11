@echo off
setlocal
rem Starts the dev build of Teluza Pets.
set EXE=%~dp0bin\Release\net6.0-windows\TeluzaPets.exe
if not exist "%EXE%" (
    call "%~dp0build.bat"
    if errorlevel 1 exit /b 1
)
start "" "%EXE%"
