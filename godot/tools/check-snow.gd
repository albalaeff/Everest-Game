# See docs/khumbu-snow.md. Requires a CheckSnow build and a fresh profile.
extends SceneTree

func _initialize():
    if not OS.has_environment("XDG_DATA_HOME") or DirAccess.dir_exists_absolute("user://saves") or not "--climb-through" in OS.get_cmdline_user_args():
        push_error("Use an isolated profile and the climb-through arguments.")
        quit(1)
        return
    run.call_deferred()

func run():
    if change_scene_to_file("res://scenes/main.tscn") != OK:
        quit(1)
        return
    await scene_changed
    current_scene.get_node("ClimbThrough").set_process(false)
    var probe = load("res://tools/SnowProbe.cs").new()
    current_scene.add_child(probe)
    for i in 300:
        await process_frame
        if current_scene.has_node("Climbers/Pemba"):
            break
    for at in [390.0, 76.0]:
        if not probe.Run(at):
            push_error("Snow integration failed at %s m" % at)
            quit(1)
            return
        await process_frame
    print("Snow integration passed")
    quit()
