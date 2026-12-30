extends SceneTree

func _initialize():
    run.call_deferred()

func run():
    if DisplayServer.get_name() != "X11" or not OS.get_environment("XDG_DATA_HOME").begins_with("/tmp/"):
        push_error("Expected hosted X11 and an isolated user profile")
        quit(1)
        return
    root.size = Vector2i(640, 360)
    root.grab_focus()
    var probe = load("res://tools/RepairMarkerWindow.cs").new()
    root.add_child(probe)
    await process_frame
    await process_frame
    probe.SetUp()
    Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
    for frame in 6:
        probe.Pose(frame)
        await RenderingServer.frame_post_draw
        probe.CheckFrame(frame)
        await process_frame
    Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
    probe.queue_free()
    await process_frame
    print("REPAIR WINDOW COMPLETE")
    quit(0)
