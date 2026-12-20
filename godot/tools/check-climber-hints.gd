# In godot/ after import and build, use a fresh profile for each language:
# for lang in en ru; do
#   profile=$(mktemp -d)
#   touch "$profile/new-climb.fixture"
#   XDG_DATA_HOME="$profile" EVEREST_NEW_CLIMB="$lang:gamepad:first" godot --headless --fixed-fps 60 --script tools/check-climber-hints.gd || exit 1
# done
extends "res://tools/check-new-climb.gd"

func run():
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    await settle(2)
    for size in [Vector2i(1280, 720), Vector2i(1920, 1080), Vector2i(1024, 768)]:
        root.size = size
        await settle(0.3)
        await select("climb")
        if not check(focus_key() == "age", "New Game starts on age"):
            break
        for row in ["height", "weight", "sex", "training", "experience", "illness"]:
            await joy(JOY_BUTTON_A)
            check(focus_key() == row, "A advances to " + row)
        var ams := answer_picture(line("illness"), "headache")
        var asthma := answer_picture(line("conditions"), "inhaler")
        check(ams.modulate.a < 0.9 and asthma.modulate.a < 0.9, "no answers ticked by advancing")
        hints("A", "↓ ↓")
        await joy(JOY_BUTTON_A)
        check(focus_key() == "illness" and ams.modulate.a > 0.9, "seventh A ticks AMS in place")
        hints("A", "↓ ↓")
        await joy(JOY_BUTTON_A)
        check(ams.modulate.a < 0.9, "A clears AMS")
        await joy(JOY_BUTTON_DPAD_RIGHT)
        check(has_text(local("Fluid on the lungs or the brain (HAPE, HACE)", "Жидкость в лёгких или в мозге (ВОЛ, ВОМ)")), "Right browses the second answer")
        await joy(JOY_BUTTON_DPAD_LEFT)
        check(ams.modulate.a < 0.9 and answer_picture(line("illness"), "lungs").modulate.a < 0.9, "browsing leaves both answers clear")
        await joy(JOY_BUTTON_DPAD_DOWN)
        check(focus_key() == "conditions", "Down reaches conditions")
        hints("A", "↓")
        await joy(JOY_BUTTON_DPAD_DOWN)
        check(focus_key() == "next", "Down reaches Next")
        hints("A")
        await joy(JOY_BUTTON_A)
        await settle(0.5)
        check(focus_key() == "jumar" and heading(local("Your pack", "Твой рюкзак")), "A opens pack")
        await back("next")
        hints("A")
        check(ams.modulate.a < 0.9 and asthma.modulate.a < 0.9, "answers still clear after Back")
        await key_press(KEY_UP)
        hints("Enter", "↓")
        await key_press(KEY_ENTER)
        check(focus_key() == "conditions" and asthma.modulate.a > 0.9, "Enter ticks asthma in place")
        await click(asthma)
        check(asthma.modulate.a < 0.9, "click clears asthma")
        await hover(ams.get_global_rect().get_center())
        hints("Enter", "↓ ↓")
        await hover(line("experience").get_global_rect().get_center())
        hints("Enter")
        await back("climb")
    check(not FileAccess.file_exists(CHOICES) and not FileAccess.file_exists(SAVE), "no writes before Set off")
    print("Climber hints ", language, " failures=", failures)
    quit(0 if failures == 0 else 1)

func hints(accept: String, down := ""):
    var bar := current_scene.find_child("Hints", true, false) as Control
    var bounds := bar.get_global_rect()
    var labels := bar.find_children("*", "Label", true, false)
    var words := labels.map(func(l): return l.text)
    var action := local("Select", "Выбрать")
    if not down.is_empty():
        action = local("Tick or untick  ·  %s to “Next”", "Поставить/снять галочку  ·  %s до «Дальше»") % down
    var arrows := local("Change", "Изменить") if down.is_empty() else local("Browse answers", "Варианты")
    check(words == ["←", "→", arrows, accept, action, "B" if accept == "A" else "Esc", local("Back", "Назад")], focus_key() + " " + str(words))
    check(root.get_visible_rect().encloses(bounds), "hint bar fits " + str(bounds))
    var next_text := line("next").find_children("*", "Label", true, false).filter(func(l): return l.is_visible_in_tree())
    check(next_text.size() == 1 and next_text[0].get_global_rect().end.y < bounds.position.y, "Next label clears hints")
    if not down.is_empty():
        var guide := current_scene.find_child("Said", true, false) as Control
        check(line("next").get_global_rect().end.y < bounds.position.y and bounds.end.x < guide.global_position.x, "toggle hints clear Next and the guide column")
    check(labels.all(func(l): return bounds.encloses(l.get_global_rect()) and l.get_line_count() == 1 and l.get_visible_line_count() == 1), "complete single-line hints")
