# Run in godot/ on a Linux display after build/import. Omit --manual to check assisted too.
# for lang in en ru; do
#   profile=$(mktemp -d) || exit 1
#   XDG_DATA_HOME="$profile" EVEREST_PRECLIMB_TEST="$lang:gamepad" godot --fixed-fps 30 --disable-render-loop --script tools/check-pause-controls.gd -- --windowed --manual || exit 1
#   rm -rf -- "$profile"
# done
extends "res://tools/check-preclimb-input.gd"

func run():
    if mode != "gamepad" or DisplayServer.get_name() == "headless":
        push_error("Use a fresh gamepad profile and a display that can draw the frozen climb.")
        quit(1)
        return
    await super.run()

func gamepad_flow():
    await super.gamepad_flow()
    if failures:
        return
    var cue := local("Gamepad for menus and pause. Use a keyboard and mouse to climb.",
        "Геймпад — для меню и паузы. Для восхождения нужны клавиатура и мышь.")
    check(not has_text(cue), "no pause note on the climb")
    root.size = Vector2i(960, 540)
    await settle(0.3)
    await joy(JOY_BUTTON_START)
    # Screens.Hold waits for the real climb picture before it opens Pause.
    RenderingServer.force_draw()
    await settle(0.6)
    if not check(paused and root.disable_3d and focus_key() == "resume", "Start opens Pause on Resume"):
        return
    var hints := current_scene.find_child("Hints", true, false) as Control
    var notes := current_scene.find_children("*", "Label", true, false).filter(func(l): return l.is_visible_in_tree() and l.text == cue)
    if not check(notes.size() == 1, "one localized note on Pause"):
        return
    var note := notes[0] as Label
    check(note.mouse_filter == Control.MOUSE_FILTER_IGNORE and note.focus_mode == Control.FOCUS_NONE, "noninteractive")
    for size in [Vector2i(960, 540), Vector2i(1024, 768), Vector2i(800, 720), Vector2i(1280, 720), Vector2i(1920, 1080)]:
        root.size = size
        await settle(0.3)
        RenderingServer.force_draw()
        var bounds := note.get_global_rect()
        check(root.get_visible_rect().encloses(bounds) and note.get_line_count() == 1 and note.get_visible_line_count() == 1, "note fits " + str(size))
        check(line("quit").get_global_rect().end.y < bounds.position.y and bounds.end.y < hints.global_position.y, "clear of rows and footer")
        check(focus_key() == "resume" and has_text("A") and has_text("B"), "same selection and gamepad hints")
    await joy(JOY_BUTTON_DPAD_UP)
    check(focus_key() == "quit", "wraps to Quit")
    await joy(JOY_BUTTON_B)
    await settle(0.6)
    check(not paused and not has_text(cue), "B resumes without the note")
