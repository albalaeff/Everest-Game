@echo off
rem The game's benchmark (#393): every benchmark place, full screen at the screen's own size,
rem timed at each of the settings' qualities: High (the game's own picture, the 3D at the
rem screen's own pixels), Medium and Low (what the test laptop was tuned to, the 3D at 75 %).
rem Each run writes <label>-results.txt and .json and a picture of each place into the results
rem folder beside this file, then the folder opens.
rem Leave the computer alone while it runs (about 8 minutes): plugged in, nothing else open.
cd /d "%~dp0"
if not exist results mkdir results
Everest.exe --rendering-method mobile -- --benchmark --label=high --out=results
Everest.exe --rendering-method mobile -- --benchmark --label=medium --quality=medium --out=results
Everest.exe --rendering-method mobile -- --benchmark --label=low --quality=low --out=results
start "" results
