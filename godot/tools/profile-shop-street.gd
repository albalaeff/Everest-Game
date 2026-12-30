extends "res://tools/check-shop-street.gd"
## A staged player-eye observation of the production rooms. See docs/kathmandu-shops.md.
## Only the unmarked frames supply render counters. The second pass tests line of sight in pixels.

const SIZE := Vector2i(1920, 1080)
const SEED := 655
var output := ""

func run() -> void:
    for arg in OS.get_cmdline_user_args():
        if arg.begins_with("--shop-output="):
            output = arg.trim_prefix("--shop-output=")
    if DisplayServer.get_name() == "headless" or not output.is_absolute_path() or not DirAccess.dir_exists_absolute(output):
        push_error("Use a rendering display and --shop-output= with an existing absolute directory")
        quit(1)
        return
    seed(SEED)
    build_street()
    stage_fronts()
    setup_view()
    await physics_frame
    await physics_frame
    # Enter from beyond the unload radius both times. The shell hysteresis spans 54–60 m.
    sample_at(100.)
    await process_frame
    if root.get_visible_rect().size != Vector2(SIZE):
        push_error("Expected a 1920 x 1080 render target")
        quit(1)
        return
    sample_at(0.)
    check_openings()
    var first := snapshot("eye")
    var original := await measure("approach")
    sample_at(100.)
    await process_frame
    check(snapshot("away").stocked == ANCHORS.size(), "Stock retained on departure")
    sample_at(0.)
    check(snapshot("back") == first, "Unmatched detail on return")
    check(await measure("return") == original, "Unmatched rendering on return")
    await apertures()
    print("SHOP PROFILE COMPLETE failures=", failures)
    quit(1 if failures else 0)

# The stock fixture's last few doors narrow to one pixel or less behind the jambs.
# Spread the same unscaled rooms across a wider street for this measurement only.
func stage_fronts() -> void:
    for i in rooms.size():
        var side := 1 if i%2 else -1
        var room := rooms[i]
        room.position = Vector3(side*14.6, 0, -13.7-7.85*floorf(i*.5))
        room.rotation.y = -side*deg_to_rad(81.5)
        if i >= 2:
            var prev := rooms[i-2]
            check(absf(prev.to_local(room.position).x) > prev.half_width()+room.half_width(), "Overlapping shops")

func setup_view() -> void:
    # City.OwnEye at rest and the High viewport and sun settings, without the rest of the city.
    # Keep the native render target even on the small hosted desktop.
    root.content_scale_size = SIZE
    root.content_scale_aspect = Window.CONTENT_SCALE_ASPECT_KEEP
    root.content_scale_mode = Window.CONTENT_SCALE_MODE_VIEWPORT
    camera.keep_aspect = Camera3D.KEEP_HEIGHT
    camera.fov = 71.
    camera.near = .045
    camera.far = 18000.
    root.use_occlusion_culling = true
    root.scaling_3d_scale = 1.
    root.msaa_3d = Viewport.MSAA_4X
    root.screen_space_aa = Viewport.SCREEN_SPACE_AA_DISABLED
    root.mesh_lod_threshold = 1.
    RenderingServer.directional_shadow_atlas_set_size(4096, true)
    var sun := DirectionalLight3D.new()
    sun.rotation_degrees = Vector3(-44, -30, 0)
    sun.shadow_enabled = true
    sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_4_SPLITS
    sun.directional_shadow_max_distance = 160.
    sun.directional_shadow_blend_splits = true
    sun.shadow_bias = .03
    sun.shadow_normal_bias = 1.3
    root.add_child(sun)
    var day := Environment.new()
    day.background_mode = Environment.BG_COLOR
    day.background_color = Color("acc7df")
    day.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
    day.ambient_light_color = Color("b8d3f8")
    day.ambient_light_energy = .45
    day.tonemap_mode = Environment.TONE_MAPPER_FILMIC
    day.tonemap_white = 4.
    camera.environment = day
    print("SHOP CONFIG ", Engine.get_version_info().string, " ", RenderingServer.get_video_adapter_name(),
        " ", RenderingServer.get_current_rendering_method(), " ", RenderingServer.get_current_rendering_driver_name(),
        " window=", root.size, " viewport=", root.get_visible_rect().size, " scale=", root.scaling_3d_scale, " msaa=", root.msaa_3d,
        " lod=", root.mesh_lod_threshold, " fov_y=", camera.fov, " seed=", SEED)

func counts(pass_type: Viewport.RenderInfoType) -> Vector3i:
    return Vector3i(root.get_render_info(pass_type, Viewport.RENDER_INFO_OBJECTS_IN_FRAME),
        root.get_render_info(pass_type, Viewport.RENDER_INFO_PRIMITIVES_IN_FRAME),
        root.get_render_info(pass_type, Viewport.RENDER_INFO_DRAW_CALLS_IN_FRAME))

func image_at(name: String) -> Image:
    var frame := root.get_texture().get_image()
    var path := output.path_join(name + ".png")
    check(frame.get_size() == SIZE, "Unexpected viewport")
    check(not FileAccess.file_exists(path) and frame.save_png(path) == OK, "Cannot write new image " + name)
    return frame

func measure(stage: String) -> Array:
    var detail := {"fittings":0, "shell_only":0, "proxy":0}
    var order: Array[String] = []
    for room in rooms:
        check(room._shell.visible != room._proxy.visible, "Expected a single exterior tier")
        var tier := "proxy" if room._proxy.visible else ("fittings" if room._fittings.visible else "shell_only")
        detail[tier] += 1
        order.append(tier)
    print("SHOP TIERS ", stage, " eye=", camera.position, " ", detail)
    for warmup in 8:
        await RenderingServer.frame_post_draw
    var reference := []
    for sample in 3:
        await RenderingServer.frame_post_draw
        var view := counts(Viewport.RENDER_INFO_TYPE_VISIBLE)
        var shadow := counts(Viewport.RENDER_INFO_TYPE_SHADOW)
        print("SHOP FRAME ", stage, " ", sample, " objects/primitives/draws visible=", view, " shadow=", shadow)
        check(view[view.min_axis_index()] > 0 and shadow[shadow.min_axis_index()] > 0, "Missing render data")
        if sample == 0:
            reference = [view, shadow]
        check([view, shadow] == reference, "Unstable counters")
    image_at(stage)
    return [order, reference]

# Depth-tested cards just inside each opening. Count only unobstructed strips, never
# silhouetted facades, physics rays or MultiMesh visibility flags. No card casts shadows.
func apertures() -> void:
    var ink := StandardMaterial3D.new()
    ink.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
    ink.albedo_color = Color.RED
    var spans: Array[Vector2i] = []
    for room in rooms:
        var half := (1.39 if room.half_width() == 4.5 else .94) - .04
        var card := MeshInstance3D.new()
        var quad := QuadMesh.new()
        quad.size = Vector2(2.*half, 1.94)
        card.mesh = quad
        card.visibility_range_end = 105.
        card.position = Vector3(0, 1.21, -.13)
        card.material_override = ink
        card.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
        room.add_child(card)
        check(camera.position.distance_to(room.to_global(Vector3(0, 1.5, -4))) < 105., "Door beyond shell range")
        var a := camera.unproject_position(card.to_global(Vector3.LEFT*half)).x
        var b := camera.unproject_position(card.to_global(Vector3.RIGHT*half)).x
        var span := Vector2i(ceili(a-.5), floori(b-.5))
        check(span.x >= 0 and span.y < SIZE.x and span.x <= span.y, "Invalid projected aperture")
        for other in spans:
            check(span.y < other.x or span.x > other.y, "Ambiguous aperture")
        spans.append(span)
    if failures > 0:
        return
    for frame in 3:
        await RenderingServer.frame_post_draw
    var red := image_at("red")
    if failures > 0:
        return
    ink.albedo_color = Color.GREEN
    for frame in 3:
        await RenderingServer.frame_post_draw
    var green := image_at("green")
    if failures > 0:
        return
    var visible := 0
    var widths: Array[int] = []
    for span in spans:
        var best := 0
        var run_length := 0
        for x in range(span.x, span.y+1):
            var clear := true
            for y in range((SIZE.y >> 1) - 3, (SIZE.y >> 1) + 3):
                var r := red.get_pixel(x, y)
                var g := green.get_pixel(x, y)
                if r.r-g.r < .55 or g.g-r.g < .55:
                    clear = false
                    break
            run_length = run_length+1 if clear else 0
            best = maxi(best, run_length)
        widths.append(best)
        if best >= 2:
            visible += 1
    print("SHOP APERTURES visible=", visible, "/", COUNT, " widths_px=", widths)
    check(visible >= 20, "Fewer than 20 raster-visible doors")
