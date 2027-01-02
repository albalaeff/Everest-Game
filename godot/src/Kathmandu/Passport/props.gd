extends "stage.gd"

const Pair = preload("pair.gd")
const FOIL = "e8b665"
const AQUA = "5edbfa"
const INK = "2c526b"
const PAPER = "f2dfbe"
const WINE = "8e1f31"

var base := Node3D.new()
var leaf := Node3D.new()
var beams: Array[Node3D] = []
var indicator: MeshInstance3D
var progress: MeshInstance3D
var status: Label3D
var light: OmniLight3D

# The desk pose keeps the hips stationary. At the lower belt edge the
# traveller's right thigh reaches (105, 137) mm in the horizontal plane.
# Follow that fuller section all the way round, including between rivets.
static func waist(a: float, y: float, offset := 0.0) -> Vector3:
	return Vector3(.010+(.148+offset)*cos(a),y,.002+(.183+offset)*sin(a))

static func panel(strip: SurfaceTool, a: Vector3, b: Vector3, c: Vector3, d: Vector3, dye: Color) -> void:
	strip.set_color(dye)
	for p in [a,b,c,a,c,d]:
		strip.add_vertex(p)

# The two tabs have different reaches. Each wraps down over the actual belt
# before turning out to join the back panel, behind the passport slot.
func hanger(strip: SurfaceTool, bag: Node3D, angle: float, x: float) -> void:
	var left = angle+.072
	var right = angle-.072
	var rows = []
	for y in [.943,.918]:
		rows.append([waist(left,y,.004),waist(right,y,.004),
			waist(right,y,-.001),waist(left,y,-.001)])
	var end = Pair.Traveler.BAG_CENTER+Vector3(x,-.025,-.022)
	rows.append([end+Vector3(-.012,0,0),end+Vector3(.012,0,0),
		end+Vector3(.012,0,-.005),end+Vector3(-.012,0,-.005)])
	for i in 2:
		var top = rows[i]
		var bottom = rows[i+1]
		for j in 4:
			var k = (j+1)%4
			panel(strip,top[j],top[k],bottom[k],bottom[j],Color("81462b") if j == 0 else Color("432516"))
	panel(strip,rows[0][3],rows[0][2],rows[0][1],rows[0][0],Color("965632"))
	oval(bag,waist(angle,.933,.004),Vector3(.009,.009,.008),"c59c5e")

func belt(bag: Node3D) -> void:
	var strip := SurfaceTool.new()
	strip.begin(Mesh.PRIMITIVE_TRIANGLES)
	# Height and inset of the burnished edges, from the lining out and back.
	var profile = [Vector2(.914,-.014),Vector2(.914,-.002),Vector2(.916,0),
		Vector2(.946,0),Vector2(.948,-.002),Vector2(.948,-.014)]
	var dyes = [Color("392016"),Color("442316"),Color("5e3422"),Color("8c5030"),Color("4b2a1e")]
	var step_angle = TAU/144
	for i in 144:
		var a = step_angle*i
		var b = step_angle*(i+1)
		for j in dyes.size():
			var p = profile[j]
			var q = profile[j+1]
			panel(strip,waist(a,p.x,p.y),waist(b,p.x,p.y),waist(b,q.x,q.y),waist(a,q.x,q.y),dyes[j])
		for y in [.919,.943]:
			var stop = a+step_angle*.62
			panel(strip,waist(a,y,.0004),waist(stop,y,.0004),
				waist(stop,y+.0009,.0004),waist(a,y+.0009,.0004),Color("bb8651"))
	hanger(strip,bag,1.40,-.068)
	hanger(strip,bag,.88,.031)
	var hide := StandardMaterial3D.new()
	hide.vertex_color_use_as_albedo = true
	hide.vertex_color_is_srgb = true
	hide.roughness = .61
	strip.set_material(hide)
	strip.generate_normals()
	strip.index()
	var band := MeshInstance3D.new()
	band.mesh = strip.commit()
	bag.add_child(band)

func pouch(stage: Node3D) -> void:
	var bag = Node3D.new()
	stage.add_child(bag)
	bag.transform = Pair.OPPOSITE
	belt(bag)
	var pocket = Node3D.new()
	bag.add_child(pocket)
	pocket.position = Pair.Traveler.BAG_CENTER
	for z in [-.022,.00725]:
		var thickness = .006 if z < 0 else .0025
		box(pocket,Vector3(0,-.03165,z),Vector3(.172,.0633,thickness),"865035")
		box(pocket,Vector3(0,-.004,z),Vector3(.172,.007,thickness+.0002),"562e22")
	for x in [-.083,.083]:
		box(pocket,Vector3(x,-.03165,-.0065),Vector3(.006,.0633,.025),"532d21")
	box(pocket,Vector3(0,-.0663,-.00825),Vector3(.172,.006,.0335),"532d21")
	for x in [-.068,.031]:
		oval(pocket,Vector3(x,-.017,.0085),Vector3(.008,.008,.0038),"c59c5e")
	for i in 22:
		box(pocket,Vector3(-.074+i*.007,-.054,.00869),Vector3(.004,.00085,.00031),"c09966")

func binding(parent: Node3D, y: float) -> void:
	for z in [-.038,.038]:
		box(parent,Vector3(0,y,z),Vector3(.113,.00010,.00049),FOIL,.04,.47)
	for x in [-.0565,.0565]:
		box(parent,Vector3(x,y,0),Vector3(.00049,.00010,.076),FOIL,.04,.47)
	for side in [-1,1]:
		var ridge = box(parent,Vector3(.008,y,.009*side),Vector3(.025,.0001,.0013),FOIL,.08,.51)
		ridge.rotation.y = side*.82
	box(parent,Vector3(-.011,y,0),Vector3(.00078,.00010,.045),FOIL,.08,.47)

func page(parent: Node3D, y: float, normal: float) -> void:
	box(parent,Vector3(.05,y,0),Vector3(.003,.0001,.073),"b66f35")
	for i in 5:
		box(parent,Vector3(.036-i*.008,y,.018),Vector3(.002,.0001,.021+i%3*.004),INK)
	if parent == base:
		box(parent,Vector3(.012,y,-.019),Vector3(.046,.0001,.033),INK)
		oval(parent,Vector3(.02,y+.00006,-.019),Vector3(.018,.00014,.014),PAPER)
		oval(parent,Vector3(.001,y+.00006,-.019),Vector3(.012,.00014,.026),PAPER)
	else:
		for i in 5:
			box(parent,Vector3(.036-i*.008,y,-.019),Vector3(.002,.0001,.029),INK)
	for i in 3:
		box(parent,Vector3(-.023-i*.008,y,0),Vector3(.002,.0001,.070-i*.006),INK)
	beams.append(box(parent,Vector3(0,y+.00029*normal,0),Vector3(.005,.00025,.085),AQUA,2.4))

func booklet(stage: Node3D) -> void:
	stage.add_child(base)
	stage.add_child(leaf)
	box(base,Vector3(0,-.0026,0),Vector3(.125,.0008,.088),WINE)
	box(base,Vector3(0,-.0011,0),Vector3(.1242,.0022,.087),PAPER)
	box(base,Vector3(0,-.0015,-.0435),Vector3(.125,.003,.001),WINE)
	box(leaf,Vector3(0,.0011,0),Vector3(.125,.0008,.088),WINE)
	box(leaf,Vector3(0,-.0004,0),Vector3(.1242,.0022,.087),PAPER)
	binding(base,-.00306)
	binding(leaf,.00156)
	page(base,.00007,1)
	page(leaf,-.00157,-1)

func computer(stage: Node3D) -> void:
	box(stage,Vector3(1.097,1.542,-.72),Vector3(.067,.352,.58),"182329")
	box(stage,Vector3(1.192,1.335,-.72),Vector3(.06,.27,.071),"957553",0,.45)
	box(stage,Vector3(1.18,1.187,-.72),Vector3(.24,.033,.39),"253039")
	box(stage,Vector3(1.062,1.542,-.72),Vector3(.005,.299,.515),"163849",.27)
	box(stage,Vector3(1.057,1.56,-.56),Vector3(.003,.128,.116),"25495b",.45)
	oval(stage,Vector3(1.053,1.58,-.56),Vector3(.004,.052,.046),"b8e3ea")
	oval(stage,Vector3(1.053,1.523,-.56),Vector3(.004,.042,.084),"b8e3ea")
	for i in 4:
		var length = [.205,.167,.223,.149][i]
		box(stage,Vector3(1.056,1.574-i*.022,-.659-length/2),Vector3(.002,.006,length),"6399a1",.45)
	status = Label3D.new()
	status.position = Vector3(1.052,1.63,-.795)
	status.rotation.y = -PI/2
	status.font = preload("res://fonts/Khand.ttf")
	status.double_sided = false
	status.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	status.font_size = 72
	status.pixel_size = .00055
	status.outline_size = 0
	status.modulate = Color("acfffd")
	stage.add_child(status)
	box(stage,Vector3(1.055,1.445,-.72),Vector3(.002,.016,.42),"315960",.5)
	progress = box(stage,Vector3(1.052,1.445,-.72),Vector3(.002,.012,.42),AQUA,1.35)
	box(stage,Vector3(.611,1.187,-.01),Vector3(.274,.034,.256),"223038")
	box(stage,Vector3(.611,1.206,-.01),Vector3(.207,.005,.194),"29505c",.15)
	indicator = box(stage,Vector3(.487,1.205,-.01),Vector3(.005,.002,.1),AQUA,1.4)
	light = OmniLight3D.new()
	light.light_color = Color(AQUA)
	light.omni_range = .265
	light.light_energy = .038
	stage.add_child(light)

func build(stage: Node3D) -> void:
	room(stage)
	computer(stage)
	booklet(stage)
	pouch(stage)

func show_pose(actors: Pair, t: float) -> void:
	base.transform = actors.book
	leaf.transform = actors.lid
	var scan = t >= Pair.SCAN_START and t < Pair.SCAN_END
	var ratio = clampf(inverse_lerp(Pair.SCAN_START,Pair.SCAN_END,t),0,1)
	indicator.visible = scan
	for beam in beams:
		beam.visible = scan
		beam.position.x = lerpf(-.057,.057,ratio)
	light.position = base.transform*Vector3(beams[0].position.x,.074,-.04)
	light.visible = scan
	progress.visible = ratio > 0
	progress.scale.z = maxf(ratio,.001)
	progress.position.z = -.93+.21*ratio
	status.text = "Scanning" if scan else ("Scan complete" if ratio == 1 else "Document")
