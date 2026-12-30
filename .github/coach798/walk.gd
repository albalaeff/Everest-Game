extends SceneTree

func _initialize():
    if not OS.has_environment("GITHUB_ACTIONS") or not "Everest798-" in ProjectSettings.globalize_path("user://") or DirAccess.dir_exists_absolute("user://saves") or FileAccess.file_exists("user://settings.cfg"):
        push_error("Requires the disposable Windows profile")
        quit(1)
        return
    var config := ConfigFile.new()
    config.set_value("interface", "language", "en")
    if config.save("user://settings.cfg") != OK:
        quit(1)
        return
    run.call_deferred()

func run():
    if change_scene_to_file("res://scenes/main.tscn") != OK:
        quit(1)
        return
    await scene_changed
    current_scene.get_node("ClimbThrough").set_process(false)
    var probe = load("res://CoachWalkProbe.cs").new()
    current_scene.add_child(probe)
    Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
    var dir := OS.get_environment("COACH_OUTPUT")
    for warm in 5:
        await RenderingServer.frame_post_draw
    print("COACH viewport ", root.get_visible_rect(), " adapter ", RenderingServer.get_video_adapter_name())
    for i in 300:
        await RenderingServer.frame_post_draw
        var result: String = probe.Observe(i)
        if result != "":
            var image := root.get_texture().get_image()
            if image.save_jpg(dir.path_join("walk-%03d.jpg" % i), 0.9) != OK:
                quit(1)
                return
            if result in ["transition", "clip", "done", "failed"]:
                print("COACH ", result, " frame=", i)
                image.resize(768, 432, Image.INTERPOLATE_LANCZOS)
                var data := Marshalls.raw_to_base64(image.save_jpg_to_buffer(0.86))
                for k in range(0, data.length(), 5000):
                    print("MARK ", i, " ", data.substr(k, 5000))
        if result == "failed":
            quit(1)
            return
        if result == "clip":
            for pressed in [true, false]:
                var event := InputEventKey.new()
                event.physical_keycode = KEY_R
                event.keycode = KEY_R
                event.pressed = pressed
                root.push_input(event, true)
                await process_frame
        if result == "done":
            Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
            await process_frame
            var entries := PackedStringArray()
            if DirAccess.dir_exists_absolute("user://saves"):
                entries = DirAccess.get_files_at("user://saves")
                if not DirAccess.get_directories_at("user://saves").is_empty():
                    quit(1)
                    return
            print("COACH isolated files ", entries)
            # WalkHud remembers learned hints even in a no-expedition-save climb.
            if Input.mouse_mode != Input.MOUSE_MODE_VISIBLE or (not entries.is_empty() and entries != PackedStringArray(["coach.json"])):
                quit(1)
                return
            print("COACH WALK COMPLETE")
            quit(0)
            return
    push_error("Timed out waiting for the walk or the clipping control")
    quit(1)
