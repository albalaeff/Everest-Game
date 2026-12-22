extends SceneTree
# Run after import using godot --headless --path godot --script res://tools/check_fleet.gd
var failures := 0

func check(ok: bool, label: String) -> void:
    if not ok:
        push_error(label)
        failures += 1

func parts(car: String) -> Dictionary:
    var scene := load("res://vehicles/" + car + ".glb") as PackedScene
    if not scene:
        check(false, car + " failed to import")
        return {}
    var root := scene.instantiate()
    var result := {}
    for part in root.find_children("*", "MeshInstance3D", true, false):
        var mesh: Mesh = part.mesh
        check(mesh.get_surface_count() == 1, str(part.name) + " material splits")
        check(part.basis.is_equal_approx(Basis.IDENTITY), str(part.name) + " orientation")
        var data := mesh.surface_get_arrays(0)
        check(data[Mesh.ARRAY_COLOR] != null, str(part.name) + " no colour")
        if car == "Cabin":
            check(data[Mesh.ARRAY_TEX_UV] != null, str(part.name) + " missing finish IDs")
            check(part.position.is_zero_approx(), str(part.name) + " trim pivot")
            if part.name == &"Interior":
                check_radio(mesh)
        var n := mesh.get_faces().size() / 3
        var bounds := (part.transform as Transform3D) * mesh.get_aabb()
        result[str(part.name)] = [n, bounds]
    root.free()
    return result

func check_radio(mesh: Mesh) -> void:
    # The upper fascia must stay behind the full display, including the lower
    # frequency scale. Check the right-hand driver's view and a forward lean.
    var trim := mesh.generate_triangle_mesh()
    var frame := Basis(Vector3.UP, .17) * Basis(Vector3.RIGHT, -.5)
    for eye in [Vector3(.395, .796, .144), Vector3(.395, .816, -.115), Vector3(.395, .816, -.186)]:
        for i in 9:
            for j in 5:
                var p := Vector3(-.012, .419, -.635) + frame * Vector3((i - 4) * .037, (j - 2) * .037, .027)
                check(trim.intersect_segment(eye, p).is_empty(), "Obstructed radio at " + str(p))

func _initialize() -> void:
    var cabin := parts("Cabin")
    var triangles := 0
    for piece in ["Interior", "Hub"]:
        check(cabin.has(piece), "Missing cabin " + piece)
        if not cabin.has(piece):
            continue
        triangles += int(cabin[piece][0])
        var bounds: AABB = cabin[piece][1]
        if piece == "Hub":
            # The rotating spokes overlap the 155 mm inner edge of the leather.
            check(bounds.position.x < -.155 and bounds.end.x > .155 and
                bounds.size.x < .37 and bounds.end.z < .06, "Steering hub fit")
        else:
            check(bounds.position.y > -.28 and bounds.end.y < 1.13 and
                bounds.position.x > -.98 and bounds.end.x < .98, "Cabin envelope")
    print("Cabin trim triangles ", triangles)
    check(triangles > 0 and triangles <= 44000, "Cabin trim budget")
    var wheels := parts("Wheels")
    for name in ["Hero", "Road", "Far"]:
        if not wheels.has(name):
            check(false, name + " wheel missing")
            continue
        var b: AABB = wheels[name][1]
        check(b.get_center().length() < .001 and absf(b.size.y - .76) < .001 and absf(b.size.z - .76) < .001 and b.size.x <= .299, name + " hub")
        print(name, " wheel ", wheels[name])
    for name in ["Kite", "Rank", "Ridge", "Local"]:
        var car := parts(name)
        if name == "Rank":
            check(car.has("Summit"), "Missing expedition plate")
        var near_count := 4 * int(wheels.get("Road", [0])[0])
        for piece in ["Shell", "DoorLF", "DoorRF", "DoorLR", "DoorRR", "Hood", "Gate", "Windows", "Driver", "Passenger"]:
            check(car.has(piece), name + " missing " + piece)
            if not car.has(piece):
                continue
            near_count += car[piece][0]
            var b: AABB = car[piece][1]
            check(b.position.y > .12 and b.end.y < 2.5 and absf(b.position.z) < 2.28 and absf(b.end.z) < 2.28 and maxf(absf(b.position.x), absf(b.end.x)) < 1.24, name + " envelope " + piece)
        var far_count := 4 * int(wheels.get("Far", [0])[0]) + int(car.get("Distance", [0])[0])
        check(near_count >= 30000 and near_count <= 60000, name + " traffic triangle count")
        check(far_count >= 5000 and far_count <= 15000, name + " far triangle count")
        check(car.has("Proxy") and car.Proxy[0] < 1000, name + " silhouette")
        print(name, " assembled triangles ", near_count, " / ", far_count, " / ", car.get("Proxy",[0])[0])
    quit(1 if failures else 0)
