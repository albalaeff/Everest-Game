# In godot/, after import and build, run each combination of en/ru and mouse/gamepad:
# profile=$(mktemp -d)
# EVEREST_PRECLIMB_TEST=en:mouse XDG_DATA_HOME="$profile" godot --headless --script tools/check-preclimb-input.gd
# rm -rf "$profile"
# This injects raw events into the real main scene, not calls to UI methods or a staged screen.
extends SceneTree

var failures := 0
var language := ""
var mode := ""
var mouse_at := Vector2.ZERO

func _initialize():
    var parts := OS.get_environment("EVEREST_PRECLIMB_TEST").split(":")
    if parts.size() != 2 or not parts[0] in ["en", "ru"] or not parts[1] in ["mouse", "gamepad"] or not OS.has_environment("XDG_DATA_HOME") or FileAccess.file_exists("user://settings.cfg") or DirAccess.dir_exists_absolute("user://saves") or OS.has_environment("EVEREST_SCREENS"):
        push_error("Use en/ru:mouse/gamepad, a fresh XDG_DATA_HOME, and no EVEREST_SCREENS.")
        quit(1)
        return
    language = parts[0]
    mode = parts[1]
    var config := ConfigFile.new()
    config.set_value("interface", "language", language)
    if config.save("user://settings.cfg") != OK:
        quit(1)
        return
    run.call_deferred()

func run():
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    root.size = Vector2i(1920, 1080)
    await settle(2.0)
    print("Preclimb ", language, " ", mode, " size ", root.size, " accept ", InputMap.action_get_events("ui_accept"), " cancel ", InputMap.action_get_events("ui_cancel"))
    if not check(focus_key() == "climb" and has_text(local("Climb", "Начать восхождение")), "localized main menu, initial focus"):
        quit(1)
        return
    if mode == "gamepad":
        await gamepad_flow()
    else:
        await mouse_flow()
    print("Preclimb ", language, " ", mode, ": ", failures, " failures")
    quit(0 if failures == 0 else 1)

func check(ok: bool, what: String) -> bool:
    print("PASS " if ok else "FAIL ", what)
    if not ok:
        failures += 1
    return ok

func local(en: String, ru: String) -> String:
    return en if language == "en" else ru

func settle(seconds := 0.06):
    await create_timer(seconds, true).timeout
    await process_frame

func focus_key() -> String:
    var focus := root.gui_get_focus_owner()
    if focus == null:
        return ""
    return str(focus.get("Key"))

func line(key: String) -> Control:
    for node in current_scene.find_children("*", "Control", true, false):
        if node.is_visible_in_tree() and node.get("Key") == key:
            return node
    return null

func has_text(words: String) -> bool:
    for label in current_scene.find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and label.text == words:
            return true
    return false

func heading(words: String) -> bool:
    for label in current_scene.find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and label.theme_type_variation == "SheetTitle" and label.text == words:
            return true
    return false

func value(row: Control) -> String:
    for label in row.find_children("*", "Label", true, false):
        if label.theme_type_variation == "RowValue":
            return label.text
    return ""

func answer_picture(row: Control, glyph: String) -> TextureRect:
    for picture in row.find_children("*", "TextureRect", true, false):
        if picture.texture != null and picture.texture.resource_path == "res://icons/ui/" + glyph + ".svg":
            return picture
    return null

func checked_kit_saved() -> bool:
    var saved = JSON.parse_string(FileAccess.get_file_as_string("user://saves/choices.json"))
    if not saved is Dictionary or not saved.get("kit") is Dictionary:
        return false
    var kit: Dictionary = saved["kit"]
    return kit.get("crampons") == true and kit.get("lamp") == true and kit.get("water") == true

func gear_state(expected: String) -> bool:
    for plate in current_scene.find_children("Said", "Control", true, false):
        if not plate.is_visible_in_tree():
            continue
        for picture in plate.find_children("*", "TextureRect", true, false):
            if picture.texture != null and picture.texture.resource_path == "res://icons/ui/" + expected + ".svg":
                return true
    return false

func hover(at: Vector2):
    var motion := InputEventMouseMotion.new()
    motion.position = at
    motion.global_position = at
    motion.relative = at - mouse_at
    mouse_at = at
    root.push_input(motion, true)
    await settle(0.2)

func click(row: Control, button := MOUSE_BUTTON_LEFT):
    var at := row.get_global_rect().get_center()
    await hover(at)
    for pressed in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = at
        event.global_position = at
        event.button_index = button
        event.pressed = pressed
        root.push_input(event, true)
        await settle()

func joy(button: JoyButton):
    for pressed in [true, false]:
        var event := InputEventJoypadButton.new()
        event.button_index = button
        event.pressed = pressed
        Input.parse_input_event(event)
        Input.flush_buffered_events()
        await settle()

func stick(axis: JoyAxis, direction: float):
    for strength in [direction, 0.0]:
        var event := InputEventJoypadMotion.new()
        event.axis = axis
        event.axis_value = strength
        Input.parse_input_event(event)
        Input.flush_buffered_events()
        await settle()

func go_to(key: String):
    for i in 30:
        if focus_key() == key:
            return
        await joy(JOY_BUTTON_DPAD_DOWN)
    check(false, "D-pad reached " + key)

func mouse_flow():
    await hover(line("settings").get_global_rect().get_center())
    check(focus_key() == "settings", "mouse hover moves focus")
    await click(line("climb"))
    await settle(0.5)
    if not check(heading(local("Your climber", "Ваш альпинист")), "mouse opens localized questionnaire"):
        return
    var age := line("age")
    var before := value(age)
    await click(age, MOUSE_BUTTON_WHEEL_UP)
    check(focus_key() == "age" and value(age) != before and not value(age).is_empty(), "mouse wheel changes age")
    await click(age, MOUSE_BUTTON_WHEEL_DOWN)
    check(value(age) == before, "mouse wheel reverses age")
    var illness := answer_picture(line("illness"), "headache")
    if not check(illness != null and illness.modulate.a < 0.9, "illness answer initially unchecked"):
        return
    await click(illness)
    check(illness.modulate.a > 0.9, "mouse toggles questionnaire answer")
    await click(illness)
    check(illness.modulate.a < 0.9, "mouse untoggles questionnaire answer")
    await click(line("next"))
    await settle(0.5)
    if not check(heading(local("Your pack", "Твой рюкзак")), "mouse opens localized pack"):
        return
    await click(line("next"))
    await settle(0.5)
    if not check(heading(local("Gear check", "Проверка снаряжения")), "mouse opens localized gear check"):
        return
    for key in ["crampons", "lamp", "water"]:
        var row := line(key)
        await hover(row.get_global_rect().get_center())
        check(focus_key() == key and gear_state("alert"), "mouse focuses unchecked " + key)
        for expected in ["check", "alert", "check"]:
            await click(row)
            check(focus_key() == key and gear_state(expected), "mouse " + key + " detail " + expected)
    await click(line("set-off"))
    await settle(1.5)
    check(not paused and current_scene.get_node("Climb").Underway, "mouse set off begins climb")
    check(checked_kit_saved(), "mouse checked kit saved in temporary profile")

func gamepad_flow():
    await joy(JOY_BUTTON_DPAD_UP)
    check(focus_key() == "quit", "D-pad wraps up")
    await stick(JOY_AXIS_LEFT_Y, 1)
    check(focus_key() == "climb", "stick wraps down")
    await go_to("settings")
    if not check(focus_key() == "settings", "D-pad moves to Settings"):
        return
    await joy(JOY_BUTTON_A)
    await settle(0.5)
    var opened := check(focus_key() != "settings" and line("climb") == null, "A opens Settings")
    if not opened:
        # Keep the B reproduction independent of a broken A. Enter Settings by mouse only for this check.
        await click(line("settings"))
        await settle(0.5)
        if not check(line("climb") == null, "mouse fallback opens Settings"):
            return
    await joy(JOY_BUTTON_B)
    await settle(0.5)
    var returned := check(focus_key() == "settings" and line("climb") != null, "B returns to main menu")
    if not opened or not returned:
        return
    await joy(JOY_BUTTON_DPAD_UP)
    await joy(JOY_BUTTON_A)
    await settle(0.5)
    if not check(heading(local("Your climber", "Ваш альпинист")), "A opens localized questionnaire"):
        return
    var age := line("age")
    var before := value(age)
    await joy(JOY_BUTTON_DPAD_RIGHT)
    check(value(age) != before and not value(age).is_empty(), "D-pad changes age")
    await stick(JOY_AXIS_LEFT_X, -1)
    check(value(age) == before, "stick reverses age")
    await joy(JOY_BUTTON_A)
    check(focus_key() == "height", "A advances numeric question")
    await go_to("illness")
    var illness := answer_picture(line("illness"), "headache")
    if not check(illness != null and illness.modulate.a < 0.9, "illness answer initially unchecked"):
        return
    await joy(JOY_BUTTON_A)
    check(illness.modulate.a > 0.9, "A toggles questionnaire answer")
    await joy(JOY_BUTTON_A)
    check(illness.modulate.a < 0.9, "A untoggles questionnaire answer")
    await go_to("next")
    await joy(JOY_BUTTON_A)
    await settle(0.5)
    if not check(heading(local("Your pack", "Твой рюкзак")), "A opens localized pack"):
        return
    await joy(JOY_BUTTON_B)
    await settle(0.5)
    check(heading(local("Your climber", "Ваш альпинист")) and focus_key() == "next", "B restores questionnaire focus")
    await joy(JOY_BUTTON_A)
    await settle(0.5)
    await go_to("next")
    await joy(JOY_BUTTON_A)
    await settle(0.5)
    if not check(heading(local("Gear check", "Проверка снаряжения")), "A opens localized gear check"):
        return
    for key in ["crampons", "lamp", "water"]:
        await go_to(key)
        check(focus_key() == key and gear_state("alert"), "gamepad focuses unchecked " + key)
        for expected in ["check", "alert", "check"]:
            await joy(JOY_BUTTON_A)
            check(focus_key() == key and gear_state(expected), "A toggles " + key + " detail " + expected)
    await joy(JOY_BUTTON_B)
    await settle(0.5)
    check(heading(local("Your pack", "Твой рюкзак")) and focus_key() == "next", "B restores pack focus")
    await joy(JOY_BUTTON_A)
    await settle(0.5)
    for key in ["crampons", "lamp", "water"]:
        await go_to(key)
        check(gear_state("check"), "reopened gear preserves " + key)
    await go_to("set-off")
    await joy(JOY_BUTTON_A)
    await settle(1.5)
    check(not paused and current_scene.get_node("Climb").Underway, "A set off begins climb")
    check(checked_kit_saved(), "gamepad checked kit saved in temporary profile")
