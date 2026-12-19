# From godot/ on Linux, after build/import. Each profile is disposable and used twice.
# for language in en ru; do for input in mouse keyboard gamepad; do
#   profile=$(mktemp -d)
#   touch "$profile/new-climb.fixture"
#   for phase in first replace; do
#     XDG_DATA_HOME="$profile" EVEREST_NEW_CLIMB="$language:$input:$phase" godot --headless --fixed-fps 60 --script tools/check-new-climb.gd || exit 1
#   done
#   rm -rf -- "$profile"
# done; done
extends "res://tools/check-preclimb-input.gd"

const SAVE := "user://saves/solo.json"
const CHOICES := "user://saves/choices.json"
var replacing := false

func _initialize():
    var parts := OS.get_environment("EVEREST_NEW_CLIMB").split(":")
    var home := OS.get_environment("XDG_DATA_HOME")
    if parts.size() != 3 or not parts[0] in ["en", "ru"] or not parts[1] in ["mouse", "keyboard", "gamepad"] or not parts[2] in ["first", "replace"]:
        quit(1)
        return
    language = parts[0]
    mode = parts[1]
    replacing = parts[2] == "replace"
    if home.is_empty() or not ProjectSettings.globalize_path("user://").begins_with(home + "/") or not FileAccess.file_exists(home + "/new-climb.fixture") or OS.has_environment("EVEREST_SCREENS") or not OS.get_cmdline_user_args().is_empty():
        push_error("Use the disposable profile above, without staged screens or game arguments.")
        quit(1)
        return
    if replacing:
        if not FileAccess.file_exists(SAVE) or not FileAccess.file_exists(CHOICES):
            quit(1)
            return
    else:
        if DirAccess.dir_exists_absolute("user://saves") or FileAccess.file_exists("user://settings.cfg"):
            quit(1)
            return
        var config := ConfigFile.new()
        config.set_value("interface", "language", language)
        if config.save("user://settings.cfg") != OK:
            quit(1)
            return
    run.call_deferred()

func key_press(code: Key):
    for pressed in [true, false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.physical_keycode = code
        event.pressed = pressed
        root.push_input(event, true)
        await settle()

func select(key: String):
    if not check(line(key) != null, "available " + key):
        return
    if mode == "mouse":
        await click(line(key))
    elif mode == "gamepad":
        await go_to(key)
        await joy(JOY_BUTTON_A)
    else:
        for i in 12:
            if focus_key() == key:
                break
            await key_press(KEY_TAB)
        if check(focus_key() == key, "Tab reaches " + key):
            await key_press(KEY_ENTER)
    await settle(0.5)

func back(expected: String):
    if mode == "mouse":
        await click(current_scene.find_child("Hints", true, false).get_child(-1))
    elif mode == "gamepad":
        await joy(JOY_BUTTON_B)
    else:
        await key_press(KEY_ESCAPE)
    await settle(0.5)
    check(focus_key() == expected, "Back restores " + expected)

func file_text(path: String) -> String:
    return FileAccess.get_file_as_string(path) if FileAccess.file_exists(path) else ""

func run():
    var save := file_text(SAVE)
    var choices := file_text(CHOICES)
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    root.size = Vector2i(1920, 1080)
    await settle(2)
    var start := "new-climb" if replacing else "climb"
    check(focus_key() == "climb" and (line("new-climb") != null) == replacing, "initial menu and focus")
    await select(start)
    check(focus_key() == "age", "questionnaire")
    var hints := current_scene.find_child("Hints", true, false) as Control
    check(line("next").get_global_rect().end.y < hints.get_global_rect().position.y, "questionnaire clears hints")
    await select("next")
    check(has_text(local("Check gear", "Проверить снаряжение")), "localized gear entry")
    check(has_text(local("Optional. Skipping checks affects your climb.", "По желанию. Пропущенные проверки влияют на подъём.")), "optional checks explained")
    var warning := local("Setting off replaces your saved climb.", "Выход на маршрут заменит текущее сохранение.")
    check(has_text(warning) == replacing, "save warning only when replacing")
    if not check(focus_key() == "jumar" and line("set-off") != null and line("crampons") == null, "pack offers direct departure"):
        quit(1)
        return
    for size in [Vector2i(1920, 1080), Vector2i(1280, 720), Vector2i(1024, 768), Vector2i(960, 540)]:
        root.size = size
        await settle(0.3)
        var panels := current_scene.find_children("Said", "Control", true, false).filter(func(node): return node.is_visible_in_tree())
        if not check(panels.size() == 1, "one pack detail panel"):
            quit(1)
            return
        var end := line("set-off").get_global_rect().end
        check(focus_key() == "jumar" and end.y < hints.global_position.y and end.x < panels[0].global_position.x, "departure clears hints and panel at " + str(size))
    var empty_water := replacing and mode == "mouse"
    if replacing:
        await select("next")
        check(has_text(warning), "optional departure also warns")
        await select("crampons")
        await back("next")
        await back("next")
        await back(start)
        check(file_text(SAVE) == save and file_text(CHOICES) == choices, "cancelling preserves both files")
        await select(start)
        await select("next")
        if empty_water:
            await click(line("water"), MOUSE_BUTTON_WHEEL_DOWN)
            await click(line("water"), MOUSE_BUTTON_WHEEL_DOWN)
            check(value(line("water")) == local("0 L", "0 л"), "empty water selection")
        await select("next")
        check(gear_state("alert"), "cancelled check discarded")
        check(has_text(local("Water supply checked", "Запас воды проверен")), "water check makes no quantity claim")
        await select("water" if empty_water else "lamp")
        await back("next")
    if mode == "mouse":
        await click(line("jumar"), MOUSE_BUTTON_WHEEL_UP if replacing else MOUSE_BUTTON_WHEEL_DOWN)
    elif mode == "gamepad":
        await go_to("jumar")
        await joy(JOY_BUTTON_DPAD_RIGHT if replacing else JOY_BUTTON_DPAD_LEFT)
    else:
        if replacing:
            await key_press(KEY_DOWN)
            await key_press(KEY_DOWN)
        await key_press(KEY_RIGHT if replacing else KEY_LEFT)
    check(value(line("jumar")) == ("×1" if replacing else "×0"), "jumar changed")
    check(file_text(SAVE) == save and file_text(CHOICES) == choices, "no write until departure")
    await select("set-off")
    await settle(1.2)
    check(not paused and current_scene.get_node("Climb").Underway and line("crampons") == null, "direct departure starts climb")
    var chosen = JSON.parse_string(file_text(CHOICES))
    var saved = JSON.parse_string(file_text(SAVE))
    if chosen is Dictionary and saved is Dictionary:
        check(chosen.kit == {"crampons": false, "lamp": replacing and not empty_water, "water": empty_water}, "only explicit checks committed")
        check(chosen.pack.jumar == int(replacing), "jumar selection")
        if empty_water:
            var pack = saved.rules.packs.climbers[0]
            check(pack.id == "player" and chosen.pack.water == 0 and pack.items.water == 0, "checking water adds no bottles")
        var player = saved.scenario.start["slope-physics"].climbers[0]
        check(player.id == "player" and player.kit == chosen.kit and player.gear.jumar == replacing, "actual player kit and gear")
    else:
        check(false, "new save and choices")
    print("New climb ", language, " ", mode, " replace=", replacing, ": ", failures, " failures")
    quit(0 if failures == 0 else 1)
