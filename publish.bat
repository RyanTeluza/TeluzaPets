@echo off
setlocal enabledelayedexpansion
rem ============================================================================
rem  Teluza Pets  -  publish a new version
rem ============================================================================
rem  Builds the game, packs the shipped files, tags the version, pushes it to
rem  GitHub, and refreshes the download your friends pull from the About tab.
rem
rem  Usage:  publish.bat [version]
rem          publish.bat 1.1.1     bump to a new version and release it
rem          publish.bat           release the version already in the project
rem
rem  Needs:  GitHub CLI signed in  -  run  gh auth login  once.
rem
rem  This repository and its releases are public. Nothing else in the account
rem  is touched: no other repo, gist or release is ever read or written.
rem ============================================================================

set REPO=RyanTeluza/TeluzaPets
set ROOT=%~dp0
set DOTNET=%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe
if not exist "%DOTNET%" set DOTNET=dotnet
cd /d "%ROOT%"

where gh >nul 2>nul
if errorlevel 1 goto no_gh
gh auth status >nul 2>nul
if errorlevel 1 goto no_login

rem never pop up a credential window; gh is the login
set GIT_TERMINAL_PROMPT=0
set GIT_ASKPASS=echo
gh auth setup-git >nul 2>nul

rem ------------------------------------------------------------------ version
powershell -NoProfile -ExecutionPolicy Bypass -File "%ROOT%csproj-version.ps1" -Project "%ROOT%TeluzaPets.csproj" > "%TEMP%\teluza-version.txt"
set /p VER=<"%TEMP%\teluza-version.txt"
del "%TEMP%\teluza-version.txt" >nul 2>nul
set TAG=%1
if "%TAG%"=="" set TAG=%VER%
if "%TAG%"=="%VER%" goto version_ready
powershell -NoProfile -ExecutionPolicy Bypass -File "%ROOT%csproj-set-version.ps1" -Project "%ROOT%TeluzaPets.csproj" -Version "%TAG%"
set VER=%TAG%
:version_ready
echo Publishing Teluza Pets %VER%

taskkill /IM TeluzaPets.exe /F >nul 2>nul

rem ------------------------------------------------------------------ repository
if exist "%ROOT%.git" goto have_git
echo Creating the repository %REPO% (only happens once)...
git init -q -b main
git add -A
git commit -q -m "Teluza Pets %VER%"
gh repo create %REPO% --public --source . --remote origin --push
if errorlevel 1 goto fail
:have_git
git remote get-url origin >nul 2>nul
if not errorlevel 1 goto have_remote
git remote add origin https://github.com/%REPO%.git
gh repo create %REPO% --public --source . --remote origin --push
:have_remote
git checkout -q -B main

rem ------------------------------------------------------------------ build
"%DOTNET%" publish TeluzaPets.csproj -c Release -v q -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o publish
if errorlevel 1 goto fail

rem ------------------------------------------------------------------ pack the download
set RELEASE=%ROOT%releases\%VER%
if exist "%RELEASE%" rmdir /s /q "%RELEASE%"
mkdir "%RELEASE%"
copy /y "publish\TeluzaPets.exe" "%RELEASE%\" >nul
xcopy "publish\mods" "%RELEASE%\mods\" /e /i /q >nul
powershell -NoProfile -Command "Compress-Archive -Path (Join-Path '%RELEASE%' '*') -DestinationPath (Join-Path '%RELEASE%' 'TeluzaPets-%VER%.zip') -Force"
if errorlevel 1 goto fail
rem the pointer file the game reads; GitHub serves it at releases/latest/download/latest.json
powershell -NoProfile -Command "$v='%VER%'; $json=[ordered]@{schema=1; version=$v; url='https://github.com/%REPO%/releases/download/v' + $v + '/TeluzaPets-' + $v + '.zip'; notes='Teluza Pets ' + $v; sha256=''}; $json | ConvertTo-Json | Set-Content -Encoding utf8 -LiteralPath (Join-Path '%RELEASE%' 'latest.json')"
if errorlevel 1 goto fail

rem ------------------------------------------------------------------ commit + push
git add -A
git commit -q -m "Teluza Pets %VER%"
git push -q origin main
if errorlevel 1 goto fail

rem ------------------------------------------------------------------ release
gh release view "v%VER%" --repo %REPO% >nul 2>nul
if not errorlevel 1 goto release_exists
gh release create "v%VER%" --repo %REPO% --title "Teluza Pets %VER%" --notes ""
goto upload
:release_exists
echo Release v%VER% exists, replacing its files...
gh release delete "v%VER%" --repo %REPO% --yes --cleanup-tag >nul 2>nul
gh release create "v%VER%" --repo %REPO% --title "Teluza Pets %VER%" --notes ""
:upload
if errorlevel 1 goto fail
gh release upload "v%VER%" "%RELEASE%\TeluzaPets-%VER%.zip" "%RELEASE%\latest.json" --repo %REPO% --clobber
if errorlevel 1 goto fail
powershell -NoProfile -Command "(Get-Content 'docs\release-notes.md' -Raw) -replace '%%VER%%','%VER%' | Set-Content '%RELEASE%\notes.md' -Encoding utf8"
gh release edit "v%VER%" --repo %REPO% --notes-file "%RELEASE%\notes.md"
if errorlevel 1 goto fail

echo.
echo Published Teluza Pets %VER%.
echo Friends: care center - About - Check for updates. You: nothing else to do.
exit /b 0

:no_gh
echo GitHub CLI (gh) is missing. Install it from https://cli.github.com and run this again.
exit /b 1
:no_login
echo GitHub CLI is not signed in. Run:  gh auth login
exit /b 1
:fail
echo.
echo Publish failed - nothing was published. Fix the message above and run it again.
exit /b 1

