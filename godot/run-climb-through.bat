@echo off
rem The climb through (#400): the body climbs from Base Camp to Camp 1 by itself, as the game plays,
rem full screen at Low (what the test laptop was tuned to), every frame timed as it is shown,
rem vsync on. It writes low-climb.txt and .json and a picture every half minute into the
rem results-climb folder beside this file, then the folder opens. Your own climb is left as it is.
rem Leave the computer alone while it runs (about 10 minutes): plugged in, nothing else open.
cd /d "%~dp0"
if not exist results-climb mkdir results-climb
Everest.exe --rendering-method mobile -- --climb-through --quality=low --label=low --out=results-climb
start "" results-climb
