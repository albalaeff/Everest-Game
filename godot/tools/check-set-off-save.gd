# Linux bash, as an ordinary user, in godot/ after import and build.
# (set -eu
# for lang in en ru; do for phase in first replace; do (
#   XDG_DATA_HOME=$(mktemp -d)
#   export XDG_DATA_HOME
#   trap 'rm -rf -- "$XDG_DATA_HOME"' EXIT
#   touch "$XDG_DATA_HOME/new-climb.fixture"
#   if [ "$phase" = replace ]; then
#     touch "$XDG_DATA_HOME/save-continue.fixture"
#     EVEREST_SAVE_CONTINUE_TEST="$lang:start" godot --headless --fixed-fps 60 --script tools/check-save-continue.gd
#     chmod a-w "$XDG_DATA_HOME"/godot/app_userdata/*/saves/choices.json
#   fi
#   EVEREST_NEW_CLIMB="$lang:keyboard:$phase" godot --headless --fixed-fps 60 --script tools/check-set-off-save.gd
# ); done; done)
# Inherit the disposable-profile checks and ordinary input helpers.
extends "res://tools/check-new-climb.gd"

func run():
    var save := file_text(SAVE)
    var choices := file_text(CHOICES)
    if replacing:
        if not check((FileAccess.get_unix_permissions(CHOICES) & FileAccess.UNIX_WRITE_OWNER) == 0, "read-only choices fixture"):
            quit(1)
            return
    else:
        # A regular file prevents creating the directory on the first Set off.
        if FileAccess.file_exists("user://saves") or FileAccess.open("user://saves", FileAccess.WRITE) == null:
            quit(1)
            return
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    root.size = Vector2i(1280, 720)
    await settle(2)
    var climb := current_scene.get_node("Climb")
    var curtain := current_scene.find_child("Curtain", true, false) as Control
    var error := local("Couldn't save your choices. The new climb hasn't started. Select “Set off” to try again or choose “Back”.",
        "Не удалось сохранить выбор. Новое восхождение не началось. Выбери «В путь», чтобы повторить попытку, или «Назад».")
    await select("new-climb" if replacing else "climb")
    await select("next")
    await change_jumar(false)
    for attempt in 2:
        await select("set-off")
        await settle(1.0)
        if not check(paused and climb.Underway == replacing and not curtain.visible and is_zero_approx(curtain.modulate.a)
                and focus_key() == "set-off" and line("jumar") != null, "failed departure restores the pack and focus"):
            quit(1)
            return
        var panels := current_scene.find_children("Said", "Control", true, false).filter(func(node): return node.is_visible_in_tree())
        check(panels.size() == 1 and root.get_visible_rect().encloses(panels[0].get_global_rect()), "recovery panel fits")
        check(has_text(local("Setting off replaces your saved climb.", "Выход на маршрут заменит текущее сохранение.")) == replacing, "replacement warning retained")
        check(has_text(error) and value(line("jumar")) == "×0", "localized recovery and edited pack")
        check(file_text(SAVE) == save and file_text(CHOICES) == choices, "neither file changed")
    if replacing:
        await back("next")
        await back("new-climb")
        check(has_text(local("Go on climbing", "Продолжить восхождение")), "Continue still offered")
        await select("climb")
        await settle(11)
        var before = JSON.parse_string(save)
        var after = JSON.parse_string(file_text(SAVE))
        check(after is Dictionary and after.scenario == before.scenario and after.step > before.step and file_text(CHOICES) == choices,
            "Continue advances the previous autosave with its original choices")
    else:
        if DirAccess.remove_absolute("user://saves") != OK:
            quit(1)
            return
        await select("set-off")
        await settle(1.0)
        var chosen = JSON.parse_string(file_text(CHOICES))
        check(chosen is Dictionary and chosen.pack.jumar == 0 and chosen.kit == {"crampons": true, "lamp": true, "water": true},
            "retry keeps edited pack and prepared kit")
        check(FileAccess.file_exists(SAVE), "retry creates the first save")
    check(not paused and climb.Underway and not curtain.visible, "climbing after recovery")
    print("Set off save ", language, " replace=", replacing, ": ", failures, " failures")
    unload_current_scene()
    await settle(0.2)
    quit(0 if failures == 0 else 1)
