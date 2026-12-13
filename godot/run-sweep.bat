@echo off
rem The speed-up's second sweep (#398): every benchmark place timed with the ground's hidden
rem pixels skipped two ways (--prepass: its depth drawn first; --near-first: its pieces drawn
rem nearest first), with fewer samples where the ground is seen at a slant (--aniso), then with
rem the settings the first sweep found cheapest for their look, all with the Mobile renderer at
rem 75% of the screen and each of the graphics card's passes timed (Godot's --gpu-profile).
rem Each run writes <label>-results.txt and .json into the results-sweep-2 folder beside this
rem file; runs 01, 11 and 15 take pictures.
rem Leave the laptop alone while it runs (about 17 minutes): plugged in, nothing else open.
cd /d "%~dp0"
set OUT=results-sweep-2
if not exist %OUT% mkdir %OUT%
set RUN=Everest.exe --rendering-method mobile --gpu-profile -- --benchmark --settle=1.5 --measure=3 --out=%OUT%
set TOGETHER=--lod=4 --far=40 --shadows=2 --shadow-distance=100
%RUN% --label=01-usual-settings
%RUN% --label=02-prepass --no-screenshots --prepass
%RUN% --label=03-near-first --no-screenshots --near-first
%RUN% --label=04-near-first-prepass --no-screenshots --near-first --prepass
%RUN% --label=05-prepass-aniso-4 --no-screenshots --prepass --aniso=4
%RUN% --label=06-prepass-aniso-2 --no-screenshots --prepass --aniso=2
%RUN% --label=07-prepass-lod-4 --no-screenshots --prepass --lod=4
%RUN% --label=08-prepass-shadows-2-100m --no-screenshots --prepass --shadows=2 --shadow-distance=100
%RUN% --label=09-prepass-shadows-2-100m-2048 --no-screenshots --prepass --shadows=2 --shadow-distance=100 --shadow-size=2048
%RUN% --label=10-prepass-together-4096 --no-screenshots --prepass %TOGETHER% --aniso=4
%RUN% --label=11-prepass-together --prepass %TOGETHER% --shadow-size=2048 --aniso=4
%RUN% --label=12-near-first-together --no-screenshots --near-first %TOGETHER% --shadow-size=2048 --aniso=4
%RUN% --label=13-both-together --no-screenshots --near-first --prepass %TOGETHER% --shadow-size=2048 --aniso=4
%RUN% --label=14-prepass-together-no-msaa --no-screenshots --prepass %TOGETHER% --shadow-size=2048 --aniso=4 --msaa=0
%RUN% --label=15-prepass-together-smaa --prepass %TOGETHER% --shadow-size=2048 --aniso=4 --msaa=0 --smaa
%RUN% --label=16-prepass-together-aniso-2 --no-screenshots --prepass %TOGETHER% --shadow-size=2048 --aniso=2
start "" %OUT%
