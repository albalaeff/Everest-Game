extends SceneTree
# Isolated contact selection. Use actual physics manifolds and the game's scuff
# observer. Simple panel and bumper test surfaces make the selected owner explicit.
const Scuffs := preload("res://src/Kathmandu/ContactScuffs.gd")

class Probe extends RigidBody3D:
	var marks := Scuffs.new()
	var skin := MeshInstance3D.new()
	var bumper := MeshInstance3D.new()
	var expected := 0
	var events := 0
	var point := Vector3.ZERO

	func _integrate_forces(state: PhysicsDirectBodyState3D) -> void:
		marks.observe(self, state, skin, bumper, true, false)

	func marked(_layer: int, hit: Vector3, _speed: float, _heavy: bool) -> void:
		events += 1
		point = hit

func _initialize() -> void:
	call_deferred("_test")

func _shape(body: PhysicsBody3D, position: Vector3, size: Vector3) -> void:
	var collider := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = size
	collider.shape = box
	collider.position = position
	body.add_child(collider)

func _panel(car: Probe, node: MeshInstance3D, size: Vector3, height: float) -> void:
	var mesh := BoxMesh.new()
	mesh.size = size
	node.mesh = mesh
	node.position.y = height
	car.add_child(node)

func _case(n: int, end: int, size: Vector3, expected: int, gap: float = -1.0, offset: float = 0.0, extra_side: int = 0) -> Probe:
	var car := Probe.new()
	car.position = Vector3(n * 12, .67, 0)
	car.expected = expected
	car.collision_layer = 4
	car.collision_mask = 11
	car.gravity_scale = 0
	car.continuous_cd = true
	car.linear_damp_mode = RigidBody3D.DAMP_MODE_REPLACE
	car.max_contacts_reported = 32
	car.linear_velocity = Vector3(0, 0, end * 3.11)
	car.marks.marked.connect(car.marked)
	_shape(car, Vector3(0, .015, 0), Vector3(1.97, .78, 4.43))
	_panel(car, car.skin, Vector3(1.9, .78, 4.368), .015)
	_panel(car, car.bumper, Vector3(1.9, .2, 4.48), -.235)
	root.add_child(car)
	if gap >= 0:
		for side in [-1, 1]:
			var tile := StaticBody3D.new()
			tile.collision_mask = 0
			tile.collision_layer = 1
			# An unrelated box changes the wall's local shape index only.
			if side == extra_side:
				_shape(tile, Vector3(n * 12, 30, 0), Vector3.ONE)
			_shape(tile, Vector3(n * 12 + offset + side * (size.x + gap) * .5, .685, end * 3.25), size)
			root.add_child(tile)
		return car
	var wall := StaticBody3D.new()
	wall.collision_mask = 0
	wall.collision_layer = 1
	_shape(wall, Vector3(n * 12, .685, end * 3.25), size)
	root.add_child(wall)
	return car

func _test() -> void:
	var cases: Array[Probe] = []
	for end in [-1, 1]:
		cases.append(_case(cases.size(), end, Vector3(10, 3, .5), 1))
		cases.append(_case(cases.size(), end, Vector3(10, .12, .5), 0))
		cases.append(_case(cases.size(), end, Vector3(.12, 3, .5), 0))
	var seams: Array[Probe] = []
	for end in [-1, 1]:
		for gap in [0.0, 0.2]:
			seams.append(_case(cases.size() + seams.size(), end, Vector3(5, 3, .5), 1 if gap == 0 else 2, gap))
	var offsets: Array[Probe] = []
	for end in [-1, 1]:
		for offset in [-.8, -.5, .5, .8]:
			var n := cases.size() + seams.size() + offsets.size()
			offsets.append(_case(n, end, Vector3(5, 3, .5), 1, 0.0, offset))
		for side in [-1, 1]:
			for offset in [-.8, .8]:
				var n := cases.size() + seams.size() + offsets.size()
				offsets.append(_case(n, end, Vector3(5, 3, .5), 1, 0.0, offset, side))
	for i in 45:
		await physics_frame
	var passed := true
	for car in cases:
		var owner: int = car.marks._owners[0]
		var y := -.165 if car.expected == 1 else .015
		print("CONTACT605 ", car.events, " owner ", owner, " expected ", car.expected, " hit ", car.point)
		if car.events != 1 or owner != car.expected or absf(car.point.y - y) > .001:
			passed = false
	for car in seams:
		print("SEAM605 ", car.events, " expected ", car.expected)
		if car.events != car.expected: passed = false
	for car in offsets:
		var owner: int = car.marks._owners[0]
		print("CENTER605 ", car.events, " owner ", owner, " hit ", car.point)
		if car.events != 1 or owner != 1 or absf(car.point.x) > .001 or absf(car.point.y + .165) > .001:
			passed = false
	quit(0 if passed else 1)
