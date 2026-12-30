# Isolated full-window diagnostic. Run through check-own-catch-window.sh on hosted CI.
extends "res://tools/check-new-climb.gd"

var probe: Node
var climb: Node
var camera: Camera3D
var side_view: SubViewport
var side_camera: Camera3D

func _initialize():
    var home := OS.get_environment("XDG_DATA_HOME")
    var args := OS.get_cmdline_user_args()
    if home.is_empty() or not ProjectSettings.globalize_path("user://").begins_with(home + "/") or not FileAccess.file_exists(home + "/new-climb.fixture") or args != PackedStringArray(["--windowed", "--quality=low", "--scale=0.5", "--shadows=0", "--msaa=0", "--manual"]) or OS.has_environment("EVEREST_SCREENS"):
        push_error("Use the disposable profile with the specified windowed diagnostic options.")
        quit(1)
        return
    if DirAccess.dir_exists_absolute("user://saves") or FileAccess.file_exists("user://settings.cfg"):
        push_error("The diagnostic requires a fresh profile.")
        quit(1)
        return
    language = "en"
    mode = "mouse"
    var config := ConfigFile.new()
    config.set_value("interface", "language", language)
    if config.save("user://settings.cfg") != OK:
        quit(1)
        return
    run.call_deferred()

func run():
    print("CATCH BOOT request main scene")
    if not check(DisplayServer.get_name() == "X11", "native X11 window"):
        quit(1)
        return
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    while current_scene == null:
        await process_frame
    print("CATCH BOOT scene ready; mode=", DisplayServer.window_get_mode())
    await settle(2.0)
    print("CATCH BOOT menu ready")
    await select("climb")
    print("CATCH BOOT climb selected")
    await select("next")
    print("CATCH BOOT choices opened")
    await select("set-off")
    await settle(2.0)
    print("CATCH BOOT set off")
    climb = current_scene.get_node("Climb")
    if not check(not paused and climb.Underway and FileAccess.file_exists(SAVE), "live climb with fresh save"):
        quit(1)
        return
    camera = root.get_camera_3d()
    if not check(camera != null, "active first-person camera"):
        quit(1)
        return
    if Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
        await click_to_capture()
    if not check(Input.mouse_mode == Input.MOUSE_MODE_CAPTURED, "gameplay click captures the pointer"):
        quit(1)
        return
    probe = load("res://tools/OwnCatchWindowProbe.cs").new()
    current_scene.add_child(probe)
    var ready_until := Time.get_ticks_msec() + 15000
    while not probe.ReadyForReplay() and Time.get_ticks_msec() < ready_until:
        await RenderingServer.frame_post_draw
    if not check(probe.ReadyForReplay(), "own model and rope gear are ready"):
        quit(1)
        return
    var catch_passed := await accept_catch()
    if side_view != null:
        side_view.render_target_update_mode = SubViewport.UPDATE_DISABLED
    await key_press(KEY_ESCAPE)
    await settle(0.5)
    if not check(paused and Input.mouse_mode == Input.MOUSE_MODE_VISIBLE, "pause releases the pointer"):
        quit(1)
        return
    if not check(line("quit") != null, "normal quit control"):
        quit(1)
        return
    print("CATCH ACCEPTANCE ", "PASS" if catch_passed else "FAIL")
    print("CATCH WINDOW COMPLETE")
    await select("quit")
    await settle(5.0)
    quit(1)

func click_to_capture():
    var at := root.get_visible_rect().get_center()
    await hover(at)
    for pressed in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = at
        event.global_position = at
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = pressed
        root.push_input(event, true)
        await settle()

func set_held_key(key: int, pressed: bool):
    var motion := InputEventKey.new()
    motion.keycode = key
    motion.physical_keycode = key
    motion.pressed = pressed
    Input.parse_input_event(motion)

func set_up_side_view():
    side_view = SubViewport.new()
    side_view.size = Vector2i(320, 180)
    side_view.world_3d = root.world_3d
    side_view.gui_disable_input = true
    side_view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
    current_scene.add_child(side_view)
    side_camera = Camera3D.new()
    side_camera.projection = Camera3D.PROJECTION_ORTHOGONAL
    side_camera.size = 3.2
    side_camera.near = 0.05
    side_camera.cull_mask = camera.cull_mask
    side_camera.set_cull_mask_value(20, true)
    side_view.add_child(side_camera)
    side_camera.make_current()
    position_side_camera()
    process_frame.connect(position_side_camera)

func position_side_camera():
    if side_camera == null:
        return
    var focus: Vector3 = probe.SideFocus()
    side_camera.look_at_from_position(focus + probe.SideOffset(), focus, Vector3.UP)

func capture_side(number: int):
    var frame := side_view.get_texture().get_image()
    if not frame.is_empty():
        record_image(100 + number, frame)

func accept_catch() -> bool:
    if not check(probe.Stage(), "fresh manual climb with both devices on intact first-crevasse"):
        return false
    set_up_side_view()
    var approach_step: int = probe.Step() + 7
    while probe.Step() < approach_step:
        await RenderingServer.frame_post_draw
    var started := Time.get_ticks_msec()
    var next_trace := started
    set_held_key(KEY_SPACE, true)
    set_held_key(KEY_W, true)
    while not probe.OnTarget() and Time.get_ticks_msec() - started < 35000:
        await RenderingServer.frame_post_draw
        var position: Dictionary = probe.Sample()
        if Time.get_ticks_msec() >= next_trace:
            next_trace = Time.get_ticks_msec() + 1500
            print("CATCH APPROACH x=", position.x, " side=", position.side, " step=", position.step,
                " walk=", position.walk, " ladder=", position.ladder, " jumar=", position.jumar, " held=", position.held)
        if position.falling:
            break
    set_held_key(KEY_W, false)
    set_held_key(KEY_SPACE, false)
    var sample: Dictionary = probe.Sample()
    var released_at := Time.get_ticks_msec()
    while sample.jumar and Time.get_ticks_msec() - released_at < 2500:
        await RenderingServer.frame_post_draw
        sample = probe.Sample()
    print("CATCH STAGE RUNG step=", sample.step, " ", sample.x, " ", sample.y, " ladder=", sample.ladder, " both=", sample.both)
    if not check(probe.OnTarget() and not sample.jumar,
            "bound W and Space reach the first-crevasse rung, then the jumar locks again"):
        return false
    var top: float = sample.y
    record_image(0)
    capture_side(0)
    if not check(probe.Slip(), "one staged slip"):
        return false
    var samples := 0
    var still := 0
    var minimum_y := top
    var last_y := top
    var last_step: int = sample.step
    var minimum_ice := INF
    var minimum_limb := INF
    var worst_contact: Image
    var worst_side: Image
    var contact_fact := ""
    var maximum_mismatch := 0.0
    var linked := true
    var settled := false
    var yaw_before := 0.0
    var looking := 0
    started = Time.get_ticks_msec()
    while Time.get_ticks_msec() - started < 75000 and samples < 90:
        await RenderingServer.frame_post_draw
        sample = probe.Sample()
        if not sample.falling:
            if samples > 0:
                break
            continue
        samples += 1
        var y: float = sample.y
        minimum_y = minf(minimum_y, y)
        minimum_ice = minf(minimum_ice, float(sample.ice))
        if float(sample.limbs) < minimum_limb:
            minimum_limb = float(sample.limbs)
            if not String(sample.contact).is_empty():
                worst_contact = root.get_texture().get_image()
                worst_side = side_view.get_texture().get_image()
                contact_fact = "draw=%s step=%s %s" % [samples, sample.step, sample.contact]
        maximum_mismatch = maxf(maximum_mismatch, float(sample.mismatch))
        linked = linked and bool(sample.both) and bool(sample.drawn) and not bool(sample.injured) and float(sample.mismatch) >= 0.0
        var advanced: bool = int(sample.step) > last_step
        var clear_y := absf(y - last_y) < 0.028
        if advanced:
            still = still + 1 if sample.hanging and clear_y and top - minimum_y >= 1.0 else 0
            last_y = y
            last_step = sample.step
        print("CATCH DRAW n=", samples, " step=", sample.step, " y=", y, " hanging=", sample.hanging,
            " anchors=", sample.both, " rope_chords=", sample.first_chord, ",", sample.second_chord,
            " eye_delta=", sample.mismatch, " ice=", sample.ice, " limb=", sample.limbs)
        if samples == 6 or samples == 14 or samples == 25:
            record_image(samples)
            capture_side(samples)
        if settled and advanced:
            if not sample.hanging or not linked or not clear_y:
                break
            looking += 1
            if looking >= 6:
                record_image(20)
                capture_side(20)
                break
        elif not settled and still >= 7:
            settled = true
            yaw_before = sample.yaw
            record_image(10)
            capture_side(10)
            var aim := InputEventMouseMotion.new()
            aim.position = root.get_visible_rect().get_center()
            aim.relative = Vector2(70, 28)
            aim.screen_relative = aim.relative
            Input.parse_input_event(aim)
    print("CATCH WATCH draws=", samples, " settled=", settled, " post_aim=", looking, " elapsed_ms=", Time.get_ticks_msec() - started)
    if worst_contact != null:
        print("CATCH CONTACT ", contact_fact)
        record_image(99, worst_contact)
        if worst_side != null and not worst_side.is_empty():
            record_image(199, worst_side)
    var caught := check(settled and looking >= 6 and linked and probe.Airborne(),
        "both actual devices hold an unhauled airborne catch and settled hang")
    var clear := check(minimum_ice > 0.06 and minimum_limb >= -0.035 and maximum_mismatch <= 0.0001,
        "drawn first-person eye follows the fall pose and clears the ice")
    var aim_ok := check(settled and absf(wrapf(float(sample.yaw) - yaw_before, -PI, PI)) > 0.025,
        "captured mouse still turns the hanging view")
    print("CATCH SUMMARY draws=", samples, " drop=", top - minimum_y, " ice=", minimum_ice,
        " limb=", minimum_limb, " eye_delta=", maximum_mismatch, " yaw_delta=", float(sample.yaw) - yaw_before)
    return caught and clear and aim_ok

func record_image(number: int, frame: Image = null):
    if frame == null:
        frame = root.get_texture().get_image()
    if number != 99 and frame.get_size() != Vector2i(320, 180):
        frame.resize(320, 180, Image.INTERPOLATE_LANCZOS)
    var encoded := Marshalls.raw_to_base64(frame.save_png_to_buffer())
    const CHUNK := 3000
    var chunks := ceili(float(encoded.length()) / CHUNK)
    for index in range(chunks):
        print("CATCH PNG ", number, " ", index + 1, "/", chunks, " ", encoded.substr(index * CHUNK, CHUNK))
