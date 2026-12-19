#!/usr/bin/env bash
# Godot .NET project already imported and built; run from any directory on Linux.
set -euo pipefail
cd "$(dirname "$0")/.."
for language in en ru; do
    profile=$(mktemp -d)
    trap 'rm -rf -- "$profile"' EXIT
    touch "$profile/save-continue.fixture"
    for phase in start continue new; do
        XDG_DATA_HOME="$profile" EVEREST_SAVE_CONTINUE_TEST="$language:$phase" \
            timeout 180 godot --headless --fixed-fps 60 --script tools/check-save-continue.gd
    done
    rm -rf -- "$profile"
    trap - EXIT
done
