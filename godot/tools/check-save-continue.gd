# Run tools/check-save-continue.sh; each phase is a separate process of the real main scene.
# No staged screens, benchmark, god mode or direct calls into saving/loading.
extends SceneTree

const SAVE := "user://saves/solo.json"
const CHOICES := "user://saves/choices.json"
var language := ""
var phase := ""
var failures := 0
var mouse_at := Vector2.ZERO

func _initialize():
    var parts := OS.get_environment("EVEREST_SAVE_CONTINUE_TEST").split(":")
    var profile := OS.get_environment("XDG_DATA_HOME")
    if parts.size() != 2 or not parts[0] in ["en", "ru"] or not parts[1] in ["start", "continue", "new"] or profile.is_empty() or not ProjectSettings.globalize_path("user://").begins_with(profile + "/") or not FileAccess.file_exists(profile + "/save-continue.fixture") or OS.has_environment("EVEREST_SCREENS") or not OS.get_cmdline_user_args().is_empty():
        push_error("Use the disposable profile created by check-save-continue.sh, without staged screens or game arguments.")
        quit(1)
        return
    language = parts[0]
    phase = parts[1]
    if phase == "start":
        if FileAccess.file_exists("user://settings.cfg") or DirAccess.dir_exists_absolute("user://saves"):
            quit(1)
            return
        var config := ConfigFile.new()
        config.set_value("interface", "language", language)
        if config.save("user://settings.cfg") != OK:
            quit(1)
            return
    elif not FileAccess.file_exists(SAVE) or not FileAccess.file_exists(CHOICES):
        quit(1)
        return
    run.call_deferred()

func check(ok: bool, what: String) -> bool:
    print("PASS " if ok else "FAIL ", language, " ", phase, ": ", what)
    if not ok:
        failures += 1
    return ok

func local(en: String, ru: String) -> String:
    return en if language == "en" else ru

func settle(seconds := 0.1):
    await create_timer(seconds, true).timeout
    await process_frame

func read_json(path: String) -> Dictionary:
    if not FileAccess.file_exists(path):
        return {}
    var data = JSON.parse_string(FileAccess.get_file_as_string(path))
    return data if data is Dictionary else {}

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

func value(row: Control) -> String:
    if row != null:
        for label in row.find_children("*", "Label", true, false):
            if label.theme_type_variation == "RowValue":
                return label.text
    return ""

func click(key: String, button := MOUSE_BUTTON_LEFT) -> bool:
    var row := line(key)
    if not check(row != null, "visible row " + key):
        return false
    var at := row.get_global_rect().get_center()
    var motion := InputEventMouseMotion.new()
    motion.position = at
    motion.global_position = at
    motion.relative = at - mouse_at
    mouse_at = at
    root.push_input(motion, true)
    await settle(0.2)
    for pressed in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = at
        event.global_position = at
        event.button_index = button
        event.pressed = pressed
        root.push_input(event, true)
        await settle()
    return true

func key_press(code: Key):
    for pressed in [true, false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.physical_keycode = code
        event.pressed = pressed
        root.push_input(event, true)
        await settle()

func food_count() -> String:
    var tile := line("food")
    if tile != null:
        for label in tile.find_children("*", "Label", true, false):
            if label.theme_type_variation == "TileCount":
                return label.text
    return ""

func player(state: Dictionary, rule: String) -> Dictionary:
    for climber in state.get(rule, {}).get("climbers", []):
        if climber.get("id") == "player":
            return climber
    return {}

func loadout(save: Dictionary, choices: Dictionary) -> bool:
    var start: Dictionary = save.get("scenario", {}).get("start", {})
    return not choices.is_empty() and player(start, "packs").get("items") == choices.get("pack") and player(start, "slope-physics").get("kit") == choices.get("kit")

func run():
    var settings := FileAccess.get_file_as_string("user://settings.cfg")
    var before := read_json(SAVE)
    var old_choices := read_json(CHOICES)
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    root.size = Vector2i(1920, 1080)
    await settle(2.0)
    var climb := current_scene.get_node("Climb")
    if phase == "start":
        if check(paused and not climb.Underway and line("new-climb") == null and has_text(local("Climb", "Начать восхождение")), "fresh menu offers Climb, not Continue") and check(read_json(SAVE).is_empty(), "stand-in not saved"):
            await start_climb(before, old_choices, climb)
    elif check(paused and climb.Underway and line("new-climb") != null and has_text(local("Go on climbing", "Продолжить восхождение")) and has_text(local("New climb", "Новое восхождение")), "saved menu offers localized Continue and New climb"):
        check(read_json(SAVE) == before and read_json(CHOICES) == old_choices, "menu does not overwrite existing save")
        var saved_position = player(before.get("rules", {}), "slope-physics").get("along")
        check(saved_position != null and abs(climb.Along - float(saved_position)) < 0.05, "player position loaded before Continue")
        if phase == "continue":
            await continue_climb(before, old_choices, climb)
        else:
            await start_climb(before, old_choices, climb)
    check(FileAccess.get_file_as_string("user://settings.cfg") == settings, "settings unchanged")
    print("Save/Continue ", language, " ", phase, ": ", failures, " failures")
    unload_current_scene()
    await settle(0.2)
    quit(0 if failures == 0 else 1)

func start_climb(before: Dictionary, old_choices: Dictionary, climb: Node):
    if not await click("climb" if phase == "start" else "new-climb"):
        return
    await settle(0.4)
    if not check(has_text(local("Your climber", "Ваш альпинист")), "localized questionnaire"):
        return
    var age_before := value(line("age"))
    if not await click("age", MOUSE_BUTTON_WHEEL_UP):
        return
    check(value(line("age")) != age_before, "changed age through questionnaire")
    if not await click("next"):
        return
    await settle(0.4)
    if not check(has_text(local("Your pack", "Твой рюкзак")), "localized pack"):
        return
    var food_before := value(line("food"))
    if phase == "new":
        check(food_before == "×1", "new climb pre-fills committed pack, not depleted live pack")
    if not await click("food", MOUSE_BUTTON_WHEEL_DOWN if phase == "start" else MOUSE_BUTTON_WHEEL_UP):
        return
    check(value(line("food")) != food_before, "changed food through pack")
    check(line("next") == null and has_text(local("Set off", "В путь")), "depart directly from the pack")
    check(has_text(local("Setting off replaces your saved climb.", "Выход на маршрут заменит текущее сохранение.")) == (phase == "new"), "warn only for replacement")
    check(read_json(SAVE) == before and read_json(CHOICES) == old_choices, "uncommitted choices leave previous save alone")
    if not await click("set-off"):
        return
    await settle(1.6)
    if not check(not paused and climb.Underway, "Set off starts real climb"):
        return
    var initial := read_json(SAVE)
    var choices := read_json(CHOICES)
    if not check(not initial.is_empty() and not choices.is_empty(), "climb and choices written"):
        return
    check(initial.get("step") == 0 and initial.get("actions") == [], "committed expedition starts at step zero")
    check(loadout(initial, choices), "chosen pack and kit committed into scenario")
    check(choices.get("kit") == {"crampons": true, "lamp": true, "water": true}, "new climb has prepared kit")
    check(player(initial["rules"], "slope-physics").get("kit") == choices["kit"], "live kit matches committed choices")
    check(player(initial["rules"], "body").get("water") == 0, "no initial thirst penalty")
    check(choices.get("answers", {}).get("age") == (41 if phase == "start" else 42), "changed questionnaire committed")
    check(choices.get("pack", {}).get("food") == (1 if phase == "start" else 2), "changed pack committed")
    var position = player(initial.get("rules", {}), "slope-physics").get("along")
    check(position != null and abs(climb.Along - float(position)) < 0.5, "new climb begins at saved starting position")
    if phase == "new":
        check(initial["scenario"]["seed"] != before["scenario"]["seed"], "new seed replaces old seed")
        check(before["step"] > initial["step"] and initial["rules"]["mountain-clock"]["steps"] == 0, "old simulation progress cleared")
        check(player(initial["rules"], "packs").get("items") == choices["pack"], "new live pack resets consumed inventory")
        return
    # Change real simulation inventory after Set off, through the normal live pack UI.
    await key_press(KEY_I)
    await settle(0.5)
    if not check(food_count() == "×1", "live pack shows committed food before use"):
        return
    if not await click("food"):
        return
    await settle(0.5)
    check(food_count() == "×0", "using food in live pack consumes it")
    await key_press(KEY_I)
    await advance_to_save(initial, choices, climb)

func continue_climb(before: Dictionary, choices: Dictionary, climb: Node):
    var committed := FileAccess.get_file_as_string(CHOICES)
    if not await click("climb"):
        return
    await settle(1.6)
    if not check(not paused and climb.Underway, "Continue starts resumed climb without pre-climb screens"):
        return
    await key_press(KEY_I)
    await settle(0.5)
    check(food_count() == "×0", "resumed live pack shows previously consumed food")
    await key_press(KEY_I)
    await advance_to_save(before, choices, climb)
    check(FileAccess.get_file_as_string(CHOICES) == committed, "Continue leaves saved choices byte-for-byte intact")

func advance_to_save(before: Dictionary, choices: Dictionary, climb: Node):
    # Wait for the ordinary ten-second autosave, not a call to Solo.Save.
    var after := read_json(SAVE)
    for i in 30:
        if after.get("step", 0) >= before["step"] + 200:
            break
        await settle(0.5)
        after = read_json(SAVE)
    check(after.get("step", 0) >= before["step"] + 200, "autosave advances committed step count")
    check(after.get("scenario") == before.get("scenario"), "same committed seed and scenario after playing")
    check(read_json(CHOICES) == choices and loadout(after, choices), "committed choices survive autosave")
    var expected_pack: Dictionary = choices["pack"].duplicate()
    expected_pack["food"] = 0.0
    print("Saved live pack=", player(after.get("rules", {}), "packs").get("items"), " expected=", expected_pack, " kit=", player(after.get("rules", {}), "slope-physics").get("kit"))
    check(player(after.get("rules", {}), "packs").get("items") == expected_pack and player(after.get("rules", {}), "slope-physics").get("kit") == choices.get("kit"), "live pack preserves consumed food and committed kit")
    check(after.get("actions", []).size() >= before.get("actions", []).size(), "action history retained")
    check(after["step"] <= before["step"] + 240, "autosave continues from checkpoint rather than restarting")
    check(after.get("rules", {}).get("mountain-clock", {}).get("steps", 0) > before["rules"]["mountain-clock"]["steps"], "mountain clock progresses")
    print("Checkpoint seed=", after["scenario"]["seed"], " step=", after["step"], " along=", climb.Along)
