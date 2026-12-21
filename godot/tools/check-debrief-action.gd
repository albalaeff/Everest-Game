# Linux, after build/import with a display. Use a disposable solo save from the last 10 m
# before Camp 1, a death or a completed evacuation. The inherited setup copies it to a fresh profile.
# Repeat for ru and each outcome from godot/.
# XDG_DATA_HOME="$(mktemp -d)" EVEREST_CAMP_SAVE=/path/to/solo.json EVEREST_DEBRIEF_LANG=en \
#   godot --fixed-fps 30 --disable-render-loop --script tools/check-debrief-action.gd -- --windowed
extends "res://tools/check-camp-arrival.gd"

func footer() -> Array:
    var bar := current_scene.get_node("Screens").find_child("Hints", true, false)
    return bar.find_children("*", "Label", true, false).map(func(l): return l.text)

func run():
    language = OS.get_environment("EVEREST_DEBRIEF_LANG")
    var config := ConfigFile.new()
    config.set_value("interface", "language", language)
    if language not in ["en", "ru"] or config.save("user://settings.cfg") != OK:
        quit(1)
        return
    var before = JSON.parse_string(FileAccess.get_file_as_string(SAVE))
    var page: Dictionary = before.rules.logbook.pages[0]
    var terminal := page.get("died") != null or page.get("evacuated") != null
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    root.grab_focus()
    await settle(2)
    if not check(current_scene.get_node("Climb").Underway and focus_key() == "climb", "saved climb"):
        quit(1)
        return
    await click(line("climb"))
    await settle(1.7)
    if not terminal:
        forward(true)
        await settle(12)
        forward(false)
    RenderingServer.force_draw()
    await settle(0.7)
    var first := "start-over" if terminal else "continue"
    if not check(paused and focus_key() == first and line("continue") != null and line("start-over") != null, "debrief focus"):
        quit(1)
        return
    var action := local("Close report", "Закрыть отчёт") if terminal else local("Continue", "Продолжить")
    var labels := line("continue").find_children("*", "Label", true, false)
    check(labels.any(func(l): return l.is_visible_in_tree() and l.text == action), "row " + action)
    check(footer() == ["Enter", local("Select", "Выбрать"), "Esc", action], "keyboard footer")
    await joy(JOY_BUTTON_DPAD_UP)
    check(footer() == ["A", local("Select", "Выбрать"), "B", action], "controller footer")
    var report := FileAccess.get_file_as_string(SAVE)
    await joy(JOY_BUTTON_B)
    await settle(0.7)
    check(not paused and current_scene.get_node("Hud").visible and line("continue") == null
        and FileAccess.get_file_as_string(SAVE) == report, "B closes without starting over")
    unload_current_scene()
    await settle(0.2)
    quit(0 if failures == 0 else 1)
