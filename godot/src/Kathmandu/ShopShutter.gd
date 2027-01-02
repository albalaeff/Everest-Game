extends StaticBody3D
## A manual roll-down shutter. Keep collision and the bottom rail at the same height.
## Fictional hours keep the first round of visits possible at the city's 07:30 start.
const OPEN := {"tea":360,"produce":365,"butcher":390,"momo":400,"cafe":415}
const CLOSE := {"tea":1140,"produce":1080,"butcher":1080,"momo":1260,"cafe":1320,
    "mobile":1140,"barber":1140,"pharmacy":1200,"mithai":1200,"tailor":1080}
const DROP := 2.50
var _width: float
var _opens: int
var _closes: int
var _target := false
var _amount := 0.
var _panel := MeshInstance3D.new()
var _contact := CollisionShape3D.new()
var _box := BoxShape3D.new()
var _rail := MeshInstance3D.new()

func install(trade: String, layout: int, width: float) -> void:
    _width = width-.08
    _opens = int(OPEN.get(trade,420))+layout*5
    _closes = int(CLOSE.get(trade,1200))+layout*5
    collision_mask = 0
    collision_layer = 0
    _box.size = Vector3(_width,.025,.057)
    _contact.position = Vector3(0,DROP,.221)
    _contact.shape = _box
    add_child(_contact)
    _panel.mesh = BoxMesh.new()
    var paint := StandardMaterial3D.new()
    paint.albedo_color = Color("858987")
    paint.metallic = .32
    paint.roughness = .57
    var path := "res://textures/kt_shutter.jpg"
    if ResourceLoader.exists(path):
        paint.albedo_texture = load(path)
    _panel.material_override = paint
    add_child(_panel)
    _rail.mesh = BoxMesh.new()
    _rail.scale = Vector3(_width,.048,.095)
    var trim := StandardMaterial3D.new()
    trim.albedo_color = Color("51463c")
    _rail.material_override = trim
    add_child(_rail)
    visible = false

func schedule(minute: int) -> void:
    _target = minute < _opens or minute >= _closes

func closed() -> bool:
    return _amount >= 1.

func admitting() -> bool:
    return not _target and _amount == 0.

func advance(player: Vector3, dt: float, occupied := false) -> void:
    # Inside always wins, even following a teleport. A visitor approaching during
    # closing reverses the movement before reaching the panel. Once shut, stay shut.
    var inside := absf(player.x)<_width*.5 and player.z < .15 and player.z > -8.
    var near := absf(player.x)<_width*.5+.4 and player.z > -8. and player.z < 1.32
    var lower := _target and not occupied and not inside and (closed() or not near)
    var goal := 1. if lower else 0.
    if _amount == goal:
        return
    var distant := player.length_squared() > 40.*40.
    _amount = goal if distant else move_toward(_amount,goal,dt*(.31 if lower else .64))
    var h := DROP*smoothstep(0.,1.,_amount)
    visible = h > .025
    collision_layer = 1 if visible else 0
    if not visible:
        _box.size = Vector3(_width,.025,.057)
        _contact.position = Vector3(0,DROP,.221)
        return
    _box.size = Vector3(_width,h,.057)
    _contact.position = Vector3(0,DROP-h*.5,.221)
    _panel.scale = _box.size
    _panel.position = _contact.position
    _panel.material_override.uv1_scale = Vector3(_width/2.3,h/2.3,1.)
    _rail.position = Vector3(0,DROP-h+.024,.221)
