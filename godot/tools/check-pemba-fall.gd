# Build with dotnet build Everest.csproj -p:CheckPembaFall=true after import.
# XDG_DATA_HOME="$(mktemp -d)" godot --headless --fixed-fps 60 --script res://tools/check-pemba-fall.gd -- --climb-through --seed=1 --along=28 --hour=7:10 --quality=medium --pictures=0
extends SceneTree

func _initialize():
    var args := OS.get_cmdline_user_args()
    if (OS.get_environment("XDG_DATA_HOME").is_empty() or DirAccess.dir_exists_absolute("user://saves")
            or FileAccess.file_exists("user://settings.cfg") or OS.has_environment("EVEREST_SCREENS")
            or not "--climb-through" in args or not "--seed=1" in args or not "--along=28" in args or "--allow-skip" in args):
        push_error("Use the disposable profile and climb-through arguments above.")
        quit(1)
        return
    run.call_deferred()

func run():
    var script = load("res://tools/PembaFallProbe.cs")
    if not script or not script.can_instantiate():
        push_error("Rebuild with -p:CheckPembaFall=true")
        quit(1)
        return
    if change_scene_to_file("res://scenes/main.tscn") != OK:
        quit(1)
        return
    await scene_changed
    var probe = script.new()
    current_scene.add_child(probe)
    for i in 1800:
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
    push_error("Pemba did not finish the fall scenario")
    quit(1)
