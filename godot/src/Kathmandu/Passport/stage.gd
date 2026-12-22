extends RefCounted

# A separate cutaway keeps both wrists within reach without moving the player
# to a mark or depending on the exact point where the desk prompt appeared.
var materials := {}

func box(parent: Node3D, at: Vector3, size: Vector3, color: String, glow := 0.0, metal := 0.0) -> MeshInstance3D:
	var key = [color,glow,metal]
	if not materials.has(key):
		var mat = StandardMaterial3D.new()
		mat.albedo_color = Color(color)
		mat.roughness = .68 if metal == 0 else .34
		mat.metallic = metal
		if glow > 0:
			mat.emission_enabled = true
			mat.emission = mat.albedo_color
			mat.emission_energy_multiplier = glow
		materials[key] = mat
	var block = BoxMesh.new()
	block.size = size
	block.material = materials[key]
	var node = MeshInstance3D.new()
	node.mesh = block
	parent.add_child(node)
	node.position = at
	if glow > 0:
		node.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return node

func oval(parent: Node3D, at: Vector3, size: Vector3, color: String) -> void:
	var shape = box(parent,at,Vector3.ONE,color)
	var sphere = SphereMesh.new()
	sphere.radial_segments = 16
	sphere.rings = 8
	sphere.material = shape.mesh.material
	shape.mesh = sphere
	shape.scale = size

func lamps(stage: Node3D) -> void:
	var env = Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color("425664")
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color("dbe6ef")
	env.ambient_light_energy = .66
	env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	var world = WorldEnvironment.new()
	world.environment = env
	stage.add_child(world)
	var key = DirectionalLight3D.new()
	stage.add_child(key)
	key.rotation_degrees = Vector3(-54,145,0)
	key.light_color = Color("ffe6cc")
	key.light_energy = 1.65
	key.shadow_enabled = true
	key.directional_shadow_max_distance = 6
	key.shadow_normal_bias = .35
	key.light_angular_distance = 1.4
	for pos in [Vector3(-.84,2.4,.51),Vector3(1.59,1.92,1.31),Vector3(1.84,1.19,-.64)]:
		var light = OmniLight3D.new()
		light.omni_range = 2.4
		light.light_color = Color("ffdbb0") if pos.x < 0 else Color("def2ff")
		light.light_energy = 1.15 if pos.y > 1.4 else .47
		light.position = pos
		stage.add_child(light)

func room(stage: Node3D) -> void:
	lamps(stage)
	box(stage,Vector3(.95,.027,0),Vector3(8,.056,8),"baa788")
	for side in [-1,1]:
		var z = 3.62*side
		var wall = box(stage,Vector3(1,1.9,z),Vector3(8,3.8,.1),"203945")
		wall.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		for i in range(-8,9):
			var x = 1+.43*i
			if i % 4 == 0:
				box(stage,Vector3(x,1.8,z*.96),Vector3(.192,3.6,.15),"613d2d")
				box(stage,Vector3(x,1.71,z*.935),Vector3(.045,.65,.02),"ffbd76",2.5)
			else:
				box(stage,Vector3(x,1.8,z*.98),Vector3(.405,1.9,.027),"264950")
		for height in [.98,2.33]:
			box(stage,Vector3(1,height,z*.942),Vector3(8,.017,.024),"bd854d",.12,.42)
		var end = 1+3.46*side
		wall = box(stage,Vector3(end,1.9,0),Vector3(.1,3.8,8),"425966")
		wall.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		for i in range(-12,13):
			box(stage,Vector3(end-side*.07,1.9,.302*i),Vector3(.062,3.8,.051),"714735")
		for height in [.98,2.33]:
			box(stage,Vector3(end-side*.105,height,0),Vector3(.02,.022,8),"ffbe79",1.3)
	box(stage,Vector3(1,1.115,0),Vector3(1.32,.11,2.91),"d4c3a9")
	box(stage,Vector3(1,.54,0),Vector3(1.13,1.04,2.73),"523327")
	for k in range(-18,19):
		box(stage,Vector3(1.577,.55,.072*k),Vector3(.042,.85,.059),"794935")
	box(stage,Vector3(1.6,.99,0),Vector3(.073,.032,2.7),"c69854",0,.66)
	box(stage,Vector3(1.61,1.036,0),Vector3(.046,.018,2.67),"ffbb6c",1.2)
	box(stage,Vector3(1.29,1.177,0),Vector3(.43,.014,.61),"213438")
	box(stage,Vector3(1.29,1.185,0),Vector3(.412,.003,.59),"275052")
	box(stage,Vector3(1.18,1.194,-.204),Vector3(.144,.012,.012),"bf965d",0,.56)
	box(stage,Vector3(1.14,1.194,-.204),Vector3(.043,.014,.014),"223239")
