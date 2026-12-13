@echo off
rem The Godot test's benchmark (#393): every benchmark place, full screen at the screen's own
rem size, timed three ways: the Mobile renderer drawing the 3D at 75% and at 100% of the screen,
rem and Forward+ at 75% with FSR. Each run writes <label>-results.txt and .json and a picture of
rem each place into the results folder beside this file, then the folder opens.
rem Leave the laptop alone while it runs (about 5 minutes): plugged in, nothing else open.
cd /d "%~dp0"
if not exist results mkdir results
Everest.exe --rendering-method mobile -- --benchmark --label=mobile-75 --scale=0.75 --out=results
Everest.exe --rendering-method mobile -- --benchmark --label=mobile-100 --scale=1.0 --out=results
Everest.exe --rendering-method forward_plus -- --benchmark --label=forward-75 --scale=0.75 --out=results
start "" results
