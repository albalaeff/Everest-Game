# From godot/ on Linux after import, using the .NET editor. Repeat at --fixed-fps 30 with a fresh profile.
# dotnet build Everest.csproj -p:CustomAfterMicrosoftCommonTargets="$PWD/tools/WideRepair.targets"
# profile=$(mktemp -d)
# XDG_DATA_HOME="$profile" godot --headless --fixed-fps 60 --script tools/check-wide-repair.gd -- --climb-through --seed=1 --quality=medium --pictures=0 --out="$profile/diagnostic" >"$profile/run.log" && grep "^PASS seed 1 repair wait" "$profile/run.log"
# Require the PASS line. The runner itself can exit successfully even if the climb stalls.
# Rebuild normally afterwards. This observer never sends input or revises a climb report.
extends SceneTree

func _initialize():
    var home := OS.get_environment("XDG_DATA_HOME")
    var out := home + "/diagnostic"
    var expected := PackedStringArray(["--climb-through", "--seed=1", "--quality=medium", "--pictures=0", "--out=" + out])
    if (DisplayServer.get_name() != "headless" or not home.is_absolute_path()
            or not ProjectSettings.globalize_path("user://").begins_with(home + "/")
            or DirAccess.dir_exists_absolute("user://saves") or FileAccess.file_exists("user://settings.cfg")
            or DirAccess.dir_exists_absolute(out) or OS.get_cmdline_user_args() != expected
            or OS.has_environment("EVEREST_SCREENS") or OS.has_environment("EVEREST_WEATHER")
            or OS.get_environment("EVEREST_STARTUP_TRACE") == "1"):
        push_error("Use the exact seed-1 diagnostic command above with a new profile.")
        quit(1)
        return
    run.call_deferred()

func run():
    var script = load("res://tools/WideRepairProbe.cs")
    if not script or not script.can_instantiate():
        push_error("Build with tools/WideRepair.targets first.")
        quit(1)
        return
    if change_scene_to_file("res://scenes/main.tscn") != OK:
        quit(1)
        return
    await scene_changed
    var probe = script.new()
    current_scene.add_child(probe)
    # Stop just beyond the wide ladder. Never treat a partial observation as a pass.
    for frame in 60 * 220:
        await process_frame
        var result = probe.Check()
        if result == "":
            continue
        if result != "pass":
            push_error(result)
        unload_current_scene()
        await process_frame
        quit(0 if result == "pass" else 1)
        return
    push_error("Timed out observing the wide ladder repair")
    quit(1)
