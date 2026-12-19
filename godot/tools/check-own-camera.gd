# In godot/, after import, build with dotnet build Everest.csproj -p:CheckOwnCamera=true
# XDG_DATA_HOME="$(mktemp -d)" godot --headless --fixed-fps 30 --script res://tools/check-own-camera.gd -- --climb-through --seed=1 --quality=medium --pictures=0
# Rebuild without CheckOwnCamera for normal play.
extends SceneTree

func _initialize():
    var args := OS.get_cmdline_user_args()
    if (OS.get_environment("XDG_DATA_HOME").is_empty() or DirAccess.dir_exists_absolute("user://saves")
            or FileAccess.file_exists("user://settings.cfg") or OS.has_environment("EVEREST_SCREENS")
            or not "--climb-through" in args or not "--seed=1" in args or "--allow-skip" in args):
        push_error("Use the disposable profile and climb-through arguments above.")
        quit(1)
        return
    run.call_deferred()

func run():
    if change_scene_to_file("res://scenes/main.tscn") != OK:
        quit(1)
        return
    await scene_changed
    current_scene.get_node("ClimbThrough").set_process(false)
    var script = load("res://tools/OwnCameraProbe.cs")
    if not script or not script.can_instantiate():
        push_error("Rebuild with -p:CheckOwnCamera=true")
        quit(1)
        return
    var probe = script.new()
    current_scene.add_child(probe)
    for i in 600:
        await process_frame
        if current_scene.has_node("Ropework/Own") and current_scene.get_node("Camps").Triangles > 0:
            break
    if not current_scene.has_node("Ropework/Own") or current_scene.get_node("Camps").Triangles == 0:
        push_error("The player's gear or tents did not load")
        quit(1)
        return
    var initial = probe.Sample()
    if initial != "Outside":
        push_error("Expected a standing start, got %s" % initial)
        quit(1)
        return
    probe.Knock()
    var phases := ["fall", "rising", "Outside", "GoingIn", "Inside", "ComingOut", "Outside"]
    var previous := ""
    for i in 600:
        await process_frame
        var state = probe.Sample()
        if state == previous:
            continue
        if state != phases[0]:
            push_error("Expected %s, got %s on frame %d" % [phases[0], state, i])
            quit(1)
            return
        previous = phases.pop_front()
        print("PASS own camera ", state, " at frame ", i)
        if phases.is_empty():
            unload_current_scene()
            await process_frame
            quit()
            return
        if state == "Outside":
            probe.Enter()
        elif state == "Inside":
            probe.Turn()
            # Let the camera follow the turn before the first kneeling frames on exit.
            for j in 8:
                await process_frame
                var seated = probe.Sample()
                if seated != "Inside":
                    push_error("Expected seated pose after sharp turn, got %s" % seated)
                    quit(1)
                    return
            print("PASS own camera seated turn")
            probe.Leave()
    push_error("Timed out waiting for %s" % phases[0])
    quit(1)
