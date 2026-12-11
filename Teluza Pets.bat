@echo off
rem Launch Teluza Pets from anywhere. Runs quietly in the background (tray icon).
if exist "%~dp0publish\TeluzaPets.exe" (
    start "" "%~dp0publish\TeluzaPets.exe" %*
) else (
    start "" "%~dp0bin\Release\net6.0-windows\TeluzaPets.exe" %*
)
