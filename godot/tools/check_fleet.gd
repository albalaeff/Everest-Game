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
    for piece in ["Interior", "DoorTrim", "Hub"]:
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
    for name in ["Rank", "Kite", "Crest", "Volt", "Ridge", "Local", "Tempo", "Bus", "Freight", "Moto", "Scooter", "Hero"]:
        check_vehicle(name, parts(name))
        check_lamps(name)
        if name in ["Local", "Tempo"]:
            check_transit(name)
    for name in ["Roadster", "Trishaw"]:
        check_vehicle(name, parts(name))
    # What stands at the kerb: a barrow, roadworks, and the drum the policeman stands on.
    for name in ["Thela", "Works", "Podium"]:
        var pieces := parts(name)
        for piece in pieces:
            var b: AABB = pieces[piece][1]
            check(b.end.y < 3 and (b.position.y > -.2 or piece.begins_with("Wheel")), name + " envelope " + piece)
    for name in ["Bicycle", "Rickshaw"]:
        var cycle := parts(name)
        for piece in ["Shell", "Distance", "WheelF"]:
            check(cycle.has(piece), name + " missing " + piece)
    quit(1 if failures else 0)

# One of tools/fleet: every level of detail, and wheels that stand on the road.
func check_vehicle(name: String, car: Dictionary) -> void:
    for piece in ["Body", "Distance", "Proxy", "Wheel", "WheelFar"]:
        check(car.has(piece), name + " missing " + piece)
        if not car.has(piece):
            return
    var bike := name in ["Moto", "Scooter", "Roadster"]
    var pedals := name in ["Roadster", "Trishaw"]
    for piece in ["Fork", "Crank"] if pedals else ["Fork", "ForkGlass", "Stand"] if bike else ["Glass"]:
        check(car.has(piece), name + " missing " + piece)
    if name == "Hero":
        for piece in ["WindscreenGlass", "Hatch", "HatchGlass", "Door", "DoorGlass"]:
            check(car.has(piece), name + " missing " + piece)
    var hubs := places(name, "Hub")
    check(hubs.size() == (2 if bike else 3 if name in ["Tempo", "Trishaw"] else 6 if name == "Freight" else 4), name + " hubs")
    var near := 0
    for piece in car:
        if piece not in ["Distance", "Proxy", "Wheel", "WheelFar"]:
            near += int(car[piece][0])
        var b: AABB = car[piece][1]
        if piece.begins_with("Wheel"):
            check(b.get_center().length() < .01 and absf(b.size.y - 2 * hubs[0].y) < .02, name + " " + piece + " size")
        else:
            check(b.position.y > -.01 and b.end.y < 3.6 and maxf(-b.position.x, b.end.x) < 1.5 and maxf(-b.position.z, b.end.z) < 4.7, name + " envelope " + piece)
    near += hubs.size() * int(car.Wheel[0])
    var far: int = int(car.Distance[0]) + hubs.size() * int(car.WheelFar[0])
    check(near >= (9000 if pedals else 20000) and near <= 125000, name + " triangles close by")
    check(far >= 3000 and far <= 16000, name + " triangles further off")
    check(car.Proxy[0] < 1000, name + " silhouette")
    print("%-8s %6d / %5d / %3d triangles" % [name, near, far, car.Proxy[0]])

# Local's rack supports its load. Tempo has an open rear but still has a floor
# and a bulkhead when the detailed benches and inside surfaces drop away.
func check_transit(name: String) -> void:
    var root := (load("res://vehicles/" + name + ".glb") as PackedScene).instantiate()
    var local := name == "Local"
    var driver := Vector3(.42, .90, -1.16) if local else Vector3(0, .84, -.70)
    var seat := root.find_child("SeatFR", true, false) as Node3D
    check(seat != null and seat.position.is_equal_approx(driver), name + " driver anchor")
    var seats := places(name, "Seat") if local else places(name, "Side")
    check(seats.size() == (11 if local else 8), name + " seats")
    for level in ["Distance", "Proxy"]:
        var part := root.find_child(level, true, false) as MeshInstance3D
        if level == "Proxy":
            check(part.mesh.get_faces().size() <= 900 * 3, name + " transit silhouette budget")
        var mesh := part.mesh.generate_triangle_mesh()
        if local:
            check(part.mesh.get_aabb().end.y > 2.12, level + " lost the roof load")
            var support := mesh.intersect_segment(Vector3(-1, 2.01, 1.24), Vector3(1, 2.01, 1.24))
            check(not support.is_empty(), level + " unsupported luggage")
        else:
            for x in [-.2, 0., .2]:
                var rear := Vector3(x, 1.03, 2.1)
                var hit := mesh.intersect_segment(rear, Vector3(x, 1.03, -.7))
                check(not hit.is_empty() and hit.position.z < 1.55, level + " lost Tempo interior or opening")
    root.free()

# A clear lens has a lamp behind it: nobody looks through it into the empty body or at the road.
func check_lamps(name: String) -> void:
    var root := (load("res://vehicles/" + name + ".glb") as PackedScene).instantiate()
    for part: MeshInstance3D in root.find_children("*Glass", "MeshInstance3D", true, false):
        var behind := "Body" if part.name == &"Glass" else str(part.name).trim_suffix("Glass")
        var body := root.find_child(behind, true, false) as MeshInstance3D
        if body == null:
            continue # The windscreen, a pane on its own.
        var solid := body.mesh.generate_triangle_mesh()
        var data := part.mesh.surface_get_arrays(0)
        var points: PackedVector3Array = data[Mesh.ARRAY_VERTEX]
        var normals: PackedVector3Array = data[Mesh.ARRAY_NORMAL]
        var made: PackedVector2Array = data[Mesh.ARRAY_TEX_UV2]
        var index: PackedInt32Array = data[Mesh.ARRAY_INDEX]
        var seen := 0.0
        var lost := 0.0
        var worst := 0.0
        var where := Vector3.ZERO
        for i in range(0, index.size(), 3):
            if roundi(made[index[i]].x) != 1:
                continue
            var a := points[index[i]]
            var b := points[index[i + 1]]
            var c := points[index[i + 2]]
            var area := (b - a).cross(c - a).length()
            var way := -(normals[index[i]] + normals[index[i + 1]] + normals[index[i + 2]]).normalized()
            var aside := way.cross(Vector3.UP).normalized()
            var over := aside.cross(way)
            var from := (a + b + c) / 3
            var out := 0
            for turn: float in [-.9, -.45, 0., .45, .9]:
                for tilt: float in [-.7, 0., .4]:
                    var look := (way + aside * turn + over * tilt).normalized()
                    var hit := solid.intersect_ray(from, look)
                    # The back of a panel isn't drawn.
                    if hit.is_empty() or from.distance_to(hit.position) > .3 or look.dot(hit.normal) > 0:
                        out += 1
            seen += area * 15
            lost += area * out
            if area * out > worst:
                worst = area * out
                where = from
        if seen > 0:
            print("%-8s %-10s %.1f %% of the looks into its lamps go through them" % [name, part.name, 100 * lost / seen])
            # Guard the corner divider and the two round lamps on these clear covers.
            var limit := .001 if name in ["Local", "Tempo"] else .03
            check(lost < limit * seen, "%s: you can see through a lamp near %s" % [name, where])
    root.free()

func places(name: String, prefix: String) -> Array[Vector3]:
    var root := (load("res://vehicles/" + name + ".glb") as PackedScene).instantiate()
    var found: Array[Vector3] = []
    for node in root.find_children(prefix + "*", "Node3D", true, false):
        found.append((node as Node3D).position)
    root.free()
    return found
