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
    setup_view()
    await physics_frame
    await physics_frame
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

func setup_view() -> void:
    # City.OwnEye at rest and the High viewport and sun settings, without the rest of the city.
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
        " viewport=", root.size, " scale=", root.scaling_3d_scale, " msaa=", root.msaa_3d,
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
    for room in rooms:
        var tier := "proxy" if room._proxy.visible else ("fittings" if room._fittings.visible else "shell_only")
        detail[tier] += 1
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
    return reference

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
        card.position = Vector3(0, 1.21, -.13)
        card.material_override = ink
        card.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
        room.add_child(card)
        var a := camera.unproject_position(card.to_global(Vector3.LEFT*half)).x
        var b := camera.unproject_position(card.to_global(Vector3.RIGHT*half)).x
        var span := Vector2i(ceili(a-.5), floori(b-.5))
        check(span.x >= 0 and span.y < SIZE.x and span.x <= span.y, "Invalid projected aperture")
        for other in spans:
            check(span.y < other.x or span.x > other.y, "Ambiguous aperture")
        spans.append(span)
    for frame in 3:
        await RenderingServer.frame_post_draw
    var red := image_at("red")
    ink.albedo_color = Color.GREEN
    for frame in 3:
        await RenderingServer.frame_post_draw
    var green := image_at("green")
    var visible := 0
    var widths: Array[int] = []
    for span in spans:
        var best := 0
        var run_length := 0
        for x in range(span.x, span.y+1):
            var clear := true
            for y in range(537, 543):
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
