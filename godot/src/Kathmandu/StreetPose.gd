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
