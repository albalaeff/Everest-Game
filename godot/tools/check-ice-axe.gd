# In godot/, run with a fresh XDG_DATA_HOME and a display that supports mouse capture.
# godot --fixed-fps 10 --script tools/check-ice-axe.gd -- --climb-through --seed=1 --no-screenshots --windowed --quality=medium
# X11 can also use --display-driver x11 --rendering-driver dummy for input-only checks.
# Climb-through omits Screens and its gamepad mappings. Test controller A/B from a normal menu launch.
extends SceneTree

var climb
var hud

func _initialize():
    var args := OS.get_cmdline_user_args()
    if (OS.get_environment("XDG_DATA_HOME").is_empty() or DirAccess.dir_exists_absolute("user://saves")
            or FileAccess.file_exists("user://settings.cfg") or OS.has_environment("EVEREST_SCREENS")
            or not "--climb-through" in args or not "--seed=1" in args or "--allow-skip" in args
            or DisplayServer.get_name() == "headless"):
        push_error("Use the climb-through arguments above, a display and a fresh profile.")
        quit(1)
        return
    run.call_deferred()

func frames(count):
    for i in count:
        await process_frame

func tap(code):
    for pressed in [true, false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.physical_keycode = code
        event.pressed = pressed
        root.push_input(event)

func click(button):
    for pressed in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = Vector2(root.size) / 2
        event.button_index = button
        event.pressed = pressed
        root.push_input(event, true)

func look(pixels):
    var motion := InputEventMouseMotion.new()
    motion.relative = pixels
    root.push_input(motion, true)
    await frames(4)

func prompt(words, style = "Prompt"):
    for label in hud.find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and label.theme_type_variation == style and label.text == words:
            return true
    return false

func check(ok, what):
    print("PASS " if ok else "FAIL ", what, " at ", climb.Along)
    if not ok:
        quit(1)
    return ok

func run():
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    climb = current_scene.get_node("Climb")
    hud = current_scene.get_node("Hud")
    # Use the route driver's W and look from Base Camp. Stop its automatic sheet dismissal
    # before the first bare wall. W remains held through the same steering as the player.
    for i in 1200:
        if climb.Along >= 82.0:
            break
        await process_frame
    current_scene.get_node("ClimbThrough").set_process(false)
    for i in 100:
        if climb.OwnIce:
            break
        await process_frame
    if not check(root.get_camera_3d() != null and climb.OwnIce and not climb.Immortal, "first ice sheet on the real approach"):
        return
    await frames(6)
    tap(KEY_ENTER)
    await frames(4)
    if Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
        click(MOUSE_BUTTON_LEFT)
        await frames(2)
    if not check(Input.mouse_mode == Input.MOUSE_MODE_CAPTURED and prompt("Adjust aim"), "mouse captured, low aim"):
        return
    await look(Vector2(0, 460))
    var ring = current_scene.get_node_or_null("IceTools/Ring")
    if not check((not ring or not ring.visible) and not prompt("Plant pick"), "no axe target at boots"):
        return
    click(MOUSE_BUTTON_LEFT)
    await look(Vector2(0, -720))
    if not check(prompt("Plant pick") and current_scene.get_node("IceTools/Ring").visible, "valid placement"):
        return
    var foot = climb.Along
    click(MOUSE_BUTTON_RIGHT)
    await frames(2)
    if not check(prompt("weight.", "CardWords") and not current_scene.get_node("IceTools/Ring").visible
            and not prompt("Plant pick") and not prompt("Plant higher"), "pick taking weight"):
        return
    await frames(18)
    if not check(climb.OwnIce and climb.Along > foot and prompt("Plant higher"), "up under the pick"):
        return
    var start = climb.Along
    tap(KEY_B)
    await frames(3)
    if not check(not climb.OwnIce and not current_scene.get_node("IceTools/Ring").visible, "B returns control"):
        return
    for i in 300:
        if climb.Along >= 88.875:
            break
        await process_frame
    if check(climb.Along >= 88.875 and climb.Along > start, "assisted climb reaches the lip after hand-back"):
        unload_current_scene()
        await frames(3)
        quit()
