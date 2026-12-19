# Linux, from godot/ after import. Only menus support the gamepad. The held radio uses keys.
# dotnet build Everest.csproj -p:CheckRadio=true
# for lang in en ru; do for input in mouse keyboard gamepad; do
#   profile=$(mktemp -d) || exit 1
#   touch "$profile/new-climb.fixture"
#   XDG_DATA_HOME="$profile" EVEREST_NEW_CLIMB="$lang:$input:first" godot --headless --fixed-fps 30 --script tools/check-radio.gd || exit 1
#   rm -rf -- "$profile"
# done; done
extends "res://tools/check-new-climb.gd"

func run():
    if replacing or OS.has_environment("EVEREST_DEVICE") or change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    await scene_changed
    root.size = Vector2i(1920, 1080)
    await settle(2)
    if not check(has_text(local("Climb", "Начать восхождение")), "localized main menu"):
        quit(1)
        return
    for row in ["climb", "next", "set-off"]:
        await select(row)
    await settle(1.5)
    var climb := current_scene.get_node("Climb")
    var devices := current_scene.get_node("Devices")
    if not check(climb.Underway and not paused and not climb.Immortal, "normal New Game") \
            or not check(devices.has_method("HeardRadioChecks"), "build with -p:CheckRadio=true"):
        quit(1)
        return
    # The player sets off just past the camp boundary. Walk back into it with S.
    await button(KEY_S, true)
    for i in 200:
        if devices.InsideBaseCamp:
            break
        await process_frame
    await button(KEY_S, false)
    await settle(0.5)
    if check(devices.InsideBaseCamp, "inside Base Camp at %.2f m" % climb.Along):
        await radio_check(devices)
    print("Radio ", language, " ", mode, ": ", failures, " failures")
    unload_current_scene()
    await settle(0.2)
    quit(0 if failures == 0 else 1)

func button(code: Key, pressed: bool):
    var event := InputEventKey.new()
    event.keycode = code
    event.physical_keycode = code
    event.pressed = pressed
    Input.parse_input_event(event)
    Input.flush_buffered_events()
    await settle()

func radio_check(devices):
    var radio := devices.get_node("Radio") as Node3D
    var plate := devices.get_node("DeviceCaptions").get_child(0) as Control
    check(not devices.Out and not plate.is_visible_in_tree(), "empty hands, no caption")
    await key_press(KEY_Q)
    await settle(1.5)
    check(radio.is_visible_in_tree() and plate.is_visible_in_tree() and devices.RadioLines.is_empty(), "Q raises radio with fresh caption")
    await key_press(KEY_DOWN)
    check(devices.PickedPhrase == "position", "Down moves selection")
    await key_press(KEY_UP)
    if not check(devices.PickedPhrase == "radio-check" and devices.HeardRadioChecks(0), "Up selects radio-check without sending"):
        return
    var said := "You: " + local("Base Camp, radio check.", "База, проверка связи.")
    var heard := "BaseCamp: " + local("Loud and clear.", "Слышу хорошо.")
    var exchange := PackedStringArray([said, heard])
    await key_press(KEY_ENTER)
    check(devices.RadioStatus == "Tx" and devices.RadioLines == PackedStringArray([said, "BaseCamp: "]), said + " (TX, awaiting answer)")
    await settle(1.5)
    check(devices.HeardRadioChecks(1), "one heard check on the Base Camp channel")
    check(plate.is_visible_in_tree() and devices.RadioStatus == "Rx" and devices.RadioLines == exchange, heard + " (RX)")
    await settle(2.5)
    check(devices.RadioStatus == "Idle", "RX indicator clears")
    await key_press(KEY_ESCAPE)
    await settle(1.1)
    check(not paused and not devices.Out and not plate.is_visible_in_tree(), "Esc clears caption and radio without pausing")
    await key_press(KEY_Q)
    await settle(1.5)
    check(devices.HeardRadioChecks(1) and devices.RadioLines == exchange, "reopening retains history without sending")

    # Release Enter after the radio has left the hand. Its delayed answer may enter the
    # log, but neither stowing nor switching away should cause another call on return.
    var expected := exchange.duplicate()
    var calls := 1
    for key in [KEY_Q, KEY_G]:
        if not check(devices.PickedPhrase == "radio-check", "check phrase still selected"):
            return
        await button(KEY_ENTER, true)
        await key_press(key)
        await button(KEY_ENTER, false)
        # Stowing takes 0.9 s. Watch every frame from then through the reply at 1.2 s.
        await settle(0.8)
        var hidden := true
        for i in 45:
            hidden = hidden and not plate.is_visible_in_tree()
            await process_frame
        calls += 1
        check(devices.Out == (key == KEY_G) and not radio.visible and hidden, OS.get_keycode_string(key) + " hides caption through late reply")
        check(devices.HeardRadioChecks(calls), "one more deliberate check")
        expected.append_array(exchange)
        await key_press(KEY_Q)
        await settle(2.5)
        print("Reopened ", devices.RadioStatus, " ", devices.RadioLines)
        check(radio.visible and plate.is_visible_in_tree() and devices.RadioStatus == "Idle" \
            and devices.HeardRadioChecks(calls) and devices.RadioLines == expected, "no repeat transmission on return")
    await key_press(KEY_ESCAPE)
    await settle(1.2)
    check(not paused and not devices.Out and not plate.is_visible_in_tree(), "caption hidden after final close")
