@echo off
rem The speed-up's sweep around the settings' Low (#398, what the test laptop was tuned to):
rem every benchmark place timed at Low, then with one setting changed at a time, all with the
rem Mobile renderer and each of the graphics card's passes timed (Godot's --gpu-profile). Each
rem run writes <label>-results.txt and .json into the results-sweep-3 folder beside this file;
rem runs 01 and 11 take pictures.
rem Leave the laptop alone while it runs (about 12 minutes): plugged in, nothing else open.
cd /d "%~dp0"
set OUT=results-sweep-3
if not exist %OUT% mkdir %OUT%
set RUN=Everest.exe --rendering-method mobile --gpu-profile -- --benchmark --quality=low --settle=1.5 --measure=3 --out=%OUT%
%RUN% --label=01-low
%RUN% --label=02-first-shadows --no-screenshots --shadows=4 --shadow-distance=160 --shadow-size=4096
%RUN% --label=03-shadow-map-4096 --no-screenshots --shadow-size=4096
%RUN% --label=04-shadows-to-140m --no-screenshots --shadow-distance=140
%RUN% --label=05-no-prepass --no-screenshots --prepass=0
%RUN% --label=06-lod-1px --no-screenshots --lod=1
%RUN% --label=07-full-detail-far --no-screenshots --far=0
%RUN% --label=08-aniso-8 --no-screenshots --aniso=8
%RUN% --label=09-aniso-2 --no-screenshots --aniso=2
%RUN% --label=10-smaa --no-screenshots --msaa=0 --smaa
%RUN% --label=11-whole-screen --scale=1
start "" %OUT%
