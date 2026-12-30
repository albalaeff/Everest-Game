#!/usr/bin/env bash
set -euo pipefail

[[ "${GITHUB_ACTIONS:-}" == true && "${RUNNER_ENVIRONMENT:-}" == github-hosted && "${RUNNER_OS:-}" == Linux ]]
command -v xvfb-run
command -v godot
git rev-parse HEAD

tent_profile=$(mktemp -d)
trap 'rm -rf -- "$tent_profile"' EXIT
export XDG_DATA_HOME="$tent_profile"
export LIBGL_ALWAYS_SOFTWARE=1
touch "$tent_profile/new-climb.fixture"
export EVEREST_NEW_CLIMB=en:mouse:first

timeout -k 15s 10m godot --headless --path . --import > "$tent_profile/import.log" 2>&1 || {
    tail -n 120 "$tent_profile/import.log"
    exit 1
}
dotnet build Everest.csproj --nologo -warnaserror
timeout -k 10s 145s xvfb-run -a -s '-screen 0 1280x720x24' python3 tools/check-tent-window.py | tee "$tent_profile/window.log"
grep -Fx 'TENT WINDOW COMPLETE' "$tent_profile/window.log"
grep -Fx 'TENT EXIT 0 X11 POINTER RELEASED' "$tent_profile/window.log"
! grep -Eq '^(SCRIPT |SHADER )?ERROR:' "$tent_profile/window.log"
