# From godot/ on Linux after import and build, once per fresh profile.
# for lang in en ru; do
#   profile=$(mktemp -d) || exit 1
#   touch "$profile/new-climb.fixture"
#   XDG_DATA_HOME="$profile" EVEREST_NEW_CLIMB="$lang:mouse:first" godot --headless --fixed-fps 60 --script tools/check-escape-echo.gd || exit 1
#   rm -rf -- "$profile"
# done
extends "res://tools/check-pack-close.gd"

var finished := false

func _finalize():
    # Walker quitting on the first echo would otherwise end this test with status 0.
    if not finished:
        push_error("Climb exited before the held Escape check finished.")
        quit(1)

func run():
    if replacing or mode != "mouse" or OS.has_environment("EVEREST_DEVICE") \
            or change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    await settle(2)
    for row in ["climb", "next", "set-off"]:
        await select(row)
    await settle(1.5)
    hud = current_scene.get_node("Hud/Climb")
    var climb := current_scene.get_node("Climb")
    if not check(climb.Underway and not paused and Input.mouse_mode == Input.MOUSE_MODE_VISIBLE, "live before first world click"):
        quit(1)
        return
    for key in [KEY_TAB, KEY_I]:
        tap(key)
        await settle(0.45)
        var title := local("Check yourself", "Проверить себя") if key == KEY_TAB else local("Pack", "Рюкзак")
        check(hud.Open != null and heading(title), title)
        button(KEY_ESCAPE, true)
        check(Input.is_key_pressed(KEY_ESCAPE) and hud.Open == null and not paused, "first Esc closes the sheet")
        await settle(0.45)
        for i in 3:
            button(KEY_ESCAPE, true, true)
            await settle()
        button(KEY_ESCAPE, false)
        await settle()
        check(climb.Underway and not paused and hud.Open == null and Input.mouse_mode == Input.MOUSE_MODE_VISIBLE,
            "synthetic Esc echoes leave the climb running")
    tap(KEY_ESCAPE)
    check(paused, "fresh Esc after release pauses the climb")
    print("Held Escape ", language, " failures=", failures)
    unload_current_scene()
    await settle(0.2)
    finished = true
    quit(0 if failures == 0 else 1)
