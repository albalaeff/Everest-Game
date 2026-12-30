extends "res://tools/fleet/review.gd"
# Hosted companion to review.gd. The route vehicles use their own meshes at each range.
const TRANSIT := ["Local", "Tempo"]

func run():
    setup()
    for kind in TRANSIT:
        inspect_model(kind)
        var scene := (load("res://vehicles/" + kind + ".glb") as PackedScene).instantiate()
        distant[kind] = {}
        for part in ["Distance", "WheelFar"]:
            distant[kind][part] = scene.find_child(part, true, false).mesh
        scene.free()

    var batch_shader := ShaderMaterial.new()
    batch_shader.shader = load("res://shaders/car_body.gdshader")
    batch_shader.set_shader_parameter("many", true)
    batch_shader.set_shader_parameter("street", load("res://vehicles/Street.png"))
    batch_shader.set_shader_parameter("prints", load("res://vehicles/Prints.png"))
    finishes["batch"] = batch_shader
    for kind in TRANSIT:
        var car := fit(kind, 0, 0)
        var batch := proxy_group(kind, 1, batch_shader)
        batch.multimesh.set_instance_transform(0, Transform3D.IDENTITY)
        batch.multimesh.set_instance_custom_data(0, colour_for(kind, 0))
        batch.visible = false
        for level in ["near", "far", "proxy"]:
            if level == "far":
                reduce(car, kind)
            if level == "proxy":
                car.visible = false
                batch.visible = true
            for weather in ["day", "night", "rain"]:
                transit_light(weather)
                batch.set_instance_shader_parameter("dipped", float(weather != "day"))
                car.get_node("Body").set_instance_shader_parameter("dipped", float(weather != "day"))
                car.get_node("Body").set_instance_shader_parameter("brake", float(weather == "night"))
                if weather == "night":
                    camera.position = Vector3(0, 1.48, -6.0)
                    camera.look_at(Vector3(0, .94, 0))
                    camera.fov = 38
                    await capture(kind + "-" + level + "-lamps")
                for rear in [false, true]:
                    var scale_m := 1.0 if kind == "Local" else .81
                    camera.position = Vector3(-3.8 if not rear else 3.15, 1.52 / scale_m, 4.45 if rear else -3.65) * scale_m
                    camera.look_at(Vector3(0, 1, .05))
                    camera.fov = 36
                    await capture("%s-%s-%s-%s" % [kind, level, weather, "back" if rear else "front"])
        car.free()
        batch.free()

    var cars: Array[Node3D] = []
    var batches := {}
    for kind in TRANSIT:
        batches[kind] = proxy_group(kind, 28, batch_shader)
        batches[kind].visible = false
    for i in 56:
        var kind: String = TRANSIT[i % 2]
        var car := fit(kind, 0, i % 5)
        car.position = Vector3((i % 8 - 3.5) * 5.4, 0, (i / 8 - 3) * 6.3)
        car.rotation.y = -.38
        cars.append(car)
        var group: MultiMesh = batches[kind].multimesh
        group.set_instance_transform(i / 2, car.transform)
        group.set_instance_custom_data(i / 2, colour_for(kind, i % 5))
    camera.projection = Camera3D.PROJECTION_ORTHOGONAL
    camera.size = 31
    camera.position = Vector3(0, 46, -62)
    camera.look_at(Vector3(0, .7, 0))
    for level in ["near", "far", "proxy"]:
        if level == "far":
            for i in 56:
                reduce(cars[i], TRANSIT[i % 2])
        if level == "proxy":
            for car in cars:
                car.free()
            for batch in batches.values():
                batch.visible = true
        for weather in ["day", "night", "rain"]:
            transit_light(weather)
            for batch in batches.values():
                batch.set_instance_shader_parameter("dipped", float(weather != "day"))
            if level != "proxy":
                for car in cars:
                    car.get_node("Body").set_instance_shader_parameter("dipped", float(weather != "day"))
            await capture("Grid56-" + level + "-" + weather)
            var draws := Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)
            expect(draws >= 56 if level != "proxy" else draws >= 2 and draws < 12, "Transit draw count")
    stage.free()
    print("TRANSIT COMPLETE adapter=", RenderingServer.get_video_adapter_name(), " failures=", errors)
    quit(1 if errors else 0)

func transit_light(weather: String):
    light(weather == "night", weather == "rain")
    for mat in finishes.values():
        mat.set_shader_parameter("daylight", .09 if weather == "night" else .51 if weather == "rain" else 1.0)
    var rain := float(weather == "rain")
    RenderingServer.global_shader_parameter_set("Wetness", rain)
    RenderingServer.global_shader_parameter_set("city_weather", Vector4(rain, .7 * rain, 0, 0))

func reduce(car: Node3D, kind: String):
    for part: MeshInstance3D in car.get_children():
        if part.name == &"Body":
            part.mesh = distant[kind]["Distance"]
        elif str(part.name).begins_with("Wheel"):
            part.mesh = distant[kind]["WheelFar"]
        else:
            part.visible = false
        part.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF

func colour_for(kind: String, wear: int) -> Color:
    var colour := Color(PALETTE[kind][0]).srgb_to_linear()
    colour.a = wear_level(wear)
    return colour

func proxy_group(kind: String, count: int, shader: ShaderMaterial) -> MultiMeshInstance3D:
    var node := MultiMeshInstance3D.new()
    var batch := MultiMesh.new()
    batch.transform_format = MultiMesh.TRANSFORM_3D
    batch.use_custom_data = true
    batch.mesh = proxies[kind]
    batch.instance_count = count
    node.multimesh = batch
    node.material_override = shader
    node.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
    stage.add_child(node)
    return node
