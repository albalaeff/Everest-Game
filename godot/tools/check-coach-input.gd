# Actual beginner climb, through the main menu, questionnaire and pack (no staged screens).
# Run after import/build, for en/ru and mouse/gamepad:
# profile=$(mktemp -d)
# EVEREST_PRECLIMB_TEST=en:gamepad XDG_DATA_HOME="$profile" godot --headless --script tools/check-coach-input.gd
# rm -rf "$profile"
extends "res://tools/check-preclimb-input.gd"

func mouse_flow():
    await super.mouse_flow()
    if failures == 0:
        await coach_flow()

func gamepad_flow():
    await super.gamepad_flow()
    if failures == 0:
        await coach_flow()

func coach_flow():
    var climb := current_scene.get_node("Climb")
    var hud := current_scene.get_node("Hud")
    var words := PackedStringArray()
    for label in hud.find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and label.theme_type_variation == "CardWords":
            words.append(label.text)
    var card := " ".join(words)
    print("Beginner card: ", card)
    check(climb.Assisted and card.begins_with(local("Hold W", "Держи W")), "live assisted walk coach")
    check(card.contains(local("Gamepad: Start pauses; use keyboard and mouse to climb", "Геймпад: Start — пауза; для восхождения нужны клавиатура и мышь")), "coach explains controller's limited role")
    var camera := root.get_camera_3d()
    if not check(camera != null, "first-person camera exists"):
        return
    var before := camera.global_basis
    await stick(JOY_AXIS_RIGHT_X, 1.0)
    await stick(JOY_AXIS_RIGHT_Y, 1.0)
    await settle(0.3)
    check(camera.global_basis.is_equal_approx(before), "right stick does not look in first person")
    var along: float = climb.Along
    await stick(JOY_AXIS_LEFT_Y, -1.0)
    await settle(0.3)
    check(absf(climb.Along - along) < 0.01, "left stick does not walk in first person")
    before = camera.global_basis
    var motion := InputEventMouseMotion.new()
    motion.relative = Vector2(70, 0)
    motion.position = Vector2(root.size) / 2.0
    root.push_input(motion, true)
    await settle(0.3)
    check(camera.global_basis.is_equal_approx(before), "uncaptured mouse does not look")
    if DisplayServer.get_name() == "headless":
        print("LIMIT: headless display cannot capture the mouse; captured look needs a windowed run")
    else:
        var click_event := InputEventMouseButton.new()
        click_event.button_index = MOUSE_BUTTON_LEFT
        click_event.position = Vector2(root.size) / 2.0
        click_event.pressed = true
        root.push_input(click_event, true)
        await settle()
        click_event.pressed = false
        root.push_input(click_event, true)
        await settle()
        check(Input.mouse_mode == Input.MOUSE_MODE_CAPTURED, "click captures mouse")
        root.push_input(motion, true)
        await settle(0.3)
        check(not camera.global_basis.is_equal_approx(before), "mouse movement turns first-person camera")
    # Pause begins before the renderer freezes the picture. Headless doesn't draw that picture.
    await joy(JOY_BUTTON_START)
    await settle(0.2)
    check(paused, "controller Start pauses climb")
