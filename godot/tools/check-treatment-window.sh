#!/usr/bin/env bash
set -euo pipefail

[[ "${GITHUB_ACTIONS:-}" == true && "${RUNNER_ENVIRONMENT:-}" == github-hosted && "${RUNNER_OS:-}" == Linux ]]
command -v xvfb-run
command -v godot
printf 'AID CHECKOUT '
git rev-parse HEAD
printf 'AID PARENT '
git cat-file -p HEAD | sed -n '/^$/q; s/^parent //p'

treatment_profile=$(mktemp -d)
trap 'rm -rf -- "$treatment_profile"' EXIT
export XDG_DATA_HOME="$treatment_profile"
export LIBGL_ALWAYS_SOFTWARE=1
export EVEREST_SNOW=0
export EVEREST_LOOK='hazards=0;shadows=0;prints=0;peaks=0'
export EVEREST_STARTUP_TRACE=1
shopt -s nullglob
lavapipe_icds=(/usr/share/vulkan/icd.d/lvp_icd*.json)
unset VK_ICD_FILENAMES
if (("${#lavapipe_icds[@]}")); then
    export VK_ICD_FILENAMES="${lavapipe_icds[0]}"
fi
touch "$treatment_profile/new-climb.fixture"

timeout -k 10s 300s xvfb-run -a -s '-screen 0 1280x720x24' python3 tools/check-treatment-window.py 2>&1 | tee "$treatment_profile/window.log"
grep -Fx 'AID WINDOW COMPLETE' "$treatment_profile/window.log"
grep -Fx 'AID EXIT 0 X11 POINTER RELEASED' "$treatment_profile/window.log"
! grep -Eq '^(SCRIPT |SHADER )?ERROR:' "$treatment_profile/window.log"
grep -Fx 'AID ACCEPTANCE PASS' "$treatment_profile/window.log"
