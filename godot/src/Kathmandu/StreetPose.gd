extends RefCounted
## Additive Rocketbox takes. See docs/kathmandu-animation-sources.md for the source and conversion.
## Absolute city time keeps each person's timing independent of rig pooling and visibility.

const BREATHS: AnimationLibrary = preload("res://src/Kathmandu/StreetBreaths.tres")
# Close, hold, reopen and depth. Measured timing reference https://pubmed.ncbi.nlm.nih.gov/19157026/
const LIDS := [
    Vector4(0.093, 0.020, 0.211, 1.0),
    Vector4(0.074, 0.012, 0.157, 0.72),
    Vector4(0.110, 0.035, 0.239, 1.0),
    Vector4(0.078, 0.016, 0.184, 0.93),
]

var _rig: Skeleton3D
var _bones := PackedInt32Array()
var _standing: Array[Quaternion] = []
var _takes: Array[Animation] = []
var _length := 0.0
var _offset: float
var _rate: float
var _interval: float
var _phase: float
var _pattern: int

func _init(rig: Skeleton3D, address: Vector3) -> void:
    _rig = rig
    var rng := RandomNumberGenerator.new()
    rng.seed = hash(address)
    _rate = rng.randf_range(0.92, 1.07)
    _offset = rng.randf()
    _interval = rng.randf_range(3.0, 5.2)
    _phase = rng.randf_range(0.0, _interval)
    _pattern = rng.randi_range(0, LIDS.size() - 1)

func blink(time: float) -> float:
    # One event per slot. The onset moves within that slot and never straddles the boundary.
    var clock := time + _phase
    var slot := floori(clock / _interval)
    var onset := 0.74 + 0.52 * sin(slot * 2.4 + _phase)
    var t := fmod(clock, _interval) - onset
    if t < 0.0 or t > 0.4:
        return 0.0
    var cue: Vector4 = LIDS[(slot + _pattern) % LIDS.size()]
    return cue.w * smoothstep(0.0, cue.x, t) * (1.0 - smoothstep(cue.x + cue.y, cue.x + cue.y + cue.z, t))

func _bind_stand() -> void:
    # Bind only after the actor's own final standing sample. No changes to the walk library.
    for key in BREATHS.get_animation_list():
        var take := BREATHS.get_animation(key)
        _takes.append(take)
        _length += take.length
    var reference := _takes[0]
    for k in reference.get_track_count():
        var bone := _rig.find_bone(reference.track_get_path(k).get_subname(0))
        _bones.append(bone)
        _standing.append(_rig.get_bone_pose_rotation(bone) if bone >= 0 else Quaternion.IDENTITY)

func breathe(time: float) -> int:
    if _takes.is_empty():
        _bind_stand()
    var t := fmod(time * _rate + _length * _offset, _length)
    for i in _takes.size():
        var take := _takes[i]
        if t < take.length:
            for k in _bones.size():
                if _bones[k] >= 0:
                    var delta := take.rotation_track_interpolate(k, t)
                    _rig.set_bone_pose_rotation(_bones[k], (_standing[k] * delta).normalized())
            return i
        t -= take.length
    return -1

func release() -> void:
    for k in _bones.size():
        if _bones[k] >= 0:
            _rig.set_bone_pose_rotation(_bones[k], _standing[k])
    _bones.clear()
    _standing.clear()
    _takes.clear()
    _length = 0.0

# Added after breathe, which restores these bones to the sampled standing take every tick.
# Apply in the counter's axes so the three differently rotated shops share one gesture.
var _gaze := Vector2.ZERO
var _ack := 0.0
var _was_serving := false
var _last_time := -1.0

func attend(time: float, customer: Vector3, attention: float) -> void:
    var dt := clampf(time-_last_time, 0., .05)
    _last_time = time
    var cycle := fmod(time * _rate + 16.*_offset, 16.)
    var take := floori(cycle/5.34)
    var glance := smoothstep(.5,1.4,fmod(cycle,5.34)) * (1.-smoothstep(3.12,4.29,fmod(cycle,5.34)))
    # Register, ledger, shelf. Let the eyes rest between checks.
    var task: Vector2 = [Vector2(.23,-.19),Vector2(-.09,-.24),Vector2(-.34,-.065)][take]
    var serving := attention > .84
    if serving and not _was_serving:
        _ack = .73
    _was_serving = serving
    _ack = maxf(0.,_ack-dt)
    var nod := sin(PI*_ack/.73)
    var strength := smoothstep(0.,1.,attention)
    var yaw := clampf(atan2(-customer.x, maxf(.5,-customer.z)),-.51,.51)
    var aim := (task*glance).lerp(Vector2(yaw,-.084*nod*nod),strength)
    _gaze = _gaze.lerp(aim, 1.-exp(-dt*7.))
    var actor := _rig.get_parent()
    while actor != null and not (actor is CharacterBody3D):
        actor = actor.get_parent()
    if actor is not CharacterBody3D:
        return
    var axes: Basis = actor.global_basis.orthonormalized()
    var turn := axes * Basis.from_euler(Vector3(_gaze.y,_gaze.x,0)) * axes.inverse()
    for part in ["Spine2","Neck","Head"]:
        var joint := _rig.find_bone("Bip01 " + part)
        if joint < 0:
            continue
        var parent := _rig.get_bone_parent(joint)
        var ref := (_rig.global_basis * _rig.get_bone_global_pose(parent).basis).orthonormalized()
        var rotation := (ref.inverse() * turn * ref).get_rotation_quaternion()
        var weight := .5 if part == "Head" else .25
        _rig.set_bone_pose_rotation(joint, (Quaternion.IDENTITY.slerp(rotation,weight) *
            _rig.get_bone_pose_rotation(joint)).normalized())
