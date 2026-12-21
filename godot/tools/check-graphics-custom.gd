# From godot/ on Linux after build and import, once per language with a fresh profile.
# for lang in en ru; do
#   profile=$(mktemp -d) || exit 1
#   touch "$profile/new-climb.fixture"
#   XDG_DATA_HOME="$profile" EVEREST_NEW_CLIMB="$lang:keyboard:first" godot --headless --fixed-fps 60 --script tools/check-graphics-custom.gd || exit 1
#   rm -rf -- "$profile"
# done
extends "res://tools/check-graphics-resize.gd"

func run():
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    root.size = HD
    await settle(2)
    await select("settings")
    await select("graphics")
    quality(0)
    await key_press(KEY_RIGHT)
    quality(1)
    await key_press(KEY_DOWN)
    await key_press(KEY_RIGHT) # Medium except for 85% resolution.
    quality(-1)
    await resize_to(FULL_HD, "1632 × 918")
    quality(-1)
    await resize_to(Vector2i(960, 540), "816 × 459")
    quality(-1)
    await key_press(KEY_LEFT) # Restore the exact rows without picking a preset.
    quality(1)
    await joy(JOY_BUTTON_DPAD_DOWN)
    await joy(JOY_BUTTON_DPAD_LEFT) # Change only shadows.
    hints("shadows", true)
    quality(-1)
    var saved := file_text("user://settings.cfg")
    await back("graphics")
    hints("graphics")
    await select("graphics")
    hints("quality")
    quality(-1)
    check(file_text("user://settings.cfg") == saved, "reopening keeps the custom settings")
    await click(presets()[2])
    quality(2)
    print("Graphics custom ", language, " failures=", failures)
    unload_current_scene()
    await settle(0.2)
    quit(0 if failures == 0 else 1)

func presets() -> Array:
    return line("quality").find_children("*", "Label", true, false).filter(func(l): return l.theme_type_variation == "Choice")

func quality(index: int):
    var choices := presets()
    var bright := choices.filter(func(l): return l.modulate.a == 1)
    check(choices.size() == 3 and bright == ([] if index < 0 else [choices[index]]), "preset " + str(index))
    var labels := current_scene.find_children("*", "Label", true, false)
    var custom := labels.filter(func(l): return l.is_visible_in_tree() and l.text == local("Custom", "Свои настройки"))
    if not check(custom.size() == (1 if index < 0 else 0), "Custom only when no preset matches") or index >= 0:
        return
    var cue: Label = custom[0]
    check(cue.focus_mode == Control.FOCUS_NONE and cue.mouse_filter == Control.MOUSE_FILTER_IGNORE, "status only")
    var area := cue.get_global_rect()
    check(root.get_visible_rect().encloses(area) and cue.get_line_count() == 1 and cue.get_visible_line_count() == 1
        and not labels.any(func(l): return l != cue and l.is_visible_in_tree() and l.get_global_rect().intersects(area)), "Custom fits without overlap")
