extends RefCounted
## Reports the first qualifying point group on this vehicle for each new collider.
signal marked(layer: int, body_point: Vector3, closing_mps: float, heavy: bool)

const SCUFF := preload("res://shaders/contact_scuffs.gdshader")
# Cosmetic bands from the isolated stock parking, glancing and square approaches.
const LIGHT_MPS := 2.5
const HEAVY_MPS := 5.5
const WORLD := 1
const TRAFFIC := 8
const CAPACITY := 4
const RELEASE_GAP := 0.02

var _previous := Transform3D.IDENTITY
var _active: Dictionary[int, bool] = {}
var _faces: Dictionary = {}
var _settle := 2
var _surfaces: Array[TriangleMesh] = [null,null]
var _overlays: Array[ShaderMaterial] = [null,null]
var _owners := PackedInt32Array([-1,-1,-1,-1])
var _marks := PackedVector4Array([Vector4.ZERO,Vector4.ZERO,Vector4.ZERO,Vector4.ZERO])
var _next := 0

func observe(body: RigidBody3D, state: PhysicsDirectBodyState3D, skin: MeshInstance3D, bumper: MeshInstance3D,
		driving: bool, relocated: bool) -> void:
	# Contact positions are global at pair setup, before this integration's displacement.
	var pose := _previous
	_previous = state.transform
	if relocated:
		_active.clear()
		_faces.clear()
		_settle = 2
	var armed := driving and _settle == 0
	_settle = maxi(0, _settle - 1)
	if state.get_contact_count() == 0 and _active.is_empty():
		return

	var touching: Dictionary[int, bool] = {}
	var first: Dictionary[int, int] = {}
	var sources: Dictionary = {}
	var faces: Dictionary = {}
	var order: Array[int] = []
	for i in state.get_contact_count():
		var other := state.get_contact_collider_object(i) as StaticBody3D
		if not other or other.collision_layer not in [WORLD, TRAFFIC]:
			continue
		var id := other.get_instance_id()
		if not touching.has(id):
			touching[id] = true
			first[id] = i
			sources[id] = other
			faces[id] = []
			order.append(id)
		# The point on the wall stays on its plane even when the chassis penetrates it.
		var face := _world_face(other, state.get_contact_collider_shape(i), state.get_contact_local_normal(i), state.get_contact_collider_position(i))
		if not face.is_empty(): faces[id].append(face)
	if not _active.is_empty(): _retain_nearby(body, state, touching)
	# Two flush wall tiles can first touch the bumper in the same physics step.
	# Count that continuous face once, without suppressing a separated obstacle.
	var handled: Dictionary[int, bool] = {}
	for id in order:
		if not armed or _active.has(id) or handled.has(id): continue
		var group: Array[int] = [id]
		handled[id] = true
		var joined := false
		var cursor := 0
		while cursor < group.size():
			var current := group[cursor]
			cursor += 1
			if faces[current].is_empty(): continue
			for previous in _active:
				if touching.has(previous) and _shares_seam(_faces.get(previous, []), faces[current]):
					joined = true
					break
			for peer in order:
				if handled.has(peer) or _active.has(peer): continue
				if _shares_seam(faces[current], faces[peer]):
					handled[peer] = true
					group.append(peer)
		if not joined:
			_first_touch(body, state, pose, skin, bumper, sources[id], first[id], group)
	for id in touching:
		if not first.has(id) and _faces.has(id): faces[id] = _faces[id]
	_active = touching
	_faces = faces

static func _shares_seam(earlier: Array, current: Array) -> bool:
	for a: Dictionary in earlier:
		for b: Dictionary in current:
			if _joins_face(a, b): return true
	return false

static func _world_face(other: StaticBody3D, index: int, n: Vector3, point: Vector3) -> Dictionary:
	if other.collision_layer != WORLD or other is AnimatableBody3D or index < 0 or not n.is_normalized() or not point.is_finite():
		return {}
	var owner := other.shape_find_owner(index)
	if not other.get_shape_owners().has(owner): return {}
	for j in other.shape_owner_get_shape_count(owner):
		if other.shape_owner_get_shape_index(owner,j) == index:
			var box := other.shape_owner_get_shape(owner,j) as BoxShape3D
			if box == null: return {}
			return _box_face(other.global_transform * other.shape_owner_get_transform(owner), box.size, n, point)
	return {}

static func _box_face(pose: Transform3D, size: Vector3, n: Vector3, point: Vector3) -> Dictionary:
	var a: Array[Vector3] = [pose.basis.x,pose.basis.y,pose.basis.z]
	for v: Vector3 in a:
		if not v.is_normalized(): return {}
	if absf(a[0].dot(a[1])) > .0001 or absf(a[0].dot(a[2])) > .0001 or absf(a[1].dot(a[2])) > .0001: return {}
	for i in 3:
		var ax: Vector3 = a[i]
		if absf(ax.dot(n)) < .9999: continue
		var j := (i+1)%3
		var k := (i+2)%3
		var face := ax * signf(ax.dot(n))
		var centre := pose.origin + face * size[i] * .5
		if absf((point-centre).dot(face)) > .04: return {}
		if absf((point-centre).dot(a[j])) > size[j]*.5+.04 or absf((point-centre).dot(a[k])) > size[k]*.5+.04: return {}
		return {"n":face,"c":centre,"u":a[j],"v":a[k],"h":Vector2(size[j],size[k])*.5,"p":point}
	return {}

static func _joins_face(a: Dictionary,b: Dictionary) -> bool:
	if a.is_empty() or b.is_empty(): return false
	var n: Vector3 = a.n
	var u: Vector3 = a.u
	var v: Vector3 = a.v
	var off: Vector3 = b.c-a.c
	if n.dot(b.n) < .9999 or absf(off.dot(n)) > .001: return false
	var bh: Vector2 = b.h
	if absf(u.dot(b.u)) > .9999 and absf(v.dot(b.v)) > .9999: pass
	elif absf(u.dot(b.v)) > .9999 and absf(v.dot(b.u)) > .9999: bh = Vector2(bh.y,bh.x)
	else: return false
	var lo := Vector2(off.dot(u),off.dot(v))-bh
	var hi := lo+2.0*bh
	var ah: Vector2 = a.h
	var seam_lo := Vector2(maxf(-ah.x,lo.x),maxf(-ah.y,lo.y))
	var seam_hi := Vector2(minf(ah.x,hi.x),minf(ah.y,hi.y))
	var overlap := seam_hi-seam_lo
	# Same-face finite abutment, not a global impact cooldown.
	if not ((absf(overlap.x)<=.001 and overlap.y>.05) or (absf(overlap.y)<=.001 and overlap.x>.05)): return false
	var d: Vector3 = b.p-a.c
	var p := Vector2(d.dot(u),d.dot(v))
	return p.x >= seam_lo.x-.04 and p.x <= seam_hi.x+.04 and p.y >= seam_lo.y-.04 and p.y <= seam_hi.y+.04

func _first_touch(body: RigidBody3D, state: PhysicsDirectBodyState3D, pose: Transform3D, skin: MeshInstance3D, bumper: MeshInstance3D,
		other: StaticBody3D, first: int, group: Array[int]) -> void:
	var peak := 0.0
	var face := Vector3.ZERO
	var candidates: Array[int] = []
	for i in range(first, state.get_contact_count()):
		if not group.has(state.get_contact_collider_id(i)):
			continue
		# Godot Physics 4.8 reports a world normal toward us and world point velocities.
		# New points can have zero impulse. Later points can carry warm-start impulses.
		var normal := state.get_contact_local_normal(i)
		var incoming := state.get_contact_collider_velocity_at_position(i)
		var closing := (incoming - state.get_contact_local_velocity_at_position(i)).dot(normal)
		if closing < LIGHT_MPS or not is_finite(closing) or not normal.is_normalized():
			continue
		candidates.append(i)
		if closing > peak:
			face = normal
			peak = closing
	if candidates.is_empty():
		return
	var local := _centre(state, candidates, face, pose.affine_inverse(), group.size() > 1)
	local = _bumper_point(local, pose, face, state, candidates)
	var heavy := peak >= HEAVY_MPS
	if _paint(body, skin, bumper, local, heavy):
		marked.emit(other.collision_layer, local, peak, heavy)

func _centre(state: PhysicsDirectBodyState3D, candidates: Array[int], face: Vector3,
		to_body: Transform3D, joined: bool) -> Vector3:
	# StreetMesh batches several walls per body. Don't average perpendicular faces.
	# On a broad side hit, prefer the lower box (shape 0) to the cabin glazing.
	var shape := -1
	var point := Vector3.ZERO
	var count := 0
	var low := Vector3.ZERO
	var high := Vector3.ZERO
	for i in candidates:
		if state.get_contact_local_normal(i).dot(face) < 0.95:
			continue
		var index := state.get_contact_local_shape(i)
		if shape == -1 or index < shape:
			shape = index
			point = Vector3.ZERO
			count = 0
		if index == shape:
			var p := state.get_contact_local_position(i)
			if joined:
				# Internal tile edges add duplicate samples. Centre the continuous
				# patch on its outer bounds in the car's own axes.
				var local := to_body * p
				low = local if count == 0 else low.min(local)
				high = local if count == 0 else high.max(local)
			point += p
			count += 1
	return (low + high) * .5 if joined else to_body * (point / count)

# A square hit can centre the scrape behind the plate or grille. Aim at
# the exposed V4 bumper lip only if the same contact patch spans it.
static func _bumper_point(point: Vector3, pose: Transform3D, face: Vector3,
		state: PhysicsDirectBodyState3D, candidates: Array[int]) -> Vector3:
	const LIP_Y := -.165
	const HALF_WIDTH := .35
	if absf(face.dot(pose.basis.z)) < .98 or absf(point.x) > HALF_WIDTH or absf(point.y) > .10:
		return point
	var to_body := pose.affine_inverse()
	# Shape indices are local to each collider. A joined wall can have
	# different indices on its tiles, but separate shapes on one body
	# still cannot justify spanning an unverified gap.
	var shapes: Dictionary[int, int] = {}
	var left := false
	var right := false
	for i in candidates:
		if state.get_contact_local_shape(i) != 0 or state.get_contact_local_normal(i).dot(face) < .95:
			continue
		var other := state.get_contact_collider_shape(i)
		var id := state.get_contact_collider_id(i)
		if shapes.has(id) and shapes[id] != other: return point
		shapes[id] = other
		var p := to_body * state.get_contact_local_position(i)
		if p.y <= LIP_Y and absf(p.z - point.z) < .01:
			left = left or p.x <= point.x - HALF_WIDTH
			right = right or p.x >= point.x + HALF_WIDTH
	if left and right:
		point.y = LIP_Y
	return point

func _retain_nearby(body: RigidBody3D, state: PhysicsDirectBodyState3D, touching: Dictionary) -> void:
	# A missing manifold alone does not prove separation. Only on a dropout, check
	# the existing chassis shapes for neighbours within 2 cm. Never change their size.
	if touching.has_all(_active.keys()):
		return
	var query := PhysicsShapeQueryParameters3D.new()
	query.collision_mask = WORLD | TRAFFIC
	query.margin = RELEASE_GAP
	for child in body.get_children():
		if child is not CollisionShape3D or child.disabled:
			continue
		query.shape = child.shape
		query.transform = state.transform * child.transform
		for hit in state.get_space_state().intersect_shape(query, 32):
			if _active.has(hit.collider_id):
				touching[hit.collider_id] = true

func _paint(body: RigidBody3D, skin: MeshInstance3D, bumper: MeshInstance3D, point: Vector3, heavy: bool) -> bool:
	if not is_instance_valid(skin) or not is_instance_valid(bumper) or not point.is_finite(): return false
	var nodes: Array[MeshInstance3D] = [skin,bumper]
	var start := point * 1.5
	var best := INF
	var target := -1
	var local := Vector3.ZERO
	for i in 2:
		var node := nodes[i]
		if node.mesh == null: continue
		if _surfaces[i] == null: _surfaces[i] = node.mesh.generate_triangle_mesh()
		if _surfaces[i] == null: continue
		var mesh_to_body := body.global_transform.affine_inverse() * node.global_transform
		var to_mesh := mesh_to_body.affine_inverse()
		var hit := _surfaces[i].intersect_segment(to_mesh * start, to_mesh.origin)
		if hit.is_empty(): continue
		var sample: Vector3 = hit.position
		if not sample.is_finite(): continue
		var d := start.distance_squared_to(mesh_to_body * sample)
		if d < best:
			best = d
			target = i
			local = sample
	if target < 0: return false
	var node := nodes[target]
	if node.material_overlay != _overlays[target]: return false
	if _overlays[target] == null:
		var material := ShaderMaterial.new()
		material.shader = SCUFF
		_overlays[target] = material
		node.material_overlay = material
	_owners[_next] = target
	_marks[_next] = Vector4(local.x,local.y,local.z,2.0 if heavy else 1.0)
	_next = (_next+1)%CAPACITY
	for i in 2:
		if _overlays[i] == null or nodes[i].material_overlay != _overlays[i]: continue
		var slots := PackedVector4Array()
		slots.resize(CAPACITY)
		for k in CAPACITY:
			if _owners[k] == i: slots[k] = _marks[k]
		_overlays[i].set_shader_parameter("marks",slots)
	return true
