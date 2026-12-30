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
export EVEREST_SNOW=0
export EVEREST_LOOK='hazards=0;shadows=0;prints=0'
touch "$tent_profile/new-climb.fixture"
export EVEREST_NEW_CLIMB=en:mouse:first

timeout -k 10s 230s xvfb-run -a -s '-screen 0 1280x720x24' python3 tools/check-tent-window.py 2>&1 | tee "$tent_profile/window.log"
grep -Fx 'TENT WINDOW COMPLETE' "$tent_profile/window.log"
grep -Fx 'TENT EXIT 0 X11 POINTER RELEASED' "$tent_profile/window.log"
! grep -Eq '^(SCRIPT |SHADER )?ERROR:' "$tent_profile/window.log"
