# Linux, from godot/ after import and build. Repeat with --fixed-fps 30.
# for lang in en ru; do
#   profile=$(mktemp -d) || exit 1
#   touch "$profile/new-climb.fixture"
#   XDG_DATA_HOME="$profile" EVEREST_NEW_CLIMB="$lang:mouse:first" godot --headless --fixed-fps 60 --script tools/check-pack-close.gd || exit 1
#   rm -rf -- "$profile"
# done
extends "res://tools/check-new-climb.gd"

var hud: Control

func button(code: Key, pressed: bool, echo := false):
    var event := InputEventKey.new()
    event.keycode = code
    event.physical_keycode = code
    event.pressed = pressed
    event.echo = echo
    Input.parse_input_event(event)
    Input.flush_buffered_events()

func tap(code: Key):
    button(code, true)
    button(code, false)

func count_of(item: String) -> String:
    var tile := line(item)
    if tile:
        for label in tile.find_children("*", "Label", true, false):
            if label.theme_type_variation == "TileCount":
                return label.text
    return ""

func check_hints(item: String, usable: bool):
    # Read the active sheet only. Its predecessor can still be sliding out.
    var actual := []
    for label in hud.Open.find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and label.theme_type_variation in ["KeyName", "Hint"]:
            actual.append(label.text)
    var expected := ["↕ ↔", local("Choose", "Выбрать")]
    if usable:
        expected.append_array(["Enter", local("Use", "Использовать")])
    expected.append_array(["-", "+", local("Leave · take", "Оставить · взять"), "Esc", local("Close", "Закрыть")])
    check(focus_key() == item and actual == expected, item + " " + count_of(item) + " hints " + str(actual))

func open_pack() -> bool:
    tap(KEY_I)
    await settle(0.45)
    return check(hud.Open != null and heading(local("Pack", "Рюкзак")) and focus_key() == "jumar" \
        and hud.Open.is_ancestor_of(root.gui_get_focus_owner()), "open pack owns fresh focus")

func click_now(tile: Control):
    var at := tile.get_global_rect().get_center()
    var motion := InputEventMouseMotion.new()
    motion.position = at
    motion.global_position = at
    root.push_input(motion, true)
    for down in [true, false]:
        var click_event := InputEventMouseButton.new()
        click_event.position = at
        click_event.global_position = at
        click_event.button_index = MOUSE_BUTTON_LEFT
        click_event.pressed = down
        root.push_input(click_event, true)

func try_closing(item: String):
    for i in (2 if item == "water" else 3):
        tap(KEY_RIGHT)
        await process_frame
    if not check(focus_key() == item, "focused " + item):
        return
    check_hints(item, true)
    var sheet: Control = hud.Open
    var tile := root.gui_get_focus_owner()
    tap(KEY_ESCAPE)
    check(not paused and hud.Open == null and root.gui_get_focus_owner() == null, "Esc releases focus immediately")
    # Hit the close boundary, mid-fade, the transparent end of the slide and after removal.
    tap(KEY_ENTER)
    var fading := false
    var transparent := false
    for frame in 20:
        await process_frame
        if not is_instance_valid(sheet):
            break
        if not fading and sheet.modulate.a > 0 and sheet.modulate.a < 0.7:
            fading = true
            tap(KEY_ENTER)
            for down in [true, false]:
                var pad := InputEventJoypadButton.new()
                pad.button_index = JOY_BUTTON_A
                pad.pressed = down
                root.push_input(pad, true)
        if not transparent and sheet.modulate.a == 0:
            transparent = true
            tap(KEY_ENTER)
            click_now(tile)
            check(root.gui_get_focus_owner() == null, "pointer cannot reclaim the fading tile")
    check(fading and transparent and not is_instance_valid(sheet), "fade, transparent slide and removal")
    tap(KEY_ENTER)
    await settle()

func run():
    if replacing or mode != "mouse" or change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    root.size = Vector2i(1920, 1080)
    await settle(2)
    await select("climb")
    await select("next")
    await click(line("food"), MOUSE_BUTTON_WHEEL_DOWN)
    await select("set-off")
    await settle(1.5)
    hud = current_scene.get_node("Hud/Climb")
    var choices := file_text(CHOICES)
    var start = JSON.parse_string(file_text(SAVE))
    if not check(not paused and current_scene.get_node("Climb").Underway and start.step == 0, "fresh climb") or not await open_pack():
        quit(1)
        return
    check_hints("jumar", false)
    await key_press(KEY_DOWN)
    check_hints("oxygen", false)
    await key_press(KEY_UP)
    check_hints("jumar", false)
    tap(KEY_ENTER)
    for item in ["water", "food"]:
        await try_closing(item)
        if not await open_pack():
            quit(1)
            return
        check(count_of("water") == local("2 L", "2 л") and count_of("food") == "×1", "unchanged after closing on " + item)

    await reopen_while_held()
    await use_open_pack()
    await check_save(start, choices)
    unload_current_scene()
    await settle(0.2)
    quit(0 if failures == 0 else 1)

func reopen_while_held():
    # Press Enter as the pack slides out and hold it while opening the next one.
    await joy(JOY_BUTTON_DPAD_RIGHT)
    check_hints("ice-tool", false)
    await joy(JOY_BUTTON_DPAD_RIGHT)
    check_hints("water", true)
    await joy(JOY_BUTTON_DPAD_LEFT)
    check_hints("ice-tool", false)
    await joy(JOY_BUTTON_DPAD_RIGHT)
    check(focus_key() == "water", "D-pad selects water before toggle")
    var old: Control = hud.Open
    tap(KEY_I)
    button(KEY_ENTER, true)
    await process_frame
    tap(KEY_I)
    check(is_instance_valid(old) and hud.Open != old and focus_key() == "jumar", "new focus during old slide")
    check_hints("jumar", false)
    await settle(0.45)
    tap(KEY_RIGHT)
    tap(KEY_RIGHT)
    button(KEY_ENTER, true, true)
    button(KEY_ENTER, false)
    await settle(0.3)
    check(focus_key() == "water" and count_of("water") == local("2 L", "2 л"), "echo and release do not drink")
    check_hints("water", true)

func use_open_pack():
    await key_press(KEY_ENTER)
    await settle(0.3)
    check(count_of("water") == local("1.5 L", "1,5 л"), "Enter drinks once")
    check_hints("water", true)
    await joy(JOY_BUTTON_A)
    await settle(0.3)
    check(count_of("water") == local("1 L", "1 л"), "gamepad A drinks once")
    await hover(line("helmet").get_global_rect().get_center())
    check_hints("helmet", false)
    await joy(JOY_BUTTON_A)
    await hover(line("food").get_global_rect().get_center())
    check_hints("food", true)
    await click(line("food"))
    await settle(0.3)
    check(focus_key() == "food" and count_of("food") == "×0", "click eats the bar")
    check_hints("food", false)
    await key_press(KEY_ENTER)
    await click(line("jumar"))
    await settle(0.3)
    check(count_of("food") == "×0" and count_of("jumar") == "×1", "empty food and gear cannot be used")

func check_save(start: Dictionary, choices: String):
    tap(KEY_ESCAPE)
    await settle(0.3)
    tap(KEY_ESCAPE)
    await settle(0.5)
    var saved = JSON.parse_string(file_text(SAVE))
    var items: Dictionary = JSON.parse_string(choices).pack
    items.water = 1.0
    items.food = 0.0
    var used := []
    for step in saved.actions:
        for action in step.actions:
            if action.kind == "use" and action.climber == "player":
                used.append(action.item)
    check(paused and saved.step > start.step and saved.scenario == start.scenario and file_text(CHOICES) == choices, "pause saves the same expedition")
    check(used == ["water", "water", "food"], "only deliberate uses saved")
    var player = saved.rules.packs.climbers[0]
    check(player.id == "player" and player.items == items, "saved inventory matches the open pack")
    print("Pack close ", language, " step ", saved.step, " uses ", used, " failures ", failures)
