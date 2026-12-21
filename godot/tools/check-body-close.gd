# From godot/ on Linux after import and build, once per fresh profile.
# for lang in en ru; do
#   profile=$(mktemp -d) || exit 1
#   touch "$profile/new-climb.fixture"
#   XDG_DATA_HOME="$profile" EVEREST_NEW_CLIMB="$lang:mouse:first" godot --headless --fixed-fps 60 --script tools/check-body-close.gd || exit 1
#   rm -rf -- "$profile"
# done
extends "res://tools/check-new-climb.gd"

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
    var hud := current_scene.get_node("Hud/Climb")
    var devices := current_scene.get_node("Devices")
    if not check(current_scene.get_node("Climb").Underway and not paused and not devices.Out, "fresh climb"):
        quit(1)
        return
    await key_press(KEY_Q)
    await settle(1.3)
    await key_press(KEY_TAB)
    await settle(0.45)
    var sheet := hud.Open as Control
    if not check(sheet != null and devices.get_node("Radio").is_visible_in_tree() and heading(local("Check yourself", "Проверить себя")), "self-check over radio"):
        quit(1)
        return
    await joy(JOY_BUTTON_B)
    if not check(hud.Open == sheet and not paused, "B leaves the self-check open"):
        quit(1)
        return
    for size in [Vector2i(1280, 720), Vector2i(1920, 1080), Vector2i(1024, 768)]:
        root.size = size
        await settle(0.3)
        var labels := sheet.find_children("*", "Label", true, false).filter(func(l):
            return l.is_visible_in_tree() and l.theme_type_variation in ["KeyName", "Hint"])
        var words := labels.map(func(l): return l.text)
        if not check(words == ["Tab", local("Close", "Закрыть")], str(size) + " " + str(words)):
            continue
        var pair := labels[1].get_parent() as Control
        var bounds := pair.get_global_rect()
        check(root.get_visible_rect().encloses(bounds) and sheet.get_global_rect().encloses(bounds)
            and pair.position.x == sheet.get_theme_constant("left", "Sheet")
            and bounds.end.y == size.y - sheet.get_theme_constant("bottom", "Sheet"), "hint fits at the sheet's foot")
        check(labels.all(func(l): return bounds.encloses(l.get_global_rect()) and l.get_visible_line_count() == 1), "both labels fit")
    await key_press(KEY_TAB)
    await settle(0.45)
    check(hud.Open == null and not paused and devices.Out, "Tab closes only the self-check")
    await key_press(KEY_TAB)
    await settle(0.45)
    await key_press(KEY_ESCAPE)
    await settle(1.3)
    check(hud.Open != null and not paused and not devices.Out, "Esc stows the radio first")
    await key_press(KEY_ESCAPE)
    check(hud.Open == null and not paused, "empty-handed Esc still closes")
    print("Self-check close ", language, " failures=", failures)
    unload_current_scene()
    await settle(0.3)
    quit(0 if failures == 0 else 1)
