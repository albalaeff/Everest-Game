# Hosted Windows only. The runner provides a fresh APPDATA root and a validated solo save.
extends "res://tools/check-debrief-action.gd"

var report_captured := false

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

func fits(tag: String, label: Label) -> bool:
    if label == null:
        return check(false, tag + " visible")
    var bounds := label.get_global_rect()
    var minimum := label.get_combined_minimum_size()
    print("REPORT LABEL ", tag, " rect=", bounds, " min=", minimum, " viewport=", root.get_visible_rect(), " text=", label.text)
    return check(bounds.size.x > 1 and root.get_visible_rect().encloses(bounds) and bounds.size.y + 1 >= minimum.y, tag + " fits")

func trace_report(phase: String):
    print("REPORT TRACE ", Time.get_ticks_msec(), " ms ", phase)

func select_continue(row: Control):
    var at := row.get_global_rect().get_center()
    var motion := InputEventMouseMotion.new()
    motion.position = at
    motion.global_position = at
    motion.relative = at - mouse_at
    mouse_at = at
    trace_report("before hover input")
    root.push_input(motion, true)
    trace_report("after hover input, before settle")
    await process_frame
    trace_report("after hover settle")
    for pressed in [true, false]:
        var phase := "mouse down" if pressed else "mouse up"
        var event := InputEventMouseButton.new()
        event.position = at
        event.global_position = at
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = pressed
        trace_report("before " + phase + " input")
        root.push_input(event, true)
        trace_report("after " + phase + " input, before settle")
        await process_frame
        trace_report("after " + phase + " settle")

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
    root.disable_3d = true
    root.size = Vector2i(1024, 768)
    root.grab_focus()
    await settle(2.0)
    var climb := current_scene.get_node("Climb")
    var resume := line("climb")
    var replace_save := line("new-climb")
    print("REPORT ENTRY paused=", paused, " underway=", climb.Underway, " focus=", focus_key(), " continue=", resume != null)
    # Kathmandu precedes Continue in the current menu. Select the visible saved-climb action.
    if not check(paused and climb.Underway and resume != null and replace_save != null, "normal saved-climb entry"):
        quit(1)
        return
    var hud := current_scene.get_node("Hud") as CanvasLayer
    if not check(hud != null, "native climb HUD is available"):
        quit(1)
        return
    # Keep real input and state updates. Enable the world for the actual frozen report frame.
    hud.visibility_changed.connect(func():
        if not report_captured and paused and not hud.visible and line("climb") == null:
            root.disable_3d = false
            trace_report("native world enabled for terminal hold")
        elif hud.visible and report_captured:
            root.disable_3d = true
    )
    await select_continue(resume)
    var resumed := not paused
    for frame_index in range(46):
        if line("continue") != null and line("start-over") != null:
            break
        if not paused and not resumed:
            resumed = true
            trace_report("climb unpaused")
        if resumed and paused and not hud.visible and line("climb") == null:
            trace_report("terminal hold reached; before frozen draw")
            root.disable_3d = false
            RenderingServer.force_draw()
            trace_report("after frozen draw")
            break
        if frame_index % 12 == 0:
            print("REPORT WAIT ", Time.get_ticks_msec(), " ms frame=", frame_index, " paused=", paused, " menu=", line("climb") != null, " hud=", hud.visible)
        await process_frame
    for frame_index in range(8):
        if line("continue") != null and line("start-over") != null:
            break
        await process_frame
    if OS.get_environment("EVEREST_DEBRIEF_QUIT_PROBE") == "1":
        await follow_ordinary_quit()
        return
    var close := local("Close report", "Закрыть отчёт")
    var badge := visible_label(local("Cause unconfirmed", "Причина не подтверждена"))
    var explanation := visible_label(local("You died during the climb. The log does not confirm the cause.", "Ты погиб во время восхождения. Журнал не подтверждает причину."))
    var caption := visible_label(local("Falls with no rope to hold you", "Срывы без верёвки"))
    var action := visible_label(close)
    if not check(paused and focus_key() == "start-over" and line("continue") != null, "terminal report focus"):
        quit(1)
        return
    check(footer() == ["Enter", local("Select", "Выбрать"), "Esc", close], "localized keyboard action")
    await joy(JOY_BUTTON_DPAD_UP)
    check(footer() == ["A", local("Select", "Выбрать"), "B", close], "localized controller action")
    # Give the queued container layout time to settle before the evidence frame.
    await process_frame
    await process_frame
    print("REPORT DRAW localized panel")
    RenderingServer.force_draw()
    await process_frame
    print("REPORT ADAPTER ", RenderingServer.get_video_adapter_name())
    var frame := root.get_texture().get_image()
    fits("badge", badge)
    fits("explanation", explanation)
    fits("fall caption", caption)
    fits("Close report", action)
    if caption != null:
        var count_labels := caption.get_parent().find_children("*", "Label", true, false)
        check(count_labels.any(func(l): return l.is_visible_in_tree() and l.text == "1"), "one unroped fall shown")
    if action != null and explanation != null and badge != null:
        check(not action.get_global_rect().intersects(explanation.get_global_rect()) and not action.get_global_rect().intersects(badge.get_global_rect()), "Close report is unobscured")
    var target := OS.get_environment("EVEREST_REPORT_FRAME").replace("\\", "/")
    if frame != null:
        print("REPORT FRAME pixels=", frame.get_size(), " window=", root.size, " viewport=", root.get_visible_rect())
        check(target.is_absolute_path() and frame.save_png(target) == OK, "native report screenshot saved")
        check(frame.get_size() == Vector2i(1024, 768), "1024x768 rendered report")
    else:
        check(false, "native report screenshot available")
    report_captured = true
    var before := FileAccess.get_file_as_string(SAVE)
    await joy(JOY_BUTTON_B)
    await settle(0.7)
    check(not paused and current_scene.get_node("Hud").visible and line("continue") == null
        and not before.is_empty() and FileAccess.get_file_as_string(SAVE) == before, "B closes with unchanged save")
    unload_current_scene()
    await settle(0.2)
    print("REPORT PROOF ", language, " failures=", failures)
    quit(0 if failures == 0 else 1)

# Diagnostic only: use the real Pause menu Quit after the report is dismissed.
func follow_ordinary_quit():
    if not check(paused and line("continue") != null and line("start-over") != null, "terminal report ready for Quit comparison"):
        quit(1)
        return
    report_captured = true
    var before := FileAccess.get_file_as_string(SAVE)
    await joy(JOY_BUTTON_B)
    await settle(0.7)
    if not check(not paused and current_scene.get_node("Hud").visible and line("continue") == null
            and not before.is_empty() and FileAccess.get_file_as_string(SAVE) == before,
            "return from report without changing save"):
        quit(1)
        return
    await joy(JOY_BUTTON_START)
    RenderingServer.force_draw()
    await settle(0.25)
    if not check(paused and line("resume") != null and line("quit") != null, "ordinary Pause menu"):
        quit(1)
        return
    await go_to("quit")
    if not check(focus_key() == "quit" and failures == 0, "ordinary Quit focused"):
        quit(1)
        return
    print("REPORT QUIT invoking Pause menu")
    await joy(JOY_BUTTON_A)
    await settle(3.0)
    push_error("Ordinary Quit did not close the game")
    quit(1)
