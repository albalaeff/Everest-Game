@echo off
rem The speed-up's second sweep (#398): every benchmark place timed with the ground's hidden
rem pixels skipped two ways (--prepass: its depth drawn first; --near-first: its pieces drawn
rem nearest first), then each with the settings the first sweep found cheapest for their look,
rem all with the Mobile renderer at 75% of the screen and each of the graphics card's passes
rem timed (Godot's --gpu-profile). Each run writes <label>-results.txt and .json into the
rem results-sweep-2 folder beside this file; the first and the last take pictures.
rem Leave the laptop alone while it runs (about 15 minutes): plugged in, nothing else open.
cd /d "%~dp0"
set OUT=results-sweep-2
if not exist %OUT% mkdir %OUT%
set RUN=Everest.exe --rendering-method mobile --gpu-profile -- --benchmark --settle=1.5 --measure=3 --out=%OUT%
%RUN% --label=01-usual-settings
%RUN% --label=02-prepass --no-screenshots --prepass
%RUN% --label=03-near-first --no-screenshots --near-first
%RUN% --label=04-near-first-prepass --no-screenshots --near-first --prepass
%RUN% --label=05-prepass-lod-4 --no-screenshots --prepass --lod=4
%RUN% --label=06-near-first-lod-4 --no-screenshots --near-first --lod=4
%RUN% --label=07-prepass-shadows-4-100m --no-screenshots --prepass --shadow-distance=100
%RUN% --label=08-prepass-shadows-2-100m --no-screenshots --prepass --shadows=2 --shadow-distance=100
%RUN% --label=09-prepass-shadows-2-100m-2048 --no-screenshots --prepass --shadows=2 --shadow-distance=100 --shadow-size=2048
%RUN% --label=10-prepass-together-4096 --no-screenshots --prepass --lod=4 --far=40 --shadows=2 --shadow-distance=100
%RUN% --label=11-prepass-together --no-screenshots --prepass --lod=4 --far=40 --shadows=2 --shadow-distance=100 --shadow-size=2048
%RUN% --label=12-near-first-together --no-screenshots --near-first --lod=4 --far=40 --shadows=2 --shadow-distance=100 --shadow-size=2048
%RUN% --label=13-both-together --no-screenshots --near-first --prepass --lod=4 --far=40 --shadows=2 --shadow-distance=100 --shadow-size=2048
%RUN% --label=14-both-together-no-msaa --near-first --prepass --lod=4 --far=40 --shadows=2 --shadow-distance=100 --shadow-size=2048 --msaa=0
start "" %OUT%
