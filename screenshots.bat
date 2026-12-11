@echo off
setlocal
rem Renders the Teluza Pets artwork: the app icon (icon-*.png, TeluzaPets.ico) and every window screenshot.
rem Usage: screenshots.bat [output folder]
set OUT=%1
if "%OUT%"=="" set OUT=%~dp0docs
set EXE=%~dp0publish\TeluzaPets.exe
if not exist "%EXE%" set EXE=%~dp0bin\Release\net6.0-windows\TeluzaPets.exe
if not exist "%EXE%" (
    call "%~dp0build.bat"
    if errorlevel 1 exit /b 1
    set EXE=%~dp0bin\Release\net6.0-windows\TeluzaPets.exe
)
if not exist "%OUT%" mkdir "%OUT%"
start /wait "" "%EXE%" --icon "%OUT%"
start /wait "" "%EXE%" --demo --stage adult --job --room cabin --shot "%OUT%\screenshot-pet.png" --shot-tabs --shot-gate
if exist "%OUT%\screenshot-pet-gate.png" move /y "%OUT%\screenshot-pet-gate.png" "%OUT%\play-menu.png" >nul
if exist "%OUT%\screenshot-pet-menu.png" move /y "%OUT%\screenshot-pet-menu.png" "%OUT%\screenshot-menu.png" >nul
if exist "%OUT%\screenshot-pet-jobs.png" move /y "%OUT%\screenshot-pet-jobs.png" "%OUT%\screenshot-jobs.png" >nul
if exist "%OUT%\screenshot-pet-shop.png" move /y "%OUT%\screenshot-pet-shop.png" "%OUT%\screenshot-shop.png" >nul
if exist "%OUT%\screenshot-pet-bag.png" move /y "%OUT%\screenshot-pet-bag.png" "%OUT%\screenshot-bag.png" >nul
if exist "%OUT%\screenshot-pet-settings.png" move /y "%OUT%\screenshot-pet-settings.png" "%OUT%\screenshot-settings.png" >nul
if exist "%OUT%\screenshot-pet-about.png" move /y "%OUT%\screenshot-pet-about.png" "%OUT%\screenshot-about.png" >nul
start /wait "" "%EXE%" --demo --night --shot "%OUT%\screenshot-night.png"
start /wait "" "%EXE%" --demo --shot-off --shot "%OUT%\screenshot-off.png"
start /wait "" "%EXE%" --demo --shot-picker --shot "%OUT%\screenshot-picker.png"
echo Rendered to %OUT%
