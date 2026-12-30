# Isolated full-window diagnostic. Run through check-tent-window.sh on hosted CI.
extends "res://tools/check-new-climb.gd"

var probe: Node
var climb: Node
var camera: Camera3D

func run():
    if not check(DisplayServer.get_name() == "X11", "native X11 window"):
        quit(1)
        return
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    root.size = Vector2i(640, 360)
    root.grab_focus()
    await settle(2.0)
    await select("climb")
    await select("next")
    await select("set-off")
    await settle(2.0)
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
    if not check(camera != null and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED, "rendered first-person view captures the pointer"):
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
    if repeat:
        await key_press(KEY_T)
        if not check(probe.Phase(climb) == moving, "repeat T keeps " + moving):
            return false
    while probe.Phase(climb) == moving and Time.get_ticks_msec() - started < 15000:
        await RenderingServer.frame_post_draw
        var here := camera.global_position
        step = maxf(step, here.distance_to(last))
        last = here
        frames += 1
    var met := first.distance_to(last)
    print("TENT MOTION ", moving, " repeat=", repeat, " frames=", frames, " time_ms=", Time.get_ticks_msec() - started,
        " displacement=", met, " max_frame_step=", step, " phase=", probe.Phase(climb))
    return check(probe.Phase(climb) == finish and probe.Sheltered(climb) == (finish == "Inside")
        and frames >= 8 and met > 0.5 and step < 1.25, moving + " renders a continuous path to " + finish)
