# Run in godot/ with Godot .NET, for en and ru, with and without --manual.
# EVEREST_SCREENS='open=climb;language=ru;frames=120' XDG_DATA_HOME="$(mktemp -d)" godot --headless --script tools/check-walk-keys.gd -- --hour=03:00
extends SceneTree

func _initialize():
    if not OS.get_environment("EVEREST_SCREENS").begins_with("open=climb;") or DirAccess.dir_exists_absolute("user://saves"):
        push_error("Use open=climb and a fresh user data directory.")
        quit(1)
        return
    check.call_deferred()

func check():
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    var hud = current_scene.get_node("Hud")
    # Screens stages samples on a deferred call. Restore live readings after it runs.
    await process_frame
    await process_frame
    hud.Staged = false
    for i in 4:
        await process_frame
    var manual = "--manual" in OS.get_cmdline_user_args()
    var ok = keys(hud, manual)
    for pressed in [true, false, true, false]:
        var event = InputEventKey.new()
        event.keycode = KEY_F1
        event.pressed = pressed
        root.push_input(event)
        await process_frame
    ok = keys(hud, manual) and ok
    quit(0 if ok else 1)

func keys(hud, manual):
    var caps = []
    var words = []
    for label in hud.find_children("*", "Label", true, false):
        if label.is_visible_in_tree():
            if label.theme_type_variation == "KeyName":
                caps.append(label.text)
            if label.theme_type_variation == "CardWords":
                words.append(label.text)
    print("Walk HUD: ", caps, " ", " ".join(words))
    var russian = "language=ru" in OS.get_environment("EVEREST_SCREENS")
    var start = "Держи W" if russian else "Hold W"
    return "W" in caps and "S" in caps and ("Shift" in caps) == manual and " ".join(words).begins_with(start)
