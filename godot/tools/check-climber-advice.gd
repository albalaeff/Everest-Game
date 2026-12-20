# In godot/ after import and build, reuse the New Game fixture and raw controls:
# for lang in en ru; do
#   profile=$(mktemp -d)
#   touch "$profile/new-climb.fixture"
#   XDG_DATA_HOME="$profile" EVEREST_NEW_CLIMB="$lang:keyboard:first" godot --headless --fixed-fps 60 --script tools/check-climber-advice.gd || exit 1
# done
extends "res://tools/check-new-climb.gd"

const LONG := ["much-less-fit", "older", "severe-obesity", "novice", "peak", "ams", "hape-hace",
    "asthma", "copd", "heart", "sleep-apnoea", "diabetes", "heart-attack-or-stroke"]
var words: Dictionary

func run():
    var source := ProjectSettings.globalize_path("res://").path_join("../content/climber.json")
    words = JSON.parse_string(FileAccess.get_file_as_string(source))[language]
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    await settle(2)
    for size in [Vector2i(1280, 720), Vector2i(1920, 1080), Vector2i(1024, 768)]:
        root.size = size
        await settle(0.3)
        await select("climb")
        if not check(focus_key() == "age", "New Game starts on age at " + str(size)):
            break
        await inspect_advice(["as-fit", "peak"])
        await longest()
        await inspect_advice(LONG)
        if size.x == 1920:
            root.size = Vector2i(1024, 768)
            await settle(0.3)
            await inspect_advice(LONG)
        var guide := current_scene.find_child("Said", true, false).find_children("*", "ScrollContainer", true, false)
        await joy(JOY_BUTTON_DPAD_DOWN)
        check(focus_key() == "next", "D-pad advances to Next")
        await joy(JOY_BUTTON_A)
        await settle(0.5)
        await key_press(KEY_PAGEDOWN)
        await joy(JOY_BUTTON_RIGHT_SHOULDER)
        check(focus_key() == "jumar" and guide.all(func(v): return v.scroll_vertical == 0), "pack keeps focus and hidden advice ignores input")
        await joy(JOY_BUTTON_B)
        await settle(0.5)
        check(focus_key() == "next" and value(line("age")) == "80", "Back keeps Next and answers")
        await back("climb")
    check(not FileAccess.file_exists(CHOICES) and not FileAccess.file_exists(SAVE), "no save during setup")
    print("Climber advice ", language, " failures=", failures)
    quit(0 if failures == 0 else 1)

# Reach all thirteen messages through the actual rows, including both illness and all six condition chips.
func longest():
    for steps in [40, -35, 85, 0, -4, -2]:
        for i in abs(steps):
            await key_press(KEY_LEFT if steps < 0 else KEY_RIGHT)
        await key_press(KEY_ENTER)
    for count in [2, 6]:
        if count == 6:
            await key_press(KEY_DOWN)
        for i in count:
            if i > 0:
                await key_press(KEY_RIGHT)
            await key_press(KEY_ENTER)
    await settle(0.3)
    check(focus_key() == "conditions" and value(line("height")) == "140" and value(line("weight")) == "160", "long profile")

func inspect_advice(names: Array):
    var panel := current_scene.find_child("Said", true, false) as Control
    var bounds := panel.get_global_rect()
    var hints := current_scene.find_child("Hints", true, false) as Control
    check(root.get_visible_rect().encloses(bounds) and not bounds.intersects(hints.get_global_rect()), "advice inside window clear of hints")
    check(line("next").get_global_rect().end.x < bounds.position.x, "questionnaire clear of advice")
    var labels := panel.find_children("*", "Label", true, false)
    var rows := labels.filter(func(l): return l.theme_type_variation == "GuideWords")
    var expected := names.map(func(id): return words["guide-" + id].replace("{age}", "59").replace("{peak}", local("7,000", "7\u00a0000")))
    check(rows.map(func(l): return l.text) == expected, "complete localized messages in order")
    var overflows := names == LONG
    var cue := labels.filter(func(l): return l.text.contains("PgDn") and l.text.contains("RB") and l.is_visible_in_tree())
    check(cue.size() == int(overflows) and cue.all(func(l): return bounds.encloses(l.get_global_rect())), "paging hint only on overflow")
    var views := panel.find_children("*", "ScrollContainer", true, false)
    if not check(views.size() == 1, "one bounded guide"):
        return
    var view := views[0] as ScrollContainer
    check(bounds.encloses(view.get_global_rect()) and view.scroll_vertical == 0, "starts at top inside panel")
    check(view.accessibility_name == words.guide and view.accessibility_region, "localized guide region")
    check(view.get_v_scroll_bar().visible == overflows and not view.get_h_scroll_bar().visible, "vertical scrollbar only when needed")
    check(rows.all(func(l): return l.get_theme_font_size("font_size") == panel.get_theme_font_size("font_size", "GuideWords") and l.get_visible_line_count() == l.get_line_count()), "full lines at guide font size")
    if not overflows:
        check(rows.all(func(l): return view.get_global_rect().encloses(l.get_global_rect())), "typical messages fit without scrolling")
        return
    for device in ["keyboard", "gamepad", "mouse"]:
        await read_all(view, rows, device)

func read_all(view: ScrollContainer, rows: Array, device: String):
    var focus := root.gui_get_focus_owner()
    var window := view.get_global_rect()
    var bar := view.get_v_scroll_bar()
    for down in [true, false]:
        var seen := {}
        for i in 32:
            for label in rows:
                if window.encloses(label.get_global_rect()):
                    seen[label] = true
            if (down and view.scroll_vertical >= bar.max_value - bar.page) or (not down and view.scroll_vertical == 0):
                break
            if device == "mouse":
                await click(view, MOUSE_BUTTON_WHEEL_DOWN if down else MOUSE_BUTTON_WHEEL_UP)
            elif device == "keyboard":
                await key_press(KEY_PAGEDOWN if down else KEY_PAGEUP)
            else:
                await joy(JOY_BUTTON_RIGHT_SHOULDER if down else JOY_BUTTON_LEFT_SHOULDER)
        var edge: Label = rows.back() if down else rows.front()
        check(seen.size() == rows.size() and window.encloses(edge.get_global_rect()), device + " reads every message through " + str(edge.get_global_rect()))
        check(root.gui_get_focus_owner() == focus, device + " keeps question focus")
    check(view.scroll_vertical == 0, device + " returns to top")
