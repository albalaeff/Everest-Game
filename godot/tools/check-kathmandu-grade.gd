# Godot .NET, fresh user data directory: godot --headless --fixed-fps 60 --script tools/check-kathmandu-grade.gd
# This checks mesh geometry and physics queries. It does not inspect rendered frames.
extends SceneTree

const GATE = Vector3(551, 0, 150)
const BRIDGE = Vector3(520, 0, 42)
var space: PhysicsDirectSpaceState3D
var failures = 0

func _initialize():
    if DirAccess.dir_exists_absolute("user://saves") or OS.get_environment("EVEREST_KTM_CHECK") != "":
        push_error("Use an isolated, empty user data directory and unset EVEREST_KTM_CHECK.")
        quit(1)
        return
    check.call_deferred()

func fail(reason, point):
    if failures < 8:
        push_error("%s at %s" % [reason, point])
    failures += 1

func floor_at(p):
    var hit = space.intersect_ray(PhysicsRayQueryParameters3D.create(p + Vector3.UP * 3, p + Vector3.DOWN * 3, 2))
    if hit.is_empty() or hit.normal.y < 0.94:
        fail("Missing or steep support", p)
        return -10.0
    return hit.position.y

func check():
    if change_scene_to_file("res://scenes/kathmandu.tscn") != OK:
        quit(1)
        return
    await scene_changed
    await physics_frame
    await physics_frame
    space = current_scene.get_world_3d().direct_space_state
    var street = current_scene.get_node_or_null("GateBridgeSurface")
    var car = current_scene.get_node_or_null("Expedition4x4")
    if not street or not street.mesh or not street.is_visible_in_tree() or not car:
        push_error("Missing visible road mesh or expedition car.")
        quit(1)
        return
    var faces = street.mesh.get_faces()
    var error = 0.0
    var raised = 0
    # Compare each drawn triangle against the layer used by the four suspension rays.
    for i in range(0, faces.size(), 3):
        var p = street.to_global((faces[i] + faces[i+1] + faces[i+2]) / 3)
        var delta = absf(floor_at(p) - p.y)
        error = maxf(error, delta)
        if delta > 0.002:
            fail("Mesh and support disagree", p)
        if p.y > 0.03:
            raised += 1
            var under = PhysicsRayQueryParameters3D.create(p - Vector3.UP * 0.01, p - Vector3.UP * 2, 2)
            if not space.intersect_ray(under).is_empty():
                fail("Duplicate underlying floor", p)
    var axis = GATE.direction_to(BRIDGE)
    var side = axis.cross(Vector3.UP)
    var peak = 0.0
    var slope = 0.0
    var previous = 0.0
    for i in 451:
        var p = GATE + axis * (i * 0.25)
        var y = floor_at(p)
        peak = maxf(peak, y)
        slope = maxf(slope, absf(y - previous) * 4)
        previous = y
        if y < -0.002 or ((i <= 46 or i >= 404) and absf(y) > 0.002):
            fail("Changed approach or unsupported depression", p)
        for u in [-17, -6.92, -2, 2, 6.92, 17]:
            var h = floor_at(p + side * u)
            if abs(u) == 17 and absf(h) > 0.002:
                fail("Outside pilot", p + side * u)
            if abs(u) == 2 and absf(h - y) > 0.002:
                fail("Lane mismatch", p + side * u)
            if is_equal_approx(absf(u), 6.92) and i >= 56 and i <= 392 and absf(h - y - 0.06) > 0.002:
                fail("Footway mismatch", p + side * u)
        if i >= 56 and i <= 392:
            for sign_x in [-1, 1]:
                var curb = p + side * (sign_x * 6.15)
                if absf(floor_at(curb) - y - 0.03) > 0.002:
                    fail("Missing kerb blend", curb)
    if peak < 0.8 or peak > 1.0 or slope > 0.05 or raised == 0 or absf(floor_at(GATE.lerp(BRIDGE, 0.375)) - peak) > 0.002:
        fail("Unexpected grade", Vector3(peak, slope, raised))
    for p in [GATE, BRIDGE, Vector3(683,0,150.65), Vector3(676,0,150), Vector3(661,0,150), Vector3(648,0,153), Vector3(640,0,150),
            Vector3(418,0,12), Vector3(175,0,-44), Vector3(-475,0,-292), Vector3(99,0,-52), Vector3(-438,0,-55)]:
        if absf(floor_at(p)) > 0.002:
            fail("Moved junction, interaction or spawn", p)
    # Probe the wheel tracks on each adjoining road.
    for ends in [[GATE, Vector3(640,0,150)], [GATE, Vector3(387,0,149)],
            [GATE, Vector3(517,0,359)], [BRIDGE, Vector3(418,0,12)]]:
        var lateral = ends[0].direction_to(ends[1]).cross(Vector3.UP)
        for i in 201:
            for u in [-3, 0, 3]:
                var p = ends[0].lerp(ends[1], i / 200.0) + lateral * u
                if absf(floor_at(p)) > 0.002:
                    fail("Changed neighbouring road", p)
    # Include the exact four seams as well as both sides of each join.
    for delta in [-0.005, 0, 0.005]:
        for i in 121:
            for p in [Vector3(497+delta,0,30+i*1.1), Vector3(574+delta,0,30+i*1.1),
                    Vector3(497+77*i/120.0,0,30+delta), Vector3(497+77*i/120.0,0,162+delta)]:
                if absf(floor_at(p)) > 0.002:
                    fail("Support gap at seam", p)
    # Let the stock springs settle before measuring the unoccupied car on both slopes.
    var drift = 0.0
    for station in [26, 67]:
        var spot = GATE + axis * station - side * 4.5 # clear the traffic lane
        spot.y = floor_at(spot) + 0.68
        car.global_transform = Transform3D(Basis.looking_at(axis), spot)
        car.linear_velocity = Vector3.ZERO
        car.angular_velocity = Vector3.ZERO
        car.reset_physics_interpolation()
        for i in 120:
            await physics_frame
        var parked = car.position
        for i in 300:
            await physics_frame
            drift = maxf(drift, parked.distance_to(car.position))
        if drift > 0.02 or absf(car.position.y - floor_at(car.position) - 0.67) > 0.015:
            fail("Parked car drift or ride height", car.position)
    print("Gate-Bridge triangles=", faces.size()/3, " raised=", raised, " max error=", error,
        " m peak=", peak, " m max grade=", slope*100, "% park drift=", drift, " m failures=", failures)
    quit(1 if failures else 0)
