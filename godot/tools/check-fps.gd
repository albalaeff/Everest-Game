# Run in a fresh hosted profile twice. See .github/workflows/fps-counter.yml.
extends "res://tools/check-new-climb.gd"

const CONFIG := "user://settings.cfg"

func _initialize():
    if OS.get_environment("GITHUB_ACTIONS") != "true" or not OS.has_environment("EVEREST_FPS_PHASE"):
        push_error("Use the disposable hosted FPS fixture.")
        quit(1)
        return
    if OS.get_environment("EVEREST_FPS_PHASE") == "fresh":
        if FileAccess.file_exists(CONFIG) or DirAccess.dir_exists_absolute("user://saves"):
            quit(1)
            return
        # A previous version saved a language but had no FPS preference.
        var config := ConfigFile.new()
        config.set_value("interface", "language", "en")
        if config.save(CONFIG) != OK:
            quit(1)
            return
    mode = "keyboard"
    run.call_deferred()

func run():
    var phase := OS.get_environment("EVEREST_FPS_PHASE")
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    # Skip the 3D menu background while navigating on the software adapter.
    root.disable_3d = true
    await settle(2.0)
    var counter := root.get_node_or_null("FrameRate") as CanvasLayer
    if not check(counter != null, "one shared FPS overlay"):
        quit(1)
        return
    var label := counter.get_node("Reading") as Label
    if phase == "fresh":
        check(not label.is_visible_in_tree() and counter.get_node("Refresh").is_stopped(), "off by default")
        await select("settings")
        await select("fps")
        check(label.is_visible_in_tree() and saved() and not counter.get_node("Refresh").is_stopped(), "Settings enables and saves FPS")
        check(label.mouse_filter == Control.MOUSE_FILTER_IGNORE and focus_key() == "fps", "never takes input")
        await key_press(KEY_F3)
        check(not label.is_visible_in_tree() and not saved(), "F3 hides and saves")
        await joy(JOY_BUTTON_DPAD_RIGHT)
        check(label.is_visible_in_tree() and saved(), "menu follows F3 and D-pad restores FPS")
        var repeat := InputEventKey.new()
        repeat.keycode = KEY_F3
        repeat.pressed = true
        repeat.echo = true
        root.push_input(repeat, true)
        check(label.is_visible_in_tree(), "key repeat ignored")
        check(has_text("FPS counter (F3)") and has_text("Off") and has_text("On"), "English FPS setting")
        if not check(line("hide-hud") != null and has_text("Hide HUD (F4)"), "English Hide HUD setting"):
            quit(1)
            return
        await select("hide-hud")
        check(not label.is_visible_in_tree() and saved() and hidden(), "hide HUD leaves FPS enabled")
        await key_press(KEY_LEFT)
        check(label.is_visible_in_tree() and not hidden(), "show HUD again without a function key")
        await select("language")
        check(saved(), "changing language preserves FPS")
        check(has_text("Счётчик FPS (F3)") and has_text("Выкл.") and has_text("Вкл."), "Russian FPS setting")
        check(has_text("Скрыть интерфейс (F4)"), "Russian Hide HUD setting")
        var cap := Engine.max_fps
        Engine.max_fps = 12
        await settle(2.5)
        check(label.text.to_int() > 0 and label.text.to_int() <= 14, "reading follows a temporary frame cap " + label.text)
        Engine.max_fps = cap
        for size in [Vector2i(960, 540), Vector2i(1280, 720)]:
            root.size = size
            await settle(0.3)
            var bounds := label.get_global_rect()
            check(root.get_visible_rect().encloses(bounds) and label.get_line_count() == 1, "reading fits " + str(size))
            check(bounds.end.y <= size.y / 30.0, "clear of upper HUD " + str(bounds))
        root.disable_3d = false
        await capture("settings")
        root.disable_3d = true
        await back("settings")
        await select("climb")
        await select("next")
        await select("set-off")
        await settle(1.5)
        check(not paused and label.is_visible_in_tree(), "counter on climb")
        root.disable_3d = false
        await capture("climb")
        await toggle_hud("climb", label)
        # Enable during the one frame that Pause is copying into the frozen background.
        await key_press(KEY_F3)
        check(not label.is_visible_in_tree(), "counter hidden before pause")
        await process_frame
        for code in [KEY_ESCAPE, KEY_F3]:
            for pressed in [true, false]:
                var key := InputEventKey.new()
                key.keycode = code
                key.physical_keycode = code
                key.pressed = pressed
                root.push_input(key, true)
        check(paused and saved() and not label.is_visible_in_tree(), "same-frame F3 saved but excluded from pause capture")
        await settle(0.6)
        check(paused and label.is_visible_in_tree(), "live counter restored in pause")
        await capture("paused-on")
        await key_press(KEY_F3)
        check(not label.is_visible_in_tree(), "F3 while paused")
        await capture("paused-off", false)
        await key_press(KEY_F3)
        await select("settings")
        await select("hide-hud")
        check(paused and hidden() and saved() and not label.is_visible_in_tree(), "climb Settings hides HUD")
    elif phase == "restore":
        check(not label.is_visible_in_tree() and saved() and hidden(), "hidden HUD and enabled FPS restored after relaunch")
        check(has_text("Настройки"), "F3 preserved the new language")
        await select("settings")
        await select("hide-hud")
        check(label.is_visible_in_tree() and not hidden(), "restore after relaunch from Settings")
        await back("settings")
        for place in ["kathmandu", "swayambhu"]:
            root.disable_3d = true
            paused = false
            if change_scene_to_file("res://scenes/" + place + ".tscn") != OK:
                quit(1)
                return
            await scene_changed
            await settle(1.5)
            check(root.get_node("FrameRate") == counter and label.is_visible_in_tree(), "same counter in " + place)
            root.disable_3d = false
            await capture(place)
            await toggle_hud(place, label)
            await key_press(KEY_F3)
            check(not label.is_visible_in_tree() and counter.get_node("Refresh").is_stopped(), "off in " + place)
            if place == "kathmandu":
                await key_press(KEY_F3)
        check(not saved(), "off saved")
        root.disable_3d = true
        if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
            quit(1)
            return
        await scene_changed
        await settle(2.0)
        check(root.get_node("FrameRate") == counter and not label.is_visible_in_tree(), "return keeps counter off")
        await key_press(KEY_F3)
        check(label.is_visible_in_tree() and saved(), "shortcut still works on return")
    else:
        quit(1)
        return
    print("FPS ", phase, " failures=", failures)
    unload_current_scene()
    await settle(0.3)
    quit(0 if failures == 0 else 1)

func toggle_hud(place: String, label: Label):
    # Render the world for each comparison, skipping it between inputs on the software adapter.
    root.disable_3d = true
    var traffic: Control
    if place == "kathmandu":
        await key_press(KEY_F9)
        traffic = current_scene.get_node("TrafficOverlay").get_child(0)
        check(traffic.is_visible_in_tree(), "F9 overlay on")
    await key_press(KEY_F4)
    check(not paused and not label.is_visible_in_tree() and saved(), place + " F4 hides FPS without changing the preference")
    if traffic:
        check(not traffic.is_visible_in_tree(), "F4 hides traffic diagnostics")
    root.disable_3d = false
    await capture(place + "-hidden", false)
    root.disable_3d = true
    for modifier in ["echo", "shift_pressed", "ctrl_pressed", "meta_pressed", "alt_pressed"]:
        var event := InputEventKey.new()
        event.keycode = KEY_F4
        event.physical_keycode = KEY_F4
        event.pressed = true
        event.set(modifier, true)
        root.push_input(event, true)
        check(not label.is_visible_in_tree(), place + " ignores F4 with " + modifier)
    if place == "climb":
        var hud := current_scene.get_node("Hud/Climb")
        check(not hud.find_children("*", "Label", true, false).any(func(l): return l.is_visible_in_tree()), "climb readouts hidden")
        check(not current_scene.get_node("Hud/PlaceBanner").is_visible_in_tree(), "place banner hidden")
        await key_press(KEY_Q)
        await settle(1.3)
        var captions := current_scene.get_node("Devices/DeviceCaptions").get_child(0) as Control
        check(captions.visible and not captions.is_visible_in_tree(), "active radio captions hidden")
        await key_press(KEY_Q)
        await settle(1.3)
        await key_press(KEY_TAB)
        await settle(0.45)
        check(hud.Open != null and hud.Open.is_visible_in_tree(), "self-check still opens")
        await key_press(KEY_TAB)
        await settle(0.45)
        check(hud.Open == null, "self-check closes")
    await key_press(KEY_F3)
    await key_press(KEY_F3)
    check(saved() and not label.is_visible_in_tree(), place + " F3 cannot bypass F4")
    await key_press(KEY_ESCAPE)
    await settle(0.6)
    check(paused, place + " can pause while hidden")
    await key_press(KEY_F4)
    check(not label.is_visible_in_tree(), place + " ignores F4 in menus")
    await capture(place + "-menu", false)
    if place == "kathmandu":
        await city_settings(label, traffic)
    await key_press(KEY_ESCAPE)
    await settle(0.6)
    check(not paused and not label.is_visible_in_tree(), place + " resumes with HUD hidden")
    root.disable_3d = true
    if place == "kathmandu":
        check(Input.mouse_mode == Input.MOUSE_MODE_CAPTURED, "resume returns mouse look")
        for pressed in [true, false]:
            var physical := InputEventKey.new()
            physical.physical_keycode = KEY_F4
            physical.pressed = pressed
            root.push_input(physical, true)
            await settle()
        check(not hidden(), "physical F4 restores HUD and saves")
    else:
        await key_press(KEY_F4)
    check(not paused and label.is_visible_in_tree() and saved(), place + " F4 restores HUD and FPS")
    if traffic:
        check(traffic.is_visible_in_tree(), "F4 restores traffic diagnostics")
        await key_press(KEY_ESCAPE)
        check(paused and not traffic.is_visible_in_tree(), "pause hides diagnostics even with the HUD on")
        root.disable_3d = false
        await capture("kathmandu-pause-en")
        root.disable_3d = true
        await key_press(KEY_ESCAPE)
        check(not paused and traffic.is_visible_in_tree(), "resume restores diagnostics")
        await key_press(KEY_F9)
    root.disable_3d = false
    await capture(place + "-restored")

func city_settings(label: Label, traffic: Control):
    var city := current_scene
    var feet := city.get_node("OnFoot") as Node3D
    var here := feet.global_position
    # The last choice is Settings, with or without the optional old city walk.
    await key_press(KEY_UP)
    await key_press(KEY_ENTER)
    await settle(0.5)
    if not check(paused and line("hide-hud") != null and has_text("Настройки"), "Kathmandu opens shared Settings"):
        return
    check(Input.mouse_mode == Input.MOUSE_MODE_VISIBLE and hidden(), "cursor free, F4 reflected in Settings")
    await select("graphics")
    await key_press(KEY_DOWN)
    await key_press(KEY_LEFT)
    check(paused and is_equal_approx(root.scaling_3d_scale, 0.75), "city resolution changes while paused")
    await key_press(KEY_RIGHT)
    await back("graphics")
    await select("hide-hud")
    check(label.is_visible_in_tree() and saved() and not hidden(), "Settings restores HUD hidden by F4")
    check(not traffic.is_visible_in_tree(), "F9 text stays out of Settings")
    root.disable_3d = false
    await capture("kathmandu-settings")
    root.disable_3d = true
    await select("language")
    check(has_text("Hide HUD (F4)") and not hidden() and saved(), "city language change preserves both switches")
    await key_press(KEY_ESCAPE)
    check(paused and line("hide-hud") == null, "Esc returns to the city pause menu")
    # Airport pause menu, fourth row in the 720-unit layout.
    var at := Vector2(140, 382) * minf(root.size.y / 720.0, root.size.x / 1100.0)
    await hover(at)
    for pressed in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = at
        event.global_position = at
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = pressed
        root.push_input(event, true)
        await settle()
    await settle(0.5)
    if not check(paused and line("hide-hud") != null, "click reopens Settings"):
        return
    var choices := line("hide-hud").find_children("*", "Label", true, false)
    await click(choices.back())
    check(hidden() and not label.is_visible_in_tree(), "click hides HUD again")
    root.disable_3d = false
    await capture("kathmandu-settings-en", false)
    root.disable_3d = true
    await click(line("back"))
    check(paused and line("hide-hud") == null and current_scene == city and feet.global_position == here, "Back keeps the same city and position paused")

func hidden() -> bool:
    var config := ConfigFile.new()
    return config.load(CONFIG) == OK and config.get_value("interface", "hide_hud", false)

func saved() -> bool:
    var config := ConfigFile.new()
    if not check(config.load(CONFIG) == OK and config.has_section_key("interface", "show_fps"), "saved preference present"):
        return false
    return config.get_value("interface", "show_fps")

func capture(place: String, shown := true):
    await RenderingServer.frame_post_draw
    await RenderingServer.frame_post_draw
    var label := root.get_node("FrameRate/Reading") as Label
    if shown:
        check(label.is_visible_in_tree() and label.text.ends_with(" FPS") and label.text.to_int() > 0, place + " live reading " + label.text)
    var image := root.get_texture().get_image()
    # Keep a small native-resolution HUD sample alongside the assertions in the job log.
    var corner := image.get_region(Rect2i(image.get_width() - 112, 0, 112, 42))
    print("FPS_CORNER ", place, " ", Marshalls.raw_to_base64(corner.save_png_to_buffer()))
    check(image.save_png(OS.get_environment("EVEREST_FPS_VIEWS").path_join(place + ".png")) == OK, "captured " + place)
