# In godot/ with a display, after build/import. Use a solo save from the last 10 m before Camp 1
# with Pemba leading, or one already stopped behind him. The source save is only copied.
# Run once as below and once without --manual for the assisted control.
# XDG_DATA_HOME="$(mktemp -d)" EVEREST_CAMP_SAVE=/path/to/solo.json godot --fixed-fps 30 --script tools/check-camp-arrival.gd -- --windowed --manual
extends "res://tools/check-preclimb-input.gd"

const SAVE := "user://saves/solo.json"

func _initialize():
    var home := OS.get_environment("XDG_DATA_HOME")
    var source := OS.get_environment("EVEREST_CAMP_SAVE")
    if (home.is_empty() or not ProjectSettings.globalize_path("user://").begins_with(home + "/")
            or DirAccess.dir_exists_absolute("user://saves") or FileAccess.file_exists("user://settings.cfg")
            or OS.has_environment("EVEREST_SCREENS") or not source.is_absolute_path()):
        push_error("Use a fresh profile and an absolute path to the approach save.")
        quit(1)
        return
    for arg in OS.get_cmdline_user_args():
        if arg not in ["--manual", "--windowed"]:
            quit(1)
            return
    if DirAccess.make_dir_absolute("user://saves") != OK or DirAccess.copy_absolute(source, SAVE) != OK:
        quit(1)
        return
    run.call_deferred()

func forward(pressed: bool):
    var event := InputEventKey.new()
    event.keycode = KEY_W
    event.physical_keycode = KEY_W
    event.pressed = pressed
    Input.parse_input_event(event)
    Input.flush_buffered_events()

func run():
    var before = JSON.parse_string(FileAccess.get_file_as_string(SAVE))
    var edge: float = before.rules.sherpa.arrival.from
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    var climb = current_scene.get_node("Climb")
    root.grab_focus()
    await settle(2.2)
    var manual := "--manual" in OS.get_cmdline_user_args()
    if not check(paused and climb.Underway and not climb.Immortal and climb.Assisted == (not manual)
            and climb.Sherpa == "pemba" and climb.Along >= edge - 10 and climb.Along < edge
            and before.rules.logbook.pages[0].arrived == null and line("climb") != null, "Continue outside Camp 1"):
        quit(1)
        return
    await click(line("climb"))
    await settle(1.7)
    forward(true)
    check(root.has_focus() and Input.is_physical_key_pressed(KEY_W) and not paused, "holding W in play")
    await settle(12.0)
    forward(false)
    var player = climb.AlongOf(climb.Player)
    var pemba = climb.AlongOf(climb.Sherpa)
    print("Manual=", manual, " player=", player, " Pemba=", pemba, " camp=", edge)
    check(player >= edge and pemba > player, "player across the boundary with Pemba ahead")
    # The paused screen waits for a draw to freeze the picture, even with --disable-render-loop.
    RenderingServer.force_draw()
    await settle(0.7)
    var saved = JSON.parse_string(FileAccess.get_file_as_string(SAVE))
    check(saved.rules.logbook.pages[0].arrived != null, "arrival saved")
    for climber in saved.rules["slope-physics"].climbers:
        check(not climber.dead, climber.id + " alive")
    check(paused and line("continue") != null and line("start-over") != null
            and (has_text("Camp 1") or has_text("Лагерь 1")), "Camp 1 debrief")
    quit(0 if failures == 0 else 1)
