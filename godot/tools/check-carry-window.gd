# Isolated full-window diagnostic. Run through check-carry-window.sh on hosted CI.
extends "res://tools/check-new-climb.gd"

var probe: Node
var climb: Node
var camera: Camera3D

func _initialize():
    var home := OS.get_environment("XDG_DATA_HOME")
    var args := OS.get_cmdline_user_args()
    if home.is_empty() or not ProjectSettings.globalize_path("user://").begins_with(home + "/") or not FileAccess.file_exists(home + "/new-climb.fixture") or args != PackedStringArray(["--windowed", "--quality=low", "--scale=0.5", "--shadows=0", "--msaa=0", "--flat-ground"]) or OS.has_environment("EVEREST_SCREENS"):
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
    print("CARRY BOOT request main scene")
    if not check(DisplayServer.get_name() == "X11", "native X11 window"):
        quit(1)
        return
    if change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene")) != OK:
        quit(1)
        return
    while current_scene == null:
        await process_frame
    print("CARRY BOOT scene ready; mode=", DisplayServer.window_get_mode())
    await settle(2.0)
    print("CARRY BOOT menu ready")
    await select("climb")
    print("CARRY BOOT climb selected")
    await select("next")
    print("CARRY BOOT choices opened")
    await select("set-off")
    await settle(2.0)
    print("CARRY BOOT set off")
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
    probe = load("res://tools/CarryWindowProbe.cs").new()
    current_scene.add_child(probe)
    var started := Time.get_ticks_msec()
    while current_scene.get_node_or_null("Climbers/Pemba") == null and Time.get_ticks_msec() - started < 15000:
        await process_frame
    var along: float = probe.Begin()
    if not check(along >= 15.0 and along <= 17.0, "fresh rescue staged on the moraine"):
        quit(1)
        return
    var carry_passed := await accept_carry()
    await key_press(KEY_ESCAPE)
    await settle(0.5)
    if not check(paused and Input.mouse_mode == Input.MOUSE_MODE_VISIBLE, "pause releases the pointer"):
        quit(1)
        return
    if not check(line("quit") != null, "normal quit control"):
        quit(1)
        return
    print("CARRY ACCEPTANCE ", "PASS" if carry_passed else "FAIL")
    print("CARRY WINDOW COMPLETE")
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

func accept_carry() -> bool:
    var start := Time.get_ticks_msec()
    var sample: Dictionary = probe.Sample()
    if not check(sample.terrain_visible, "live terrain is drawn"):
        return false
    var saw_down: bool = sample.down
    var last_down_eye: Vector3 = sample.eye
    while not sample.carried and Time.get_ticks_msec() - start < 160000:
        await RenderingServer.frame_post_draw
        sample = probe.Sample()
        if sample.down:
            saw_down = true
            last_down_eye = sample.eye
    if not check(saw_down and sample.carried, "Pemba treated and lifted the injured player"):
        return false
    # The first carried images precede any injected look input.
    var previous_eye := last_down_eye
    var pickup_step := 0.0
    var visible_pickup := 0
    var pickup_rearward := INF
    var pickup_terrain := INF
    var pickup_link := true
    for frame in range(3):
        pickup_link = pickup_link and bool(sample.carried) and is_finite(float(sample.ground_clearance))
        var eye: Vector3 = sample.eye
        var step := previous_eye.distance_to(eye)
        previous_eye = eye
        pickup_step = maxf(pickup_step, step)
        visible_pickup += int(sample.carrier_visible)
        pickup_rearward = minf(pickup_rearward, float(sample.behind))
        pickup_terrain = minf(pickup_terrain, float(sample.ground_clearance))
        print("CARRY PICKUP frame=", frame, " carried=", sample.carried, " carrier_visible=", sample.carrier_visible,
            " rearward=", sample.behind, " ground_clearance=", sample.ground_clearance,
            " eye_step=", step)
        if frame != 1:
            record_image(10 + frame)
        await RenderingServer.frame_post_draw
        sample = probe.Sample()
    var pickup := check(pickup_link and pickup_rearward >= 0.53 and pickup_terrain > 0.08 and visible_pickup == 3,
        "first three pickup draws clear terrain and the pack with Pemba visible")
    var pickup_continuous := check(pickup_step <= 0.60, "pickup eye moves without a long frame jump")
    # Wait for the first rendered carry pose before measuring or turning the native view.
    await RenderingServer.frame_post_draw
    sample = probe.Sample()
    var chest: Vector3 = sample.carrier_chest
    for attempt in range(7):
        var toward := (chest - camera.global_position).normalized()
        var forward := -camera.global_basis.z
        var facing := forward.dot(toward)
        print("CARRY LOOK iteration=", attempt, " facing=", facing, " rearward=", sample.behind,
            " yaw=", sample.yaw, " aim_yaw=", sample.aim_yaw)
        if facing > 0.90:
            break
        var yaw := wrapf(atan2(-toward.x, -toward.z) - atan2(-forward.x, -forward.z), -PI, PI)
        var pitch := asin(clampf(toward.y, -1.0, 1.0)) - asin(clampf(forward.y, -1.0, 1.0))
        var motion := InputEventMouseMotion.new()
        motion.position = root.get_visible_rect().get_center()
        motion.relative = Vector2(-yaw, -pitch).limit_length(0.55) / 0.0022 # FirstPersonLook.Mouse.
        motion.screen_relative = motion.relative
        Input.parse_input_event(motion)
        await settle(0.11)
        await RenderingServer.frame_post_draw
        sample = probe.Sample()
        chest = sample.carrier_chest
    var aimed := check((-camera.global_basis.z).dot((chest - camera.global_position).normalized()) > 0.80,
        "captured mouse turns the carried view toward Pemba")
    var at: float = sample.along
    var first_descent_eye: Vector3 = sample.eye
    var last_eye := first_descent_eye
    var frames := 0
    var behind := 0
    var visible := 0
    var in_view := 0
    var closest := INF
    var greatest := -INF
    var lowest := INF
    var highest := -INF
    var max_step := 0.0
    var distance := 0.0
    var captured := 0
    var sample_started := Time.get_ticks_msec()
    while sample.carried and (distance < 3.0 or frames < 12) and Time.get_ticks_msec() - sample_started < 20000:
        var eye: Vector3 = sample.eye
        var depth: float = sample.behind
        var height: float = sample.height
        distance = at - float(sample.along)
        frames += 1
        behind += int(depth > 0.12)
        visible += int(sample.carrier_visible)
        chest = sample.carrier_chest
        if not camera.is_position_behind(chest) and root.get_visible_rect().has_point(camera.unproject_position(chest)):
            in_view += 1
        closest = minf(closest, depth)
        greatest = maxf(greatest, depth)
        lowest = minf(lowest, height)
        highest = maxf(highest, height)
        max_step = maxf(max_step, eye.distance_to(last_eye))
        last_eye = eye
        if captured < 3 and distance >= captured * 0.6:
            record_image(captured)
            captured += 1
        await RenderingServer.frame_post_draw
        sample = probe.Sample()
    print("CARRY MOTION samples=", frames, " distance=", distance, " eyes_moved=", first_descent_eye.distance_to(last_eye),
        " max_camera_step=", max_step, " visible_carrier=", visible, " behind_chest=", behind, " carrier_in_view=", in_view,
        " rearward_depth_range=", closest, ",", greatest, " eye_height_range=", lowest, ",", highest)
    var moved := check(frames >= 12 and distance >= 3.0 and first_descent_eye.distance_to(last_eye) >= 2.0,
        "camera moves during an actual Pemba carry")
    var support := check(behind * 5 >= frames * 4 and visible * 5 >= frames * 4 and in_view * 5 >= frames * 4,
        "eyes stay behind a visible Pemba during the carry")
    return pickup and pickup_continuous and aimed and moved and support and captured == 3

func record_image(number: int):
    var frame := root.get_texture().get_image()
    frame.resize(320, 180, Image.INTERPOLATE_LANCZOS)
    var encoded := Marshalls.raw_to_base64(frame.save_png_to_buffer())
    const CHUNK := 3000
    var chunks := ceili(float(encoded.length()) / CHUNK)
    for index in range(chunks):
        print("CARRY PNG ", number, " ", index + 1, "/", chunks, " ", encoded.substr(index * CHUNK, CHUNK))
