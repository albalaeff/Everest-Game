# Passive trace of the real climb-through. See docs/khumbu-pace.md.
extends SceneTree

func _initialize():
    var args = OS.get_cmdline_user_args()
    var fresh = OS.has_environment("XDG_DATA_HOME") and not DirAccess.dir_exists_absolute("user://saves")
    var diagnostic = DisplayServer.get_name() == "headless" or Array(args).any(func(a): return a.begins_with("--to="))
    if not fresh or not diagnostic or not "--climb-through" in args or "--benchmark" in args or FileAccess.file_exists("user://motion.csv"):
        push_error("Use an isolated fresh profile and a headless or bounded climb-through.")
        quit(1)
        return
    run.call_deferred()

func run():
    var probe = load("res://tools/PaceProbe.cs")
    if probe == null or not probe.can_instantiate() or change_scene_to_file("res://scenes/main.tscn") != OK:
        push_error("Build the opt-in pace probe before running.")
        quit(1)
        return
    await scene_changed
    var trace = probe.new()
    current_scene.add_child(trace)
    if OS.get_environment("KHUMBU_STOPS") == "1" and DisplayServer.get_name() == "headless":
        current_scene.get_node("ClimbThrough").set_process(false)
        for along in [0.0, 390.0, 655.5, 659.5, 669.5]:
            trace.Drive(0, 0)
            trace.StandAt(along)
            print("Standing sample at ", along, " on frame ", Engine.get_process_frames())
            for i in 15:
                await process_frame
            trace.Drive(1, 0)
            for i in 210:
                await process_frame
            trace.Drive(0, 0)
            for i in 30:
                await process_frame
            trace.Drive(0, PI * 0.9)
            for i in 30:
                await process_frame
            trace.Drive(1, 0)
            for i in 60:
                await process_frame
        quit()
        return
    if DisplayServer.get_name() == "headless":
        return
    # Draw two views of the same state only on requested frames. Restore the normal
    # camera before the next simulation step. Never time a capture as a gate run.
    var observer = Camera3D.new()
    observer.fov = 58.0
    observer.far = 40000
    current_scene.add_child(observer)
    var climb = current_scene.get_node("Climb")
    for mark in OS.get_environment("KHUMBU_SHOTS").split(",", false):
        if not mark.is_valid_float():
            quit(1)
            return
        while climb.Along < mark.to_float() or not current_scene.has_node("Climbers/Pemba"):
            await process_frame
        var eyes = root.get_camera_3d()
        var figure = current_scene.get_node("Climbers/Pemba")
        var focus = figure.global_position + Vector3.UP * 0.9
        var offset = figure.global_basis.x * 2.45 + Vector3.UP * 0.7 + figure.global_basis.z * 0.75
        capture(mark + "-eye")
        observer.global_position = focus + offset
        observer.look_at(focus)
        observer.make_current()
        capture(mark + "-guide")
        eyes.make_current()

func capture(label):
    RenderingServer.force_draw(false)
    var path = "user://" + label + ".jpg"
    if root.get_texture().get_image().save_jpg(path, 0.9) != OK:
        push_error("Could not save " + path)
        quit(1)
    print("Captured ", path, " at ", current_scene.get_node("Climb").Along)
