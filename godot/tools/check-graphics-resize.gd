# From godot/ on Linux, after import and build. Use a fresh profile for each language.
# for lang in en ru; do
#   profile=$(mktemp -d) || exit 1
#   touch "$profile/new-climb.fixture"
#   XDG_DATA_HOME="$profile" EVEREST_NEW_CLIMB="$lang:keyboard:first" godot --headless --fixed-fps 60 --script tools/check-graphics-resize.gd || exit 1
#   rm -rf -- "$profile"
# done
extends "res://tools/check-settings-hints.gd"

const HD := Vector2i(1280, 720)
const FULL_HD := Vector2i(1920, 1080)

func run():
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    root.size = HD
    await settle(2)
    await select("settings")
    var listeners := root.size_changed.get_connections().size()
    await select("graphics")
    hints("quality")
    await key_press(KEY_RIGHT) # High to Medium, still 100%.
    await resize_to(FULL_HD, "1920 × 1080")
    await resize_to(HD, "1280 × 720")
    await key_press(KEY_DOWN)
    await key_press(KEY_RIGHT) # Resolution to 85%.
    check(focus_key() == "resolution" and is_equal_approx(root.scaling_3d_scale, 0.85), "85% selected")
    await resize_to(FULL_HD, "1632 × 918")
    await resize_to(HD, "1088 × 612")
    await resize_to(Vector2i(960, 800), "816 × 680") # Same theme scale as HD.
    await resize_to(Vector2i(1010, 750), "858 × 638") # Both half pixels round to even.
    await resize_to(Vector2i(960, 540), "816 × 459")
    await back("graphics")
    hints("graphics")
    check(root.size_changed.get_connections().size() == listeners, "resize listener removed")
    root.size = FULL_HD
    await settle(0.3)
    await select("graphics")
    hints("quality")
    check(has_text(readout("1632 × 918")), "reopens at current size and scale")
    await resize_to(HD, "1088 × 612")
    await back("graphics")
    hints("graphics")
    check(root.size_changed.get_connections().size() == listeners, "no accumulated listeners")
    print("Graphics resize ", language, " failures=", failures)
    unload_current_scene()
    await settle(0.2)
    quit(0 if failures == 0 else 1)

func readout(pixels: String) -> String:
    return local("The 3D drawn at ", "3D рисуется в разрешении ") + pixels

func resize_to(size: Vector2i, pixels: String):
    var notes := current_scene.find_children("*", "Label", true, false).filter(func(l): return l.is_visible_in_tree() and l.theme_type_variation == "LineNote")
    if not check(notes.size() == 1, "one resolution note"):
        return
    var note: Label = notes[0]
    var focus := root.gui_get_focus_owner()
    var saved := file_text("user://settings.cfg")
    var scale := root.scaling_3d_scale
    root.size = size
    await settle(0.3)
    check(root.get_visible_rect().size == Vector2(size), "visible viewport " + str(size))
    check(root.gui_get_focus_owner() == focus and root.scaling_3d_scale == scale and file_text("user://settings.cfg") == saved, "focus, scale and settings unchanged")
    if check(is_instance_valid(note) and note.is_visible_in_tree(), "same label"):
        check(note.text == readout(pixels), "expected " + pixels + ", got " + note.text)
        var bounds := note.get_global_rect()
        check(root.get_visible_rect().encloses(bounds) and note.get_line_count() == 1 and note.get_visible_line_count() == 1
            and bounds.end.y < line("quality").global_position.y, "single line above choices")
