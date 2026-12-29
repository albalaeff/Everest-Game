extends AnimatableBody3D
## One signed car on the left edge of the airport spur. StreetLife owns the
## physics tick, the cast and the only clock. No through circuit visits this spur.

enum Phase { PARKED, ARRIVING, DWELL, LEAVING, DONE }
const AXLE := 1.0875 # The small taxi of tools/fleet/taxi.py.
const TYRE := 0.262
const RADIUS := 4.8
const HANDLE := 0.55228475 * RADIUS # Quarter-circle Bezier handle.
const CRUISE := 2.25
const BRAKE := 2.3
const DWELL := 3.2
const SHORTEST_LOOK := 1.0
const MAX_DWELL := 5.6 # A late walker or a blocked crossing must never pin the service.

var _phase := Phase.PARKED
var _edge: Vector3
var _home: Transform3D
var _path := Curve3D.new()
var _at := 0.0
var _stop := 0.0
var _speed := 0.0
var _wait := 0.0
var _look := 0.0
var _look_span := 0.0
var _last_viewer: Vector3
var _head_on_wait := 0.0

# Read by StreetLife after this same physics step. The rank uses the fleet lamps.
var braking := false
var watching := false
var indicating := false
var travelled: float:
    get:
        return _at

var _wheels: Array[MeshInstance3D] = []
var _roll := PackedFloat64Array()
var _yaw := PackedFloat64Array()
var _query := PhysicsShapeQueryParameters3D.new()


func _init(edge: Vector3) -> void:
    sync_to_physics = false
    _edge = edge


# The curve tracks the rear axle, starting and ending at the slot's actual
# slightly angled pose. Turn away before the zebra, then pass south of the trees.
func _prepare() -> bool:
    _home = transform
    if not position.is_equal_approx(Vector3(638.5, 0, 140)) or not _edge.is_equal_approx(Vector3(640, 0, 144)):
        return false
    if not (-basis.z).is_equal_approx(Vector3.BACK.rotated(Vector3.UP, 0.025)):
        return false
    for part in get_children():
        if part is MeshInstance3D and part.name.begins_with("Wheel") and is_equal_approx(absf(part.position.z), AXLE):
            _wheels.append(part)
    if _wheels.size() != 4:
        return false
    _roll.resize(4)
    _yaw.resize(4)
    var rear := position + basis.z * AXLE
    var forward := -basis.z
    var entry := rear + forward * ((_edge.z - RADIUS - rear.z) / forward.z)
    var corner := _edge + Vector3.RIGHT * 7.7
    _path.bake_interval = 0.10
    _path.add_point(rear, Vector3.ZERO, -basis.z * 0.2)
    _path.add_point(entry, basis.z * 0.2, -basis.z * HANDLE)
    _path.add_point(Vector3(entry.x + RADIUS, 0, _edge.z), Vector3.LEFT * HANDLE, Vector3.RIGHT)
    _path.add_point(corner, Vector3.LEFT, Vector3.RIGHT * HANDLE)
    _stop = _path.get_baked_length() + RADIUS * 0.78
    _path.add_point(corner + Vector3(RADIUS, 0, -RADIUS), Vector3.BACK * HANDLE, Vector3.FORWARD * 0.16)
    _path.add_point(Vector3(corner.x + RADIUS, 0, rear.z), Vector3.BACK * 0.16, Vector3.FORWARD * HANDLE)
    _path.add_point(Vector3(corner.x, 0, rear.z - RADIUS), Vector3.RIGHT * HANDLE, Vector3.LEFT)
    _path.add_point(rear + Vector3(RADIUS, 0, -RADIUS), Vector3.RIGHT, Vector3.LEFT * HANDLE)
    _path.add_point(rear, basis.z * HANDLE)
    var envelope := BoxShape3D.new()
    # Includes the mirrors (0.88 m half-span), bumpers and a buffer
    # between successive poses. Ignore only the flat support and this body.
    envelope.size = Vector3(2.35, 1.70, 3.90)
    _query.shape = envelope
    _query.exclude = [get_rid()]
    _query.collision_mask = 1 | 4 | 8 | 16 | 32
    return true


func _pose(s: float) -> Transform3D:
    if s <= 0 or s >= _path.get_baked_length():
        return _home
    var axle := _path.sample_baked_with_rotation(s, false, false)
    return axle.translated_local(Vector3.FORWARD * AXLE)


func _clearance(left: float) -> float:
    var space := get_world_3d().direct_space_state
    var world := global_transform * transform.affine_inverse()
    var reach := minf(left, 0.55 + _speed * _speed / (2 * BRAKE) + _speed * 0.2)
    for i in range(ceili(reach / 0.25) + 1):
        var ahead := minf(i * 0.25, reach)
        _query.transform = world * _pose(_at + ahead).translated(Vector3.UP * 0.86)
        if not space.intersect_shape(_query, 1).is_empty():
            return maxf(0, ahead - 0.5)
    return left


func _drive(dt: float, limit: float) -> void:
    var free := _clearance(limit - _at)
    # Include the distance covered this tick when braking to the exact mark.
    var half_step := 0.5 * BRAKE * dt
    var goal := minf(CRUISE, sqrt(2.0 * BRAKE * free + half_step * half_step) - half_step)
    braking = free <= 0 or goal < _speed
    _speed = move_toward(_speed, goal, (BRAKE if goal < _speed else 1.6) * dt)
    var travel := free if free <= BRAKE * dt * dt else minf(_speed * dt, free)
    if travel <= 0:
        _speed = 0
        return
    var previous := transform
    _at = minf(_at + travel, limit)
    transform = _pose(_at)
    var steer := previous.basis.z.signed_angle_to(basis.z, Vector3.UP)
    for i in _wheels.size():
        var wheel := _wheels[i]
        var offset := wheel.position
        var distance := (previous * offset).distance_to(transform * offset)
        _roll[i] += distance / TYRE
        if offset.z < 0:
            var desired := atan2(2 * AXLE * steer, travel + offset.x * steer)
            _yaw[i] = move_toward(_yaw[i], desired, dt * 2.5)
        # The left-hand wheels are the right-hand ones turned about.
        var facing := Basis(Vector3.UP, PI) if offset.x < 0 else Basis.IDENTITY
        wheel.basis = Basis(Vector3.UP, _yaw[i]) * Basis(Vector3.LEFT, _roll[i]) * facing
    if _at >= limit:
        _speed = 0
        _phase = Phase.DWELL if _phase == Phase.ARRIVING else Phase.DONE
        braking = _phase == Phase.DWELL


# The terminal pillar stands at z=146. Wait until the pedestrian is safely
# north of it. StreetLife handles the last step, the turn and the gaze.
func _wait_for_walker(dt: float, viewer: Vector3, walker: CharacterBody3D, northbound: bool) -> bool:
    _wait += dt
    var available := northbound and walker.visible and viewer.distance_squared_to(walker.position) >= 2.5 * 2.5
    if _look_span > 0:
        # Once interrupted, let the pedestrian return to their route without rearming.
        if not available:
            _look = _look_span
    elif available and _wait + SHORTEST_LOOK <= MAX_DWELL:
        if walker.position.z <= 145.35:
            # A passenger already at the kerb can look a little longer than one arriving late.
            _look_span = 1.65 if _wait < 2.0 else (1.35 if _wait + 1.35 <= MAX_DWELL else SHORTEST_LOOK)
        elif walker.position.z < 147.0:
            return true
    if _look < _look_span and _wait < MAX_DWELL:
        watching = true
        _look += dt
        return true
    return _wait + 0.000001 < DWELL


# Give a moving player priority where the terminal walk crosses the exit.
# Keep the waiting point on the correct side. A short courtesy can survive a
# pause; a stationary viewer goes back to ordinary obstacle handling.
func _give_way(dt: float, viewer: Vector3, driving: bool, walker: CharacterBody3D, northbound: bool) -> bool:
    var step := viewer - _last_viewer
    _last_viewer = viewer
    if not walker.visible:
        _head_on_wait = 0
        return false
    var dx := step.x
    var to_walk := walker.position.x - viewer.x
    var gap := (walker.position.z - viewer.z) * (1 if northbound else -1)
    if driving:
        _head_on_wait = 0
        if absf(dx) < 0.02 * dt or absf(dx) > 36 * dt:
            return false
        var approach := minf(20, 3.2 + 1.6 * absf(dx) / dt)
        var crossing := absf(to_walk) < 2.9 or (to_walk * dx > 0 and absf(to_walk) < approach)
        return absf(viewer.z - 150) < 5 and crossing and 1.45 < gap and gap < 2.1
    var across := absf(viewer.z - 150) < 1.8 and absf(dx) >= 0.02 * dt and absf(dx) <= 6 * dt and absf(to_walk) < 3.8 and to_walk * dx > 0 and 1.0 < gap and gap < 1.65
    if absf(viewer.z - 150) >= 1.8 or Vector2(step.x, step.z).length_squared() > (6 * dt) ** 2:
        _head_on_wait = 0
        return across
    # Keep a committed head-on yield through close approach and a brief stop.
    # Exit wider than entry (the body radii total 0.536 m), or let a parked
    # player return to ordinary obstacle handling when the short courtesy ends.
    var toward := step.z * (1 if northbound else -1)
    if gap <= 0 or gap >= 1.75 or absf(to_walk) >= 0.68 or toward < -0.15 * dt:
        _head_on_wait = 0
    elif toward >= 0.15 * dt and (_head_on_wait > 0 or absf(to_walk) < 0.60 and 0.536 < gap and gap < 1.65):
        _head_on_wait = 0.65
    else:
        _head_on_wait = maxf(0, _head_on_wait - dt)
    return across or _head_on_wait > 0


# Read the hold set by the same advance call without changing any taxi state.
func is_head_on_holding() -> bool:
    return _head_on_wait > 0


func advance(dt: float, viewer: Vector3, driving: bool, walker: CharacterBody3D, northbound: bool) -> bool:
    if dt <= 0:
        return false
    watching = false
    var yield_path := _give_way(dt, viewer, driving, walker, northbound)
    if _phase == Phase.DONE:
        return yield_path
    if _phase == Phase.PARKED:
        # A passing walker gives one opportunity. No camera, clearance or input trigger.
        if not walker.visible or not northbound or walker.position.z < 154.0:
            return yield_path
        if not _prepare():
            _phase = Phase.DONE
            return yield_path
        _phase = Phase.ARRIVING
    if _phase == Phase.DWELL:
        if _wait_for_walker(dt, viewer, walker, northbound):
            indicating = false
            return yield_path or watching
        _phase = Phase.LEAVING
    _drive(dt, _stop if _phase == Phase.ARRIVING else _path.get_baked_length())
    # Both bends beside the pickup are left turns. Cancel on the back straight.
    indicating = _phase == Phase.ARRIVING or (_phase == Phase.LEAVING and _at < _stop + 4.0)
    return yield_path
