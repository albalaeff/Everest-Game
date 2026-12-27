extends RefCounted

# Street trees on the two existing airport verges, from the first block to the hall.
# Original geometry. TU roadside sampling, table 1, airport site, pp. 38–39.
# https://elibrary.tucl.edu.np/JQ99OgQIizUxyjI9nB0on9OyLkqsGIf4/api/core/bitstreams/19b01154-fe20-444a-9014-3476849f80bd/content
# Slots 0–4 are the taxi side. Each tree uses its own seed, with a different
# crown width, height, branching pattern and orientation at every position.
enum { CAMPHOR, JACARANDA, SILKY_OAK }
const FORMS := [SILKY_OAK, CAMPHOR, JACARANDA, SILKY_OAK, CAMPHOR,
        CAMPHOR, SILKY_OAK, CAMPHOR, JACARANDA, JACARANDA]
const HEIGHTS := [7.6, 5.3, 6.6, 8.3, 6.0, 5.6, 7.7, 5.9, 6.7, 5.1]
const SPREADS := [1.38, 1.71, 2.45, 1.47, 2.02, 1.83, 1.36, 1.95, 2.38, 1.83]
const GOLDEN_ANGLE := 2.39996323
const BARK := [Color("746550"), Color("766d64"), Color("695843")]
const LEAF := [Color("4c763a"), Color("789c48"), Color("4e7352")]
const TREE_SHADER := preload("res://shaders/approach_tree.gdshader")
var rng := RandomNumberGenerator.new()
var wood := SurfaceTool.new()
var inner: Array[Transform3D] = []
var tips: Array[Transform3D] = []
var form: int
var height: float
var width: float
var wall: float
var turn: float


func build(slot: int, street_range: int) -> Node3D:
    form = FORMS[slot]
    height = HEIGHTS[slot]
    width = SPREADS[slot]
    # At the first two rear walls the tree grows out into the available light.
    wall = -1.0 if slot == 0 else (1.0 if slot == 5 else 0.0)
    rng.seed = 41933 + 1031 * slot
    turn = rng.randf_range(0, TAU)
    wood.begin(Mesh.PRIMITIVE_TRIANGLES)
    var fork := Vector3.UP * rng.randf_range(2.34, 2.64) + _radial(turn) * 0.036
    _trunk(fork)
    var count := 13 if form == SILKY_OAK else 10
    var top := Vector3(0.19 * cos(turn), height - 0.52, wall * 1.1 + 0.18 * sin(turn))
    var stem := fork
    for level in count:
        var t := float(level) / count
        var f := float(level + 1) / count
        var next := fork.lerp(top, f) + _radial(turn + 5.0 * f) * (0.25 * sin(PI * f))
        _limb(stem, next, lerpf(0.124, 0.018, t), lerpf(0.124, 0.018, f), 9)
        _bough(stem, t, level)
        stem = next
    _spray(inner, top, Vector3.UP, 1.0)

    var tree := Node3D.new()
    tree.name = "ApproachTree%d" % slot
    var trunk := MeshInstance3D.new()
    trunk.name = "Bark"
    wood.set_material(_surface(false))
    trunk.mesh = wood.commit()
    trunk.extra_cull_margin = 0.09
    trunk.visibility_range_end = street_range
    tree.add_child(trunk)
    var spray := _foliage()
    tree.add_child(_batch("Crown", spray, inner, street_range))
    tree.add_child(_batch("Tips", spray, tips, mini(130, street_range)))
    return tree


func _radial(angle: float) -> Vector3:
    return Vector3(cos(angle), 0, sin(angle))


func _bough(base: Vector3, t: float, level: int) -> void:
    var angle := turn + level * GOLDEN_ANGLE + rng.randf_range(-0.25, 0.25)
    var side := _radial(angle)
    if wall != 0.0:
        side.z = wall * (0.54 + 0.52 * absf(side.z))
    var length := width * rng.randf_range(0.81, 1.08)
    var y := height - 0.54 - (1.0 - t) * (height - 3.62)
    if form == SILKY_OAK:
        length *= 1.0 - 0.76 * pow(t, 1.6)
    elif form == JACARANDA:
        length *= 1.12 - 0.84 * t * t
        y = height - 0.63 - 1.28 * (1.0 - t)
    else:
        length *= sqrt(1.0 - t * t)
    var end := side * length + Vector3.UP * (y + rng.randf_range(-0.23, 0.24))
    end.z += wall * t * 0.64
    var elbow := base.lerp(end, 0.48) + Vector3.UP * (0.45 if form == JACARANDA else -0.09)
    elbow += _radial(angle + PI / 2) * rng.randf_range(-0.21, 0.21)
    var knee := base.lerp(elbow, 0.43) + side.cross(Vector3.UP) * (0.085 * sin(turn + level))
    knee += Vector3.UP * (0.16 if form == JACARANDA else 0.09)
    _limb(base, knee, 0.075 - 0.040 * t, 0.053 - 0.024 * t, 8)
    _limb(knee, elbow, 0.053 - 0.024 * t, 0.036 - 0.012 * t, 7)
    _limb(elbow, end, 0.036 - 0.012 * t, 0.016, 6)
    var forks := 3 if form == SILKY_OAK else 4
    for j in forks:
        var a := angle + (1.0 if j % 2 else -1.0) * (1.35 - j * 0.28)
        var start := elbow.lerp(end, float(j) / (forks - 1))
        var dir := _radial(a)
        if wall != 0.0:
            dir.z = wall * (0.51 + absf(dir.z) * 0.44)
        var lift := 0.47 if form == SILKY_OAK else rng.randf_range(0.05, 0.49)
        var tip := start + dir * rng.randf_range(0.31, 0.52) + Vector3.UP * lift
        # The collar thickens at the fork. Outer shoots turn back up to the light.
        var joint := start.lerp(tip, 0.42) + side * 0.045
        joint.y -= 0.054 if form == CAMPHOR else 0.032
        _limb(start, joint, 0.026, 0.015, 5)
        _limb(joint, tip, 0.015, 0.007, 5)
        _spray(inner, tip, dir + Vector3.UP * 0.9, 1.13)
        _twigs(tip, a)


func _twigs(base: Vector3, angle: float) -> void:
    for j in 3:
        var axis := _radial(angle + j * 2.11 + rng.randf_range(-0.33, 0.33))
        var rise := rng.randf_range(-0.36, 0.91)
        if form == SILKY_OAK:
            rise += 0.36
        if wall != 0.0:
            axis.z = wall * (0.19 + absf(axis.z) * 0.65)
        axis.y = rise
        axis = axis.normalized()
        var tip := base + axis * rng.randf_range(0.19, 0.38)
        _limb(base, tip, 0.011, 0.004, 4)
        _spray(inner if j == 0 else tips, tip, axis, rng.randf_range(0.86, 1.20))


func _spray(batch: Array[Transform3D], at: Vector3, axis: Vector3, size: float) -> void:
    var y := axis.normalized()
    var x := y.cross(Vector3.RIGHT if absf(y.y) > 0.95 else Vector3.UP).normalized()
    x = x.rotated(y, rng.randf_range(0, TAU))
    batch.append(Transform3D(Basis(x, y, x.cross(y)).scaled(Vector3.ONE * size), at))


# Continuous bark flutes and a modest flare stay inside the original trunk footprint.
func _trunk(fork: Vector3) -> void:
    var levels := [0.0, 0.031, 0.069, 0.14, 0.29, 0.44, 0.58, 0.75, 0.91, 1.0]
    var radii := [0.169, 0.169, 0.155, 0.146, 0.139, 0.134, 0.13, 0.123, 0.122, 0.126]
    const STEPS := 24
    var prev: Array[Vector3] = []
    for i in levels.size():
        var ring: Array[Vector3] = []
        var t: float = levels[i]
        var centre := (Vector3.DOWN * 0.058).lerp(fork, t)
        centre += _radial(turn + 0.68) * (0.014 * sin(t * TAU))
        for j in STEPS:
            var a := TAU * j / STEPS
            var ridge := sin(9.0 * a + turn + 1.6 * t)
            var k := 0.95 + 0.05 * ridge - 0.04 * (1.0 - t) * (1.0 + cos(5.0 * a))
            ring.append(centre + _radial(a + 0.07 * t) * (radii[i] * k))
        if i > 0:
            _bark_strip(prev, ring, t)
        prev = ring
    wood.set_color(BARK[form])
    wood.set_normal(Vector3.UP)
    for j in STEPS:
        wood.add_vertex(fork)
        wood.add_vertex(prev[j])
        wood.add_vertex(prev[(j + 1) % STEPS])


func _bark_strip(lower: Array[Vector3], upper: Array[Vector3], t: float) -> void:
    var shade: Color = BARK[form]
    for j in lower.size():
        var k := (j + 1) % lower.size()
        var a := TAU * j / lower.size()
        var ridge := 0.11 * sin(9.0 * a + turn + 1.6 * t) + 0.075 * cos(5.0 * a - 3.2 * t)
        var v := 0.13 - ridge + 0.12 * exp(-6 * t) + 0.055 * sin(j * 3.8 + t * 32)
        wood.set_color(shade.darkened(v))
        wood.set_normal(_radial(a + 0.07 * t))
        wood.add_vertex(lower[j])
        wood.set_normal(_radial(TAU * k / lower.size() + 0.07 * t))
        wood.add_vertex(lower[k])
        wood.add_vertex(upper[k])
        wood.add_vertex(upper[k])
        wood.set_normal(_radial(a + 0.07 * t))
        wood.add_vertex(upper[j])
        wood.add_vertex(lower[j])


# Slightly overlapping tapered segments hide joints even on oblique forks.
func _limb(a: Vector3, b: Vector3, r: float, s: float, sides: int) -> void:
    var axis := (b - a).normalized()
    a -= axis * (r * 0.33)
    b += axis * (s * 0.45)
    var first := axis.cross(Vector3.RIGHT if absf(axis.y) > 0.93 else Vector3.UP).normalized()
    var last := first
    var tint: Color = BARK[form]
    for i in sides:
        var n := first.rotated(axis, TAU * (i + 1) / sides)
        var c := tint * (0.97 + 0.13 * sin(18.9 * a.y + 2.7 * i))
        c.a = 1.0
        wood.set_color(c)
        wood.set_normal(last)
        wood.add_vertex(a + last * r)
        wood.add_vertex(b + last * s)
        wood.set_normal(n)
        wood.add_vertex(b + n * s)
        wood.add_vertex(b + n * s)
        wood.add_vertex(a + n * r)
        wood.set_normal(last)
        wood.add_vertex(a + last * r)
        last = n


# Each tree shares one small mesh of radial shoots between both leaf batches.
func _foliage() -> ArrayMesh:
    var leaf := SurfaceTool.new()
    leaf.begin(Mesh.PRIMITIVE_TRIANGLES)
    var broad := form == CAMPHOR
    var pairs := 4 if broad else 6
    var shafts := 7 if broad else 6
    # Negative U marks a woody rachis, left uncut even in a divided leaf.
    leaf.set_uv(Vector2(-1, 0))
    leaf.set_color(Color("6e6737"))
    leaf.set_normal(Vector3.FORWARD)
    leaf.add_vertex(Vector3.LEFT * 0.011)
    leaf.add_vertex(Vector3.UP * (0.03 * shafts))
    leaf.add_vertex(Vector3.RIGHT * 0.011)
    for j in shafts:
        var side := _radial(j * GOLDEN_ANGLE)
        var axis := (side + Vector3.UP * rng.randf_range(-0.42, 1.36)).normalized()
        var across := side.cross(Vector3.UP)
        var stem := axis * rng.randf_range(0.35, 0.52)
        var start := Vector3.UP * 0.03 * j
        var normal := (axis + Vector3.UP * 0.88).normalized()
        leaf.set_uv(Vector2(-1, 0))
        leaf.set_color(Color("6e6737"))
        leaf.set_normal(normal)
        leaf.add_vertex(start - across * 0.007)
        leaf.add_vertex(start + stem)
        leaf.add_vertex(start + across * 0.007)
        for k in pairs:
            var t := (k + 0.5) / pairs
            for signum: float in [-1.0, 1.0]:
                var point := start + stem * (t + signum * 0.045 if broad else t)
                var aim := across * signum + axis * (t + 0.30)
                aim.y += rng.randf_range(-0.4, 0.4)
                var color: Color = LEAF[form]
                var shade := color.lerp(Color("a9bb57"), 0.34 * t + rng.randf_range(-0.12, 0.22))
                if broad and t > 0.8 and j % 3 == 0:
                    shade = shade.lerp(Color("ac7144"), 0.58)
                _blade(leaf, point, aim.normalized(), axis, normal, shade)
    leaf.set_material(_surface(true))
    return leaf.commit()


# Camphor has a folded, pointed blade. In a compound leaf the same coordinates
# run the length of a whole pinna. The shader cuts the small divisions at eye range.
func _blade(leaf: SurfaceTool, base: Vector3, aim: Vector3, stem: Vector3, n: Vector3, shade: Color) -> void:
    var broad := form == CAMPHOR
    var edge := stem.cross(aim).cross(aim).normalized()
    var length := 0.145 if broad else (0.201 if form == JACARANDA else 0.172)
    var rim := edge * (0.041 if broad else (0.031 if form == JACARANDA else 0.035))
    var mid := base + aim * length * 0.43
    var tip := base + aim * length - Vector3.UP * rng.randf_range(0.01, 0.052)
    var normal := (n + aim * 0.26).normalized()
    for signum: float in [-1.0, 1.0]:
        var flank := mid + rim * signum - normal * 0.009
        var u := 0.5 + signum * 0.5
        leaf.set_normal((normal + edge * signum * 0.29).normalized())
        _point(leaf, base, 0.5, 0, shade.darkened(0.19))
        if broad:
            _point(leaf, flank - rim * signum * 0.21 - aim * 0.037, u * 0.79 + 0.105, 0.18, shade)
            _point(leaf, flank + aim * 0.016, u, 0.54, shade)
            _point(leaf, base, 0.5, 0, shade.darkened(0.19))
            _point(leaf, flank + aim * 0.016, u, 0.54, shade)
        else:
            _point(leaf, flank, u, 0.43, shade)
        _point(leaf, tip, 0.5, 1, shade.lightened(0.055))


func _point(leaf: SurfaceTool, p: Vector3, u: float, v: float, colour: Color) -> void:
    leaf.set_uv(Vector2(u, v))
    leaf.set_color(colour)
    leaf.add_vertex(p)


func _batch(label: String, mesh: ArrayMesh, poses: Array[Transform3D], distance: int) -> MultiMeshInstance3D:
    var group := MultiMesh.new()
    group.transform_format = MultiMesh.TRANSFORM_3D
    group.use_colors = true
    group.use_custom_data = true
    group.mesh = mesh
    group.instance_count = poses.size()
    var bounds := poses[0] * mesh.get_aabb()
    for i in poses.size():
        bounds = bounds.merge(poses[i] * mesh.get_aabb())
        group.set_instance_transform(i, poses[i])
        group.set_instance_custom_data(i, Color(poses[i].origin.y, 0, 0, 0))
        var t := clampf(poses[i].origin.y / height, 0.0, 1.0)
        var shade := lerpf(0.73, 1.0, t) * rng.randf_range(0.91, 1.0)
        group.set_instance_color(i, Color(shade, shade, shade, 1.0))
    group.custom_aabb = bounds.grow(0.09)
    var node := MultiMeshInstance3D.new()
    node.name = label
    node.multimesh = group
    node.visibility_range_end = distance
    return node


func _surface(spray: bool) -> ShaderMaterial:
    var mat := ShaderMaterial.new()
    mat.shader = TREE_SHADER
    mat.set_shader_parameter("species", form)
    mat.set_shader_parameter("tree_height", height)
    mat.set_shader_parameter("spray", spray)
    return mat
