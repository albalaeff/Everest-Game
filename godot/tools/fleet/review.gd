extends SceneTree
# Isolated rendering check. Never loads a player save or changes the live city.
# Run on a hosted machine with --script res://tools/fleet/review.gd -- --out=ABSOLUTE_DIRECTORY
const PALETTE := {
    "Kite": ["556776", "b1bdc5", "a74138"],
    "Rank": ["ece4cf", "f0f0eb", "cac8b9"],
    "Ridge": ["a45239", "64715b", "747b82"],
    "Local": ["dddbcc", "508a8b", "d0d5da"],
    "Tempo": ["f1f0e5", "dee7e5", "fff8df"],
    "Bus": ["117472", "346893", "992c36"],
    "Freight": ["a43730", "216e69", "334675"],
    "Moto": ["af3230", "344d68", "27463f"],
    "Scooter": ["7da7a4", "e1d7bc", "91293e"],
    "Bicycle": ["265361", "933f2b", "344137"],
    "Rickshaw": ["b22c43", "167f83", "d06a24"]
}
const THROUGH_TRAFFIC := ["Kite", "Rank", "Ridge", "Local"]
const WIDTH := 8
const HEIGHT := 7
var stage := Node3D.new()
var camera := Camera3D.new()
var sun := DirectionalLight3D.new()
var sky := Environment.new()
var models := {}
var proxies := {}
var finishes := {}
var out := ""
var errors := 0
var wheelset: Node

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
    wheelset = load("res://vehicles/Wheels.glb").instantiate()

func material(name: String, variant: int, glass: bool) -> ShaderMaterial:
    var key := "glass" if glass else name + str(variant)
    if not finishes.has(key):
        var mat := ShaderMaterial.new()
        mat.shader = load("res://shaders/vehicle_glass.gdshader" if glass else "res://shaders/vehicle_body.gdshader")
        mat.set_shader_parameter("linear_vertex", true)
        if not glass:
            mat.set_shader_parameter("paint", Color(PALETTE[name][variant]))
        finishes[key] = mat
    return finishes[key]

func inspect_model(name: String):
    var stock := name in THROUGH_TRAFFIC
    var path := "res://vehicles/"
    var asset := load(path + name + ".glb") as PackedScene
    if not asset:
        expect(false, name + " could not import")
        return
    var parts := {}
    var scene := asset.instantiate()
    var near_count := 0
    var far_count := 0
    for part in scene.find_children("*", "MeshInstance3D", true, false):
        var label := str(part.name)
        if label == "Proxy":
            proxies[name] = part.mesh
            continue
        if label == "Summit":
            continue
        var mesh: Mesh = part.mesh
        var count := mesh.get_faces().size() / 3
        if label == "Distance":
            far_count += count
        else:
            near_count += count
        expect(mesh.surface_get_arrays(0)[Mesh.ARRAY_COLOR] != null, name + " " + label + " lacks finish ID")
        expect(part.transform.basis.is_equal_approx(Basis.IDENTITY), name + " " + label + " axes")
        parts[label] = [mesh, part.position]
    scene.free()
    if stock:
        expect(proxies.has(name), name + " missing extreme proxy")
        var wheel: Mesh = wheelset.get_node("Road").mesh
        for i in 4:
            parts["Wheel" + str(i)] = [wheel, Vector3(-0.9 if i % 2 == 0 else 0.9, 0.38, -1.39 if i < 2 else 1.39)]
        near_count += 4 * (wheel.get_faces().size() / 3)
        far_count += 4 * (wheelset.get_node("Far").mesh.get_faces().size() / 3)
    var axles := 0
    for label in parts:
        if label.begins_with("Wheel"):
            axles += 1
            var b: AABB = parts[label][0].get_aabb()
            var pos: Vector3 = parts[label][1]
            expect(absf(b.position.y + pos.y) <= 0.004, name + " wheel gap " + str(b.position.y + pos.y))
            expect(absf(b.get_center().z) < 0.004 and absf(b.get_center().y) < 0.004, name + " off-centre hub")
    var expected := 3 if name in ["Rickshaw","Tempo"] else 2 if name in ["Bicycle","Moto","Scooter"] else 4
    expect(axles == expected and parts.has("Shell"), name + " rig")
    expect(near_count >= 30000 and near_count <= 60000, name + " near budget")
    expect(far_count >= 5000 and far_count <= 15000, name + " far budget")
    print("FLEET ", name, " near=", near_count, " far=", far_count, " hubs=", axles)
    models[name] = parts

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
        part.position = models[name][label][1]
        var glass: bool = label == "Windows"
        part.material_override = material(name, variant, glass)
        if glass:
            part.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
        car.add_child(part)
        part.set_instance_shader_parameter("part_origin", part.position)
        part.set_instance_shader_parameter("wear", float(wear if name in THROUGH_TRAFFIC else -1))
        if not glass and name in THROUGH_TRAFFIC:
            part.set_instance_shader_parameter("damage_side", -1.0)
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
        car.get_node("Shell").set_instance_shader_parameter("dipped", 1.0)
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
        car.get_node("Shell").set_instance_shader_parameter("brake", 1.0)
        car.get_node("Shell").set_instance_shader_parameter("turn_signal", -1.0)
        light(true, false)
        await capture("RankNight")
        lamp.free()
        car.get_node("Shell").set_instance_shader_parameter("brake", 0.0)
        car.get_node("Shell").set_instance_shader_parameter("turn_signal", 0.0)
        camera.position = target + Vector3(-0.48, 0.14, -0.36) * radius
        camera.look_at(target + Vector3(0, 0.25, -0.65))
        car.get_node("Shell").set_instance_shader_parameter("dipped", 0.0)
        light(false, true)
        await capture("RankWet")
    car.free()

func variants(render: bool):
    var family := Node3D.new()
    stage.add_child(family)
    var row := 0
    for name in PALETTE:
        if name in THROUGH_TRAFFIC:
            continue
        for variant in 3:
            var rig := fit(name, variant, 0)
            rig.reparent(family)
            rig.position = Vector3((variant - 1) * 11.0, 0, (row - 3) * 6.4)
            rig.rotation.y = -1.05
        row += 1
    if render:
        camera.projection = Camera3D.PROJECTION_ORTHOGONAL
        camera.size = 27.5
        camera.position = Vector3(0, 36, -66)
        camera.look_at(Vector3(0, 0.9, 0))
        light(false, false)
        await capture("Variants")
    family.free()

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

    var groups := {}
    var shader := ShaderMaterial.new()
    shader.shader = load("res://shaders/vehicle_body.gdshader")
    shader.set_shader_parameter("linear_vertex", true)
    shader.set_shader_parameter("proxy_instance", true)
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
        batch.set_instance_custom_data(i / 4, Color(PALETTE[name][(i / 4) % 3]).srgb_to_linear())
        high[i].free()
    if render:
        await capture("Proxy56")
        var draws := Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)
        print("FLEET proxy grid total draws=", draws)
        expect(draws >= 4 and draws < 30, "Unexpected proxy batches")

func inspect_maps():
    var instruments := load("res://vehicles/Instruments.svg") as Texture2D
    expect(instruments != null and instruments.get_size() == Vector2(1024, 1024), "Instrument atlas size")
    if instruments:
        var face := instruments.get_image()
        expect(face.get_mipmap_count() == 10, "Instrument mip chain")
        expect(face.get_pixel(567, 614).r > .8 and face.get_pixel(819, 728).r < .2, "Radio artwork")
    for channel in ["ARM", "Albedo", "Normal"]:
        var tex := load("res://vehicles/Hero" + channel + ".png") as Texture2D
        expect(tex != null and tex.get_size() == Vector2(2048,2048), channel + " size")
        if tex:
            var data := tex.get_image()
            expect(data.get_mipmap_count() == 11, channel + " mip chain")
            if channel == "ARM":
                expect(data.get_pixel(1090,398).r < .65 and data.get_pixel(850,454).r > .9, "Door handle occlusion")
                expect(absf(data.get_pixel(850,454).g - .32) < .05, "Body roughness")
                expect(absf(data.get_pixel(850,454).b - .23) < .05, "Body metallic")
    print("FLEET MAPS 2048 complete")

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
    wheelset.free()
    stage.free()
    print("FLEET COMPLETE rendered=", render, " failures=", errors)
    quit(1 if errors else 0)
