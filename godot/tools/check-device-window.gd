# Live device input proof. Setup uses a disposable profile and a real X11 window.
extends "res://tools/check-new-climb.gd"

var probe: Node
var climb: Node
var devices: Node

func _initialize():
    var home := OS.get_environment("XDG_DATA_HOME")
    var args := OS.get_cmdline_user_args()
    if home.is_empty() or not ProjectSettings.globalize_path("user://").begins_with(home + "/") or not FileAccess.file_exists(home + "/new-climb.fixture") or args != PackedStringArray(["--windowed", "--quality=low", "--scale=0.5", "--shadows=0", "--msaa=0"]) or OS.has_environment("EVEREST_SCREENS"):
        push_error("Use the disposable profile with the specified windowed diagnostic options.")
        quit(1)
        return
    if DirAccess.dir_exists_absolute("user://saves") or FileAccess.file_exists("user://settings.cfg"):
        push_error("The diagnostic requires a fresh profile.")
        quit(1)
        return
    language = "en"
    mode = "mouse"
    var config := ConfigFile.new()
    config.set_value("interface", "language", language)
    if config.save("user://settings.cfg") != OK:
        quit(1)
        return
    node_added.connect(hide_distant_draws)
    run.call_deferred()

func hide_distant_draws(node: Node):
    # The real terrain still builds and is used by physics, camps and Walker.
    # Drop just the glacier geometry from the drawing workload on llvmpipe.
    if node.name == &"Level" and node is Node3D:
        (node as Node3D).hide()
        print("DEVICE BOOT terrain drawing hidden; production terrain data retained")

func run():
    if not check(DisplayServer.get_name() == "X11", "native X11 window"):
        quit(1)
        return
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    while current_scene == null:
        await process_frame
    await settle(2.0)
    await select("climb")
    await select("next")
    await select("set-off")
    await settle(2.0)
    climb = current_scene.get_node("Climb")
    devices = current_scene.get_node("Devices")
    if not check(not paused and climb.Underway and FileAccess.file_exists(SAVE), "live climb with fresh save"):
        quit(1)
        return
    probe = load("res://tools/DeviceWindowProbe.cs").new()
    current_scene.add_child(probe)
    if Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
        await click_to_capture()
    if not check(root.get_camera_3d() != null and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED, "camera and captured pointer"):
        quit(1)
        return
    if not await interruption(KEY_ESCAPE, "stow", "None") or not await interruption(KEY_G, "swap", "Tracker"):
        quit(1)
        return
    if not await meter_ready() or not await turn_off():
        quit(1)
        return
    capture("off")
    await key_press(KEY_L)
    await RenderingServer.frame_post_draw
    if not check(probe.MeterReady(climb) and probe.MeterOn(devices), "normal ready L tap turns meter on"):
        quit(1)
        return
    capture("tap-on")
    await key_press(KEY_ESCAPE)
    if not await wait_for(func(): return probe.Selected(climb) == "None" and probe.Outgoing(climb) == 0):
        quit(1)
        return
    await key_press(KEY_ESCAPE)
    await settle(0.5)
    if not check(paused and Input.mouse_mode == Input.MOUSE_MODE_VISIBLE, "pause releases pointer"):
        quit(1)
        return
    if not check(line("quit") != null, "normal quit control"):
        quit(1)
        return
    print("DEVICE WINDOW COMPLETE")
    await select("quit")
    await settle(5.0)
    quit(1)

func wait_for(predicate: Callable, timeout_ms := 12000) -> bool:
    var stop := Time.get_ticks_msec() + timeout_ms
    while not predicate.call() and Time.get_ticks_msec() < stop:
        await RenderingServer.frame_post_draw
    return predicate.call()

func meter_ready() -> bool:
    for _slot in range(5):
        if probe.Selected(climb) == "Wind":
            return check(await wait_for(func(): return probe.MeterReady(climb)), "weather meter fully out and ready")
        var previous: String = probe.Selected(climb)
        await key_press(KEY_G)
        if not check(await wait_for(func(): return probe.Selected(climb) != previous), "G selects another device"):
            return false
    return false

func key_edge(code: Key, pressed: bool):
    var event := InputEventKey.new()
    event.keycode = code
    event.physical_keycode = code
    event.pressed = pressed
    root.push_input(event, true)

func turn_off() -> bool:
    if not check(probe.MeterReady(climb) and probe.MeterOn(devices), "meter starts on and ready"):
        return false
    key_edge(KEY_L, true)
    var off := await wait_for(func(): return not probe.MeterOn(devices))
    key_edge(KEY_L, false)
    await RenderingServer.frame_post_draw
    return check(off and not probe.MeterOn(devices), "long L switches off and release leaves it off")

func interruption(switch_key: Key, label: String, expected: String) -> bool:
    if not await meter_ready() or not await turn_off():
        return false
    key_edge(KEY_L, true)
    await RenderingServer.frame_post_draw
    if not check(probe.HoldingPower(devices), label + " starts with a short L held against an off meter"):
        return false
    key_edge(switch_key, true)
    if not check(await wait_for(func(): return probe.Selected(climb) == expected and probe.Outgoing(climb) > 0),
        label + " changes selection while the meter is still visible"):
        return false
    key_edge(switch_key, false)
    if not check(not probe.HoldingPower(devices) and not probe.MeterOn(devices), label + " cancels before L release"):
        return false
    key_edge(KEY_L, false)
    var frames := 0
    var started := Time.get_ticks_msec()
    while probe.Outgoing(climb) > 0 and Time.get_ticks_msec() - started < 12000:
        await RenderingServer.frame_post_draw
        if not check(not probe.MeterOn(devices), label + " meter stays off"):
            return false
        frames += 1
        if frames == 1:
            capture(label)
    print("DEVICE MOTION ", label, " outgoing_frames=", frames, " time_ms=", Time.get_ticks_msec() - started)
    return check(frames >= 3 and probe.Outgoing(climb) == 0 and not probe.MeterOn(devices), label + " finishes without phantom activation")

func capture(label: String):
    var frame := root.get_texture().get_image()
    frame.resize(320, 180, Image.INTERPOLATE_LANCZOS)
    var encoded := Marshalls.raw_to_base64(frame.save_png_to_buffer())
    for i in range(0, encoded.length(), 3500):
        print("DEVICE PNG ", label, " ", i, " ", encoded.substr(i, 3500))

func click_to_capture():
    var at := root.get_visible_rect().get_center()
    await hover(at)
    for pressed in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = at
        event.global_position = at
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = pressed
        root.push_input(event, true)
        await settle()

