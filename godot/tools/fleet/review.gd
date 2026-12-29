extends SceneTree
# Isolated rendering check. Never loads a player save or changes the live city.
# Run on a hosted machine with --script res://tools/fleet/review.gd -- --out=ABSOLUTE_DIRECTORY
const PALETTE := {
    "Rank": ["ece4cf", "f0f0eb", "cac8b9"],
    "Kite": ["556776", "b1bdc5", "a74138"],
    "Crest": ["8d2a24", "e4e4e0", "3b5069"],
    "Volt": ["5b7f86", "cfd8da", "2e3338"],
    "Ridge": ["a45239", "2c3a33", "747b82"],
    "Local": ["e4e2d6", "d0d5da", "dcd3bd"],
    "Tempo": ["f1f0e5", "e6e8dc", "f1f0e5"],
    "Bus": ["e8e6dc", "117472", "b5452c"],
    "Freight": ["b8452c", "2c5f8f", "c98a2a"],
    "Moto": ["a3201f", "1f3f7a", "1c1e22"],
    "Scooter": ["1f5f7a", "c9c6bc", "7d1f2c"],
    "Hero": ["eab354", "eab354", "eab354"],
    "Bicycle": ["265361", "933f2b", "344137"],
    "Rickshaw": ["b22c43", "167f83", "d06a24"]
}
# These two keep the plain finish of their own; the rest come out of tools/fleet.
const CYCLES := ["Bicycle", "Rickshaw"]
const THROUGH_TRAFFIC := ["Kite", "Rank", "Ridge", "Crest"]
const WIDTH := 8
const HEIGHT := 7
var stage := Node3D.new()
var camera := Camera3D.new()
var sun := DirectionalLight3D.new()
var sky := Environment.new()
var models := {}
var proxies := {}
var distant := {}
var finishes := {}
var out := ""
var errors := 0

func _initialize():
    for arg in OS.get_cmdline_user_args():
        if arg.begins_with("--out="):
            out = arg.trim_prefix("--out=")
    run.call_deferred()

func expect(ok: bool, message: String):
    if not ok:
        errors += 1
        push_error(message)

func setup():
    root.add_child(stage)
    root.size = Vector2i(1280, 720)
    root.content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
    root.msaa_3d = Viewport.MSAA_2X
    stage.add_child(camera)
    camera.current = true
    camera.fov = 43
    var world := WorldEnvironment.new()
    stage.add_child(world)
    world.environment = sky
    sky.background_mode = Environment.BG_SKY
    sky.sky = Sky.new()
    sky.sky.sky_material = ProceduralSkyMaterial.new()
    sky.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
    sky.tonemap_mode = Environment.TONE_MAPPER_ACES
    sun.shadow_enabled = true
    sun.directional_shadow_max_distance = 125
    stage.add_child(sun)
    sun.rotation_degrees = Vector3(-38, -43, 0)
    var ground := MeshInstance3D.new()
    var plane := PlaneMesh.new()
    plane.size = Vector2(220, 220)
    ground.mesh = plane
    var concrete := StandardMaterial3D.new()
    concrete.albedo_color = Color("68655e")
    concrete.roughness = 0.88
    ground.material_override = concrete
    stage.add_child(ground)

func material(name: String, variant: int, glass: bool) -> ShaderMaterial:
    var cycle := name in CYCLES
    var key := name + str(variant) if cycle else "glass" if glass else "body"
    if not finishes.has(key):
        var mat := ShaderMaterial.new()
        mat.shader = load("res://shaders/" + ("vehicle_body" if cycle else "car_glass" if glass else "car_body") + ".gdshader")
        if cycle:
            mat.set_shader_parameter("paint", Color(PALETTE[name][variant]))
        else:
            mat.set_shader_parameter("street", load("res://vehicles/Street.png"))
            if not glass:
                mat.set_shader_parameter("prints", load("res://vehicles/Prints.png"))
        finishes[key] = mat
    return finishes[key]

func inspect_model(name: String):
    var asset := load("res://vehicles/" + name + ".glb") as PackedScene
    if not asset:
        expect(false, name + " could not import")
        return
    var parts := {}
    var hubs: Array[Vector3] = []
    var scene := asset.instantiate()
    for part in scene.find_children("*", "Node3D", true, false):
        var label := str(part.name)
        if label.begins_with("Hub"):
            hubs.append(part.position)
        if not part is MeshInstance3D:
            continue
        expect(part.mesh.surface_get_arrays(0)[Mesh.ARRAY_COLOR] != null, name + " " + label + " lacks finish ID")
        expect(part.transform.basis.is_equal_approx(Basis.IDENTITY), name + " " + label + " axes")
        if label == "Proxy":
            proxies[name] = part.mesh
        elif label in ["Distance", "WheelFar"] and name in THROUGH_TRAFFIC:
            if not distant.has(name):
                distant[name] = {}
            distant[name][label] = part.mesh
        elif label not in ["Distance", "WheelFar"]:
            parts[label] = [part.mesh, Transform3D(Basis.IDENTITY, part.position)]
    scene.free()
    if name not in CYCLES:
        # One wheel in the file, set on every hub and turned about on the left.
        expect(proxies.has(name) and parts.has("Wheel") and not hubs.is_empty(), name + " rig")
        var wheel: Array = parts["Wheel"]
        parts.erase("Wheel")
        for i in hubs.size():
            parts["Wheel" + str(i)] = [wheel[0], Transform3D(Basis(Vector3.UP, PI if hubs[i].x < -.01 else 0.0), hubs[i])]
    var count := 0
    for label in parts:
        count += parts[label][0].get_faces().size() / 3
        if label.begins_with("Wheel"):
            var low: float = (parts[label][1] * parts[label][0].get_aabb()).position.y
            expect(absf(low) <= 0.012, name + " wheel gap " + str(low))
    print("FLEET ", name, " near=", count, " parts=", parts.size())
    models[name] = parts

func wear_level(index: int) -> float:
    return 0.2 + 0.2 * index

func fit(name: String, variant: int, wear: int) -> Node3D:
    var car := Node3D.new()
    car.name = name + str(variant)
    stage.add_child(car)
    for label in models[name]:
        if label == "Distance":
            continue
        var part := MeshInstance3D.new()
        part.name = label
        part.mesh = models[name][label][0]
        part.transform = models[name][label][1]
        var glass: bool = label.contains("Glass")
        part.material_override = material(name, variant, glass)
        if glass:
            part.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
        car.add_child(part)
        if name in CYCLES:
            part.set_instance_shader_parameter("part_origin", part.position)
            continue
        part.set_instance_shader_parameter("wear", wear_level(wear))
        if not glass:
            part.set_instance_shader_parameter("paint", Color(PALETTE[name][variant]))
            # Rows of Prints.png: six private plates, six for hire, three electric.
            part.set_instance_shader_parameter("plate", float((12 if name == "Volt" else 6 if name in ["Rank", "Local", "Tempo", "Bus", "Freight"] else 0) + variant))
    return car

func light(night: bool, rain: bool):
    sun.light_energy = 0.09 if night else (0.65 if rain else 1.25)
    sun.light_color = Color("9bbaea") if night else Color("fff5de")
    sky.background_energy_multiplier = 0.12 if night else (0.68 if rain else 1.0)
    for mat in finishes.values():
        mat.set_shader_parameter("rain", 1.0 if rain else 0.0)

func pixels() -> Image:
    for frame in 3:
        await RenderingServer.frame_post_draw
    return root.get_texture().get_image()

func capture(label: String):
    var image := await pixels()
    expect(image != null and not image.is_empty(), label + " no pixels")
    if image and not image.is_empty():
        var colours := {}
        for x in range(0, image.get_width(), 19):
            for y in range(0, image.get_height(), 19):
                colours[image.get_pixel(x, y).to_rgba32()] = true
        expect(colours.size() > 24, label + " blank or incomplete")
    if image and not out.is_empty():
        expect(image.save_png(out.path_join(label + ".png")) == OK, "Could not write " + label)
    print("FLEET VIEW ", label, " draws=", Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME))

func study(name: String):
    var car := fit(name, 0, 0)
    var bounds := AABB()
    for part in car.get_children():
        bounds = bounds.merge(part.transform * part.get_aabb())
    var target := bounds.get_center()
    var radius := bounds.size.length()
    camera.position = target + Vector3(-0.86, 0.32, -0.75) * radius
    camera.look_at(target)
    light(false, false)
    await capture(name)
    if name == "Rank":
        light(true, false)
        var before := await pixels()
        car.get_node("Body").set_instance_shader_parameter("dipped", 1.0)
        await capture("RankDipped")
        var after := root.get_texture().get_image()
        var lit := 0
        for y in range(0, after.get_height(), 2):
            for x in range(0, after.get_width(), 2):
                if after.get_pixel(x,y).r > before.get_pixel(x,y).r + 0.18:
                    lit += 1
        expect(lit >= 16, "Traffic headlights did not brighten at night")
        print("FLEET dipped changed samples=", lit)
        camera.position = target + Vector3(-0.79, 0.20, 0.80) * radius
        camera.look_at(target)
        var lamp := SpotLight3D.new()
        stage.add_child(lamp)
        lamp.position = Vector3(-2, 5, 1)
        lamp.look_at(target)
        lamp.light_color = Color("ffe6bb")
        lamp.light_energy = 6.0
        lamp.spot_range = 10
        lamp.shadow_enabled = true
        car.get_node("Body").set_instance_shader_parameter("brake", 1.0)
        car.get_node("Body").set_instance_shader_parameter("turn_signal", -1.0)
        light(true, false)
        await capture("RankNight")
        lamp.free()
        car.get_node("Body").set_instance_shader_parameter("brake", 0.0)
        car.get_node("Body").set_instance_shader_parameter("turn_signal", 0.0)
        camera.position = target + Vector3(-0.48, 0.14, -0.36) * radius
        camera.look_at(target + Vector3(0, 0.25, -0.65))
        car.get_node("Body").set_instance_shader_parameter("dipped", 0.0)
        light(false, true)
        await capture("RankWet")
    car.free()

func variants(render: bool):
    var family := Node3D.new()
    stage.add_child(family)
    var row := 0
    for name in PALETTE:
        if name in THROUGH_TRAFFIC or name == "Hero":
            continue
        for variant in 3:
            var rig := fit(name, variant, 0)
            rig.reparent(family)
            rig.position = Vector3((variant - 1) * 11.0, 0, (row - 4) * 6.0)
            rig.rotation.y = -1.05
        row += 1
    if render:
        camera.projection = Camera3D.PROJECTION_ORTHOGONAL
        camera.size = 32
        camera.position = Vector3(0, 36, -66)
        camera.look_at(Vector3(0, 0.9, 0))
        light(false, false)
        await capture("Variants")
    family.free()

func sample_row(level: String, frame: Image):
    # Four makes at the same pixels in all three passes, also after the PNGs expire.
    var row := frame.get_region(Rect2i(640, 301, 536, 100))
    var jpg := Marshalls.raw_to_base64(row.save_jpg_to_buffer(.9))
    for start in range(0, jpg.length(), 6000):
        print("FLEET ROW ", level, " ", start, " ", jpg.substr(start, 6000))

func field(render: bool):
    # All 56 use the high-detail rig. Keep the whole grid in frame.
    var high: Array[Node3D] = []
    for i in WIDTH * HEIGHT:
        var name: String = THROUGH_TRAFFIC[i % 4]
        var car := fit(name, (i / 4) % 3, i % 5)
        car.position = Vector3((i % WIDTH - 3.5) * 5.4, 0, (i / WIDTH - 3) * 5.8)
        car.rotation.y = -0.38
        high.append(car)
    camera.projection = Camera3D.PROJECTION_ORTHOGONAL
    camera.size = 29
    camera.position = Vector3(0, 46, -62)
    camera.look_at(Vector3(0, 0.7, 0))
    light(false, false)
    if render:
        await capture("Field56")
        sample_row("near", root.get_texture().get_image())
        var times := PackedFloat64Array()
        for i in 36:
            var start := Time.get_ticks_usec()
            await RenderingServer.frame_post_draw
            if i >= 6:
                times.append((Time.get_ticks_usec() - start) / 1000.0)
        times.sort()
        print("FLEET 56 adapter=", RenderingServer.get_video_adapter_name(),
            " p50_ms=", times[15], " p95_ms=", times[28], " samples=", times.size(),
            " draws=", Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME))

    # The middle level keeps the hubs and the car's own paint, wear and plate.
    for i in high.size():
        var name: String = THROUGH_TRAFFIC[i % 4]
        for part: MeshInstance3D in high[i].get_children():
            if part.name == &"Body":
                part.mesh = distant[name]["Distance"]
            elif str(part.name).begins_with("Wheel"):
                part.mesh = distant[name]["WheelFar"]
            else:
                part.visible = false
            part.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
    if render:
        sample_row("distance", await pixels())
        var middle_draws := Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)
        print("FLEET distance grid total draws=", middle_draws)
        expect(middle_draws >= WIDTH * HEIGHT, "Missing distance bodies")

    var groups := {}
    var shader := ShaderMaterial.new()
    shader.shader = load("res://shaders/car_body.gdshader")
    shader.set_shader_parameter("street", load("res://vehicles/Street.png"))
    shader.set_shader_parameter("prints", load("res://vehicles/Prints.png"))
    shader.set_shader_parameter("many", true)
    for name in THROUGH_TRAFFIC:
        var node := MultiMeshInstance3D.new()
        var batch := MultiMesh.new()
        batch.transform_format = MultiMesh.TRANSFORM_3D
        batch.use_custom_data = true
        batch.mesh = proxies[name]
        batch.instance_count = WIDTH * HEIGHT / 4
        node.multimesh = batch
        node.material_override = shader
        node.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
        stage.add_child(node)
        groups[name] = batch
    for i in high.size():
        var name: String = THROUGH_TRAFFIC[i % 4]
        var batch: MultiMesh = groups[name]
        batch.set_instance_transform(i / 4, high[i].transform)
        var finish := Color(PALETTE[name][(i / 4) % 3]).srgb_to_linear()
        finish.a = wear_level(i % 5)
        batch.set_instance_custom_data(i / 4, finish)
        high[i].free()
    if render:
        await capture("Proxy56")
        var draws := Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)
        print("FLEET proxy grid total draws=", draws)
        expect(draws >= 4 and draws < 30, "Unexpected proxy batches")
        # Change only wear, with the camera, light and paint held fixed.
        var before := root.get_texture().get_image()
        sample_row("proxy", before)
        for batch: MultiMesh in groups.values():
            for slot in batch.instance_count:
                var finish := batch.get_instance_custom_data(slot)
                finish.a = 1.0 - finish.a
                batch.set_instance_custom_data(slot, finish)
        var after := await pixels()
        var changed := 0
        for y in range(0, after.get_height(), 4):
            for x in range(0, after.get_width(), 4):
                if absf(before.get_pixel(x, y).get_luminance() - after.get_pixel(x, y).get_luminance()) > .02:
                    changed += 1
        print("FLEET proxy wear changed samples=", changed)
        expect(changed > 100, "Batched vehicles lost their individual wear")

func inspect_maps():
    var instruments := load("res://vehicles/Instruments.svg") as Texture2D
    expect(instruments != null and instruments.get_size() == Vector2(1024, 1024), "Instrument atlas size")
    if instruments:
        var face := instruments.get_image()
        expect(face.get_mipmap_count() == 10, "Instrument mip chain")
        expect(face.get_pixel(567, 614).r > .8 and face.get_pixel(819, 728).r < .2, "Radio artwork")
    for sheet in {"Prints": Vector2(2048, 2048), "Street": Vector2(1024, 512)}:
        var tex := load("res://vehicles/" + sheet + ".png") as Texture2D
        expect(tex != null and tex.get_image().has_mipmaps(), sheet + " mip chain")
        if tex:
            print("FLEET ", sheet, " ", tex.get_size())
    print("FLEET MAPS complete")

func run():
    setup()
    inspect_maps()
    for name in PALETTE:
        inspect_model(name)
    var render := DisplayServer.get_name() != "headless"
    if errors == 0:
        if render:
            for name in PALETTE:
                await study(name)
        await variants(render)
        await field(render)
    stage.free()
    print("FLEET COMPLETE rendered=", render, " failures=", errors)
    quit(1 if errors else 0)
