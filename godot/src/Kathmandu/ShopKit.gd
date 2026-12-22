extends RefCounted
## Dimensioned, reusable modules. Coordinates inside a bay are metres with +Z toward the shopper.
const FINISH := {"paint":0,"wood":1,"metal":2,"fabric":3,"paper":4,"brass":5,
    "rubber":6,"ceramic":7,"light":8,"tile":9,"plaster":10}
const SURFACE := preload("res://shaders/shop_fittings.gdshader")
static var _shapes: Array[Mesh] = []
static var _shader: ShaderMaterial
var _items: Array = [[], [], []]
var _parent: Node3D
var _frame := Transform3D.IDENTITY
var _limit: float

func _init(parent: Node3D, limit: float) -> void:
    _parent = parent
    _limit = limit
    if not _shapes.is_empty():
        return
    var oval_mesh := SphereMesh.new()
    oval_mesh.radial_segments = 10
    oval_mesh.rings = 4
    var drum := CylinderMesh.new()
    drum.radial_segments = 12
    drum.rings = 0
    drum.height = 1
    _shapes.assign([BoxMesh.new(), oval_mesh, drum])
    _shader = ShaderMaterial.new()
    _shader.shader = SURFACE

func bay(p := Vector3.ZERO, yaw := 0.0) -> void:
    _frame = Transform3D(Basis(Vector3.UP, yaw), p)

func _piece(index: int, p: Vector3, size: Vector3, colour: String, finish: String, basis: Basis) -> void:
    var pose := _frame * Transform3D(basis * Basis.from_scale(size), p)
    assert(pose.is_finite() and pose.basis.determinant() > 0)
    _items[index].append([pose, Color(colour), Color(FINISH[finish], size.x, size.y, size.z)])

func box(p: Vector3, size: Vector3, colour: String, finish := "paint", rotation := Vector3.ZERO) -> void:
    _piece(0, p, size, colour, finish, Basis.from_euler(rotation))

func oval(p: Vector3, size: Vector3, colour: String, finish := "paint", rotation := Vector3.ZERO) -> void:
    _piece(1, p, size, colour, finish, Basis.from_euler(rotation))

func tube(p: Vector3, size: Vector3, colour: String, finish := "paint", rotation := Vector3.ZERO) -> void:
    _piece(2, p, size, colour, finish, Basis.from_euler(rotation))

func rod(a: Vector3, b: Vector3, diameter: float, colour: String, finish := "paint") -> void:
    var direction := b - a
    var q := Quaternion(Vector3.UP, direction.normalized())
    _piece(2, (a+b)*.5, Vector3(diameter,direction.length(),diameter), colour, finish, Basis(q))

func label(p: Vector3, caption: String, size: float, colour: String, yaw := 0.0) -> Label3D:
    var text := Label3D.new()
    text.transform = _frame * Transform3D(Basis(Vector3.UP,yaw),p)
    text.text = caption
    text.font_size = 56
    var path := "res://fonts/NotoSansDevanagari.ttf" if caption.unicode_at(0) >= 0x900 else "res://fonts/Inter.ttf"
    if ResourceLoader.exists(path):
        text.font = load(path)
    text.pixel_size = size/52.
    text.outline_size = 0
    text.modulate = Color(colour)
    text.double_sided = false
    text.visibility_range_end = minf(_limit, 26.)
    text.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
    _parent.add_child(text)
    return text

func flush() -> void:
    for index in _items.size():
        var pieces: Array = _items[index]
        if pieces.is_empty():
            continue
        var multi := MultiMesh.new()
        multi.transform_format = MultiMesh.TRANSFORM_3D
        multi.use_colors = true
        multi.use_custom_data = true
        multi.mesh = _shapes[index]
        multi.instance_count = pieces.size()
        for i in pieces.size():
            multi.set_instance_transform(i, pieces[i][0])
            multi.set_instance_color(i, pieces[i][1])
            multi.set_instance_custom_data(i, pieces[i][2])
        var batch := MultiMeshInstance3D.new()
        batch.multimesh = multi
        batch.material_override = _shader
        batch.visibility_range_end = _limit
        if _limit < 40:
            batch.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
        _parent.add_child(batch)
        pieces.clear()
