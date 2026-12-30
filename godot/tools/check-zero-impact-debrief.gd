# Hosted Windows only. The runner provides a fresh APPDATA root and a validated solo save.
extends "res://tools/check-debrief-action.gd"

func _initialize():
    var home := OS.get_environment("APPDATA").replace("\\", "/").trim_suffix("/")
    var source := OS.get_environment("EVEREST_CAMP_SAVE")
    var user_dir := ProjectSettings.globalize_path("user://").replace("\\", "/")
    if not check(OS.get_name() == "Windows" and not home.is_empty() and user_dir.to_lower().begins_with(home.to_lower() + "/")
            and source.is_absolute_path() and not DirAccess.dir_exists_absolute("user://saves")
            and not FileAccess.file_exists("user://settings.cfg"), "fresh Windows profile"):
        quit(1)
        return
    if not check(DirAccess.make_dir_absolute("user://saves") == OK and DirAccess.copy_absolute(source, SAVE) == OK, "copy validated fixture"):
        quit(1)
        return
    run.call_deferred()

func visible_label(words: String) -> Label:
    for label in current_scene.find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and label.text.to_upper() == words.to_upper():
            return label
    return null

func fits(label: Label) -> bool:
    return label != null and root.get_visible_rect().encloses(label.get_global_rect()) \
        and label.size.y + 1 >= label.get_combined_minimum_size().y

func run():
    language = OS.get_environment("EVEREST_DEBRIEF_LANG")
    var config := ConfigFile.new()
    config.set_value("interface", "language", language)
    if language not in ["en", "ru"] or config.save("user://settings.cfg") != OK:
        quit(1)
        return
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    root.grab_focus()
    await settle(4.0)
    var climb := current_scene.get_node("Climb")
    var resume := line("climb")
    var replace_save := line("new-climb")
    print("REPORT ENTRY paused=", paused, " underway=", climb.Underway, " focus=", focus_key(), " continue=", resume != null)
    # Kathmandu precedes Continue in the current menu. Select the visible saved-climb action.
    if not check(paused and climb.Underway and resume != null and replace_save != null, "normal saved-climb entry"):
        quit(1)
        return
    await click(resume)
    await settle(3.0)
    print("REPORT DRAW opening frozen climb")
    RenderingServer.force_draw()
    await settle(0.7)
    var close := local("Close report", "Закрыть отчёт")
    var badge := visible_label(local("Cause unconfirmed", "Причина не подтверждена"))
    var explanation := visible_label(local("You died during the climb. The log does not confirm the cause.", "Ты погиб во время восхождения. Журнал не подтверждает причину."))
    var caption := visible_label(local("Falls with no rope to hold you", "Срывы без верёвки"))
    var action := visible_label(close)
    if not check(paused and focus_key() == "start-over" and line("continue") != null, "terminal report focus"):
        quit(1)
        return
    var labels_fit := fits(badge) and fits(explanation) and fits(caption) and fits(action)
    check(labels_fit, "localized badge, explanation, fall caption and Close report fit")
    if labels_fit:
        var count_labels := caption.get_parent().find_children("*", "Label", true, false)
        check(count_labels.any(func(l): return l.is_visible_in_tree() and l.text == "1"), "one unroped fall shown")
        check(not action.get_global_rect().intersects(explanation.get_global_rect()) and not action.get_global_rect().intersects(badge.get_global_rect()), "Close report is unobscured")
    check(footer() == ["Enter", local("Select", "Выбрать"), "Esc", close], "localized keyboard action")
    await joy(JOY_BUTTON_DPAD_UP)
    check(footer() == ["A", local("Select", "Выбрать"), "B", close], "localized controller action")
    print("REPORT DRAW localized panel")
    RenderingServer.force_draw()
    await process_frame
    print("REPORT ADAPTER ", RenderingServer.get_video_adapter_name())
    var frame := root.get_texture().get_image()
    var target := OS.get_environment("EVEREST_REPORT_FRAME")
    check(target.is_absolute_path() and frame != null and frame.get_width() == 1024 and frame.get_height() == 768 and frame.save_png(target) == OK, "1024x768 rendered report")
    var before := FileAccess.get_file_as_string(SAVE)
    await joy(JOY_BUTTON_B)
    await settle(0.7)
    check(not paused and current_scene.get_node("Hud").visible and line("continue") == null
        and not before.is_empty() and FileAccess.get_file_as_string(SAVE) == before, "B closes with unchanged save")
    unload_current_scene()
    await settle(0.2)
    print("REPORT PROOF ", language, " failures=", failures)
    quit(0 if failures == 0 else 1)
