@echo off
setlocal enabledelayedexpansion
rem ============================================================================
rem  Teluza Pets  -  publish a new version
rem ============================================================================
rem  Builds the game, packs the shipped files, tags the version, pushes it to
rem  GitHub and uploads the download your friends pull from the About tab.
rem
rem  Usage:  publish.bat [version]
rem          publish.bat 1.1.1        (bumps the version and releases it)
rem          publish.bat              (releases the version already in the project)
rem
rem  Needs:  GitHub CLI signed in  -  run  gh auth login  once.
rem ============================================================================

set REPO=RyanTeluza/TeluzaPets
set ROOT=%~dp0
set DOTNET=%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe
if not exist "%DOTNET%" set DOTNET=dotnet
set CSPROJ=%ROOT%TeluzaPets.csproj

where gh >nul 2>nul
if errorlevel 1 goto no_gh
gh auth status >nul 2>nul
if errorlevel 1 goto no_login

rem ---------------------------------------------------------------- version
for /f "tokens=2 delims=<>" %%v in ('findstr /c:"<Version>" "%CSPROJ%"') do set VER=%%v
set TAG=%1
if "%TAG%"=="" set TAG=%VER%
if "%VER%"=="%TAG%" goto tag_ok
rem bump the version in the project so the build reports the new number
powershell -NoProfile -Command "$p='%CSPROJ%'; $t=[IO.File]::ReadAllText($p); $t=$t -replace '<Version>[^<]*</Version>','<Version>%TAG%</Version>'; [IO.File]::WriteAllText($p,$t)"
for /f "tokens=2 delims=<>" %%v in ('findstr /c:"<Version>" "%CSPROJ%"') do set VER=%%v
:tag_ok
echo Publishing Teluza Pets %VER%...

rem ---------------------------------------------------------------- stop the running copy
taskkill /IM TeluzaPets.exe /F >nul 2>nul

if exist "%ROOT%.git" goto have_git
echo Creating the repository %REPO%...
git -C "%ROOT%." init -q
git -C "%ROOT%." add -A
git -C "%ROOT%." commit -q -m "Teluza Pets %VER%"
gh repo create %REPO% --private --source "%ROOT%." --remote origin --push
if errorlevel 1 goto fail
:have_git
git -C "%ROOT%." remote get-url origin >nul 2>nul
if not errorlevel 1 goto have_remote
git -C "%ROOT%." remote add origin https://github.com/%REPO%.git
:have_remote

rem ---------------------------------------------------------------- build
pushd "%ROOT%"
"%DOTNET%" publish TeluzaPets.csproj -c Release -v q -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o publish
if errorlevel 1 goto fail

rem ---------------------------------------------------------------- pack what friends download
set RELEASE=%ROOT%releases\%VER%
if exist "%RELEASE%" rmdir /s /q "%RELEASE%"
mkdir "%RELEASE%"
copy /y "publish\TeluzaPets.exe" "%RELEASE%\" >nul
xcopy "publish\mods" "%RELEASE%\mods\" /e /i /q >nul
powershell -NoProfile -Command "Compress-Archive -Path '%RELEASE%\*' -DestinationPath '%RELEASE%\TeluzaPets-%VER%.zip' -Force"
if errorlevel 1 goto fail
copy /y "%ROOT%docs\icon-256.png" "%RELEASE%\release-icon.png" >nul
rem the pointer file the game reads; it lives at releases/latest/download/latest.json
powershell -NoProfile -Command "$v='%VER%'; $json=[ordered]@{schema=1; version=$v; url='https://github.com/%REPO%/releases/download/v' + $v + '/TeluzaPets-' + $v + '.zip'; notes='Teluza Pets ' + $v; sha256=''}; $json | ConvertTo-Json | Set-Content -Encoding utf8 -LiteralPath '%RELEASE%\latest.json'"
if errorlevel 1 goto fail

rem ---------------------------------------------------------------- commit + push
git -C "%ROOT%." add -A
git -C "%ROOT%." commit -q -m "Teluza Pets %VER%"
git -C "%ROOT%." push -q origin HEAD
if errorlevel 1 goto fail

rem ---------------------------------------------------------------- publish the release
gh release view "v%VER%" --repo %REPO% >nul 2>nul
if not errorlevel 1 goto release_exists
gh release create "v%VER%" --repo %REPO% --title "Teluza Pets %VER%" --notes "Teluza Pets %VER%"
goto upload
:release_exists
echo Release v%VER% already exists, replacing its files...
gh release delete "v%VER%" --repo %REPO% --yes --cleanup-tag >nul 2>nul
gh release create "v%VER%" --repo %REPO% --title "Teluza Pets %VER%" --notes "Teluza Pets %VER%"
:upload
if errorlevel 1 goto fail
gh release upload "v%VER%" "%RELEASE%\TeluzaPets-%VER%.zip" "%RELEASE%\latest.json" --repo %REPO% --clobber
if errorlevel 1 goto fail

echo.
echo Published Teluza Pets %VER%.
echo Your friends just open the care center - About tab - Check for updates.
popd
exit /b 0

:no_gh
echo GitHub CLI (gh) is not installed. Get it from https://cli.github.com then run this again.
exit /b 1
:no_login
echo GitHub CLI is not signed in. Run:  gh auth login
exit /b 1
:fail
echo.
echo Publish failed - nothing was uploaded. Fix the message above and run it again.
popd
exit /b 1

