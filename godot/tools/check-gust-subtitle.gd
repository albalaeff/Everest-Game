# Linux, after build/import. Use the seed 2 high-pitch save at step 5658 (5674 with --manual).
# Repeat for ru in a fresh profile. Only the copy is played.
# XDG_DATA_HOME="$(mktemp -d)" EVEREST_GUST_LANG=en EVEREST_GUST_SAVE=/path/to/solo.json \
#   godot --headless --fixed-fps 60 --script tools/check-gust-subtitle.gd -- --quality=medium --windowed
extends "res://tools/check-save-continue.gd"

var manual := "--manual" in OS.get_cmdline_user_args()

func _initialize():
    phase = "manual" if manual else "assisted"
    language = OS.get_environment("EVEREST_GUST_LANG")
    var home := OS.get_environment("XDG_DATA_HOME")
    var source := OS.get_environment("EVEREST_GUST_SAVE")
    var args := PackedStringArray(["--quality=medium", "--windowed"])
    if manual:
        args.append("--manual")
    if (language not in ["en", "ru"] or not home.is_absolute_path() or not source.is_absolute_path()
            or not ProjectSettings.globalize_path("user://").begins_with(home + "/")
            or DirAccess.dir_exists_absolute("user://saves") or FileAccess.file_exists("user://settings.cfg")
            or OS.has_environment("EVEREST_SCREENS") or OS.has_environment("EVEREST_WEATHER")
            or OS.get_cmdline_user_args() != args):
        push_error("Use the seed 2 fixture and a fresh profile as above.")
        quit(1)
        return
    var config := ConfigFile.new()
    config.set_value("interface", "language", language)
    if (DirAccess.make_dir_absolute("user://saves") != OK or DirAccess.copy_absolute(source, SAVE) != OK
            or config.save("user://settings.cfg") != OK):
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

func subtitle() -> String:
    for label in current_scene.get_node("Hud").find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and label.theme_type_variation == "Said":
            return label.text
    return ""

func run():
    var save := read_json(SAVE)
    var start := 5674 if manual else 5658
    if not check(save.get("step") == start and save.get("scenario", {}).get("seed") == 2, "high-pitch checkpoint"):
        quit(1)
        return
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    root.grab_focus()
    await settle(2)
    var climb := current_scene.get_node("Climb")
    if not check(paused and climb.Underway and not climb.Immortal and climb.Assisted != manual
            and climb.Sherpa == "pemba", "Continue with Pemba") or not await click("climb"):
        quit(1)
        return
    var alert := local("Wind! You could lose your balance.", "Ветер! Можно потерять равновесие.")
    var original := local("Wind! Stand still till it's gone.", "Ветер! Замри, пока не пройдёт.")
    var ladder := local("Ladder. Me first, you watch. Bistari, bistari: slowly, slowly.",
        "Лестница. Я первый, ты смотришь. Бистари, бистари: медленно, медленно.")
    # At 60 Hz each simulation step lasts three frames. Count from the first unpaused frame.
    var press := 0 if manual else (5680 - start) * 3
    var warning := (5690 - start) * 3
    var lip := (5730 - start) * 3
    var replacement := warning + (211 if language == "en" else 188)
    var sample := 0
    for frame in 420:
        await process_frame
        if paused:
            continue
        if sample == press:
            forward(true)
        if sample == warning:
            check(root.has_focus() and Input.is_physical_key_pressed(KEY_W) and not climb.OwnIce, "W held at gust")
            check(has_text(local("Pemba", "Пемба")), "Pemba speaking")
        if sample == warning + 3:
            forward(false)
        if sample == replacement:
            check(subtitle() == ladder, "first-ladder.2 replaces gust.2 on its original frame")
            check(not Input.is_physical_key_pressed(KEY_W), "W released")
            if not manual:
                check(is_equal_approx(climb.Along, 521.0), "assisted climb stopped at the lip")
            break
        if sample >= warning:
            var expected := alert if not manual and sample < lip else original
            var actual := subtitle()
            if actual != expected:
                check(false, "sample %d expected '%s', got '%s'" % [sample, expected, actual])
                break
        sample += 1
    check(sample == replacement, "complete subtitle lifetime")
    unload_current_scene()
    await settle(0.2)
    quit(0 if failures == 0 else 1)
