#!/usr/bin/env bash
set -euo pipefail

[[ "${GITHUB_ACTIONS:-}" == true && "${RUNNER_ENVIRONMENT:-}" == github-hosted && "${RUNNER_OS:-}" == Linux ]]
repair_profile=$(mktemp -d)
trap 'rm -rf -- "$repair_profile"' EXIT
export XDG_DATA_HOME="$repair_profile"
export LIBGL_ALWAYS_SOFTWARE=1
git rev-parse HEAD

timeout -k 5s 45s xvfb-run -a -s '-screen 0 1280x720x24' python3 tools/check-repair-window.py 2>&1 |
    tee "$repair_profile/window.log"
grep -Fx 'REPAIR WINDOW COMPLETE' "$repair_profile/window.log"
grep -Fx 'REPAIR EXIT 0 X11 POINTER RELEASED' "$repair_profile/window.log"
test "$(grep -c 'REPAIR PASS frame' "$repair_profile/window.log")" -eq 6
grep -F 'REPAIR PASS camera move' "$repair_profile/window.log"
! grep -Eiq '(^|[[:space:]:])((SCRIPT|SHADER)[[:space:]]+)?(FATAL([[:space:]]+ERROR)?|ERROR)[[:space:]]*:' "$repair_profile/window.log"
