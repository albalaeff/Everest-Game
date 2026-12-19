@echo off
setlocal EnableExtensions DisableDelayedExpansion
rem The climb through (#400): the body climbs from Base Camp to Camp 1 by itself, as the game plays,
rem full screen at Low (what the test laptop was tuned to), every frame timed as it is shown,
rem vsync on. It writes low-climb.txt and .json and a picture every half minute into a new
rem results-climb\run-* folder, then the folder opens. Your own climb is left as it is.
rem Leave the computer alone while it runs (about 10 minutes): plugged in, nothing else open.
cd /d "%~dp0" || exit /b 1
set "base=run-%RANDOM%-%RANDOM%"
set "run=%base%"
set "attempt=0"

:claim
set "out=results-climb\%run%"
rem Rapid launches can repeat RANDOM. Only a successful mkdir claims a folder.
mkdir "%out%" 2>nul && goto launch
if not exist "%out%\." exit /b 1
if %attempt% geq 99 exit /b 1
set /a attempt+=1
set "run=%base%-%attempt%"
goto claim

:launch
> "%out%\status.txt" echo Running or interrupted before launcher exit. No final result confirmed.
.\Everest.exe --log-file results-climb/%run%/engine.log --rendering-method mobile -- --climb-through --quality=low --label=low --out=results-climb/%run%
set "code=%errorlevel%"
if not "%code%"=="0" goto failed
for %%F in ("%out%\low-climb.json" "%out%\low-climb.txt") do (
    if not exist "%%~F" goto incomplete
    if "%%~zF"=="0" goto incomplete
)
> "%out%\status.txt" echo Final results written. See low-climb.json for whether the climb reached its goal.
goto show

:incomplete
> "%out%\status.txt" echo Interrupted / no complete final result. Everest exited with code 0 but low-climb.json or low-climb.txt is missing or empty. See engine.log.
set "code=1"
goto show

:failed
> "%out%\status.txt" echo Interrupted / Everest failed with exit code %code%. See engine.log if available.

:show
type "%out%\status.txt"
start "" "%out%"
exit /b %code%
