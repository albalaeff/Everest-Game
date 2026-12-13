@echo off
rem The speed-up's sweep (#398): every benchmark place timed with one graphics setting changed at a
rem time, then a few together, all with the Mobile renderer at 75% of the screen and each of the
rem graphics card's passes timed (Godot's --gpu-profile). Each run writes <label>-results.txt and
rem .json into the results-sweep folder beside this file; the first and the last take pictures.
rem Leave the laptop alone while it runs (about 20 minutes): plugged in, nothing else open.
cd /d "%~dp0"
set OUT=results-sweep
if not exist %OUT% mkdir %OUT%
set RUN=Everest.exe --rendering-method mobile --gpu-profile -- --benchmark --settle=1.5 --measure=3 --out=%OUT%
%RUN% --label=01-usual-settings
%RUN% --label=02-no-shadows --no-screenshots --shadows=0
%RUN% --label=03-shadows-2-100m-2048 --no-screenshots --shadows=2 --shadow-distance=100 --shadow-size=2048
%RUN% --label=04-shadows-2-80m-2048-soft1 --no-screenshots --shadows=2 --shadow-distance=80 --shadow-size=2048 --shadow-filter=1
%RUN% --label=05-shadows-4-100m-2048 --no-screenshots --shadows=4 --shadow-distance=100 --shadow-size=2048
%RUN% --label=06-no-msaa --no-screenshots --msaa=0
%RUN% --label=07-fxaa --no-screenshots --msaa=0 --fxaa
%RUN% --label=08-no-glow --no-screenshots --no-glow
%RUN% --label=09-far-40m --no-screenshots --far=40
%RUN% --label=10-far-70m --no-screenshots --far=70
%RUN% --label=11-no-lods --no-screenshots --lod=0
%RUN% --label=12-lod-2px --no-screenshots --lod=2
%RUN% --label=13-lod-4px --no-screenshots --lod=4
%RUN% --label=14-flat-ground --no-screenshots --flat-ground
%RUN% --label=15-together --no-screenshots --shadows=2 --shadow-distance=100 --shadow-size=2048 --far=50 --lod=2
%RUN% --label=16-together-at-60 --shadows=2 --shadow-distance=100 --shadow-size=2048 --far=50 --lod=2 --scale=0.6
start "" %OUT%
