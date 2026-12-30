# Isolated full-window diagnostic. Run through check-treatment-window.sh on hosted CI.
extends "res://tools/check-new-climb.gd"

var probe: Node
var climb: Node
var camera: Camera3D
var side_view: SubViewport
var side_camera: Camera3D

func _initialize():
    var home := OS.get_environment("XDG_DATA_HOME")
    var args := OS.get_cmdline_user_args()
    if home.is_empty() or not ProjectSettings.globalize_path("user://").begins_with(home + "/") or not FileAccess.file_exists(home + "/new-climb.fixture") or args != PackedStringArray(["--windowed", "--quality=low", "--scale=0.5", "--shadows=0", "--msaa=0"]) or OS.has_environment("EVEREST_SCREENS"):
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
    print("AID BOOT request main scene")
    if not check(DisplayServer.get_name() == "X11", "native X11 window"):
        quit(1)
        return
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    while current_scene == null:
        await process_frame
    print("AID BOOT scene ready; mode=", DisplayServer.window_get_mode())
    await settle(2.0)
    print("AID BOOT menu ready")
    await select("climb")
    print("AID BOOT climb selected")
    await select("next")
    print("AID BOOT choices opened")
    await select("set-off")
    await settle(2.0)
    print("AID BOOT set off")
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
    probe = load("res://tools/TreatmentWindowProbe.cs").new()
    current_scene.add_child(probe)
    var started := Time.get_ticks_msec()
    while not probe.ReadyForRescue() and Time.get_ticks_msec() - started < 15000:
        await RenderingServer.frame_post_draw
    var along: float = probe.Begin()
    if not check(along >= 15.0 and along <= 17.0, "fresh rescue staged on the moraine"):
        quit(1)
        return
    set_up_side_view()
    var treatment_passed := await accept_treatment()
    await key_press(KEY_ESCAPE)
    await settle(0.5)
    if not check(paused and Input.mouse_mode == Input.MOUSE_MODE_VISIBLE, "pause releases the pointer"):
        quit(1)
        return
    if not check(line("quit") != null, "normal quit control"):
        quit(1)
        return
    print("AID ACCEPTANCE ", "PASS" if treatment_passed else "FAIL")
    print("AID WINDOW COMPLETE")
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

func turn_toward(target: Vector3):
    var direction := (target - camera.global_position).normalized()
    var forward := -camera.global_basis.z
    var yaw := wrapf(atan2(-direction.x, -direction.z) - atan2(-forward.x, -forward.z), -PI, PI)
    var pitch := asin(clampf(direction.y, -1.0, 1.0)) - asin(clampf(forward.y, -1.0, 1.0))
    var motion := InputEventMouseMotion.new()
    motion.position = root.get_visible_rect().get_center()
    motion.relative = Vector2(-yaw, -pitch).limit_length(0.52) / 0.0022
    if motion.relative.length() < 18.0:
        motion.relative.x += 24.0
    motion.screen_relative = motion.relative
    Input.parse_input_event(motion)

func set_up_side_view():
    side_view = SubViewport.new()
    side_view.size = Vector2i(320, 180)
    side_view.world_3d = root.world_3d
    side_view.gui_disable_input = true
    side_view.render_target_update_mode = SubViewport.UPDATE_DISABLED
    current_scene.add_child(side_view)
    side_camera = Camera3D.new()
    side_camera.projection = Camera3D.PROJECTION_ORTHOGONAL
    side_camera.size = 3.2
    side_camera.cull_mask = camera.cull_mask
    side_camera.set_cull_mask_value(20, true)
    side_view.add_child(side_camera)
    side_camera.make_current()

func capture_side(number: int, sample: Dictionary):
    var leg: Vector3 = sample.leg
    var focus := leg.lerp(sample.chest, 0.45)
    side_camera.look_at_from_position(focus + Vector3(2.4, 0.75, 0.45), focus, Vector3.UP)
    side_view.render_target_update_mode = SubViewport.UPDATE_ONCE
    await RenderingServer.frame_post_draw
    var frame := side_view.get_texture().get_image()
    if not frame.is_empty():
        record_image(100 + number, frame)

func accept_treatment() -> bool:
    var start := Time.get_ticks_msec()
    var first := false
    var mid := false
    var complete := false
    var samples := 0
    var before_aid_hip := NAN
    var lowest_aid_hip := INF
    var nearest_hand := INF
    var min_eye := INF
    var max_eye_delta := 0.0
    var aim_before := Vector3.ZERO
    var turned := false
    var aimed_frames := 0
    var working_frames := 0
    var state_ok := true
    var last_step := -1
    while Time.get_ticks_msec() - start < 100000:
        await RenderingServer.frame_post_draw
        var sample: Dictionary = probe.Sample()
        if sample.carried:
            break
        if not sample.down or not sample.fracture:
            continue
        if is_nan(before_aid_hip) and not sample.treating:
            before_aid_hip = sample.helper_hip
            record_image(0)
        if sample.splinted:
            complete = true
            print("AID COMPLETE step=", sample.step, " eye=", sample.eye_clearance)
            record_image(40)
            break
        if not sample.treating:
            continue
        if int(sample.step) <= last_step:
            continue
        last_step = sample.step
        samples += 1
        var chord: Vector3 = sample.chest - camera.global_position
        var aim := -camera.global_basis.z
        var clearance: float = sample.eye_clearance
        var eye_delta: float = sample.eye_delta
        var helper_hip: float = sample.helper_hip
        var hand: float = sample.helper_hand_to_knee
        state_ok = state_ok and bool(sample.terrain_visible) and is_finite(clearance) and eye_delta >= 0.0
        min_eye = minf(min_eye, clearance)
        max_eye_delta = maxf(max_eye_delta, eye_delta)
        lowest_aid_hip = minf(lowest_aid_hip, helper_hip)
        nearest_hand = minf(nearest_hand, hand)
        working_frames += int(before_aid_hip - helper_hip >= 0.15 and hand <= 0.45)
        turned = turned or (first and aim.angle_to(aim_before) > 0.03)
        aimed_frames += int(bool(sample.helper_visible) and aim.dot(chord.normalized()) > 0.70)
        if not first or samples <= 4 or (samples % 10 == 0):
            print("AID DRAW n=", samples, " step=", sample.step, " progress=", sample.progress,
                " eye=", clearance, " eye_delta=", eye_delta, " helper_hip=", helper_hip,
                " hand_to_knee=", hand, " facing=", aim.dot(chord.normalized()))
        if not first:
            first = true
            aim_before = aim
            record_image(10)
        if samples == 1 or (samples <= 5 and aim.dot(chord.normalized()) < 0.92):
            turn_toward(sample.chest)
        if not mid and float(sample.progress) >= 0.45:
            mid = true
            turn_toward(sample.chest.lerp(sample.leg, 0.35))
            await RenderingServer.frame_post_draw
            record_image(20)
            await capture_side(20, probe.Sample())
        if samples == 6:
            record_image(30)
            await capture_side(30, sample)
    var progress_ok := check(first and mid and complete and samples >= 3, "the splint starts, advances and completes before pickup")
    var camera_ok := check(state_ok and min_eye > 0.07 and max_eye_delta <= 0.001 and turned,
        "downed eyes match the live pose above the terrain and captured mouse turns the view")
    var lowered: float = float(before_aid_hip) - lowest_aid_hip
    var pose_ok := check(is_finite(lowered) and working_frames >= 3 and aimed_frames >= 1,
        "visible Pemba lowers and brings a hand within reach of the casualty's leg")
    print("AID SUMMARY samples=", samples, " transition=", first, ",", mid, ",", complete,
        " min_eye=", min_eye, " eye_delta=", max_eye_delta, " helper_stand_hip=", before_aid_hip,
        " helper_hip=", lowest_aid_hip, " lower_delta=", lowered, " hand_to_knee=", nearest_hand,
        " aim=", turned, " helper_in_view=", aimed_frames, " low_and_within_reach=", working_frames)
    return progress_ok and camera_ok and pose_ok

func record_image(number: int, frame: Image = null):
    if frame == null:
        frame = root.get_texture().get_image()
    if frame.get_size() != Vector2i(320, 180):
        frame.resize(320, 180, Image.INTERPOLATE_LANCZOS)
    var encoded := Marshalls.raw_to_base64(frame.save_png_to_buffer())
    const CHUNK := 3000
    var chunks := ceili(float(encoded.length()) / CHUNK)
    for index in range(chunks):
        print("AID PNG ", number, " ", index + 1, "/", chunks, " ", encoded.substr(index * CHUNK, CHUNK))
