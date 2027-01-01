# From godot/ on a hosted Linux runner after import and build:
# XDG_DATA_HOME="$(mktemp -d)" timeout 150s godot --headless --path . --script tools/check-kathmandu-grade.gd -- --quality=medium
# Real-time physics and controls. The Windows scene probe checks rendered views.
extends SceneTree

const AIRPORT := Vector3(640, 0, 150)
const GATE := Vector3(551, 0, 150)
const BRIDGE := Vector3(520, 0, 42)
const GAUSHALA := Vector3(418, 0, 12)
const BOUDHA := Vector3(618, 0, -308)
const MAITIDEVI := Vector3(175, 0, -44)
const DILLIBAZAR := Vector3(0, 0, -44)
const RATNA := Vector3(-315, 0, -63)
const THAMEL := Vector3(-469, 0, -246)
var space: PhysicsDirectSpaceState3D
var car: RigidBody3D
var charm: MeshInstance3D
var feet: CharacterBody3D
var failures := 0
var seam_pairs := 0
var sound := preload("res://tools/check-city-audio.gd").new()

func _initialize():
    var home := OS.get_environment("XDG_DATA_HOME")
    if (not home.is_absolute_path() or not ProjectSettings.globalize_path("user://").begins_with(home + "/")
            or DirAccess.dir_exists_absolute("user://saves") or FileAccess.file_exists("user://settings.cfg")
            or OS.has_environment("EVEREST_KTM_CHECK") or Engine.physics_ticks_per_second != 60
            or Engine.time_scale != 1.0 or DirAccess.make_dir_absolute("user://saves") != OK):
        push_error("Use a fresh isolated XDG_DATA_HOME and the normal 60 Hz simulation.")
        quit(1)
        return
    # Stage a repeat visit, with passport clearance and luggage in the car, but no purchases.
    var save := FileAccess.open("user://saves/kathmandu.txt", FileAccess.WRITE)
    if not save:
        quit(1)
        return
    save.store_string("KTM2:0")
    save.close()
    check.call_deferred()

func fail(reason: String, point: Vector3):
    if failures < 8:
        push_error("%s at %s" % [reason, point])
    failures += 1

# Round the car, through the driver's door and shut behind: until the feet are done with the street, or back on it.
func board(inside: bool):
    key(KEY_E, true)
    await physics_frame
    key(KEY_E, false)
    var hinge := car.get_node("DriverDoor") as Node3D
    var moved := false
    for i in 900:
        await physics_frame
        sound.sample_steps()
        moved = moved or absf(hinge.rotation.y) > 0.4
        if moved and hinge.rotation.y == 0 and (feet.collision_layer == 0) == inside:
            break
    if not moved:
        fail("Driver's door did not open", car.position)
    # The eyes settle after the door has shut.
    for i in 45:
        await physics_frame
        sound.sample_steps()

func floor_at(p: Vector3) -> float:
    p.y = 0
    var hit := space.intersect_ray(PhysicsRayQueryParameters3D.create(p + Vector3.UP * 30, p + Vector3.DOWN * 30, 2))
    if hit.is_empty():
        # Check both sides of an exact triangle boundary, as in RoadGrade.Contact.
        var delta := Vector3(0.0006, 0, 0.0004)
        var a := space.intersect_ray(PhysicsRayQueryParameters3D.create(p - delta + Vector3.UP * 30, p - delta + Vector3.DOWN * 30, 2))
        var b := space.intersect_ray(PhysicsRayQueryParameters3D.create(p + delta + Vector3.UP * 30, p + delta + Vector3.DOWN * 30, 2))
        if (not a.is_empty() and not b.is_empty() and a.normal.y >= 0.94 and b.normal.y >= 0.94
                and absf(a.position.y - b.position.y) <= 0.001):
            seam_pairs += 1
            return (a.position.y + b.position.y) * 0.5
    if hit.is_empty() or hit.normal.y < 0.94:
        fail("Missing or steep support", p)
        return 0
    return hit.position.y

func check_mesh():
    var ground := current_scene.get_node_or_null("CityGround") as StaticBody3D
    if not ground or ground.collision_layer != 2:
        fail("Missing ground on the suspension layer", GATE)
        return
    var drawings := ground.find_children("*", "MeshInstance3D", false, false)
    var colliders := ground.find_children("*", "CollisionShape3D", false, false)
    if drawings.is_empty() or drawings.size() != colliders.size():
        fail("Unpaired ground tiles", GATE)
        return
    var vertices := 0
    var inset := 0
    for i in drawings.size():
        var tile := drawings[i] as MeshInstance3D
        var body := colliders[i] as CollisionShape3D
        var shape := body.shape as ConcavePolygonShape3D
        if (not shape or body.disabled or not tile.is_visible_in_tree() or not tile.mesh
                or tile.mesh.get_surface_count() != 1 or not tile.transform.is_equal_approx(body.transform)):
            fail("Missing, disabled or misaligned tile", tile.position)
            continue
        # Each unindexed mesh and its support are emitted in the same triangle order.
        var arrays := tile.mesh.surface_get_arrays(0)
        var drawn: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
        var road: PackedVector2Array = arrays[Mesh.ARRAY_TEX_UV2]
        var faces := shape.get_faces()
        if drawn.is_empty() or drawn.size() != faces.size() or road.size() != drawn.size():
            fail("Incomplete ground mesh or collision", tile.position)
            continue
        vertices += drawn.size()
        for j in drawn.size():
            if drawn[j] == faces[j]:
                continue
            # Only the river bed sits below its support. Road decks have nonzero UV2.
            var p := drawn[j]
            if (road[j] == Vector2.ZERO and absf(p.x - 477) <= 9.501 and absf(p.z - 80) <= 225.001
                    and (p + Vector3.UP * 0.06).distance_to(faces[j]) < 0.0001):
                inset += 1
            else:
                fail("Drawn triangle disagrees with collision", p)
    print("KTM ground tiles=", drawings.size(), " vertices=", vertices, " inset river vertices=", inset)

func check_kerbs():
    var along := GATE.direction_to(BRIDGE)
    var worst := 0.0
    for station in [28, 48, 68, 88]:
        for side in [-1, 1]:
            var outward: Vector3 = along.cross(Vector3.UP) * side
            var edge: Vector3 = GATE + along * station + outward * 6
            var step := outward * 0.32
            var road := floor_at(edge)
            var walk := floor_at(edge + step)
            # Extrapolate both the road and the pavement to the middle of the
            # bevel so that side slopes do not count towards the 6 cm lip.
            var before := road - floor_at(edge - step)
            var after := floor_at(edge + step * 2) - walk
            var lip := walk - road - (before + after) * 0.5
            worst = maxf(worst, absf(lip - 0.06))
            if absf(lip - 0.06) > 0.01 or absf(floor_at(edge + step * 0.5) - (walk + road) * 0.5) > 0.004:
                fail("Missing or abrupt kerb ramp", edge)
    print("KTM kerbs max lip error=", worst)

func check_roads():
    for p in [AIRPORT, Vector3(683,0,151.22), Vector3(676,0,150), Vector3(671.5,0,150), Vector3(648,0,153)]:
        if absf(floor_at(p)) > 0.002:
            fail("Terminal or pickup moved off datum", p)
    # This point is on the bridge deck at the centre of the channel.
    var river := BRIDGE.lerp(GAUSHALA, (477.0 - BRIDGE.x) / (GAUSHALA.x - BRIDGE.x))
    print("KTM levels gate=", floor_at(GATE), " bridge=", floor_at(BRIDGE), " crossing=", floor_at(river),
        " Gaushala=", floor_at(GAUSHALA), " Boudha=", floor_at(BOUDHA), " Ratna=", floor_at(RATNA),
        " Thamel=", floor_at(THAMEL))
    if floor_at(GATE) <= floor_at(BRIDGE) or floor_at(river) > -1:
        fail("Missing descent from the airport", BRIDGE)
    for p in [GAUSHALA, BOUDHA]:
        if floor_at(p) <= floor_at(river):
            fail("Missing rise from the Bagmati", p)
    if floor_at(THAMEL) <= floor_at(RATNA):
        fail("Missing rise towards Thamel", THAMEL)
    # Check the centre and both lanes through junctions, the river and western districts.
    var max_grade := 0.0
    var samples := 0
    for route in [
        [AIRPORT, GATE, BRIDGE, GAUSHALA, MAITIDEVI, DILLIBAZAR, RATNA, Vector3(-294,0,-224), THAMEL],
        [GAUSHALA, Vector3(450,0,-253), BOUDHA],
        [THAMEL, Vector3(-472,0,-62), Vector3(-472,0,-62) + Vector3(-139,0,120).normalized() * 65,
            Vector3(-611,0,16), Vector3(-611,0,58), Vector3(-330,0,73), RATNA],
        [GATE, Vector3(517,0,359), Vector3(270,0,246), Vector3(-173,0,201), Vector3(-352,0,250)]
    ]:
        for i in range(1, route.size()):
            var a: Vector3 = route[i - 1]
            var b: Vector3 = route[i]
            var n := ceili(a.distance_to(b) * 2)
            var across := a.direction_to(b).cross(Vector3.UP)
            for offset in [-2.0, 0.0, 2.0]:
                var last := floor_at(a + across * offset)
                for j in range(1, n + 1):
                    var p: Vector3 = a.lerp(b, float(j) / n) + across * offset
                    p.y = floor_at(p)
                    var grade := absf(p.y - last) * n / a.distance_to(b)
                    max_grade = maxf(max_grade, grade)
                    if grade > 0.121:
                        fail("Road grade exceeds 12%% (%.3f)" % grade, p)
                    var under := PhysicsRayQueryParameters3D.create(p - Vector3.UP * 0.01, p - Vector3.UP * 30, 2)
                    if not space.intersect_ray(under).is_empty():
                        fail("Duplicate underlying floor", p)
                    last = p.y
                    samples += 1
    print("KTM lanes samples=", samples, " max grade=", max_grade * 100, "%")

func key(code: Key, pressed: bool):
    var event := InputEventKey.new()
    event.keycode = code
    event.physical_keycode = code
    event.pressed = pressed
    Input.parse_input_event(event)
    Input.flush_buffered_events()

# Count the entire simulation separately from the visible rigs. This is a
# headless motion check, not a simultaneous rendering or graphics benchmark.
var traffic := {}
# With the ones that are parked for the hour, out of sight below the city.
var fleet: Array[AnimatableBody3D] = []
var last_hub := {}
var min_moving := 0
var max_visible := 0
var roll_samples := 0
var max_roll_error := 0.0
var max_contact_error := 0.0
var max_lock := 0.0
var riding_at_distance := 0

func collect_traffic():
    for node in current_scene.get_children():
        var body := node as AnimatableBody3D
        # The scripted airport taxi has its own path and wheel controller.
        if not body or body.get_script() or not body.has_node("Distance"):
            continue
        fleet.append(body)
        if body.collision_layer == 8:
            traffic[body] = body.global_position
    min_moving = traffic.size()

# Hub places in each model, by its file. The first are the ones that steer.
var models := {}

func hubs_of(body: AnimatableBody3D) -> Array:
    var shell := body.get_node_or_null("Body") as MeshInstance3D
    var file := shell.mesh.resource_path.get_slice("::", 0) if shell else ""
    if not models.has(file):
        var places := []
        if ResourceLoader.exists(file):
            var scene := (load(file) as PackedScene).instantiate()
            for node in scene.find_children("Hub*", "Node3D", true, false):
                places.append(node.position)
            scene.free()
        models[file] = places
    return models[file]

func check_hub(body: AnimatableBody3D, hub: MeshInstance3D, front: bool, radius: float, bike: bool, tick: int):
    var centre := hub.global_position
    # A left-hand wheel is the right-hand one turned about.
    var facing := -1.0 if hub.position.x < -0.3 else 1.0
    var forward := body.global_basis.y.cross(hub.global_basis.x * facing)
    var spin := atan2(hub.basis.z.y * facing, hub.basis.y.y)
    var steer := atan2(-hub.basis.x.z * facing, hub.basis.x.x * facing)
    if absf(steer) > (0.561 if front else 0.0001):
        fail("Traffic wheel lock", centre)
    max_lock = maxf(max_lock, absf(steer))
    # A bike's fork carries its front wheel round a raked axis.
    if front and bike:
        return
    if tick % 15 == 0:
        var patch := centre - body.global_basis.y * radius
        max_contact_error = maxf(max_contact_error, absf(patch.y - floor_at(patch)))
    if last_hub.has(hub):
        var old: Array = last_hub[hub]
        if old[0] == tick - 1:
            var delta: Vector3 = centre - old[1]
            var tangent: Vector3 = forward + old[2]
            var distance := delta.dot(tangent.normalized())
            var rolled := angle_difference(old[3], spin) * radius
            max_roll_error = maxf(max_roll_error, absf(rolled - distance))
            if absf(distance) > 0.002:
                roll_samples += 1
    last_hub[hub] = [tick, centre, forward, spin]

func sample_traffic(tick: int):
    var moving := 0
    var shown := 0
    for vehicle in traffic:
        var body := vehicle as AnimatableBody3D
        if body.global_position.distance_to(traffic[body]) > 0.001:
            moving += 1
        traffic[body] = body.global_position
        if not body.visible:
            continue
        shown += 1
        var distance := body.get_node("Distance") as MeshInstance3D
        if distance.visible:
            var shell := body.get_node("Body") as MeshInstance3D
            if not distance.transform.is_equal_approx(shell.transform):
                fail("Suspension pose lost at distance", body.position)
            if not shell.transform.is_equal_approx(Transform3D.IDENTITY):
                riding_at_distance += 1
        var places := hubs_of(body)
        var hubs := body.get_children().filter(func(part): return str(part.name).begins_with("Wheel"))
        if places.size() < 2 or hubs.size() != places.size():
            fail("Missing traffic hub", body.position)
            continue
        var middle: float = (places.map(func(p): return p.z).min() + places.map(func(p): return p.z).max()) / 2
        for hub in hubs:
            check_hub(body, hub, hub.position.z < middle, places[0].y, places.size() == 2, tick)
    min_moving = mini(min_moving, moving)
    max_visible = maxi(max_visible, shown)
    check_batches()

func report_traffic():
    print("KTM traffic sprung distance samples=", riding_at_distance)
    if riding_at_distance == 0:
        fail("No moving distance bodies sampled", feet.position)
    print("KTM traffic total=", traffic.size(), " of ", fleet.size(), " min moving=", min_moving,
        " max visible=", max_visible, " rolling samples=", roll_samples, " max lock=", max_lock,
        " roll error m=", max_roll_error, " contact error m=", max_contact_error)
    if min_moving < 50 or roll_samples < 100 or max_roll_error > 0.002 or max_contact_error > 0.005:
        fail("Traffic movement, wheel phase or road contact", feet.position)

func walk():
    # The initial heading is due west. Use the steepest central stretch of the
    # straight Maitidevi road, between the two streams of moving traffic.
    var start := MAITIDEVI
    var rise := 0.0
    for x in range(32, 152):
        var p := Vector3(x, 0, MAITIDEVI.z)
        var change := floor_at(p + Vector3.LEFT * 8) - floor_at(p)
        if absf(change) > absf(rise):
            start = p
            rise = change
    start.y = floor_at(start) + 0.06
    feet.position = start
    feet.velocity = Vector3.ZERO
    feet.reset_physics_interpolation()
    for i in 12:
        await physics_frame
    var gap := 0.0
    var previous := feet.position
    collect_traffic()
    sound.begin()
    key(KEY_W, true)
    for i in 300:
        await physics_frame
        sound.sample_steps()
        if i < 120:
            sample_traffic(i)
        var p := feet.position
        gap = maxf(gap, absf(p.y - floor_at(p)))
        if not feet.is_on_floor() or gap > 0.02 or absf(p.y - previous.y) > 0.02:
            fail("Walk lost contact or jumped", p)
            break
        previous = p
        if start.x - p.x >= 8:
            break
    key(KEY_W, false)
    sound.finish("walk")
    report_traffic()
    var distance := start.x - feet.position.x
    var change := floor_at(feet.position) - floor_at(start)
    print("KTM walk from=", start, " distance=", distance, " rise=", change, " max foot gap=", gap)
    if distance < 8 or distance > 8.1 or absf(rise) < 0.03 or absf(change - rise) > 0.02:
        fail("Incomplete walk on grade", feet.position)

# Cross the crest using normal movement, then watch a pair on the river at 1x.
func valley():
    var crest := Vector3(765, 0, 150)
    crest.y = floor_at(crest) + 0.06
    feet.position = crest
    feet.velocity = Vector3.ZERO
    feet.reset_physics_interpolation()
    for i in 12:
        await physics_frame
    key(KEY_W, true)
    var gap := 0.0
    for i in 305:
        await physics_frame
        gap = maxf(gap, absf(feet.position.y - floor_at(feet.position)))
        if not feet.is_on_floor() or gap > 0.02:
            fail("Lost contact crossing the east wall", feet.position)
            break
    key(KEY_W, false)
    print("KTM bank crossing x=", feet.position.x, " max foot gap=", gap)
    if feet.position.x > 754 or absf(feet.position.z - crest.z) > 0.1:
        fail("Did not walk over the boundary", feet.position)

    var bank := Vector3(477, 0, 29.35)
    bank.y = floor_at(bank) + 0.06
    feet.position = bank
    feet.velocity = Vector3.ZERO
    feet.reset_physics_interpolation()
    var duck := current_scene.get_node("ValleyBirds/Shelduck4") as Node3D
    var mate := current_scene.get_node("ValleyBirds/Shelduck5") as Node3D
    for i in 15:
        await physics_frame
    var last := duck.position
    var span := 0.0
    var nearest := 100.0
    var start := Time.get_ticks_msec()
    var ticks := 0
    # A duck at rest hardly drifts: it has half a minute to get somewhere.
    while ticks < 240 or span < .08 and ticks < 1800:
        ticks += 1
        await physics_frame
        var here := duck.position
        nearest = minf(nearest, here.distance_to(mate.position))
        span += last.distance_to(here)
        if not duck.visible or not mate.visible or absf(here.y - (bank.y - .086)) > .005 or nearest < .6:
            fail("Swimming pair lost water contact or spacing", here)
            break
        last = here
    print("KTM river at 1x ticks=", ticks, " elapsed_ms=", Time.get_ticks_msec() - start,
        " travel=", span, " closest pair=", nearest)
    if span < .08:
        fail("Shelduck stalled", last)

# Match the contact rays in ExpeditionCar. Sample every physics tick, including braking.
func wheels():
    if not charm.is_visible_in_tree() or not charm.basis.is_finite() or charm.basis.y.y < 0.9569:
        fail("Mirror charm hidden, invalid or beyond its stop", car.position)
    for x in [-0.907, 0.907]:
        for z in [-1.39, 1.39]:
            var mount := car.to_global(Vector3(x, 0, z))
            var ray := PhysicsRayQueryParameters3D.create(mount, mount - car.global_basis.y * 0.88, 2)
            if space.intersect_ray(ray).is_empty():
                fail("Suspension lost road contact", mount)

# The driver's eye stays put when looking around. Project the swept cord and
# flower onto the live rear mirror plane and preserve the central 40 degrees.
func check_charm():
    var eye := Vector3(0.395, 0.796, 0.144)
    var vertices := charm.mesh.get_faces()
    if vertices.is_empty() or vertices.size() > 3000 or not charm.position.is_equal_approx(Vector3(0, 0.966, -0.628)):
        fail("Mirror charm attachment or triangle budget", car.position)
        return
    for i in 16:
        var tilt := Vector2.from_angle(TAU * i / 16) * 0.29
        var down := Vector3(tilt.x, -sqrt(1.0 - tilt.length_squared()), tilt.y)
        var frame := Basis(Quaternion(Vector3.DOWN, down))
        for vertex in vertices:
            var ray := charm.position + frame * vertex - eye
            var mirror_y := eye.y + ray.y * (-0.604 - eye.z) / ray.z
            if mirror_y > 0.970 or ray.x > 0.364 * ray.z:
                fail("Mirror charm obstructs sightline", car.position)
                return

func check_beams(lit: bool):
    var beams := car.find_children("*", "SpotLight3D", true, false)
    if beams.size() != 2:
        fail("Missing headlamps", car.position)
    for node in beams:
        var beam := node as SpotLight3D
        if beam.visible != lit or (beam.light_energy > 0) != lit:
            fail("Headlamp state", car.position)

var last_brake := Vector2.ZERO

# As a driver would, wait until nobody rides past or stands at the kerb where the 4x4 is about to be.
func wait_for_gap(spot: Vector3, along: Vector3, back: float, ahead: float, max_ticks := 5400):
    var side := along.cross(Vector3.UP)
    for i in max_ticks:
        if not fleet.any(func(body):
                var off: Vector3 = body.global_position - spot
                return absf(off.dot(side)) < 2.8 and off.dot(along) > -back and off.dot(along) < ahead):
            if i > 0:
                print("KTM waited for the traffic ticks=", i)
            return
        await physics_frame
    fail("Traffic never left a gap", spot)

func stage_car(spot: Vector3, along: Vector3, side: Vector3):
    spot.y = floor_at(spot) + 0.68
    var tilt := (floor_at(spot + along) - floor_at(spot - along)) / 2
    var roll := (floor_at(spot + side) - floor_at(spot - side)) / 2
    var normal := (Vector3.UP - along * tilt - side * roll).normalized()
    car.global_transform = Transform3D(Basis.looking_at(along.slide(normal), normal), spot)
    car.linear_velocity = Vector3.ZERO
    car.angular_velocity = Vector3.ZERO
    car.reset_physics_interpolation()
    feet.position = spot + side * 1.65
    feet.position.y = floor_at(feet.position) + 0.08
    feet.velocity = Vector3.ZERO
    feet.reset_physics_interpolation()

# Drive across the actual bridge deck, through both transitions and back out on foot.
func cross_bridge(a: Vector3, b: Vector3):
    var along := a.direction_to(b)
    var side := along.cross(Vector3.UP)
    var deck := a.lerp(b, (477.0 - a.x) / (b.x - a.x))
    var spot := deck - along * 22 - side * 4.5
    await wait_for_gap(spot, along, 20, 12, 1200)
    if failures:
        return
    stage_car(spot, along, side)
    for i in 120:
        await physics_frame
    await board(true)
    if feet.collision_layer != 0:
        fail("Could not board on the Bagmati bridge approach", feet.position)
        return
    var ticks := 0
    var control := KEY_NONE
    var deviation := 0.0
    var ride_error := 0.0
    while ticks < 900 and (car.position - spot).dot(along) < 44:
        # Keep a rolling gap in live traffic. Requiring the entire span to be
        # empty would reject this busy road before the car can start moving.
        var speed := car.linear_velocity.length()
        var blocked := fleet.any(func(body):
            var off: Vector3 = body.global_position - car.position
            return (body.collision_layer == 8 and absf(off.dot(side)) < 2.8 and absf(off.y) < 4
                and off.dot(along) > 0 and off.dot(along) < 9 + speed))
        var wanted := KEY_SPACE if blocked else (KEY_W if speed < 8 else KEY_NONE)
        if control != wanted:
            if control != KEY_NONE:
                key(control, false)
            control = wanted
            if control != KEY_NONE:
                key(control, true)
        await physics_frame
        ticks += 1
        for body in car.get_colliding_bodies():
            if body is CollisionObject3D and body.collision_layer == 8:
                fail("Traffic contact on the Bagmati bridge", car.position)
                break
        if failures:
            break
        wheels()
        deviation = maxf(deviation, absf((car.position - spot).dot(side)))
        ride_error = maxf(ride_error, absf(car.position.y - floor_at(car.position) - 0.67))
    if control != KEY_NONE:
        key(control, false)
    if failures:
        return
    var distance := (car.position - spot).dot(along)
    key(KEY_S, true)
    for i in 150:
        await physics_frame
        wheels()
        if car.linear_velocity.length() < 0.6:
            break
    key(KEY_S, false)
    var departure := (car.position - deck).dot(along)
    print("KTM Bagmati bridge from=", spot, " to=", car.position, " ticks=", ticks,
        " travel=", distance, " departure=", departure, " lateral=", deviation, " ride error=", ride_error)
    if (not car.position.is_finite() or not car.linear_velocity.is_finite()
            or distance < 44 or departure < 16 or deviation > 1 or ride_error > 0.08
            or car.linear_velocity.length() > 0.7):
        fail("Incomplete Bagmati bridge drive or brake", car.position)
    await board(false)
    if (feet.collision_layer != 32 or not feet.is_on_floor()
            or absf(feet.position.y - floor_at(feet.position)) > 0.03
            or feet.position.distance_to(car.position) > 3):
        fail("Bagmati bridge exit lost street contact", feet.position)

func drive(a: Vector3, b: Vector3, wet := false):
    var along := a.direction_to(b)
    var side := along.cross(Vector3.UP)
    # On the left, as everybody else. Pick a sustained slope along this kerb,
    # leaving room before both junctions to stop and step out.
    var spot := a
    var rise := 0.0
    var direction := -1.0 if a == GATE else 1.0
    for station in range(23, 81):
        var p := a + along * station - side * 4.5
        var change := floor_at(p + along * 9) - floor_at(p)
        if change * direction > rise * direction:
            rise = change
            spot = p
    if absf(rise) < 0.05:
        fail("No sustained incline on airport road", spot)
        return
    await wait_for_gap(spot, along, 20, 12)
    stage_car(spot, along, side)
    for i in 120:
        await physics_frame
    var parked := car.position
    var drift := 0.0
    for i in 300:
        await physics_frame
        wheels()
        drift = maxf(drift, parked.distance_to(car.position))
    if drift > 0.02 or absf(car.position.y - floor_at(car.position) - 0.67) > 0.015:
        fail("Parked car drift or ride height", car.position)
    sound.begin()
    await board(true)
    var steps_before := sound.steps
    if feet.collision_layer != 0:
        fail("Could not board on incline", feet.position)
        return
    check_beams(false)
    if a == BRIDGE:
        key(KEY_C, true)
        key(KEY_C, false)
    key(KEY_L, true)
    key(KEY_L, false)
    # Nor may anybody overtake and pull up in front: this driver doesn't look.
    await wait_for_gap(car.position, along, 45, 31)
    key(KEY_W, true)
    var run := 0.0
    var speed := 0.0
    var blade := car.get_node("RightWiper").get_child(0) as MeshInstance3D
    var sweep := 0.0
    var outward := car.get_node("WipeOut") as AudioStreamPlayer
    var returning := car.get_node("WipeReturn") as AudioStreamPlayer
    var heard_out := false
    var heard_return := false
    var idle := -charm.basis.y.z
    var pull := 0.0
    var brake := 0.0
    for i in 200:
        await physics_frame
        sound.sample_steps()
        wheels()
        heard_out = heard_out or outward.playing
        heard_return = heard_return or returning.playing
        sweep = maxf(sweep, -blade.rotation.z)
        pull = maxf(pull, -charm.basis.y.z - idle)
        run = (car.position - parked).dot(along)
        speed = car.linear_velocity.length()
        if run >= 9:
            break
    key(KEY_W, false)
    var engine := current_scene.get_node("Car_motor3" if a == BRIDGE else "Car_cab3") as AudioStreamPlayer
    var tyres := current_scene.get_node("Car_rolling") as AudioStreamPlayer
    if engine.volume_linear < .02 or tyres.volume_linear < .01 or sound.steps != steps_before:
        fail("Missing drive audio or footsteps while driving", car.position)
    if wet and current_scene.get_node("Car_wetRoad").volume_linear < .01:
        fail("Missing wet road audio", car.position)
    if a == BRIDGE:
        key(KEY_C, true)
        key(KEY_C, false)
    check_beams(true)
    var change := floor_at(car.position) - floor_at(parked)
    key(KEY_S, true)
    for i in 150:
        await physics_frame
        wheels()
        brake = minf(brake, -charm.basis.y.z - idle)
        if car.linear_velocity.length() < 0.6:
            break
    key(KEY_S, false)
    last_brake = Vector2(speed, (car.position - parked).dot(along) - run)
    print("KTM wiper maximum radians=", sweep, " heavy rain=", wet)
    if heard_out != wet or heard_return != wet:
        fail("Wiper recordings did not follow the sweep", car.position)
    if (wet and sweep < 1.4) or (not wet and sweep > 0.11):
        fail("Unexpected wiper travel", car.position)
    print("KTM mirror charm drive=", pull, " brake=", brake)
    if pull < 0.02 or brake > -0.02:
        fail("Mirror charm did not react to acceleration or braking", car.position)
    print("KTM drive from=", parked, " drift=", drift, " run=", run, " rise=", change,
        " speed=", speed, " brake distance=", (car.position - parked).dot(along) - run)
    if run < 9 or speed < 3 or change * direction < 0.03 or absf(change - rise) > 0.08 or car.linear_velocity.length() > 0.7:
        fail("Incomplete drive or brake on grade", car.position)
    await board(false)
    for i in 30:
        await physics_frame
    sound.finish("monsoon" if wet else ("chase" if a == BRIDGE else "cabin"))
    check_beams(false)
    if (feet.collision_layer != 32 or not feet.is_on_floor() or absf(feet.position.y - floor_at(feet.position)) > 0.03
            or feet.position.distance_to(car.position) > 3):
        fail("Exit lost contact with street", feet.position)

# The three expedition shops share the real player and the isolated return-visit save.
# Stage only on the pavement, then turn, enter, buy, close and reverse out using input.
func check_storefronts():
    # Physical clearances are independent of pooled people and visual streaming.
    var route := PhysicsShapeQueryParameters3D.new()
    route.shape = feet.get_child(0).shape
    route.collision_mask = 1
    var layouts := {}
    var n := 0
    for room in current_scene.find_children("ShopRoom*", "Node3D", false, false):
        var trade: String = room.store_name()
        var seen: Array = layouts.get_or_add(room._trade,[])
        if room._layout not in [0,1,2] or room._layout in seen:
            fail("Duplicate or invalid layout " + trade,room.position)
        seen.append(room._layout)
        if not room._anchor:
            # Checking just the central aisle missed a neighbouring house
            # cutting through the left-hand stock and the shopkeeper's sign.
            var interior := BoxShape3D.new()
            interior.size = Vector3(room.half_width()*2-.58,2.26,7.41)
            var volume := PhysicsShapeQueryParameters3D.new()
            volume.shape = interior
            volume.collision_mask = 1
            volume.transform = room.global_transform * Transform3D(Basis.IDENTITY,Vector3(0,1.43,-4.))
            volume.exclude = [room._solid.get_rid()]
            if not space.intersect_shape(volume,1).is_empty():
                fail("External obstruction inside " + trade,room.position)
            # The old rotated sill exposed its almost vertical end just 27 mm
            # inside the doorway. Probe the join even when a stride skips it.
            for x in [-.53,.103256,.53]:
                var previous := 0.
                for z in [-.05,-.027069,-.026962,-.025,0.,.015,.02,.04]:
                    var point: Vector3 = room.to_global(Vector3(x,0,z))
                    var height := floor_at(point)-point.y
                    if absf(height-previous) > .004 or absf(height) > .005:
                        fail("Uneven shop sill " + trade,point)
                    previous = height
        var here: Vector3 = room.to_global(Vector3(0,.965,.35))
        var back: Vector3 = room.to_global(Vector3(0,.965,-4.75))
        for reverse in [false,true]:
            route.transform = Transform3D(Basis.IDENTITY, back if reverse else here)
            route.motion = here-back if reverse else back-here
            if space.cast_motion(route)[0] < .999:
                fail("Obstructed " + trade + " aisle",here)
        # Approach the fitting bench, return rack or grain steps from the
        # entry lane. Use the real capsule and the city's rotated wall contacts.
        if room.name in [&"ShopRoom0", &"ShopRoom1", &"ShopRoom2"]:
            var side := 1.0 if room.name == &"ShopRoom0" else -1.0
            var path := [Vector3(0,.965,-1.95), Vector3(side*2.05,.965,-1.95),
                Vector3(side*2.05,.965,-4.55), Vector3(0,.965,-4.55)]
            for i in range(1,path.size()):
                var a: Vector3 = room.to_global(path[i-1])
                var b: Vector3 = room.to_global(path[i])
                route.transform = Transform3D(Basis.IDENTITY, a)
                route.motion = b-a
                if space.cast_motion(route)[0] < .999:
                    fail("Obstructed work bay " + trade,a)
            print("KTM SHOP side aisle ",trade)
        var at: Vector3 = room.to_global(Vector3(0,0,-2.5))
        if absf(floor_at(at)-at.y) > .016:
            fail("Missing shop floor " + trade,at)
        n += 1
    print("KTM SHOP rooms=", n, " trades=", layouts.size())
    if n != 63 or layouts.size() != 21:
        fail("Missing shop family",GATE)

func shop_walk(index: int, expected_receipt: String):
    var room := current_scene.get_node_or_null("ShopRoom%d" % index) as Node3D
    var camera := root.get_camera_3d()
    if not room or not camera:
        fail("Missing expedition shop or player camera", feet.position)
        return
    var target_x := .82 if index < 3 else .10
    var start := room.to_global(Vector3(target_x, 0, 0.39))
    start.y = floor_at(start) + 0.06
    feet.position = start
    feet.velocity = Vector3.ZERO
    feet.reset_physics_interpolation()
    for i in 12:
        await physics_frame
    var facing := camera.global_basis.z.slide(Vector3.UP).normalized()
    var turn := facing.signed_angle_to(room.global_basis.z, Vector3.UP)
    var arrow := KEY_LEFT if turn > 0 else KEY_RIGHT
    key(arrow, true)
    for i in roundi(absf(turn) * Engine.physics_ticks_per_second / 1.9):
        await physics_frame
    key(arrow, false)
    for i in 10:
        await physics_frame
    if camera.global_basis.z.dot(room.global_basis.z) < 0.995:
        fail("Could not face shop", feet.position)
        return
    if index == 0:
        sound.begin()
    if not await shop_leg(room, KEY_W, -4.7):
        return
    var counter := room.to_local(feet.position)
    if counter.z < -5.0 or absf(counter.x - target_x) > 0.18:
        fail("Missed the seller", feet.position)
        return
    key(KEY_E, true)
    key(KEY_E, false)
    await process_frame
    if index >= 3:
        for i in 45:
            await physics_frame
        if paused or not room._offered or room._slide < .99:
            fail("Sample did not open",feet.position)
            return
        if await shop_leg(room, KEY_S, .30):
            if paused or room._offered or room._slide > .01 or FileAccess.get_file_as_string("user://saves/kathmandu.txt") != expected_receipt:
                fail("Sample changed purchases or did not return",feet.position)
                return
            print("KTM sample ",room.store_name()," returned, save unchanged")
        return
    if not paused:
        fail("Checkout did not open", feet.position)
        return
    key(KEY_ENTER, true)
    key(KEY_ENTER, false)
    key(KEY_ESCAPE, true)
    key(KEY_ESCAPE, false)
    await process_frame
    if paused or FileAccess.get_file_as_string("user://saves/kathmandu.txt") != expected_receipt:
        fail("Checkout did not save or close", feet.position)
        return
    if not (room.get_node("Till") as AudioStreamPlayer).playing:
        fail("Missing cash drawer after purchase", feet.position)
    if await shop_leg(room, KEY_S, 0.30):
        key(KEY_E, true)
        key(KEY_E, false)
        if paused:
            fail("Checkout still active outside", feet.position)
            return
        print("KTM shop ", index, " counter=", counter, " exit=", room.to_local(feet.position), " saved=", expected_receipt)
        if index == 0:
            sound.finish("shop")

func shop_leg(room: Node3D, code: Key, target: float) -> bool:
    key(code, true)
    var reached := false
    for i in 170:
        await physics_frame
        var p := room.to_local(feet.position)
        # The 60 mm kerb bevel continues right up to some thresholds.
        # Compare soles with the actual collision triangle throughout the crossing.
        var gap := absf(feet.position.y-floor_at(feet.position))
        if not feet.is_on_floor() or gap > 0.025:
            print("KTM SHOP contact ",p," gap=",gap," grounded=",feet.is_on_floor())
            break
        if (code == KEY_W and p.z <= target) or (code == KEY_S and p.z >= target):
            reached = true
            break
    key(code, false)
    for i in 10:
        await physics_frame
    if not reached:
        fail("Blocked shop walk or lost floor contact", feet.position)
    return reached

# The first unsealed repair is 24 m down this quiet link, 2.83 m right.
# Come back along it, as the traffic on that side does, with the front left
# tyre on the hollow, and read its actual suspension ray.
func drive_repair():
    var a := Vector3(-61,0,371)
    var d := a.direction_to(Vector3(181,0,366))
    var side := d.cross(Vector3.UP)
    var spot := a + d * 32.0 + side * (2.83 - .907)
    await wait_for_gap(spot, -d, 20, 12)
    spot.y = floor_at(spot) + .68
    car.global_transform = Transform3D(Basis.looking_at(-d), spot)
    car.linear_velocity = Vector3.ZERO
    car.angular_velocity = Vector3.ZERO
    car.reset_physics_interpolation()
    feet.position = spot - side * 1.65
    feet.position.y = floor_at(feet.position) + .08
    feet.velocity = Vector3.ZERO
    feet.reset_physics_interpolation()
    for i in 45:
        await physics_frame
    await board(true)
    if feet.collision_layer != 0:
        fail("Could not board on dirt lane", car.position)
        return
    await wait_for_gap(car.position, -d, 45, 31)
    key(KEY_W, true)
    var low := 1.0
    var high := 0.0
    var closest := 100.0
    var pool := current_scene.get_node("RoadContacts") as MultiMeshInstance3D
    var spray := 0
    for i in 195:
        await physics_frame
        var mount := car.to_global(Vector3(-.907,0,-1.39))
        var along := (mount - a).dot(d)
        if along < 21:
            break
        wheels()
        spray = maxi(spray,pool.multimesh.visible_instance_count)
        if along > 25.5:
            continue
        var hit := space.intersect_ray(PhysicsRayQueryParameters3D.create(mount, mount - car.global_basis.y*.88, 2))
        if hit.is_empty():
            fail("Tyre left repair", mount)
            break
        var patch: Vector3 = hit.position
        var stroke := mount.distance_to(patch)
        low = minf(low,stroke)
        high = maxf(high,stroke)
        closest = minf(closest,Vector2(along-24,(patch-a).dot(side)-2.83).length())
    key(KEY_W,false)
    print("KTM wet dirt crossing nearest=",closest," stroke=",high-low," active particles=",spray)
    if closest > .37 or high-low < .012 or high-low > .16 or spray == 0:
        fail("Unconfirmed wet depression response",car.position)

func open_grade_city() -> bool:
    if change_scene_to_file("res://scenes/kathmandu.tscn") != OK:
        return false
    await scene_changed
    await physics_frame
    await physics_frame
    space = current_scene.get_world_3d().direct_space_state
    car = current_scene.get_node_or_null("Expedition4x4") as RigidBody3D
    feet = current_scene.get_node_or_null("OnFoot") as CharacterBody3D
    if not car or not feet:
        push_error("Missing car or walking body")
        return false
    # The route checks cabin sound, then explicitly switches to chase at the bridge.
    # Enter eye view from the new shoulder default, including on the fresh bridge visit.
    key(KEY_C, true)
    key(KEY_C, false)
    charm = car.get_node_or_null("Marigold") as MeshInstance3D
    if not charm or not charm.mesh:
        push_error("Missing mirror charm")
        return false
    return true

func check():
    var opened := await open_grade_city()
    if not opened:
        quit(1)
        return
    check_charm()
    var hero_triangles := 0
    for part in car.find_children("*", "MeshInstance3D", true, false):
        var mesh: Mesh = part.mesh
        if mesh and part.is_visible_in_tree():
            hero_triangles += mesh.get_faces().size() / 3
    print("KTM expedition parked triangles=", hero_triangles)
    if hero_triangles < 80000 or hero_triangles > 188000:
        fail("Expedition triangle budget", car.position)
    check_mesh()
    check_parked()
    check_roadside_bikes()
    check_roads()
    print("KTM confirmed seam pairs=", seam_pairs)
    if not current_scene.call("CheckStreetSupport"):
        fail("Citywide kerb and road support", GATE)
    if not current_scene.call("CheckPavement"):
        fail("Missing ground materials, depressions or raised covers", GATE)
    check_kerbs()
    check_storefronts()
    # Half past ten: the morning's shower would catch a driver who has to wait for the traffic.
    key(KEY_F8, true)
    key(KEY_F8, false)
    var first := Engine.get_physics_frames()
    var start := Time.get_ticks_msec()
    sound.start(current_scene)
    await walk()
    await valley()
    await drive(GATE, BRIDGE)
    var dry := last_brake
    await drive(BRIDGE, GATE)
    # First item from each store, in room order. The save records a cumulative bit mask.
    for i in 3:
        await shop_walk(i, ["KTM2:1", "KTM2:5", "KTM2:13"][i])
        if failures:
            break
    if not failures:
        await shop_walk(3, "KTM2:13")
    if not failures:
        key(KEY_F7, true)
        key(KEY_F7, false)
        for i in 432:
            await physics_frame
        await drive(GATE, BRIDGE, true)
        # Compare identical geometry and pedal positions. Allow modest variation in
        # entry speed, correcting by v² before comparing effective deceleration.
        print("KTM repeated descent speed/distance dry=", dry, " monsoon=", last_brake)
        if absf(last_brake.x - dry.x) > .5 or last_brake.y * dry.x * dry.x <= dry.y * last_brake.x * last_brake.x:
            fail("Missing wet braking response or changed approach", car.position)
        car.call("Recover")
        if not charm.basis.is_equal_approx(Basis.IDENTITY):
            fail("Mirror charm failed to reset on recovery", car.position)
    if not failures:
        # A player can inspect the bag with world audio paused. The zipper
        # should still play in both directions, including after resuming.
        var zip := current_scene.get_node("BagZip") as AudioStreamPlayer
        sound.begin()
        for action in ["bagOpen", "bagClose"]:
            key(KEY_I, true)
            key(KEY_I, false)
            await process_frame
            if paused != (action == "bagOpen") or not zip.playing or not zip.stream.resource_path.ends_with(action + ".ogg"):
                fail("Missing bag sound " + action, feet.position)
            await create_timer(.8, true).timeout
        sound.finish("bag")
    if not failures:
        await drive_repair()
    sound.stop()
    print("KTM motion ticks=", Engine.get_physics_frames() - first, " elapsed_ms=", Time.get_ticks_msec() - start)
    failures += preload("res://tools/check-mountain-audio.gd").check_bank()
    if not failures:
        # Start a new city after the original grade route. Its timing, shop visits
        # and audio probes must not depend on the bridge staging or traffic.
        if not await open_grade_city():
            quit(1)
            return
        fleet.clear()
        traffic.clear()
        collect_traffic()
        sound = preload("res://tools/check-city-audio.gd").new()
        await cross_bridge(BRIDGE, GAUSHALA)
        if not failures:
            await cross_bridge(GAUSHALA, BRIDGE)
    print("KTM GRADE COMPLETE failures=", failures)
    quit(1 if failures else 0)

# The two level paving meshes sit 4 mm above the corresponding shared ground.
func check_parked():
    var row := current_scene.get_node_or_null("ParkedTransport")
    var berths := {
        "Bus": Vector2(627,163.5), "Tempo": Vector2(636,163), "Freight": Vector2(650,175),
        "Moto": Vector2(648.7,163), "Scooter": Vector2(650.15,163.25), "Bicycle": Vector2(651.6,163.1),
        "Moto2": Vector2(652.95,163.04), "Scooter2": Vector2(654.4,163.25), "Rickshaw": Vector2(-644,56),
        "SquareScooter": Vector2(-647,51)
    }
    if not row or row.get_child_count() != berths.size():
        fail("Missing parked transport", AIRPORT)
        return
    var contacts := 0
    var worst := 0.0
    for label in berths:
        var body := row.get_node_or_null(str(label)) as StaticBody3D
        # The bicycle and the rickshaw keep the older names of their parts.
        var main := "Shell" if label in ["Bicycle", "Rickshaw"] else "Body"
        if not body or body.collision_layer != 8 or not body.has_node(main) or not body.has_node("Distance"):
            fail("Missing parked rig " + str(label), AIRPORT)
            continue
        var here := body.global_position
        if Vector2(here.x, here.z).distance_to(berths[label]) > 0.01 or body.has_node("Driver"):
            fail("Incorrect parked pose", here)
        var shell := body.get_node(main) as MeshInstance3D
        var far := body.get_node("Distance") as MeshInstance3D
        var box := shell.transform * shell.custom_aabb
        if box.size.is_zero_approx() or shell.visibility_range_end <= 0 or far.visibility_range_begin != shell.visibility_range_end or far.visibility_range_end <= far.visibility_range_begin:
            fail("Parked LOD seam", here)
        var shape := BoxShape3D.new()
        shape.size = box.size + Vector3(0.10, 0, 0.10)
        var test := PhysicsShapeQueryParameters3D.new()
        test.shape = shape
        test.transform = body.global_transform.translated_local(box.get_center())
        test.exclude = [body.get_rid()]
        test.collision_mask = 1 | 4 | 8 | 16 | 32
        if not space.intersect_shape(test, 1).is_empty():
            fail("Occupied parked envelope", here)
        if body.find_children("*", "CollisionShape3D", false, false).is_empty():
            fail("Parked vehicle has no contact shape", here)
        var wheels := body.find_children("Wheel*", "MeshInstance3D", false, false).filter(func(w): return w.visibility_range_begin == 0)
        var expected := 6 if label == "Freight" else 4 if label == "Bus" else (3 if label in ["Rickshaw", "Tempo"] else 2)
        if wheels.size() != expected:
            fail("Missing parked wheels", here)
        if body.has_node("WheelFar0") and wheels.size() == 2:
            # Distance includes a straight fork. Its wheel belongs on that axis.
            var front := body.get_node("WheelFar0") as MeshInstance3D
            if not front.basis.is_equal_approx(far.basis) or absf((far.transform.affine_inverse() * front.position).x) > .001:
                fail("Parked front wheel turned away from distant fork", here)
        for part in wheels:
            var wheel := part as MeshInstance3D
            var patch := wheel.global_transform * Vector3(0, wheel.mesh.get_aabb().position.y, 0)
            var gap := absf(patch.y - floor_at(patch) - 0.004)
            worst = maxf(worst, gap)
            contacts += 1
            if gap > (0.009 if wheels.size() == 2 else 0.001) or wheel.visibility_range_end != shell.visibility_range_end:
                fail("Parked contact or visibility", patch)
    print("KTM parked vehicles=", berths.size(), " tyre contacts=", contacts, " max gap=", worst)

# The rows along house fronts use different meshes from the airport stands.
# Look for tyre material at both road contacts in each shared mesh, once per type.
func check_roadside_bikes():
    var meshes := {}
    var rows := {}
    var counts := Vector2i.ZERO
    for child in current_scene.get_children():
        var node := child as MultiMeshInstance3D
        if not node or node.visibility_range_end not in [26.0, 120.0]:
            continue
        var mat := node.material_override as ShaderMaterial
        if not mat or not mat.shader or mat.shader.resource_path != "res://shaders/car_body.gdshader":
            continue
        var batch := node.multimesh
        var far := node.visibility_range_begin == 26.0
        var box := batch.custom_aabb
        var count := batch.instance_count
        if not box.has_volume() or node.visibility_range_begin != (26.0 if far else 0.0) or node.visibility_range_end != (120.0 if far else 26.0):
            fail("Invalid roadside bike visibility range or bounds", box.get_center())
        counts[int(far)] += count
        rows[box] = rows.get(box, 0) + (-count if far else count)
        var mesh := batch.mesh
        if meshes.has(mesh):
            continue
        meshes[mesh] = true
        var data := mesh.surface_get_arrays(0)
        var points: PackedVector3Array = data[Mesh.ARRAY_VERTEX]
        var finish: PackedVector2Array = data[Mesh.ARRAY_TEX_UV2]
        var low := Vector2(INF, INF)
        for i in points.size():
            if roundi(finish[i].x) == 17 and absf(points[i].z) > .4:
                var axle := int(points[i].z > 0)
                low[axle] = minf(low[axle], points[i].y)
        var triangles := mesh.get_faces().size() / 3
        print("KTM roadside far=", far, " tyre lows=", low, " triangles=", triangles)
        if maxf(absf(low.x), absf(low.y)) > .02:
            fail("Missing roadside tyre contact", box.get_center())
        if mesh.get_surface_count() != 1 or (far and triangles > 5000):
            fail("Roadside bike batch budget", box.get_center())
    print("KTM roadside near/far=", counts, " meshes=", meshes.size(), " blocks=", rows.size())
    if meshes.size() != 4 or counts.x == 0 or counts.x != counts.y or rows.values().any(func(n): return n != 0):
        fail("Mismatched roadside bike ranges or bounds", AIRPORT)

# The headless dummy renderer
# tracks counts and custom bounds, but returns zeroes for instance buffer reads.
func check_batches():
    var expected := 0
    var drawn := 0
    var capacity := 0
    for body in fleet:
        if body.visible and not body.get_node("Body").visible and not body.get_node("Distance").visible:
            expected += 1
    for model in ["Rank", "Kite", "Crest", "Volt", "Ridge", "Local", "Tempo", "Bus", "Freight", "Moto", "Scooter", "Roadster", "Trishaw"]:
        var node := current_scene.get_node_or_null("TrafficProxy" + model) as MultiMeshInstance3D
        if not node or not node.multimesh:
            fail("Missing traffic batch", feet.position)
            return
        var batch := node.multimesh
        var n := batch.visible_instance_count
        if (not batch.use_custom_data or node.visible != (n > 0) or n < 0 or n > batch.instance_count
                or (n > 0 and not batch.custom_aabb.has_volume())):
            fail("Invalid traffic batch", feet.position)
        drawn += n
        capacity += batch.instance_count
    if drawn != expected or capacity != fleet.size():
        fail("Missing or duplicate traffic proxy", feet.position)
