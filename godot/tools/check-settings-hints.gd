# Linux, after build/import in godot/. Use a fresh profile for each language.
# for lang in en ru; do
#   profile=$(mktemp -d) || exit 1
#   touch "$profile/new-climb.fixture"
#   XDG_DATA_HOME="$profile" EVEREST_NEW_CLIMB="$lang:keyboard:first" godot --headless --fixed-fps 60 --script tools/check-settings-hints.gd || exit 1
#   rm -rf -- "$profile"
# done
extends "res://tools/check-new-climb.gd"

func run():
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    await settle(2)
    await select("settings")
    await select("graphics")
    if not check(focus_key() == "quality", "Graphics opens on Quality"):
        quit(1)
        return
    await key_press(KEY_RIGHT) # High to Medium
    await back("graphics")
    var medium := file_text("user://settings.cfg")
    check(medium.contains('detail="medium"'), "Medium saved")
    for size in [Vector2i(1280, 720), Vector2i(1920, 1080)]:
        root.size = size
        await settle(0.3)
        hints("graphics")
        await key_press(KEY_UP)
        hints("screen")
        await key_press(KEY_UP)
        hints("language")
        await key_press(KEY_ENTER)
        check(focus_key() == "language" and has_text(local("Язык", "Language")), "language refresh keeps focus")
        await key_press(KEY_ENTER)
        await key_press(KEY_DOWN)
        await key_press(KEY_DOWN)
        hints("graphics")
        await key_press(KEY_RIGHT)
        hints("graphics")
        await key_press(KEY_ENTER)
        hints("quality")
        await back("graphics")
        hints("graphics")
        await joy(JOY_BUTTON_DPAD_DOWN)
        hints("fps", true)
        await joy(JOY_BUTTON_DPAD_DOWN)
        hints("hide-hud", true)
        await joy(JOY_BUTTON_DPAD_DOWN)
        hints("back", true)
        await stick(JOY_AXIS_LEFT_Y, -1)
        hints("hide-hud", true)
        await stick(JOY_AXIS_LEFT_Y, -1)
        hints("fps", true)
        await stick(JOY_AXIS_LEFT_Y, -1)
        hints("graphics", true)
        await joy(JOY_BUTTON_DPAD_LEFT)
        hints("graphics", true)
        await joy(JOY_BUTTON_A)
        hints("quality", true)
        await joy(JOY_BUTTON_B)
        hints("graphics", true)
        await hover(line("screen").get_global_rect().get_center())
        hints("screen")
        await hover(line("graphics").get_global_rect().get_center())
        hints("graphics")
        await click(line("graphics"))
        await settle(0.5)
        hints("quality")
        await click(line("back"))
        await settle(0.5)
        hints("graphics")
    await back("settings")
    check(file_text("user://settings.cfg") == medium, "navigation keeps settings")
    print("Settings hints ", language, " failures=", failures)
    unload_current_scene()
    await settle(0.2)
    quit(0 if failures == 0 else 1)

func hints(row: String, pad := false):
    var bar := current_scene.find_child("Hints", true, false) as Control
    var labels := bar.find_children("*", "Label", true, false)
    var words := labels.map(func(l): return l.text)
    var expected := ["←", "→", local("Change", "Изменить")]
    if row == "graphics":
        expected = ["A" if pad else "Enter", local("Select", "Выбрать")]
    expected.append_array(["B" if pad else "Esc", local("Back", "Назад")])
    check(focus_key() == row and words == expected, row + " " + str(words))
    var bounds := bar.get_global_rect()
    check(bar.is_visible_in_tree() and root.get_visible_rect().encloses(bounds), "footer fits " + str(root.size))
    check(labels.all(func(l): return bounds.encloses(l.get_global_rect()) and l.get_line_count() == 1 and l.get_visible_line_count() == 1), "complete single-line hints")
