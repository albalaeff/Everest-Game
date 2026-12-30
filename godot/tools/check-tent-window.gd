# Isolated full-window diagnostic. Run through check-tent-window.sh on hosted CI.
extends "res://tools/check-new-climb.gd"

var probe: Node
var climb: Node
var camera: Camera3D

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
        print("TENT BOOT terrain drawing hidden; production terrain data retained")

func run():
    print("TENT BOOT request main scene")
    if not check(DisplayServer.get_name() == "X11", "native X11 window"):
        quit(1)
        return
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    while current_scene == null:
        await process_frame
    print("TENT BOOT scene ready; mode=", DisplayServer.window_get_mode())
    await settle(2.0)
    print("TENT BOOT menu ready")
    await select("climb")
    print("TENT BOOT climb selected")
    await select("next")
    print("TENT BOOT choices opened")
    await select("set-off")
    await settle(2.0)
    print("TENT BOOT set off")
    climb = current_scene.get_node("Climb")
    if not check(not paused and climb.Underway and FileAccess.file_exists(SAVE), "live climb with fresh save"):
        quit(1)
        return
    probe = load("res://tools/TentWindowProbe.cs").new()
    current_scene.add_child(probe)
    if not check(probe.SetUp(climb) >= 0, "near a real Base Camp tent"):
        quit(1)
        return
    await settle(0.5)
    camera = root.get_camera_3d()
    if not check(camera != null, "active first-person camera"):
        quit(1)
        return
    print("TENT POINTER before gameplay click=", Input.mouse_mode)
    if Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
        await click_to_capture()
    print("TENT POINTER after gameplay click=", Input.mouse_mode)
    if not check(Input.mouse_mode == Input.MOUSE_MODE_CAPTURED, "gameplay click captures the pointer"):
        quit(1)
        return
    if not await crawl("Outside", "GoingIn", "Inside", true):
        quit(1)
        return
    if not await crawl("Inside", "ComingOut", "Outside", true):
        quit(1)
        return
    if not await crawl("Outside", "GoingIn", "Inside", false):
        quit(1)
        return
    if not await crawl("Inside", "ComingOut", "Outside", false):
        quit(1)
        return
    await settle(0.4)
    await key_press(KEY_ESCAPE)
    await settle(0.5)
    if not check(paused and Input.mouse_mode == Input.MOUSE_MODE_VISIBLE, "pause releases the pointer"):
        quit(1)
        return
    if not check(line("quit") != null, "normal quit control"):
        quit(1)
        return
    print("TENT WINDOW COMPLETE")
    await select("quit")
    # Successful quit stops this scene before the fallback below.
    await settle(5.0)
    quit(1)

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

func crawl(start: String, moving: String, finish: String, repeat: bool) -> bool:
    if not check(probe.Phase(climb) == start, "settled " + start):
        return false
    var started := Time.get_ticks_msec()
    await key_press(KEY_T)
    while probe.Phase(climb) == start and Time.get_ticks_msec() - started < 2500:
        await RenderingServer.frame_post_draw
    if not check(probe.Phase(climb) == moving, "T starts " + moving):
        return false
    var first := camera.global_position
    var last := first
    var step := 0.0
    var frames := 0
    var repeated := false
    while probe.Phase(climb) == moving and Time.get_ticks_msec() - started < 15000:
        await RenderingServer.frame_post_draw
        var here := camera.global_position
        step = maxf(step, here.distance_to(last))
        last = here
        frames += 1
        var inside: float = probe.Inside(climb)
        if repeat and not repeated and inside >= 0.25 and inside <= 0.75:
            print("TENT MID CRAWL ", moving, " inside=", inside)
            await key_press(KEY_T)
            repeated = true
            if not check(probe.Phase(climb) == moving, "mid-crawl T keeps " + moving):
                return false
    if not check(repeated == repeat, moving + " sampled requested mid-crawl input"):
        return false
    var met := first.distance_to(last)
    print("TENT MOTION ", moving, " repeat=", repeat, " frames=", frames, " time_ms=", Time.get_ticks_msec() - started,
        " displacement=", met, " max_frame_step=", step, " phase=", probe.Phase(climb))
    return check(probe.Phase(climb) == finish and probe.Sheltered(climb) == (finish == "Inside")
        and frames >= 8 and met > 0.5 and step < 1.25, moving + " renders a continuous path to " + finish)
