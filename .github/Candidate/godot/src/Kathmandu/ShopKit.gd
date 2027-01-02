extends RefCounted
## Dimensioned, reusable modules. Coordinates inside a bay are metres with +Z toward the shopper.
const FINISH := {"paint":0,"wood":1,"metal":2,"fabric":3,"paper":4,"brass":5,
    "rubber":6,"ceramic":7,"light":8,"tile":9,"plaster":10}
const SURFACE := preload("res://shaders/shop_fittings.gdshader")
const LIBRARY := "res://goods/ShopGoods.glb"
# Up close every good is its own mesh. Past this many metres one batch of printed blocks
# stands in for a whole bay, seen through the window from across the street.
const NEAR := 13.
# Metres across from which a good is never drawn as a block.
const BIG := .42
# Metres at which each of a heap's three levels of detail ends.
const HEAP_UNTIL := [2.4, 6.5, 105.]
static var _shapes: Array[Mesh] = []
static var _shader: ShaderMaterial
static var _goods := {}
static var _far: ShaderMaterial
var _items: Array = [[], [], []]
# Bay number -> name of the good -> its places there.
var _things := {}
var _heaps := {}
var _bay := 0
static var _greens: RefCounted
var _parent: Node3D
var _frame := Transform3D.IDENTITY
var _limit: float
var _near: float
var cast_shadows := true
var interior := false

func _init(parent: Node3D, limit: float, near := NEAR) -> void:
    _near = near
    _parent = parent
    _limit = limit
    if not _shapes.is_empty():
        return
    var oval_mesh := SphereMesh.new()
    oval_mesh.radial_segments = 24
    oval_mesh.rings = 11
    var drum := CylinderMesh.new()
    drum.radial_segments = 28
    drum.rings = 0
    drum.height = 1
    _shapes.assign([BoxMesh.new(), oval_mesh, drum])
    _shader = ShaderMaterial.new()
    _shader.shader = SURFACE
    _shader.set_shader_parameter("fabric_scan", load("res://climbers/cloth/cloth.jpg"))
    _shader.set_shader_parameter("lime_scan", load("res://textures/kt_plaster.jpg"))
    _shader.set_shader_parameter("stone_colour", load("res://textures/rock_albedo.jpg"))
    _shader.set_shader_parameter("stone_bump", load("res://textures/rock_normal.jpg"))
    _shader.set_shader_parameter("stone_rough", load("res://textures/rock_rough.jpg"))
    _shader.set_shader_parameter("signs", load("res://textures/kt_signs.svg"))

# The library of modelled goods, tools/goods. Its two materials are shared by every shop.
static func _open_library() -> void:
    var solid := ShaderMaterial.new()
    solid.shader = load("res://shaders/shop_goods.gdshader")
    solid.set_shader_parameter("fabric_scan", load("res://climbers/cloth/cloth.jpg"))
    solid.set_shader_parameter("prints", load("res://textures/shop_goods.jpg"))
    solid.set_shader_parameter("walls", load("res://textures/shop_walls.jpg"))
    var labels := load("res://textures/shop_parcels.jpg")
    solid.set_shader_parameter("parcels", labels)
    var glass := ShaderMaterial.new()
    glass.shader = load("res://shaders/shop_glass.gdshader")
    _far = ShaderMaterial.new()
    _far.shader = load("res://shaders/shop_far.gdshader")
    _far.set_shader_parameter("parcels", labels)
    _far.set_shader_parameter("prints", load("res://textures/shop_goods.jpg"))
    _far.set_shader_parameter("walls", load("res://textures/shop_walls.jpg"))
    for path in [LIBRARY, "res://goods/ValleyGoods.glb"]:
        _read_goods(path, solid, glass)

static func _read_goods(path: String, solid: ShaderMaterial, glass: ShaderMaterial) -> void:
    var scene: Node = load(path).instantiate()
    for node in scene.find_children("*", "MeshInstance3D", true, false):
        var mesh: ArrayMesh = node.mesh
        for i in mesh.get_surface_count():
            var clear: bool = mesh.surface_get_material(i).resource_name == "Glass"
            mesh.surface_set_material(i, glass if clear else solid)
        _goods[String(node.name)] = {"mesh": mesh, "bounds": mesh.get_aabb(), "far": node.get_meta("extras")}
    scene.free()

static func bounds(good: String) -> AABB:
    if _goods.is_empty():
        _open_library()
    return _goods[good].bounds

# One modelled good, standing on p or hanging from it. Print picks its label or pattern, dye its
# own colour, light how much of the room's light reaches its place on the shelf.
func thing(good: String, p: Vector3, turn := Vector3.ZERO, print_ := 0, dye := "ffffff", light := 1., size := 1., focus := false) -> void:
    if _goods.is_empty():
        _open_library()
    # A single near-eye edition at the working counter, inspection tray or front of a table.
    # Keep its own bounds in the placement checks and use native mesh LODs at distance.
    if focus:
        good += "_fine"
    var pose := _frame * Transform3D(Basis.from_euler(turn).scaled(Vector3.ONE*size), p)
    var c := Color(dye)
    var here: Dictionary = _things.get_or_add(_bay, {})
    var places: Array = here.get_or_add(good, [])
    var seed_ := fposmod(places.size()*.618 + p.x*3.7 + p.y*1.9, 1.)
    places.append([pose, Color(print_, light, c.r8 + 256.*c.g8 + 65536.*c.b8, seed_)])

# A heap of fruit or vegetables in a crate, or in a round tray. The pieces are Asan's: which, by its
# place in Produce.cs's list. Only the ones that show are laid: the top and the sides.
func heap(piece: int, p: Vector3, area: Vector2, high: float, in_round := false) -> void:
    if not _greens:
        _greens = load("res://src/Kathmandu/Produce.cs").new()
    var own: AABB = _greens.Piece(piece, 0, 0).get_aabb()
    var long := own.size.z > own.size.x * 1.35
    var step := Vector3(own.size.x*(.8 if long else .93), own.size.y*(.62 if long else .72), own.size.z*(.8 if long else .93))
    var layers := maxi(1, floori((high - own.size.y)/step.y) + 1)
    var here: Dictionary = _heaps.get_or_add(_bay, {})
    var n := 0
    for layer in layers:
        # Each layer sits in the hollows of the last and stops a little short of it.
        var room := area - Vector2.ONE * (layer * step.x * (.62 if in_round else .34))
        var cols := maxi(1, floori((room.x - own.size.x)/step.x) + 1)
        var rows := maxi(1, floori((room.y - own.size.z)/step.z) + 1)
        for c in cols:
            for r in rows:
                n += 1
                if layer < layers - 1 and c > 1 and c < cols - 2 and r > 1 and r < rows - 2:
                    continue
                var a := fposmod(sin(n*12.99 + piece*4.7)*43758.5, 1.)
                var b := fposmod(a*57.31, 1.)
                var at := Vector3((c - (cols-1)*.5)*step.x, own.size.y*.5 + layer*step.y, (r - (rows-1)*.5)*step.z)
                if in_round and Vector2(at.x, at.z).length() > minf(area.x, area.y)*.5 - own.size.x*.3 - layer*step.x*.4:
                    continue
                at += Vector3(a - .5, b*.3, fposmod(b*31.7, 1.) - .5) * step * .2
                var turn := Vector3((a-.5)*.3, (b-.5)*.35 + (PI if long and b > .8 else 0.), (a-.5)*.5) if long else Vector3((a-.5)*1.1, b*TAU, (b-.5)*1.1)
                var tint := Color.WHITE * (.88 + .14*b)
                tint.a = 1
                # Keep the fine fruit on the top and nearest row. Covered layers still
                # show between their neighbours but do not need the same tessellation.
                var surface := layer == layers-1 or r == rows-1
                var variant := n%2 if surface else 2
                here.get_or_add(Vector2i(piece, variant), []).append([_frame * Transform3D(Basis.from_euler(turn), p + at), tint])

# Goods placed from here on make a batch of their own, so that each part of a room is drawn as
# finely as its own distance asks for.
func part() -> void:
    _bay += 1

# Turn to another wall and go on in the same batches.
func turn_to(p := Vector3.ZERO, yaw := 0.0) -> void:
    _frame = Transform3D(Basis(Vector3.UP, yaw), p)

# Set what follows round p and smaller; restore ends it.
func shrink(p: Vector3, size: float) -> Transform3D:
    var kept := _frame
    _frame = _frame * Transform3D(Basis.from_scale(Vector3.ONE*size), p)
    return kept

func restore(frame: Transform3D) -> void:
    _frame = frame

# A sheet of glass, p the middle of its foot.
func pane(p: Vector3, size: Vector3) -> void:
    if _goods.is_empty():
        _open_library()
    var here: Dictionary = _things.get_or_add(_bay, {})
    here.get_or_add("pane", []).append([_frame * Transform3D(Basis.from_scale(size), p), Color(0, 1, 0, 0)])

func bay(p := Vector3.ZERO, yaw := 0.0) -> void:
    _bay += 1
    _frame = Transform3D(Basis(Vector3.UP, yaw), p)

func _piece(index: int, p: Vector3, size: Vector3, colour: String, finish: String, basis: Basis) -> void:
    var pose := _frame * Transform3D(basis * Basis.from_scale(size), p)
    assert(pose.is_finite() and pose.basis.determinant() > 0)
    _items[index].append([pose, Color(colour), Color(FINISH[finish], size.x, size.y, size.z)])

func box(p: Vector3, size: Vector3, colour: String, finish := "paint", rotation := Vector3.ZERO) -> void:
    _piece(0, p, size, colour, finish, Basis.from_euler(rotation))

# Use the same box batch as the stock, reserving finishes from 16 for printed faces.
func board(p: Vector3, size: Vector3, colour: String, slot: int) -> void:
    var pose := _frame * Transform3D(Basis.from_scale(size), p)
    _items[0].append([pose, Color(colour), Color(16 + slot, size.x, size.y, size.z)])

func oval(p: Vector3, size: Vector3, colour: String, finish := "paint", rotation := Vector3.ZERO) -> void:
    _piece(1, p, size, colour, finish, Basis.from_euler(rotation))

func tube(p: Vector3, size: Vector3, colour: String, finish := "paint", rotation := Vector3.ZERO) -> void:
    _piece(2, p, size, colour, finish, Basis.from_euler(rotation))

func rod(a: Vector3, b: Vector3, diameter: float, colour: String, finish := "paint") -> void:
    var direction := b - a
    var q := Quaternion(Vector3.UP, direction.normalized())
    _piece(2, (a+b)*.5, Vector3(diameter,direction.length(),diameter), colour, finish, Basis(q))

# Slots 0-4 belong to the monastery. Consecutive triples are three print runs
# for the same trade, or numbered bays on a single rack. See counter_print.py.
enum Print { COLLECTION = 5, WRAP = 6, PRODUCE = 9, FITTING = 12, RETURNS = 15,
    DRINKS = 18, CHIYA, GIFT, DHAKA, BARBER, REPAIR, PHARMACY, BAKERY, COFFEE,
    PICKUP, TAILOR, RICE, CHICKEN, CHOPS }
static var _prints: Dictionary[int, ShaderMaterial] = {}

func imprint(p: Vector3, size: Vector2, slot: int) -> void:
    var linen := slot >= Print.PRODUCE and slot < Print.FITTING or slot == Print.DHAKA
    var paper := slot in [Print.COLLECTION, Print.PICKUP, Print.BAKERY]
    if not _prints.has(slot):
        var material := ShaderMaterial.new()
        material.shader = preload("res://shaders/counter_print.gdshader")
        material.set_shader_parameter("sheet", preload("res://textures/counter_print.svg"))
        material.set_shader_parameter("tile", Vector2(slot % 4, floorf(slot / 4.)))
        material.set_shader_parameter("linen", linen)
        material.set_shader_parameter("paper", paper)
        material.set_shader_parameter("enamel", slot in [Print.DRINKS, Print.REPAIR,
            Print.PHARMACY, Print.CHICKEN, Print.CHOPS] or slot >= Print.WRAP and slot < Print.PRODUCE)
        _prints[slot] = material
    var print_mesh := QuadMesh.new()
    print_mesh.size = size
    print_mesh.material = _prints[slot]
    if linen or paper:
        print_mesh.subdivide_width = 47 if linen else 12
        print_mesh.subdivide_depth = 6
    var face := MeshInstance3D.new()
    face.mesh = print_mesh
    face.name = "Print%d" % slot
    var tilt := -.009 if slot == Print.COLLECTION else .014 if slot == Print.PICKUP else 0.
    face.transform = _frame * Transform3D(Basis(Vector3.BACK,tilt),p)
    face.visibility_range_end = minf(_limit,26.)
    face.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
    _parent.add_child(face)
    if paper:
        # The tape overlaps the cut edge and the rail. Keep its shade off the words.
        for s in [-1,1]:
            box(p+Vector3(s*(size.x*.5-.006),.011,.001),
                Vector3(.052,.023,.0016),"dcbf8b","paper",Vector3(0,0,s*.19))

# The long stock rails belong to the seller. Keep both scripts on one typeface
# per rail and fit the insert to its wording, leaving the rack visible at both ends.
func rail(p: Vector3, trade: String, layout: int, caption: String) -> void:
    var face := Lettering.PAINT
    var treatment := layout
    match trade:
        "pharmacy","mobile","oxygen":
            face = Lettering.TICKET
            treatment = (layout+1)%3
        "books","tailor","tea","lokta","pottery":
            face = Lettering.SERIF
        "cafe","khaja","momo","produce":
            face = Lettering.CHALK
            treatment = (layout+2)%3
        "craft","mithai","textile","utensils","leaf":
            face = Lettering.SIGNWRITER
        "trek":
            face = Lettering.BLOCK
    var words := caption.replace("   /   ","  /  ")
    if words.unicode_at(0) < 128 and face in [Lettering.CHALK, Lettering.SERIF] and "  /  " not in words:
        words = words.capitalize()
    var ink := "ffe5ae"
    var width := 1.95
    var at := p
    match treatment:
        0: # Cabinet lettering between two short brass rules.
            for s in [-1,1]:
                box(p+Vector3(s*1.24,0,-.003), Vector3(.36,.009,.009),"d2a965","brass")
        1: # A removable off-white insert in two spring clips.
            width = clampf(.087*words.length(),.63,1.61)
            ink = "3f2a21" if face == Lettering.SERIF else "1d3542"
            box(p+Vector3(0,0,-.002),Vector3(width+.154,.154,.011),"fff1cb","paper")
            for s in [-1,1]:
                box(p+Vector3(s*(width*.5+.042),.038,.006),
                    Vector3(.029,.082,.009),"616054","metal")
            at.z += .006
        2: # Blackened timber with a gilt edge, like a menu board.
            width = 1.66
            ink = "fff1d2"
            box(p+Vector3(0,0,.001),Vector3(1.84,.178,.018),"25322c","wood")
            for s in [-1,1]:
                box(p+Vector3(0,s*.081,.012),Vector3(1.815,.005,.006),"dca765","brass")
            at.z += .014
    label(at,words,.098,ink,face,width)

# Painted fascia, handwritten specials, paper tickets and illuminated readouts.
# Size is the nominal em in metres. Cap the width after shaping entire lines.
enum Lettering { PAINT, CHALK, TICKET, SCREEN, SERIF, SIGNWRITER, BLOCK }

func label(p: Vector3, caption: String, size: float, colour: String,
        style: Lettering, width: float) -> Label3D:
    var text := Label3D.new()
    text.transform = _frame * Transform3D(Basis.IDENTITY,p)
    text.text = caption
    text.font_size = 112
    var nepali := caption.unicode_at(0) >= 0x900 and caption.unicode_at(0) <= 0x97f
    text.language = "ne" if nepali else "en"
    match style:
        Lettering.BLOCK:
            text.font = preload("res://fonts/ArchivoBlack.ttf")
        Lettering.SIGNWRITER:
            text.font = preload("res://fonts/YatraOne.ttf")
        Lettering.CHALK:
            text.font = preload("res://fonts/Kalam.ttf")
        Lettering.SERIF:
            text.font = preload("res://fonts/Laila.ttf")
        Lettering.TICKET:
            text.font = preload("res://fonts/Mukta.ttf")
        Lettering.SCREEN:
            text.font = preload("res://fonts/Khand.ttf")
        _:
            text.font = preload("res://fonts/YatraOne.ttf") if nepali else preload("res://fonts/Khand.ttf")
    var ink := text.font.get_multiline_string_size(caption,HORIZONTAL_ALIGNMENT_LEFT,-1,text.font_size)
    text.pixel_size = minf(size * 1.24 / text.font_size, width / maxf(1., ink.x))
    text.shaded = style != Lettering.SCREEN
    text.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
    text.outline_size = 0
    text.modulate = Color(colour)
    text.double_sided = false
    text.visibility_range_end = minf(_limit, 26.)
    text.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
    _parent.add_child(text)
    return text

# Default half-metre sections. Where a bay has a recess, use the actual
# cabinet joints so an adjacent plinth cannot block the approach.
const SECTIONS := [-1.75,-1.25,-.75,-.25,.25,.75,1.25,1.75]

func front_depths(edges: Array = SECTIONS) -> PackedFloat32Array:
    var result := PackedFloat32Array()
    result.resize(edges.size()-1)
    result.fill(-.30)
    var local := _frame.affine_inverse()
    var unit := AABB(Vector3(-.5,-.5,-.5),Vector3.ONE)
    var boxes: Array[AABB] = []
    for batch in _items:
        for record in batch:
            boxes.append((local * record[0]) * unit)
    for good in _things.get(_bay, {}):
        for record in _things[_bay][good]:
            boxes.append((local * record[0]) * bounds(good))
    for box_ in boxes:
        if box_.position.y > 1.80:
            continue
        for i in result.size():
            if box_.end.x > edges[i] and box_.position.x < edges[i+1]:
                result[i] = maxf(result[i],box_.end.z)
    return result

# What has been placed and not flushed yet: the good's name, or nothing for a fitting, its bounds and its colour.
func placed() -> Array:
    var all := []
    var unit := AABB(Vector3(-.5,-.5,-.5),Vector3.ONE)
    for batch in _items:
        for record in batch:
            all.append(["", record[0] * unit, record[1]])
    for here in _things.values():
        for good in here:
            for record in here[good]:
                all.append([good.trim_suffix("_fine"), record[0] * bounds(good), record[1]])
    return all

# The bounds of all that has been placed and not flushed yet and reaches into a room.
func inside(room: AABB) -> Array[AABB]:
    var all: Array[AABB] = []
    var unit := AABB(Vector3(-.5,-.5,-.5),Vector3.ONE)
    for batch in _items:
        for record in batch:
            var own: AABB = record[0] * unit
            if own.intersects(room):
                all.append(own)
    for here in _things.values():
        for good in here:
            var size := bounds(good)
            for record in here[good]:
                var own: AABB = record[0] * size
                if own.intersects(room):
                    all.append(own)
    return all

# One shared mesh per round fitting batch. Only walk-in rooms opt in. Keep
# batches containing only small hardware on a lighter cut.
static var _round_meshes := {}

static func _round_fitting(index: int, pieces: Array) -> Mesh:
    var ball := index == 1
    var sides := 32
    for piece in pieces:
        var pose: Transform3D = piece[0]
        var size := pose.basis.get_scale()
        if maxf(size.x, size.z) >= .08 or (ball and size.y >= .08):
            sides = 64
            break
    var key := Vector2i(index, sides)
    if not _round_meshes.has(key):
        _round_meshes[key] = _turned_mesh(ball, sides)
    return _round_meshes[key]

# Turn a profile from bottom to top inside the original unit bounds. Each row
# holds radius, height and the radial and vertical components of its normal.
static func _turned_mesh(ball: bool, sides: int) -> ArrayMesh:
    var profile: Array[Vector4] = []
    if ball:
        var bands := 32 if sides == 64 else 12
        for j in range(1, bands):
            var a := PI * j / bands
            var r := sin(a)
            var y := -cos(a)
            profile.append(Vector4(.5*r, .5*y, r, y))
    else:
        # Ease the two shoulders, keeping both bearing faces perfectly flat.
        var inset := .49
        var diagonal := sqrt(.5)
        var mid := lerpf(inset, .5, diagonal)
        profile.append(Vector4(inset, -.5, 0, -1))
        if sides == 64:
            profile.append(Vector4(mid, -mid, diagonal, -diagonal))
        profile.append(Vector4(.5, -inset, 1, 0))
        profile.append(Vector4(.5, inset, 1, 0))
        if sides == 64:
            profile.append(Vector4(mid, mid, diagonal, diagonal))
        profile.append(Vector4(inset, .5, 0, 1))
    var points := PackedVector3Array([Vector3.DOWN*.5])
    var normals := PackedVector3Array([Vector3.DOWN])
    for i in sides:
        var angle := TAU * i / sides
        var radial := Vector3(cos(angle), 0, sin(angle))
        for row in profile:
            points.append(radial*row.x + Vector3.UP*row.y)
            normals.append(radial*row.z + Vector3.UP*row.w)
    points.append(Vector3.UP*.5)
    normals.append(Vector3.UP)

    var arrays := []
    arrays.resize(Mesh.ARRAY_MAX)
    arrays[Mesh.ARRAY_VERTEX] = points
    arrays[Mesh.ARRAY_NORMAL] = normals
    var rows := profile.size()
    arrays[Mesh.ARRAY_INDEX] = _turned_faces(ball, sides, rows, 1)
    var lods := {
        .006: _turned_faces(ball, sides, rows, 2),
        .022: _turned_faces(ball, sides, rows, 4)
    }
    var mesh := ArrayMesh.new()
    mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays, [], lods)
    return mesh

# Coarser levels share the poles, equator and rims. The last spoke wraps
# directly to the first so the highlight has no split down the side.
static func _turned_faces(ball: bool, sides: int, rows: int, stride: int) -> PackedInt32Array:
    var keep := range(rows)
    if ball:
        var step := mini(stride, 2) if sides == 32 else stride
        keep = range(step-1, rows, step)
    elif rows == 6 and stride > 1:
        keep = [0, 2, 3, 5]
    var top := 1 + sides*rows
    var faces := PackedInt32Array()
    for i in range(0, sides, stride):
        var a := 1 + i*rows
        var b := 1 + ((i+stride) % sides)*rows
        var prev: int = keep[0]
        faces.append(0)
        faces.append(b+prev)
        faces.append(a+prev)
        for j in range(1, keep.size()):
            var row: int = keep[j]
            faces.append(a+prev)
            faces.append(b+prev)
            faces.append(a+row)
            faces.append(a+row)
            faces.append(b+prev)
            faces.append(b+row)
            prev = row
        faces.append(a+prev)
        faces.append(b+prev)
        faces.append(top)
    return faces

func flush() -> void:
    for index in _items.size():
        var pieces: Array = _items[index]
        if pieces.is_empty():
            continue
        var multi := MultiMesh.new()
        multi.transform_format = MultiMesh.TRANSFORM_3D
        multi.use_colors = true
        multi.use_custom_data = true
        multi.mesh = _round_fitting(index, pieces) if interior and index != 0 else _shapes[index]
        multi.instance_count = pieces.size()
        for i in pieces.size():
            multi.set_instance_transform(i, pieces[i][0])
            multi.set_instance_color(i, pieces[i][1])
            multi.set_instance_custom_data(i, pieces[i][2])
        var batch := MultiMeshInstance3D.new()
        batch.multimesh = multi
        batch.material_override = _shader
        batch.visibility_range_end = _limit
        if _limit < 40 or not cast_shadows:
            batch.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
        _parent.add_child(batch)
        pieces.clear()
    for here in _things.values():
        _lay(here)
    _things.clear()
    for here in _heaps.values():
        for key in here:
            for level in HEAP_UNTIL.size():
                var detail := maxi(1,level) if key.y == 2 else level
                _heap(_greens.Piece(key.x, detail, key.y), here[key], 0. if level == 0 else HEAP_UNTIL[level - 1], HEAP_UNTIL[level])
    _heaps.clear()

func _heap(mesh: Mesh, places: Array, from: float, to: float) -> void:
    var multi := MultiMesh.new()
    multi.transform_format = MultiMesh.TRANSFORM_3D
    multi.use_colors = true
    multi.mesh = mesh
    multi.instance_count = places.size()
    for i in places.size():
        multi.set_instance_transform(i, places[i][0])
        multi.set_instance_color(i, places[i][1])
    var batch := MultiMeshInstance3D.new()
    batch.multimesh = multi
    batch.material_override = _greens.Skin()
    batch.visibility_range_begin = from
    batch.visibility_range_end = minf(to, _limit)
    batch.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
    _parent.add_child(batch)

func _lay(here: Dictionary) -> void:
    var blocks: Array = []
    var levels: Array[MultiMesh] = []
    var bounds_all := AABB()
    # What is as big as a coat or a chair would show as a block: it keeps its own shape for as far
    # as the bay is seen, and its mesh its own levels of detail.
    for good in here:
        var places: Array = here[good]
        var known: Dictionary = _goods[good]
        var span: Vector3 = known.bounds.size
        if good == "pane" or maxf(span.x, span.y) > BIG:
            _batch(known.mesh, null, places, 0., _limit)
            continue
        levels.append(_batch(known.mesh, null, places, 0., _near))
        var far: Dictionary = known.far
        var mean := Color(far.colour[0], far.colour[1], far.colour[2])
        var own: AABB = known.bounds
        var block := Transform3D(Basis.from_scale(own.size*.95), own.get_center())
        for place in places:
            var box: AABB = place[0] * own
            bounds_all = box if blocks.is_empty() else bounds_all.merge(box)
            var data: Color = place[1]
            var packed := int(data.b)
            var dye := Color8(packed & 255, (packed >> 8) & 255, (packed >> 16) & 255)
            var colour := mean * Color.WHITE.lerp(dye, far.dyed)
            blocks.append([place[0]*block, Color(data.r, data.g, far.family, 0), colour])
    if _limit > _near and not blocks.is_empty():
        levels.append(_batch(_shapes[0], _far, blocks, _near, _limit))
        # Godot measures visibility from each batch centre. A whole bay replaces
        # several groups of goods, so switch them all at the same distance.
        for level in levels:
            level.custom_aabb = bounds_all

func _batch(mesh: Mesh, material: Material, places: Array, from: float, to: float) -> MultiMesh:
    var multi := MultiMesh.new()
    multi.transform_format = MultiMesh.TRANSFORM_3D
    multi.use_custom_data = true
    multi.use_colors = material != null
    multi.mesh = mesh
    multi.instance_count = places.size()
    for i in places.size():
        multi.set_instance_transform(i, places[i][0])
        multi.set_instance_custom_data(i, places[i][1])
        if material:
            multi.set_instance_color(i, places[i][2])
    var batch := MultiMeshInstance3D.new()
    batch.multimesh = multi
    batch.material_override = material
    batch.visibility_range_begin = from
    batch.visibility_range_end = minf(to, _limit)
    batch.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
    batch.add_to_group("shop_goods")
    _parent.add_child(batch)
    return multi
